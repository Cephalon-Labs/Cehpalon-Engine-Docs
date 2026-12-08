// ADR-0056 mechanism A spike: can a host-registered OnActivityImport subscriber continue an allowlisted
// peer's traceparent on hosting's not-yet-started request activity? M0 evidence only; not Engine code.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cehpalon.Engine.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var output = args.Length > 0 ? args[0] : "spike-results.json";
var pki = Pki.Create();
Spike.Allowlist[Pki.Thumb(pki.Allowed)] = 0;

using var allSubscription = DiagnosticListener.AllListeners.Subscribe(new AllListenersObserver());

var localRoot = await Host.StartAsync(pki, localRootPropagator: true);
var control = await Host.StartAsync(pki, localRootPropagator: false);
Spike.SubscribeCompetitorFirst = true;
var reversed = await Host.StartAsync(pki, localRootPropagator: true);
Spike.SubscribeCompetitorFirst = false;

var results = new JsonArray();
var claims = new JsonObject();

// 1. Sampling modes x ingress cases over HTTP/1.1 with a single keep-alive connection per client.
string[] modes = ["diag-only", "all", "all+traceid", "all+traceid+unmasked", "propagation", "none", "none+empty-source-listener"];
foreach (var mode in modes)
{
    using var listener = Spike.Listen(mode);
    Spike.HookEnabled = true;
    Spike.MaskFlags = !mode.EndsWith("+unmasked");
    using var allowed = Host.Client(pki, pki.Allowed, HttpVersion.Version11);
    using var other = Host.Client(pki, pki.NotAllowed, HttpVersion.Version11);
    using var anonymous = Host.Client(pki, null, HttpVersion.Version11);
    var cases = new (string Name, HttpClient Client, string[]? Values, (string, string)[] Extra)[]
    {
        ("allowlisted-flags-01", allowed, [Tp.New("01")], []),
        ("allowlisted-flags-00", allowed, [Tp.New("00")], []),
        ("allowlisted-missing", allowed, null, []),
        ("allowlisted-duplicate", allowed, [Tp.New("01"), Tp.New("01")], []),
        ("allowlisted-malformed", allowed, ["00-zz" + new string('0', 50)], []),
        ("allowlisted-version-ff", allowed, ["ff" + Tp.New("01")[2..]], []),
        ("not-allowlisted", other, [Tp.New("01")], []),
        ("not-allowlisted-spoofed-headers", other, [Tp.New("01")],
            [("X-Forwarded-For", "127.0.0.1"), ("X-Forwarded-Proto", "https"),
             ("X-Forwarded-Client-Cert", "Hash=" + Pki.Thumb(pki.Allowed)), ("X-Client-Cert", Convert.ToBase64String(pki.Allowed.RawData))]),
        ("no-client-certificate", anonymous, [Tp.New("01")], []),
    };
    foreach (var c in cases)
        results.Add(await Probe.Send(c.Client, localRoot.Uri, mode, c.Name, c.Values, c.Extra));
    Spike.MaskFlags = true;
}
claims["empty_source_listener_saw_hosting_activity_starts"] = Volatile.Read(ref Spike.EmptySourceStarts);

// 2. HTTP/2: concurrent streams on one allowlisted connection beside a concurrent non-allowlisted connection.
using (Spike.Listen("all"))
{
    Spike.HookEnabled = true;
    using var allowed2 = Host.Client(pki, pki.Allowed, HttpVersion.Version20);
    using var other2 = Host.Client(pki, pki.NotAllowed, HttpVersion.Version20);
    Spike.HoldHandlers = true;
    Volatile.Write(ref Spike.PeakInFlight, 0);
    var tasks = new List<Task<JsonObject>>();
    for (var i = 0; i < 16; i++)
    {
        tasks.Add(Probe.Send(allowed2, localRoot.Uri, "all", $"h2-allowlisted-{i}", [Tp.New("01")], []));
        tasks.Add(Probe.Send(other2, localRoot.Uri, "all", $"h2-not-allowlisted-{i}", [Tp.New("01")], []));
    }
    foreach (var r in await Task.WhenAll(tasks)) results.Add(r);
    Spike.HoldHandlers = false;
    claims["h2_peak_requests_in_flight_on_server"] = Volatile.Read(ref Spike.PeakInFlight);
}

// 3. Allowlist removal mid-connection (HTTP/1.1 keep-alive), then restore.
using (Spike.Listen("all"))
{
    Spike.HookEnabled = true;
    using var allowed = Host.Client(pki, pki.Allowed, HttpVersion.Version11);
    results.Add(await Probe.Send(allowed, localRoot.Uri, "all", "removal-before", [Tp.New("01")], []));
    Spike.Allowlist.TryRemove(Pki.Thumb(pki.Allowed), out _);
    results.Add(await Probe.Send(allowed, localRoot.Uri, "all", "removal-after", [Tp.New("01")], []));
    Spike.Allowlist[Pki.Thumb(pki.Allowed)] = 0;
}

// 4. A second OnActivityImport subscriber that sets its own parent, subscribed after or before the hook.
using (Spike.Listen("all"))
{
    Spike.HookEnabled = true;
    Spike.CompetitorEnabled = true;
    using var allowed = Host.Client(pki, pki.Allowed, HttpVersion.Version11);
    results.Add(await Probe.Send(allowed, localRoot.Uri, "all", "competing-subscriber-subscribed-after-hook", [Tp.New("01")], []));
    using var allowedReversed = Host.Client(pki, pki.Allowed, HttpVersion.Version11);
    results.Add(await Probe.Send(allowedReversed, reversed.Uri, "all", "competing-subscriber-subscribed-before-hook", [Tp.New("01")], []));
    Spike.CompetitorEnabled = false;
}

// 5. Handshake refusal: a self-signed client certificate outside the fixture CA.
var seenBefore = Volatile.Read(ref Spike.RequestsSeen);
string refusal;
using (var rogue = Host.Client(pki, pki.Rogue, HttpVersion.Version11))
{
    try { await rogue.GetAsync(new Uri(localRoot.Uri, "/probe")); refusal = "request-completed"; }
    catch (HttpRequestException e) { refusal = "refused:" + (e.InnerException?.GetType().Name ?? e.GetType().Name); }
}
claims["handshake_refusal"] = new JsonObject
{
    ["outcome"] = refusal,
    ["requests_processed_during_attempt"] = Volatile.Read(ref Spike.RequestsSeen) - seenBefore,
};

// 6. Control: default propagator, hook off. Hosting adopts any caller parent, which proves detection works.
using (Spike.Listen("all"))
{
    Spike.HookEnabled = false;
    using var other = Host.Client(pki, pki.NotAllowed, HttpVersion.Version11);
    results.Add(await Probe.Send(other, control.Uri, "all", "control-default-propagator", [Tp.New("01")], []));
    using var local = Host.Client(pki, pki.NotAllowed, HttpVersion.Version11);
    results.Add(await Probe.Send(local, localRoot.Uri, "all", "control-local-root-hook-off", [Tp.New("01")], []));
}

await localRoot.App.StopAsync();
await control.App.StopAsync();
await reversed.App.StopAsync();

var report = new JsonObject
{
    ["spike"] = "ADR-0056 mechanism A (OnActivityImport) M0",
    ["runtime"] = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
    ["aspnetcore"] = typeof(WebApplication).Assembly.GetName().Version?.ToString(),
    ["os"] = System.Runtime.InteropServices.RuntimeInformation.OSDescription,
    ["claims"] = claims,
    ["results"] = results,
};
File.WriteAllText(output, report.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"wrote {results.Count} results to {output}");

static class Spike
{
    public static volatile bool HookEnabled;
    public static volatile bool CompetitorEnabled;
    public static volatile bool SubscribeCompetitorFirst;
    public static volatile bool MaskFlags = true;
    public static volatile bool HoldHandlers;
    public static int InFlight;
    public static int PeakInFlight;
    public static int EmptySourceStarts;
    public static int RequestsSeen;
    public static readonly ConcurrentDictionary<string, byte> Allowlist = new(StringComparer.Ordinal);
    public static readonly ActivityTraceId CompetitorTrace = ActivityTraceId.CreateRandom();

    [ThreadStatic] public static JsonObject? LastSample;

    public static IDisposable Listen(string mode)
    {
        if (mode == "diag-only") return new Nothing();
        var sampled = mode == "none+empty-source-listener" ? "none" : mode.Replace("+unmasked", "");
        var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> o) =>
            {
                // A ratio sampler reads the trace ID; that read fixes the ID the activity is created with.
                var read = sampled == "all+traceid" ? o.TraceId.ToHexString() : null;
                LastSample = new JsonObject
                {
                    ["mode"] = mode,
                    ["parent_is_default"] = o.Parent == default,
                    ["parent_trace"] = o.Parent.TraceId.ToHexString(),
                    ["parent_is_remote"] = o.Parent.IsRemote,
                    ["trace_id_read_by_sampler"] = read,
                };
                return sampled switch
                {
                    "all" or "all+traceid" => ActivitySamplingResult.AllDataAndRecorded,
                    "propagation" => ActivitySamplingResult.PropagationData,
                    _ => ActivitySamplingResult.None,
                };
            },
        };
        ActivitySource.AddActivityListener(listener);
        if (mode != "none+empty-source-listener") return listener;
        // Listens to the empty-name source that source-less activities report to, as legacy-activity support does.
        var legacy = new ActivityListener
        {
            ShouldListenTo = s => s.Name.Length == 0,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.PropagationData,
            ActivityStarted = a =>
            {
                if (a.OperationName == "Microsoft.AspNetCore.Hosting.HttpRequestIn") Interlocked.Increment(ref EmptySourceStarts);
            },
        };
        ActivitySource.AddActivityListener(legacy);
        return new Both(listener, legacy);
    }

    private sealed class Both(IDisposable a, IDisposable b) : IDisposable
    {
        public void Dispose() { a.Dispose(); b.Dispose(); }
    }

    public static JsonObject Snapshot(Activity a) => new()
    {
        ["trace"] = a.TraceId.ToHexString(),
        ["parent_span"] = a.ParentSpanId.ToHexString(),
        ["has_remote_parent"] = a.HasRemoteParent,
        ["recorded"] = a.Recorded,
        ["all_data"] = a.IsAllDataRequested,
        ["flags"] = a.ActivityTraceFlags.ToString(),
        ["started"] = a.StartTimeUtc != default,
        ["source"] = a.Source.Name,
    };

    public static void OnImport(Activity activity, object? payload)
    {
        if (!HookEnabled || payload is not HttpContext ctx) return;
        var record = new JsonObject { ["sample"] = LastSample?.DeepClone(), ["before"] = Snapshot(activity) };
        LastSample = null;
        var thumb = ctx.Connection.ClientCertificate is { } cert ? Pki.Thumb(cert) : null;
        record["peer"] = thumb is null ? "none" : Allowlist.ContainsKey(thumb) ? "allowlisted" : "not-allowlisted";
        var values = ctx.Request.Headers["traceparent"].ToArray();
        record["traceparent_values_seen"] = values.Length;
        string decision;
        if (thumb is null || !Allowlist.ContainsKey(thumb)) decision = "local-root:peer";
        else if (TraceParent.ParseOrNull(values) is not { } tp) decision = "local-root:value";
        else
        {
            // Flags come from local policy: keep only the local sampler's Recorded bit. The random-trace-ID bit
            // describes the locally generated ID, which the caller's ID replaces, so it must not be carried over.
            try
            {
                var flags = MaskFlags ? activity.ActivityTraceFlags & ActivityTraceFlags.Recorded : activity.ActivityTraceFlags;
                activity.SetParentId(tp.TraceId, tp.ParentSpanId, flags);
                decision = activity.TraceId == tp.TraceId && activity.ParentSpanId == tp.ParentSpanId
                    ? "set-parent:applied" : "set-parent:ignored";
            }
            catch (Exception e) { decision = "set-parent:threw:" + e.GetType().Name; }
        }
        record["decision"] = decision;
        record["after"] = Snapshot(activity);
        ctx.Items["spike.hook"] = record;
    }

    public static void OnCompetitorImport(Activity activity, object? payload)
    {
        if (!CompetitorEnabled || payload is not HttpContext ctx) return;
        activity.SetParentId(CompetitorTrace, ActivitySpanId.CreateRandom(), activity.ActivityTraceFlags);
        ctx.Items["spike.competitor"] = activity.TraceId == CompetitorTrace ? "applied" : "ignored";
    }

    private sealed class Nothing : IDisposable { public void Dispose() { } }
}

sealed class AllListenersObserver : IObserver<DiagnosticListener>
{
    public void OnNext(DiagnosticListener listener)
    {
        if (listener.Name != "Microsoft.AspNetCore") return;
        // Enable only the request activity name, so hosting keeps calling Activity.Start itself.
        static bool IsEnabled(string name, object? a, object? b) => name == "Microsoft.AspNetCore.Hosting.HttpRequestIn";
        if (Spike.SubscribeCompetitorFirst)
        {
            listener.Subscribe(new Ignore(), IsEnabled, Spike.OnCompetitorImport, null);
            listener.Subscribe(new Ignore(), IsEnabled, Spike.OnImport, null);
        }
        else
        {
            listener.Subscribe(new Ignore(), IsEnabled, Spike.OnImport, null);
            listener.Subscribe(new Ignore(), IsEnabled, Spike.OnCompetitorImport, null);
        }
    }
    public void OnCompleted() { }
    public void OnError(Exception error) { }
    private sealed class Ignore : IObserver<KeyValuePair<string, object?>>
    {
        public void OnNext(KeyValuePair<string, object?> value) { }
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}

sealed record Host(WebApplication App, Uri Uri)
{
    public static async Task<Host> StartAsync(Pki pki, bool localRootPropagator)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        if (localRootPropagator)
            builder.Services.AddSingleton<DistributedContextPropagator>(new LocalRootIngressPropagator());
        builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0, l =>
        {
            l.Protocols = HttpProtocols.Http1AndHttp2;
            l.UseHttps(h =>
            {
                h.ServerCertificate = pki.Server;
                h.ClientCertificateMode = ClientCertificateMode.AllowCertificate;
                h.ClientCertificateValidation = (cert, _, _) => pki.Validate(cert);
            });
        }));
        var app = builder.Build();
        app.MapGet("/probe", async (HttpContext ctx) =>
        {
            Interlocked.Increment(ref Spike.RequestsSeen);
            var inFlight = Interlocked.Increment(ref Spike.InFlight);
            int peak;
            while (inFlight > (peak = Volatile.Read(ref Spike.PeakInFlight)) &&
                   Interlocked.CompareExchange(ref Spike.PeakInFlight, inFlight, peak) != peak) { }
            if (Spike.HoldHandlers) await Task.Delay(200);
            Interlocked.Decrement(ref Spike.InFlight);
            var a = Activity.Current;
            var egress = new Dictionary<string, string>();
            ctx.RequestServices.GetRequiredService<DistributedContextPropagator>()
                .Inject(a, egress, static (c, k, v) => ((Dictionary<string, string>)c!)[k] = v);
            return Results.Json(new JsonObject
            {
                ["connection"] = ctx.Connection.Id,
                ["protocol"] = ctx.Request.Protocol,
                ["handler_activity"] = a is null ? null : Spike.Snapshot(a),
                ["handler_activity_is_hosting"] = a?.OperationName == "Microsoft.AspNetCore.Hosting.HttpRequestIn",
                ["egress_traceparent"] = egress.GetValueOrDefault("traceparent"),
                ["hook"] = (ctx.Items["spike.hook"] as JsonObject)?.DeepClone(),
                ["competitor"] = ctx.Items["spike.competitor"] as string,
            });
        });
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new Host(app, new Uri(address));
    }

    public static HttpClient Client(Pki pki, X509Certificate2? cert, Version version)
    {
        var handler = new SocketsHttpHandler
        {
            ActivityHeadersPropagator = null,
            MaxConnectionsPerServer = 1,
            PooledConnectionLifetime = Timeout.InfiniteTimeSpan,
        };
        var serverThumb = Pki.Thumb(pki.Server);
        handler.SslOptions.RemoteCertificateValidationCallback = (_, c, _, _) => c is X509Certificate2 x && Pki.Thumb(x) == serverThumb;
        if (cert is not null)
        {
            handler.SslOptions.ClientCertificates = [cert];
            handler.SslOptions.LocalCertificateSelectionCallback = (_, _, _, _, _) => cert;
        }
        return new HttpClient(handler) { DefaultRequestVersion = version, DefaultVersionPolicy = HttpVersionPolicy.RequestVersionExact };
    }
}

static class Probe
{
    public static async Task<JsonObject> Send(HttpClient client, Uri baseUri, string mode, string name, string[]? traceparents, (string Name, string Value)[] extra)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, "/probe"))
        {
            Version = client.DefaultRequestVersion,
            VersionPolicy = client.DefaultVersionPolicy,
        };
        foreach (var value in traceparents ?? []) request.Headers.TryAddWithoutValidation("traceparent", value);
        foreach (var (n, v) in extra) request.Headers.TryAddWithoutValidation(n, v);
        using var response = await client.SendAsync(request);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        var echoed = response.Headers.Select(h => h.Key.ToLowerInvariant())
            .Where(h => h is "traceparent" or "tracestate" or "baggage" or "traceresponse").ToArray();
        var caller = traceparents is [var one] && one.Length == 55 ? one : null;
        var callerTrace = caller?.Substring(3, 32);
        var allCallerTraces = (traceparents ?? []).Where(t => t.Length == 55).Select(t => t.Substring(3, 32)).ToArray();
        var callerSpan = caller?.Substring(36, 16);
        var handler = body["handler_activity"];
        string observed = handler is null ? "no-activity"
            : (string?)handler["trace"] == callerTrace && (string?)handler["parent_span"] == callerSpan ? "continued"
            : "local";
        var egress = (string?)body["egress_traceparent"];
        return new JsonObject
        {
            ["mode"] = mode,
            ["case"] = name,
            ["status"] = (int)response.StatusCode,
            ["caller_traceparent"] = traceparents is null ? null : string.Join(" | ", traceparents),
            ["observed"] = observed,
            ["egress_flags"] = egress?[^2..],
            ["caller_id_in_egress"] = egress is not null && allCallerTraces.Any(egress.Contains),
            ["caller_id_in_handler"] = handler is not null && allCallerTraces.Contains((string?)handler["trace"]),
            ["echoed_trace_headers"] = new JsonArray(echoed.Select(e => (JsonNode?)e).ToArray()),
            ["server"] = body,
        };
    }
}

static class Tp
{
    public static string New(string flags) =>
        $"00-{ActivityTraceId.CreateRandom().ToHexString()}-{ActivitySpanId.CreateRandom().ToHexString()}-{flags}";
}

sealed record Pki(X509Certificate2 Ca, X509Certificate2 Server, X509Certificate2 Allowed, X509Certificate2 NotAllowed, X509Certificate2 Rogue)
{
    public static string Thumb(X509Certificate2 c) => c.GetCertHashString(HashAlgorithmName.SHA256);

    public bool Validate(X509Certificate2 cert)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(Ca);
        // The fixture CA publishes no revocation data; a real host states its own revocation policy.
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.2"));
        return chain.Build(cert);
    }

    public static Pki Create()
    {
        var now = DateTimeOffset.UtcNow;
        using var caKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var caReq = new CertificateRequest("CN=ADR-0056 spike CA", caKey, HashAlgorithmName.SHA256);
        caReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        caReq.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        var ca = Reload(caReq.CreateSelfSigned(now.AddHours(-1), now.AddDays(1)));
        return new Pki(ca, Issue(ca, "localhost", server: true), Issue(ca, "allowlisted-peer", false),
            Issue(ca, "other-peer", false), SelfSigned("rogue-peer"));
    }

    private static X509Certificate2 Issue(X509Certificate2 ca, string cn, bool server)
    {
        var now = DateTimeOffset.UtcNow;
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var req = Leaf(cn, key, server);
        using var issued = req.Create(ca, now.AddMinutes(-30), now.AddHours(12), RandomNumberGenerator.GetBytes(12));
        return Reload(issued.CopyWithPrivateKey(key));
    }

    private static X509Certificate2 SelfSigned(string cn)
    {
        var now = DateTimeOffset.UtcNow;
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return Reload(Leaf(cn, key, server: false).CreateSelfSigned(now.AddMinutes(-30), now.AddHours(12)));
    }

    private static CertificateRequest Leaf(string cn, ECDsa key, bool server)
    {
        var req = new CertificateRequest("CN=" + cn, key, HashAlgorithmName.SHA256);
        req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            [new Oid(server ? "1.3.6.1.5.5.7.3.1" : "1.3.6.1.5.5.7.3.2")], false));
        if (server)
        {
            var san = new SubjectAlternativeNameBuilder();
            san.AddDnsName("localhost");
            san.AddIpAddress(IPAddress.Loopback);
            req.CertificateExtensions.Add(san.Build());
        }
        return req;
    }

    // Windows SChannel cannot use ephemeral keys; a PKCS#12 round trip gives the key a provider.
    private static X509Certificate2 Reload(X509Certificate2 c)
    {
        using (c) return X509CertificateLoader.LoadPkcs12(c.Export(X509ContentType.Pkcs12), null);
    }
}
