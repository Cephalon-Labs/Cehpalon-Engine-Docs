# ADR-0057 Lane O telemetry overhead observation (non-qualifying)

Declared 2026-12-09 under #18 and [ADR-0057](../../../adr/ADR-0057-telemetry-overhead-and-shutdown-visibility-gates.md), before any Lane O observation.

Before this declaration, preparation smokes timed short On and Off arms. They led to these changes:
- the rates;
- the outstanding-request limit and the budget capacity;
- the process priority;
- pinning each process at creation;
- the priming dispatch.

Those smokes are kept in `preparation/` with their causes. They are not observations. The user's answers were relayed through another Claude session the same day:

- **Budgets (Q1):** accepted as proposed.
- **Peer arm (Q3):** deferred.
- **Host (Q4):** this machine, as labelled observations.

This host is not a qualified reference host. Every result here is a **non-qualifying observation**. No result clears an ADR-0057 budget, #18 item 3, #3 or any production gate, and none supports a performance claim. The report states each budget only to show the observed distance from it.

## Host and topology

| Item | Value |
| --- | --- |
| OS | Windows 11 Pro 10.0.26300, x64 |
| CPU | Intel Core i5-13500. Logical CPUs 0–11 are 6 P-cores with hyper-threading; 12–19 are 8 E-cores. |
| Memory | 63.7 GB |
| Load | A developer desktop with unrelated interactive applications running. It is not quiesced, and that is a known noise source. |

Every Lane O process runs on one host. The controller (`run.py`) pins each child at creation, so the runtime sizes its thread pool and GC heaps to that mask, and the harness verifies the mask in-process:

| Process | CPU mask | Logical CPUs |
| --- | --- | --- |
| Server | `0x3F` | 0–5 |
| Load generator | `0xFC0` | 6–11 |
| Controller | `0xFF000` | 12–19 (E-cores) |
| L1 | `0x4` | 2 |

Every harness process runs at the High priority class. The load generator is the harness's own open-loop `HttpClient` client (`load` mode in `Program.cs`), not an external tool.

## Build and runtime

- **Engine:** `66aa6bf2da4fd8fc9f0693b8bc932681dc2438d9`, an exact clean checkout.
- **SDK and runtime:** SDK 11.0.100 from `D:/Cephalon/.tools/dotnet11-ga`. The harness asserts runtime `.NET 11.0.0`.
- **Build:** `build-windows.ps1` does a locked restore from `packages.lock.json`, then a Release build with `-warnaserror`. The harness refuses a Debug build or an attached debugger.
- **GC and compilation:** Web SDK defaults apply, so the server and load generator use server GC. Under its one-CPU mask, L1 resolves to workstation GC. Each process records what it got.
  - L1 runs with `DOTNET_TieredCompilation=0`, as on 2026-11-23.
  - L2 and L3 use default tiered compilation.
- **Binaries:** every arm uses the same binaries. The runner hashes every file before the run and re-checks the hashes after it.

## Arms and layers

Arms follow ADR-0057.

- **L1 Off:** no callback and no listener.
- **L1 Callback:** a completion callback that projects each record through `OperationDispatchCompletionLogRecord.ProjectOrNull` into a preallocated ring sink of 65,536 slots. The sink counts records it accepts and records that project to null (drops).
- **L1 On:** Callback, plus one aggregating `MeterListener` on `cehpalon.operation.dispatch.duration`.
- **L2 and L3 Off:** the default propagator, no hosting listener, no callback and no Engine listener.
- **L2 and L3 On:** `LocalRootIngressPropagator` registered as the `DistributedContextPropagator`, an `ActivityListener` that records `Microsoft.AspNetCore` activities (`AllDataAndRecorded`), the callback and the listener.
- **Peer:** deferred (Q3), so it is not run.

The layers, each reported separately:

- **L1:** in-process, single-threaded, synchronous dispatch of a fixed synthetic handler.
- **L2:** loopback HTTPS through `MapOperation("/work")`.
  - **Certificate:** an ephemeral self-signed P-256 certificate, which the client pins by its SHA-256 thumbprint.
  - **Principal:** `RequireAuthorization` is satisfied by a fixed fixture principal. This is not authentication proof.
  - **Dispatch:** the host bridge goes through an `OperationConcurrencyBudget` of capacity 8,192 to the Core dispatcher.
- **L3:** the same host through `MapCehpalonGraphQL`, with a fixed two-alias document. It is reported per request and per field (2 fields).

## Load shape (L2 and L3)

The schedule is open-loop at a fixed rate:

- 1,000/s, then 2,000/s;
- HTTP/1.1 over 64 connections;
- at most 4,096 requests outstanding;
- a 5 s request timeout.

Every request carries a fresh, valid, sampled `traceparent`.

Any of the following invalidates the run:

- a timeout or transport failure;
- a non-200 status or an invalid body;
- more than 4,096 requests outstanding;
- a budget rejection.

## Sizing and timing

- **L1:** each process makes one first-use dispatch and 100,000 warmup dispatches, then measures 5 batches of 500,000. The process's time per dispatch is the median across its batches. Its bytes per dispatch is the total allocation over the measured batches divided by the dispatch count. Gen 0, 1 and 2 GC counts are recorded.
- **L2 and L3:** each arm, at each rate, runs in a fresh server process and a fresh load process, with a 60 s warmup and a 180 s measurement.
  - Before serving, the server makes one priming dispatch, because Core publishes its histogram lazily (the Lane S finding). The completeness counts include it.

## Order

1. Layers run in the order L1, then L2, then L3. Within a layer, rates run in ascending order.
2. L1 runs 5 rounds. Rounds 1, 3 and 5 run Off, Callback, On; rounds 2 and 4 run On, Callback, Off.
3. L2 and L3 each run 5 pairs at each rate. Pairs 1, 3 and 5 run Off then On; pairs 2 and 4 run On then Off.
4. No owned build, test or other agent workload runs during timing. The whole run takes about 3 hours.

## Metrics and analysis

- **L1:** wall time in nanoseconds per dispatch, bytes per dispatch, and gen 0 collections per million dispatches.
- **L2 and L3 latency:** measured from each request's **scheduled** send time to its completion, so a stalled load generator cannot hide delay. Reported as nearest-rank p50, p95 and p99 over every measured request. The full histogram, in 1 µs buckets, is retained.
- **L2 and L3 throughput and cost:**
  - **Completed throughput:** successful measured requests divided by the time from the first scheduled to the last completed request.
  - **Server cost:** process CPU time per request and allocated bytes per request. The server reads both at the load generator's `MEASURE_START` and `MEASURE_END` marks, so the window includes the tail of warmup requests still in flight at the start mark, plus process background. GC counts are recorded the same way.
  - **Context:** the load generator's CPU time and maximum scheduler lag.
- **Per arm:** the median, minimum, maximum and coefficient of variation (sample standard deviation over the mean) across rounds or pairs.
- **Deltas:** signed paired differences, reported as the median and full range:
  - On minus Off on every layer;
  - Callback minus Off on L1;
  - for L2 and L3, p99 and throughput also as percentages.
- **Stability:** a coefficient of variation above 15% in either arm marks the series **unstable**. The metrics checked are p99 and throughput on L2 and L3, and nanoseconds on L1. An unstable series is reported as unstable.
- **Throughput is not informative here.** The load is open-loop at a fixed rate below saturation, and every request must finish within 5 s, so in a valid run completed throughput lies between about 0.973 and 1.0 times the offered rate. Throughput is reported for completeness, but it cannot test the -3% throughput budget, and its coefficient of variation is near zero. In practice, stability on L2 and L3 rests on p99. Testing throughput would need a separately declared saturation step.
- **p99 and host stalls:** on this desktop, a stall of the load generator or the host can dominate p99. That is why the summary keeps each pair's maximum scheduler lag and load-generator CPU next to p99. A p99 delta is read with them and is not attributed to telemetry alone.

## Completeness (100% required)

Every response is validated.

**On L2 and L3, the server must report:**
- handled dispatches equal to the offered requests times the fields per request, plus 1 for the priming dispatch;
- zero rejections, zero drops and zero invalid points.

On the On arm, completions and histogram points must each equal the handled count. On the Off arm, both must be zero.

**The arm is also proved at runtime, on L2 and L3:**
- The server reports the propagator it resolved. On must be `LocalRootIngressPropagator`, and Off must not be.
- Every request handler records whether it ran inside an `Activity`.
- **On:** one `Microsoft.AspNetCore` hosting activity starts for each request, and every handled field runs inside one.
- **Off:** no handler runs inside an activity.
- On both arms, no activity has a parent: the incoming `traceparent` must never be adopted.

**On L1:**
- every dispatch completes synchronously with the expected value;
- the Callback and On arms count one completion for every dispatch;
- the On arm records one histogram point for every dispatch.

## Retention and rules

- **Retained:**
  - every process's raw stdout and stderr, `summary.json` and the binary hashes;
  - the Engine head and the hashes of this folder's source and lock file;
  - every attempt.
- **Preparation:** `preparation/` keeps the harness checks made before this declaration, with `console-notes.md` transcribing the values that were only printed. They are not observations.
- **Manifest:** every attempt writes `manifest.json` before it times anything. It holds:
  - the argv;
  - the Engine head and whether the checkout is clean;
  - the SDK version;
  - the hashes of this folder's sources and lock file;
  - the hash of every built file.

  The runner refuses to run if the Engine head is not `66aa6bf`, the checkout is dirty, the SDK is not 11.0.100, or any `DOTNET_`, `COMPlus_` or `CORECLR_` variable is inherited. `summary.json` carries `"qualifying": false`, the non-qualifying label, the outcome, and any failure reason.
- **Attempts (declared now):**
  - An attempt is one invocation that runs `l1,l2,l3` in the declared order. Each attempt gets a fresh output folder and uses the same binaries.
  - If attempt 1 completes valid, it is the observation, and there is no attempt 2.
  - If attempt 1 stops invalid, it is kept and reported, and attempt 2 runs everything from the start. Invalid means a correctness, completeness, timeout, backlog or provenance failure, never a disliked number. A controller or harness exception (`outcome: "error"`) counts as invalid and uses up the attempt.
  - The manifest identifies the built binaries in the `--bin` folder. A rebuild into another folder hashes differently because the output path is embedded, so every attempt uses the one folder that `build-windows.ps1` produced.
  - The runner cannot stop the same attempt number being reused in a second folder; that is forbidden here, and every output folder is kept.
  - If attempt 2 also stops invalid, Lane O on this host is reported invalid. Anything further needs a new declaration.
  - No layer, rate or pair is ever rerun on its own.
- **No result shopping:**
  - no rerun of unchanged source to prefer a result;
  - no outlier exclusion, and no change to a threshold or budget.
- **Any change:** a changed protocol is declared anew before it runs, and earlier evidence is kept.

## Harness cost inside the arms

- **On-arm sink and listener:** the ring sink keeps up to 65,536 live completion records, and the listener counts points with interlocked increments. Both are part of the On arm's cost by design. The retained records can raise gen 1 and gen 2 collections.
- **Arm-proof counters:** every handler checks `Activity.Current` and increments a counter on both arms. Increments happen only when an activity exists, so On pays slightly more for them than Off.
- **Hosting listener callback:** on the On arm, the `ActivityStarted` callback makes one interlocked increment and one parent check per request.

## Budgets (stated for distance only)

- **L1, On minus Off:** at most 250 ns median and 256 B per dispatch.
- **L2 and L3:** at most +5% p99 and at most -3% completed throughput at each rate. As explained above, this design cannot test the throughput budget.

On this host the comparison is informational, and a result inside a budget clears nothing.

## Not covered

- exporters, the OpenTelemetry SDK, collectors and sampling;
- network and backend cost;
- tenant authority: the host bridge calls the plain Core dispatcher, not `TenantOperationDispatcher`, so the baseline is smaller than a protected host's and percent deltas are larger;
- the Peer arm;
- Worker and broker carriers;
- other hosts and deployment profiles;
- production SLOs;
- the original W0 and #20 benchmark gates;
- any comparison beyond the declared layer and host.
