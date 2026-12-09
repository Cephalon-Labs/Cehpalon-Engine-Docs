// ADR-0057 Lane O harness. Experimental (M0) observation tooling; see PROTOCOL.md in this folder.
// Modes:
//   l1 <off|callback|on> <smoke|full>
//   server <http|graphql> <off|on>
//   load <http|graphql> <url> <thumbprint> <rate> <warmupSeconds> <measureSeconds> <connections> <maxOutstanding> <timeoutSeconds>
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Cehpalon.Engine.Core;
using Cehpalon.Engine.Transports.GraphQL;
using Cehpalon.Engine.Transports.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

#if DEBUG
throw new InvalidOperationException("Lane O observations require a Release build.");
#else
if (Debugger.IsAttached) throw new InvalidOperationException("Lane O observations forbid an attached debugger.");
if (RuntimeInformation.FrameworkDescription != ".NET 11.0.0")
    throw new InvalidOperationException("Expected .NET 11.0.0; got " + RuntimeInformation.FrameworkDescription);
Harness.ApplyAffinity();
return args switch
{
    ["l1", var arm, var size] => Harness.RunL1(arm, size),
    ["server", var layer, var arm] => await Harness.RunServerAsync(layer, arm),
    ["load", var layer, var url, var thumbprint, var rate, var warmup, var measure, var connections, var outstanding, var timeout] =>
        await Harness.RunLoadAsync(layer, url, thumbprint, int.Parse(rate), int.Parse(warmup), int.Parse(measure),
            int.Parse(connections), int.Parse(outstanding), int.Parse(timeout)),
    _ => throw new ArgumentException("Unknown mode; see the header of Program.cs.")
};
#endif

public sealed record Request(string Tenant, int Id);
public sealed record Response(string Tenant, int Id, string Label);

/// <summary>A preallocated ring that counts every projected record and keeps the most recent ones.
/// A null projection is a drop. Retention is bounded so the sink does not model unbounded memory growth.</summary>
sealed class RingSink(int slots)
{
    private readonly OperationDispatchCompletionLogRecord?[] ring = new OperationDispatchCompletionLogRecord?[slots];
    private long accepted, drops;
    public long Accepted => Interlocked.Read(ref accepted);
    public long Drops => Interlocked.Read(ref drops);

    public void Accept(OperationDispatchCompletionLogRecord? record)
    {
        if (record is null)
        {
            Interlocked.Increment(ref drops);
            return;
        }
        var index = Interlocked.Increment(ref accepted) - 1;
        Volatile.Write(ref ring[index % ring.Length], record);
    }
}

/// <summary>One aggregating listener on the Core dispatch histogram: it counts points and invalid points with interlocked
/// increments. Its own cost is part of the On arm by design.</summary>
sealed class DispatchAggregate : IDisposable
{
    private readonly MeterListener listener = new();
    private long count, invalid;

    public DispatchAggregate()
    {
        listener.InstrumentPublished = (instrument, current) =>
        {
            if (instrument.Meter.Name == "Cehpalon.Engine.Core" && instrument.Name == "cehpalon.operation.dispatch.duration")
                current.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<double>((_, seconds, tags, _) =>
        {
            if (tags.Length != 1 || tags[0].Key != "outcome" || !Equals(tags[0].Value, "success") || !double.IsFinite(seconds) || seconds < 0)
                Interlocked.Increment(ref invalid);
            Interlocked.Increment(ref count);
        });
        listener.Start();
    }

    public long Count => Interlocked.Read(ref count);
    public long Invalid => Interlocked.Read(ref invalid);
    public void Dispose() => listener.Dispose();
}

static class Harness
{
    public const string OperationIdentifier = "lane.o.work";
    public const int SinkSlots = 65_536;
    private static readonly OperationBinding<Request, Response> Binding = new(OperationIdentifier, _ => null);
    public const string GraphQLDocument = """{ a: work(input:{tenant:"A",id:1}){ id label } b: work(input:{tenant:"A",id:2}){ id label } }""";

    public static void ApplyAffinity()
    {
        var mask = Environment.GetEnvironmentVariable("LANE_O_AFFINITY");
        if (string.IsNullOrEmpty(mask)) throw new InvalidOperationException("LANE_O_AFFINITY must be set to a hex CPU mask.");
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("The declared Lane O host is Windows.");
        // The runner pins each child at creation, so the runtime sizes the thread pool and GC heaps to the mask.
        using var self = Process.GetCurrentProcess();
        if ((long)self.ProcessorAffinity != Convert.ToInt64(mask, 16))
            throw new InvalidOperationException($"Process affinity {(long)self.ProcessorAffinity:X} does not match LANE_O_AFFINITY {mask}.");
        self.PriorityClass = ProcessPriorityClass.High; // Declared in PROTOCOL.md: reduces preemption by unrelated desktop work.
    }

    private static OperationDispatcher Dispatcher(string arm, RingSink sink, Func<int>? handled = null)
    {
        var registry = new OperationRegistryBuilder()
            .Register<Request, Response>(OperationIdentifier, () => new WorkHandler(handled)).Build();
        return arm == "off"
            ? new OperationDispatcher(registry)
            : new OperationDispatcher(registry, completion => sink.Accept(
                OperationDispatchCompletionLogRecord.ProjectOrNull(completion, TimeProvider.System.GetUtcNow(), includeCorrelation: true)));
    }

    // ---------------------------------------------------------------- L1: component
    public static int RunL1(string arm, string size)
    {
        if (arm is not ("off" or "callback" or "on")) throw new ArgumentException("L1 arm must be off, callback or on.");
        if (Environment.GetEnvironmentVariable("DOTNET_TieredCompilation") != "0")
            throw new InvalidOperationException("L1 requires DOTNET_TieredCompilation=0.");
        var (warmup, batchSize, batches) = size == "full" ? (100_000, 500_000, 5) : (1_000, 5_000, 2);
        var sink = new RingSink(SinkSlots);
        using var aggregate = arm == "on" ? new DispatchAggregate() : null;
        var dispatcher = Dispatcher(arm, sink);
        var request = new Request("A", 1);
        var context = new OperationContext("lane-o");
        void Dispatch()
        {
            var pending = dispatcher.DispatchAsync<Request, Response>(OperationIdentifier, request, context);
            if (!pending.IsCompletedSuccessfully || pending.Result.Value!.Id != 1)
                throw new InvalidOperationException("Dispatch did not complete synchronously with the expected value.");
        }
        var first = Observe("first", 1, Dispatch);
        var warm = Observe("warmup", warmup, Dispatch);
        var measured = Enumerable.Range(0, batches).Select(_ => Observe("batch", batchSize, Dispatch)).ToArray();
        long total = 1 + warmup + (long)batchSize * batches;
        long expectedCompletions = arm == "off" ? 0 : total;
        long expectedPoints = arm == "on" ? total : 0;
        var valid = sink.Accepted == expectedCompletions && sink.Drops == 0 && (aggregate?.Count ?? 0) == expectedPoints && (aggregate?.Invalid ?? 0) == 0;
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            layer = "l1", arm, size, valid, Environment = Describe(), frequency = Stopwatch.Frequency,
            completions = sink.Accepted, drops = sink.Drops, points = aggregate?.Count ?? 0, first, warm, measured
        }));
        return valid ? 0 : 3;
    }

    private static object Observe(string stage, int iterations, Action action)
    {
        var gen0 = GC.CollectionCount(0); var gen1 = GC.CollectionCount(1); var gen2 = GC.CollectionCount(2);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var started = Stopwatch.GetTimestamp();
        for (var index = 0; index < iterations; ++index) action();
        var ticks = Stopwatch.GetTimestamp() - started;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        return new
        {
            stage, iterations, ticks, allocated,
            gen0 = GC.CollectionCount(0) - gen0, gen1 = GC.CollectionCount(1) - gen1, gen2 = GC.CollectionCount(2) - gen2
        };
    }

    private static object Describe() => new
    {
        os = RuntimeInformation.OSDescription, runtime = RuntimeInformation.FrameworkDescription,
        architecture = RuntimeInformation.ProcessArchitecture.ToString(), processors = Environment.ProcessorCount,
        serverGC = System.Runtime.GCSettings.IsServerGC, priority = Process.GetCurrentProcess().PriorityClass.ToString(), affinity = Environment.GetEnvironmentVariable("LANE_O_AFFINITY"),
        tieredCompilation = Environment.GetEnvironmentVariable("DOTNET_TieredCompilation") ?? "default"
    };

    // ---------------------------------------------------------------- L2 and L3: server
    public static async Task<int> RunServerAsync(string layer, string arm)
    {
        if (layer is not ("http" or "graphql") || arm is not ("off" or "on")) throw new ArgumentException("Server needs http|graphql and off|on.");
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, false));
        var names = new SubjectAlternativeNameBuilder();
        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        using var ephemeral = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(4));
        using var certificate = X509CertificateLoader.LoadPkcs12(ephemeral.Export(X509ContentType.Pkcs12), null);

        var sink = new RingSink(SinkSlots);
        using var aggregate = arm == "on" ? new DispatchAggregate() : null;
        long hostingStarted = 0, hostingRemoteParent = 0, handled = 0, handledInActivity = 0, handledRemoteParent = 0;
        using var hosting = arm == "on" ? new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Microsoft.AspNetCore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = activity =>
            {
                Interlocked.Increment(ref hostingStarted);
                if (activity.HasRemoteParent || activity.ParentId is not null) Interlocked.Increment(ref hostingRemoteParent);
            }
        } : null;
        if (hosting is not null) ActivitySource.AddActivityListener(hosting);
        var dispatcher = Dispatcher(arm, sink, () =>
        {
            // Runtime proof of the arm: On must run every request handler inside a local-root hosting activity, Off inside none.
            if (Activity.Current is { } current)
            {
                Interlocked.Increment(ref handledInActivity);
                if (current.HasRemoteParent || current.ParentId is not null) Interlocked.Increment(ref handledRemoteParent);
            }
            return (int)Interlocked.Increment(ref handled);
        });
        var budget = new OperationConcurrencyBudget(8_192);
        // Core publishes its dispatch histogram lazily; concurrent first dispatches race that and record no point.
        // One direct dispatch before serving publishes it, and the runner adds it to every expected count.
        var primed = await dispatcher.DispatchAsync<Request, Response>(OperationIdentifier, new("A", 0), new OperationContext("lane-o-prime"));
        if (!primed.IsSuccess) throw new InvalidOperationException("The priming dispatch failed.");
        var rejected = 0L;

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [], EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<ITransportOperationDispatcher>(new BudgetBridge(budget, dispatcher, () => Interlocked.Increment(ref rejected)));
        if (arm == "on") builder.Services.AddSingleton<DistributedContextPropagator>(new LocalRootIngressPropagator());
        if (layer == "graphql") builder.Services.AddCehpalonGraphQL(new GraphQLOperationCatalog.Builder().AddQuery("work", Binding).Build());
        await using var app = builder.Build();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "lane-o")], "lane-o-fixture"));
        app.Use((http, next) =>
        {
            http.User = principal; // Fixed fixture principal; not authentication proof.
            return next(http);
        });
        app.UseAuthorization();
        if (layer == "graphql") app.MapCehpalonGraphQL();
        else app.MapOperation("/work", Binding);
        await app.StartAsync();
        var propagator = app.Services.GetService<DistributedContextPropagator>()?.GetType().Name ?? "none";
        var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            ready = true, primed = 1, layer, arm, propagator, url, thumbprint = certificate.GetCertHashString(HashAlgorithmName.SHA256), environment = Describe()
        }));
        Console.Out.Flush();

        object Snapshot(string point)
        {
            using var process = Process.GetCurrentProcess();
            return new
            {
                point, cpuMilliseconds = process.TotalProcessorTime.TotalMilliseconds, allocatedBytes = GC.GetTotalAllocatedBytes(true),
                gen0 = GC.CollectionCount(0), gen1 = GC.CollectionCount(1), gen2 = GC.CollectionCount(2),
                handled = Interlocked.Read(ref handled), rejected = Interlocked.Read(ref rejected),
                handledInActivity = Interlocked.Read(ref handledInActivity), handledRemoteParent = Interlocked.Read(ref handledRemoteParent),
                hostingStarted = Interlocked.Read(ref hostingStarted), hostingRemoteParent = Interlocked.Read(ref hostingRemoteParent),
                completions = sink.Accepted, drops = sink.Drops, points = aggregate?.Count ?? 0, invalidPoints = aggregate?.Invalid ?? 0,
                utc = DateTimeOffset.UtcNow
            };
        }
        string? line;
        while ((line = Console.ReadLine()) is not null)
        {
            if (line == "mark") Console.WriteLine(JsonSerializer.Serialize(Snapshot("mark")));
            else if (line == "stop")
            {
                Console.WriteLine(JsonSerializer.Serialize(Snapshot("stop")));
                break;
            }
            Console.Out.Flush();
        }
        Console.Out.Flush();
        await app.StopAsync();
        return 0;
    }

    private sealed class BudgetBridge(OperationConcurrencyBudget budget, OperationDispatcher dispatcher, Action onRejected)
        : ITransportOperationDispatcher
    {
        public async ValueTask<OperationResult<TResponse>> DispatchAsync<TRequest, TResponse>(HttpContext httpContext,
            string operationId, TRequest request, OperationContext operationContext, CancellationToken cancellationToken)
        {
            var result = await budget.DispatchAsync<TRequest, TResponse>(dispatcher, operationId, request, operationContext, cancellationToken);
            if (!result.IsSuccess && result.Error!.Code == OperationConcurrencyBudget.CapacityExceededCode) onRejected();
            return result;
        }
    }

    private sealed class WorkHandler(Func<int>? handled) : IOperationHandler<Request, Response>
    {
        public ValueTask<OperationResult<Response>> HandleAsync(Request request, OperationContext context, CancellationToken token)
        {
            handled?.Invoke();
            return ValueTask.FromResult(OperationResult<Response>.Success(new(request.Tenant, request.Id, "ok")));
        }
    }

    // ---------------------------------------------------------------- L2 and L3: open-loop load
    public static async Task<int> RunLoadAsync(string layer, string url, string thumbprint, int rate, int warmupSeconds,
        int measureSeconds, int connections, int maxOutstanding, int timeoutSeconds)
    {
        var handler = new SocketsHttpHandler
        {
            UseProxy = false, MaxConnectionsPerServer = connections, PooledConnectionLifetime = Timeout.InfiniteTimeSpan,
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10), AutomaticDecompression = DecompressionMethods.None
        };
        handler.SslOptions.RemoteCertificateValidationCallback = (_, certificate, _, _) =>
            certificate is X509Certificate2 presented && presented.GetCertHashString(HashAlgorithmName.SHA256) == thumbprint;
        using var client = new HttpClient(handler) { BaseAddress = new Uri(url), Timeout = Timeout.InfiniteTimeSpan };
        var path = layer == "graphql" ? "/graphql" : "/work";
        var body = layer == "graphql"
            ? JsonSerializer.SerializeToUtf8Bytes(new { query = GraphQLDocument })
            : JsonSerializer.SerializeToUtf8Bytes(new { tenant = "A", id = 1 });

        long warmupCount = (long)rate * warmupSeconds, measuredCount = (long)rate * measureSeconds, total = warmupCount + measuredCount;
        var latencyTicks = new long[measuredCount];
        var completedAt = new long[measuredCount];
        long outstanding = 0, failures = 0, timeouts = 0, overload = 0, done = 0;
        var allDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var frequency = Stopwatch.Frequency;
        var timeout = TimeSpan.FromSeconds(timeoutSeconds);
        string? firstFailure = null;

        async Task SendAsync(long index, long scheduled)
        {
            using var cancellation = new CancellationTokenSource(timeout);
            try
            {
                using var message = new HttpRequestMessage(HttpMethod.Post, path) { Content = new ByteArrayContent(body) };
                message.Content.Headers.ContentType = new("application/json");
                message.Headers.TryAddWithoutValidation("traceparent",
                    $"00-{ActivityTraceId.CreateRandom().ToHexString()}-{ActivitySpanId.CreateRandom().ToHexString()}-01");
                using var response = await client.SendAsync(message, cancellation.Token);
                var payload = await response.Content.ReadAsByteArrayAsync(cancellation.Token);
                var finished = Stopwatch.GetTimestamp();
                if (response.StatusCode != HttpStatusCode.OK || !Valid(layer, payload))
                {
                    Interlocked.Increment(ref failures);
                    Interlocked.CompareExchange(ref firstFailure, $"{(int)response.StatusCode} {Encoding.UTF8.GetString(payload)}", null);
                }
                else if (index >= warmupCount)
                {
                    latencyTicks[index - warmupCount] = finished - scheduled;
                    completedAt[index - warmupCount] = finished;
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                Interlocked.Increment(ref timeouts);
            }
            catch (Exception error)
            {
                Interlocked.Increment(ref failures);
                Interlocked.CompareExchange(ref firstFailure, error.GetType().Name + ": " + error.Message, null);
            }
            finally
            {
                Interlocked.Decrement(ref outstanding);
                if (Interlocked.Increment(ref done) == total) allDone.TrySetResult();
            }
        }

        var maxLagTicks = 0L;
        var scheduler = new Thread(() =>
        {
            var start = Stopwatch.GetTimestamp() + frequency / 10;
            for (long index = 0; index < total; ++index)
            {
                var due = start + (long)(index * (double)frequency / rate);
                while (Stopwatch.GetTimestamp() < due) Thread.SpinWait(32);
                if (index == warmupCount)
                {
                    Console.WriteLine("MEASURE_START");
                    Console.Out.Flush();
                }
                var lag = Stopwatch.GetTimestamp() - due;
                if (index >= warmupCount && lag > maxLagTicks) maxLagTicks = lag;
                if (Interlocked.Increment(ref outstanding) > maxOutstanding) Interlocked.Increment(ref overload);
                var (queuedIndex, queuedDue) = (index, due);
                ThreadPool.UnsafeQueueUserWorkItem(_ => _ = SendAsync(queuedIndex, queuedDue), null);
            }
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "lane-o-scheduler" };
        var measureStartTicks = 0L;
        scheduler.Start();
        scheduler.Join();
        await allDone.Task;
        Console.WriteLine("MEASURE_END");
        Console.Out.Flush();

        // Latency is scheduled-to-completed over every offered measured request, kept as a 1 µs count histogram.
        var histogram = new SortedDictionary<long, long>();
        var successful = 0L;
        var firstScheduled = long.MaxValue; var lastCompleted = 0L;
        for (var index = 0L; index < measuredCount; ++index)
        {
            if (completedAt[index] == 0) continue;
            successful++;
            var micros = latencyTicks[index] * 1_000_000 / frequency;
            histogram[micros] = histogram.GetValueOrDefault(micros) + 1;
            lastCompleted = Math.Max(lastCompleted, completedAt[index]);
            firstScheduled = Math.Min(firstScheduled, completedAt[index] - latencyTicks[index]);
        }
        measureStartTicks = firstScheduled;
        long Percentile(double fraction)
        {
            if (successful == 0) return -1;
            var rank = (long)Math.Ceiling(fraction * successful);
            var seen = 0L;
            foreach (var (micros, count) in histogram)
                if ((seen += count) >= rank) return micros;
            return histogram.Keys.Last();
        }
        var windowSeconds = successful == 0 ? 0 : (lastCompleted - measureStartTicks) / (double)frequency;
        var valid = failures == 0 && timeouts == 0 && overload == 0 && successful == measuredCount;
        Console.WriteLine(JsonSerializer.Serialize(new
        {
            layer, rate, warmupSeconds, measureSeconds, connections, maxOutstanding, timeoutSeconds, environment = Describe(),
            valid, offered = total, measured = measuredCount, successful, failures, timeouts, overload, firstFailure,
            p50Microseconds = Percentile(0.50), p95Microseconds = Percentile(0.95), p99Microseconds = Percentile(0.99),
            maxMicroseconds = successful == 0 ? -1 : histogram.Keys.Last(),
            schedulerMaxLagMicroseconds = maxLagTicks * 1_000_000 / frequency,
            loadCpuMilliseconds = Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds,
            completedThroughput = windowSeconds > 0 ? successful / windowSeconds : 0,
            latencyHistogramMicroseconds = histogram.Select(pair => new[] { pair.Key, pair.Value })
        }));
        return valid ? 0 : 3;
    }

    private static bool Valid(string layer, byte[] payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (layer == "http")
                return root.GetProperty("id").GetInt32() == 1 && root.GetProperty("label").GetString() == "ok";
            var data = root.GetProperty("data");
            return !root.TryGetProperty("errors", out _)
                && data.GetProperty("a").GetProperty("id").GetInt32() == 1 && data.GetProperty("a").GetProperty("label").GetString() == "ok"
                && data.GetProperty("b").GetProperty("id").GetInt32() == 2 && data.GetProperty("b").GetProperty("label").GetString() == "ok";
        }
        catch (Exception) { return false; }
    }
}
