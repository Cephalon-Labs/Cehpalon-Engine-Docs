// ADR-0056 mechanism B spike: a host middleware step that starts its own request-scoped activity whose remote
// parent is an allowlisted peer's validated traceparent. M0 evidence only; not Engine code.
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
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.AspNetCore.Server.Kestrel.Https;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var output = args.Length > 0 ? args[0] : "spike-results.json";
var pki = Pki.Create();
Spike.Allowlist[Pki.Thumb(pki.Allowed)] = 0;

// The step's own listener: parent-based on the locally decided flags, and never below PropagationData.
using var stepListener = new ActivityListener
{
    ShouldListenTo = s => s.Name == Spike.SourceName,
    Sample = (ref ActivityCreationOptions<ActivityContext> o) =>
    {
        Spike.LastStepSample = new JsonObject
        {
            ["parent_trace"] = o.Parent.TraceId.ToHexString(),
            ["parent_is_remote"] = o.Parent.IsRemote,
            ["parent_flags"] = o.Parent.TraceFlags.ToString(),
            ["trace_id_seen"] = o.TraceId.ToHexString(),
        };
        return (o.Parent.TraceFlags & ActivityTraceFlags.Recorded) != 0
            ? ActivitySamplingResult.AllDataAndRecorded : ActivitySamplingResult.PropagationData;
    },
    ActivityStopped = a => Spike.Stops.AddOrUpdate(a.SpanId.ToHexString(), 1, (_, n) => n + 1),
};
ActivitySource.AddActivityListener(stepListener);

var host = await Host.StartAsync(pki, localRootPropagator: true, step: true);
var control = await Host.StartAsync(pki, localRootPropagator: false, step: false);

var results = new JsonArray();
var claims = new JsonObject();

// 1. Hosting sampling modes x ingress cases over HTTP/1.1 keep-alive.
string[] modes = ["hosting-all", "hosting-propagation", "hosting-none"];
foreach (var mode in modes)
{
    using var listener = Spike.ListenHosting(mode);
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
        results.Add(await Probe.Send(c.Client, host.Uri, "/probe", mode, c.Name, c.Values, c.Extra));
}

// 2. HTTP/2: streams held concurrently on one allowlisted and one non-allowlisted connection.
using (Spike.ListenHosting("hosting-all"))
{
    using var allowed2 = Host.Client(pki, pki.Allowed, HttpVersion.Version20);
    using var other2 = Host.Client(pki, pki.NotAllowed, HttpVersion.Version20);
    Spike.HoldHandlers = true;
    Volatile.Write(ref Spike.PeakInFlight, 0);
    var tasks = new List<Task<JsonObject>>();
    for (var i = 0; i < 16; i++)
    {
        tasks.Add(Probe.Send(allowed2, host.Uri, "/probe", "hosting-all", $"h2-allowlisted-{i}", [Tp.New("01")], []));
        tasks.Add(Probe.Send(other2, host.Uri, "/probe", "hosting-all", $"h2-not-allowlisted-{i}", [Tp.New("01")], []));
    }
    foreach (var r in await Task.WhenAll(tasks)) results.Add(r);
    Spike.HoldHandlers = false;
    claims["h2_peak_requests_in_flight_on_server"] = Volatile.Read(ref Spike.PeakInFlight);
}

// 3. Allowlist removal mid-connection on HTTP/1.1 and on HTTP/2.
using (Spike.ListenHosting("hosting-all"))
{
    foreach (var version in new[] { HttpVersion.Version11, HttpVersion.Version20 })
    {
        using var allowed = Host.Client(pki, pki.Allowed, version);
        var tag = version == HttpVersion.Version20 ? "h2" : "h1";
        results.Add(await Probe.Send(allowed, host.Uri, "/probe", "hosting-all", $"removal-before-{tag}", [Tp.New("01")], []));
        Spike.Allowlist.TryRemove(Pki.Thumb(pki.Allowed), out _);
        results.Add(await Probe.Send(allowed, host.Uri, "/probe", "hosting-all", $"removal-after-{tag}", [Tp.New("01")], []));
        Spike.Allowlist[Pki.Thumb(pki.Allowed)] = 0;
    }
}

// 4. Lifecycle: a faulting endpoint and a client abort, each on an allowlisted continuation.
using (Spike.ListenHosting("hosting-all"))
{
    using var allowed = Host.Client(pki, pki.Allowed, HttpVersion.Version11);
    var fault = await Probe.Send(allowed, host.Uri, "/fault", "hosting-all", "lifecycle-fault", [Tp.New("01")], []);
    results.Add(fault);
    using var aborting = Host.Client(pki, pki.Allowed, HttpVersion.Version11);
    using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
    using var slow = new HttpRequestMessage(HttpMethod.Get, new Uri(host.Uri, "/slow"));
    slow.Headers.TryAddWithoutValidation("traceparent", Tp.New("01"));
    slow.Headers.TryAddWithoutValidation("x-spike-case", "hosting-all/lifecycle-client-abort");
    string abort;
    try { using var _ = await aborting.SendAsync(slow, cts.Token); abort = "completed"; }
    catch (OperationCanceledException) { abort = "client-cancelled"; }
    claims["client_abort"] = abort;
}

// 5. Handshake refusal for a certificate outside the fixture CA.
var seenBefore = Volatile.Read(ref Spike.RequestsSeen);
string refusal;
using (var rogue = Host.Client(pki, pki.Rogue, HttpVersion.Version11))
{
    try { await rogue.GetAsync(new Uri(host.Uri, "/probe")); refusal = "request-completed"; }
    catch (HttpRequestException e) { refusal = "refused:" + (e.InnerException?.GetType().Name ?? e.GetType().Name); }
}
claims["handshake_refusal"] = new JsonObject
{
    ["outcome"] = refusal,
    ["requests_processed_during_attempt"] = Volatile.Read(ref Spike.RequestsSeen) - seenBefore,
};

// 6. Control: default propagator and no step; hosting adopts the caller's parent.
using (Spike.ListenHosting("hosting-all"))
{
    using var other = Host.Client(pki, pki.NotAllowed, HttpVersion.Version11);
    results.Add(await Probe.Send(other, control.Uri, "/probe", "hosting-all", "control-default-propagator", [Tp.New("01")], []));
}

await Task.Delay(1000); // let finally blocks after the response complete
await host.App.StopAsync();
await control.App.StopAsync();

// Every step activity that was started must have stopped exactly once, and the step must have restored the
// previous Activity.Current on every exit path.
var steps = new JsonObject();
foreach (var (name, record) in Spike.StepRecords.OrderBy(p => p.Key, StringComparer.Ordinal))
{
    var span = (string?)record["step_span"];
    record["stop_count"] = span is null ? 0 : Spike.Stops.GetValueOrDefault(span);
    steps[name] = record;
}
claims["step_records"] = steps;

var report = new JsonObject
{
    ["spike"] = "ADR-0056 mechanism B (post-authentication step) M0",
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
    public const string SourceName = "Cehpalon.Spike.TrustedPeer";
    public static readonly ActivitySource Source = new(SourceName);
    public static readonly ConcurrentDictionary<string, byte> Allowlist = new(StringComparer.Ordinal);
    public static readonly ConcurrentDictionary<string, int> Stops = new(StringComparer.Ordinal);
    public static readonly ConcurrentDictionary<string, JsonObject> StepRecords = new(StringComparer.Ordinal);
    public static volatile bool HoldHandlers;
    public static int RequestsSeen;
    public static int InFlight;
    public static int PeakInFlight;
    [ThreadStatic] public static JsonObject? LastStepSample;

    public static IDisposable ListenHosting(string mode)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => mode switch
            {
                "hosting-all" => ActivitySamplingResult.AllDataAndRecorded,
                "hosting-propagation" => ActivitySamplingResult.PropagationData,
                _ => ActivitySamplingResult.None,
            },
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    public static JsonObject Snapshot(Activity a) => new()
    {
        ["trace"] = a.TraceId.ToHexString(),
        ["span"] = a.SpanId.ToHexString(),
        ["parent_span"] = a.ParentSpanId.ToHexString(),
        ["has_remote_parent"] = a.HasRemoteParent,
        ["recorded"] = a.Recorded,
        ["all_data"] = a.IsAllDataRequested,
        ["flags"] = a.ActivityTraceFlags.ToString(),
        ["source"] = a.Source.Name,
        ["operation"] = a.OperationName,
        ["in_process_parent"] = a.Parent?.OperationName,
    };

    // The mechanism B step. It runs before endpoint execution; the client certificate comes from the handshake.
    public static async Task Step(HttpContext ctx, RequestDelegate next)
    {
        var caseName = ctx.Request.Headers["x-spike-case"].ToString();
        // Hosting's request activity, taken from its feature rather than from whatever is current.
        var outer = ctx.Features.Get<IHttpActivityFeature>()?.Activity;
        var previous = Activity.Current;
        var record = new JsonObject
        {
            ["outer"] = outer is null ? null : Snapshot(outer),
            ["previous_is_outer"] = ReferenceEquals(previous, outer),
        };
        var thumb = ctx.Connection.ClientCertificate is { } cert ? Pki.Thumb(cert) : null;
        var values = ctx.Request.Headers["traceparent"].ToArray();
        string decision;
        Activity? step = null;
        if (thumb is null || !Allowlist.ContainsKey(thumb)) decision = "local-root:peer";
        else if (TraceParent.ParseOrNull(values) is not { } tp) decision = "local-root:value";
        else
        {
            // Flags come from the local root's decision, never from the caller.
            var flags = outer?.Recorded == true ? ActivityTraceFlags.Recorded : ActivityTraceFlags.None;
            var parent = new ActivityContext(tp.TraceId, tp.ParentSpanId, flags, traceState: null, isRemote: true);
            LastStepSample = null;
            step = Source.StartActivity("Cehpalon.TrustedPeer.Request", ActivityKind.Server, parent);
            record["step_sample"] = LastStepSample?.DeepClone();
            decision = step is null ? "step:not-started" : "step:started";
            record["step_span"] = step?.SpanId.ToHexString();
        }
        record["decision"] = decision;
        ctx.Items["spike.step"] = record;
        try
        {
            await next(ctx);
        }
        catch (Exception e)
        {
            record["exception"] = e.GetType().Name;
            throw;
        }
        finally
        {
            step?.Stop();
            // Observed inside the step: what Stop() left as current. An async step's AsyncLocal writes do not flow
            // back to its caller, so the restore below guards only code later in this step or a non-async step.
            record["current_after_stop"] = Activity.Current is null ? null
                : ReferenceEquals(Activity.Current, previous) ? "previous" : Activity.Current.OperationName;
            Activity.Current = previous;
            if (caseName.Length > 0) StepRecords[caseName] = record;
        }
    }
}

sealed record Host(WebApplication App, Uri Uri)
{
    public static async Task<Host> StartAsync(Pki pki, bool localRootPropagator, bool step)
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
        if (step) app.Use(Spike.Step);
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
                ["egress_traceparent"] = egress.GetValueOrDefault("traceparent"),
                ["egress_tracestate"] = egress.GetValueOrDefault("tracestate"),
                ["step"] = (ctx.Items["spike.step"] as JsonObject)?.DeepClone(),
            });
        });
        app.MapGet("/fault", (HttpContext _) =>
        {
            Interlocked.Increment(ref Spike.RequestsSeen);
            throw new InvalidOperationException("spike fault");
        });
        app.MapGet("/slow", async (HttpContext ctx) =>
        {
            Interlocked.Increment(ref Spike.RequestsSeen);
            await Task.Delay(TimeSpan.FromSeconds(10), ctx.RequestAborted);
            return Results.Ok();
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
    public static async Task<JsonObject> Send(HttpClient client, Uri baseUri, string path, string mode, string name, string[]? traceparents, (string Name, string Value)[] extra)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, path))
        {
            Version = client.DefaultRequestVersion,
            VersionPolicy = client.DefaultVersionPolicy,
        };
        request.Headers.TryAddWithoutValidation("x-spike-case", mode + "/" + name);
        foreach (var value in traceparents ?? []) request.Headers.TryAddWithoutValidation("traceparent", value);
        foreach (var (n, v) in extra) request.Headers.TryAddWithoutValidation(n, v);
        using var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var body = text.Length > 0 && text[0] == '{' ? JsonNode.Parse(text)!.AsObject() : new JsonObject();
        var echoed = response.Headers.Select(h => h.Key.ToLowerInvariant())
            .Where(h => h is "traceparent" or "tracestate" or "baggage" or "traceresponse").ToArray();
        var caller = traceparents is [var one] && one.Length == 55 ? one : null;
        var callerTrace = caller?.Substring(3, 32);
        var callerSpan = caller?.Substring(36, 16);
        var allCallerTraces = (traceparents ?? []).Where(t => t.Length == 55).Select(t => t.Substring(3, 32)).ToArray();
        var handler = body["handler_activity"];
        string observed = !body.ContainsKey("handler_activity") ? "no-body" : handler is null ? "no-activity"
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
