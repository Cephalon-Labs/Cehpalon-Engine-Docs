# ADR-0057: Telemetry overhead and shutdown-visibility gates

**Status:** Accepted 2026-12-19. The user's reply "Accept ADR-0057" was relayed through another Claude session. Acceptance adopts the two lanes, the accepted budgets and the protocol gate as the rules for #18 item 3. It clears no budget and qualifies no host, and maturity stays M0. No reference host has been chosen, so qualifying Lane O timing remains open. History: on 2026-12-08 the user chose to build Lane S first (open question 2). Lane S is implemented as M0 contract checks in Engine #75 (`66aa6bf`). On 2026-12-09 the user answered questions 1, 3 and 4, relayed through another Claude session. The proposed budgets are accepted, the Peer arm is deferred, and Lane O runs on the local host as non-qualifying observations. The Lane O [`PROTOCOL.md`](../evidence/telemetry-overhead/2026-12-09/PROTOCOL.md) is declared before any Lane O observation. Its attempt 1 ran valid on 2026-12-09 as a non-qualifying observation ([report](../validation/telemetry-overhead-lane-o.md)): L1 On minus Off was +224 ns and +144 B per dispatch, stable allocation and GC deltas were seen on L2 and L3, and p99 deltas were inconsistent in sign and not attributable. Nothing clears a budget. **Date:** 2026-12-08; Lane S note and question answers 2026-12-09.
**Tracking:** #18, acceptance item 3 ("Measure telemetry overhead and prove shutdown/recovery visibility"). The user chose this ADR as the next slice on 2026-12-08. Maturity stays M0.

## Context

#18's first two acceptance items now have M0 Engine pieces. Each one is experimental and opt-in:

- the Core dispatch completion callback and its log projection, `OperationDispatchCompletionLogRecord`;
- the Core dispatch and Composition lifecycle histograms, and the host-owned budget gauges;
- `LocalRootIngressPropagator` (#70) and `TrustedPeerTraceContinuation` (#72);
- HTTP and GraphQL rate-limit composition (#68, #69), and adapter sentinel leak checks (#74).

The third item has two halves, and they need different kinds of evidence.

1. **Overhead** is a performance claim, so it falls under section 6 of the [delivery and maturity standard](../standards/delivery-and-maturity.md). The protocol, baseline, workload, host, sample size and threshold must be declared before any run. Every attempt is kept. Nothing may be filtered or rerun selectively.
2. **Shutdown and recovery visibility** is a correctness claim. Exact counts and orderings can be proven by contract checks; it needs no timing budget.

The facts below shape the gates. Engine facts are at `b55bdbd`.

- **A prior component observation exists, for the histograms only.** The [dispatch and lifecycle histogram observation](../validation/dispatch-lifecycle-metrics.md) used single-threaded warm loops at Engine `c18757f`. For Core dispatch, the median paired delta of histograms present but no listener, minus the predecessor, was +1.73 ns (Windows) and +0.87 ns (WSL). The delta of one inline listener enabled, minus no listener, was +27.53 ns and +32.84 ns. Those rows are observations. They are not budgets, and they exclude the completion callback, log projection, propagators, transports and any exporter.
- **No reference host is qualified.**
  - The [2026-10-28 Small API benchmark memory](../memory/2026-10-28-small-api-benchmark.md) records the reference preflight as Blocked whatever the numbers show.
  - The later [machine placement](../memory/2026-11-24-small-api-w0-machine-allocation.md) found no authorized allocation, and the WSL resource gate still rejects the local environment.
  - This Windows machine is shared, and its Tooling suite needed a retry for transient file denials (Engine #73).
- **No exporter exists.** The draft [observability contract](../planning/observability-contracts.md) proposes span and log shapes, but nothing exports them. Overhead can only cover in-process Engine hooks and an in-memory sink.
- **How Core observes a dispatch.**
  - The completion callback runs synchronously inside the registered dispatch, after handler cleanup, so it finishes before an `OperationConcurrencyBudget` admission is released. A slow callback therefore adds latency and holds capacity.
  - An unregistered or mismatched operation ID returns `operation.not_found` or `operation.contract_mismatch` before any observation, so it produces no completion and no histogram point. Under a budget, it still takes and releases an admission.
  - A dispatch started inside a completion callback produces no completion, but the dispatch histogram still records it. The histogram is one process-wide `Cehpalon.Engine.Core` meter.
- **Drain is not wired to host stop.** `DrainAsync` closes admission and completes after the last admitted cleanup; canceling it only stops the wait. No Engine code calls it from host shutdown. (Update 2026-12-11: Engine #81 (`faa8d63`) documents a host recipe, `DrainOnHostStop`, in the HTTP adapter README and proves it with ShutdownVisibility rows on a loopback `WebApplication`. The library still calls nothing from host shutdown; M0.) The existing check `shared-http-graphql-drain-closes-admission-before-last-cleanup` uses a probe dispatcher and in-process contexts, not the Core dispatcher over loopback, so Lane S needs a new fixture.
- **GraphQL observes fields.** Each resolved field is one dispatch and one completion. Budget rejection is per field, as a field error.

## Decision

Declare two separate lanes. Lane S is a correctness gate and is implemented first as Engine contract checks. Lane O is a performance gate that may only run after its budgets and full protocol are accepted. It qualifies only on a reference host.

### Lane S: shutdown and recovery visibility (correctness, exact counts)

**Fixture rules for every check:**
- **Dispatcher and sink:** a real Core dispatcher whose completion callback projects with `ProjectOrNull(completion, timestamp, includeCorrelation: true)` into a non-blocking sink. The timestamp comes from the fixture's `TimeProvider`. The sink is preallocated to a declared capacity of at least the maximum completions the check expects, and it counts drops. A `null` projection or any drop fails the check.
- **Meters:** a `MeterListener` on the `Cehpalon.Engine.Core` and `Cehpalon.Engine.Composition` meters and on the budget meter, named explicitly because `CreateMetrics` takes a caller-chosen name.
- **Isolation:** each check runs serialized, or in its own process, so the process-wide dispatch and lifecycle histograms count only that check's work.
- **Transports:** HTTP and GraphQL run over loopback through the real adapters, with one shared concurrency budget.
- **Counting rule:** one admitted registered dispatch is one unit. For GraphQL, that means one per resolved field. Handler-nested dispatches count, and are declared per fixture. Callback-nested dispatches are excluded from completions but expected in the histogram.

1. **Graceful drain.** Start N admitted registered dispatches across HTTP requests and GraphQL fields. Hold all N at a barrier in handler cleanup, as the existing drain check does, then call `DrainAsync` and release them.
   - Every unit yields exactly one completion (`success`, `failure`, `canceled` or `fault`) before the `DrainAsync` task completes.
   - The dispatch histogram's outcome multiset for the check equals the completion outcome multiset.
   - A collection right after `DrainAsync` is called reads `closed = 1` and `active = N`. A collection after it completes reads `active = 0`.
   - A request or field arriving after close gets the existing generic capacity rejection (503, or a per-field error), with no completion. A two-alias GraphQL document with one admitted and one rejected field yields exactly one completion.
   - An unregistered operation ID admitted under the budget yields zero completions and zero histogram points; that row is expected to be zero.
2. **Forced deadline.** The fixture cancels its `DrainAsync` wait after 2 s, then aborts in-flight requests.
   - Every cooperative unit yields exactly one completion, `canceled` or `fault`, within 2 s of the abort. The same applies to work cut short by an `OperationDeadline`.
   - A handler that ignores cancellation is a separate row. It is released by the fixture after 10 s, and its completion must still arrive exactly once. Late arrival is reported and does not fail the check; a missing or duplicated completion does.
   - The sink outlives every unit, so no completion meets a disposed sink.
3. **Recovery.**
   - A module activation fault with rollback records the activation `fault` and one rollback outcome per activated module in the lifecycle histogram.
   - A fresh activation in the same process then records `success`, and a new dispatcher and budget emit completions again.
4. **Failure isolation (precondition).** A throwing completion callback or measurement listener leaves the results of steps 1 to 3 unchanged. Existing Core checks cover this per dispatch; Lane S rechecks it during drain.
5. **Controls.** Each item needs a broken fixture that makes it fail. Examples:
   - a sink smaller than the expected count;
   - a dispatcher built without the callback;
   - a budget whose drain is never awaited before counting;
   - a lifecycle listener started only after the faulting activation.

Lane S proves visibility only on the fixture hosts and loopback. It does not prove export, durability or delivery to any backend.

**Lane S implementation notes (Engine #75, `66aa6bf`).**
- *Ordering.* "Before the `DrainAsync` task completes" is proven per event. Each completion and histogram point arrives while the budget still holds an admission.
- *Finding.* Core publishes its dispatch histogram on the first registered dispatch, and dispatches that race that publication record no point, as Core documents. The checks run one warm-up dispatch first. The race stays an open Core question for a restarted process, and the report lists it as not covered.
- *Deviations.* Recovery dispatches in process without a transport, and it reads the budget by snapshot, not gauges. Callback-nested dispatches are left to the Core checks.
- *Observed outcomes.* The forced cooperative units observe their own request token, so Core reports `canceled` for them, and the fixed summary pins that.

### Lane O: telemetry overhead (performance)

**Arms**, defined per layer. All arms use the same Release binary in separate processes; only the configuration changes.

- **L1 arms:** Off (no listener, no callback), Callback (callback and projection into the preallocated sink only), and On (Callback plus one aggregating `MeterListener`). Propagators and hosting activity do not exist at this layer.
- **L2 and L3 arms:** Off (default propagator, no hosting listener, no callback, no Engine listener) and On (`LocalRootIngressPropagator`, a recorded hosting activity, the callback and the listener). Every request carries a valid `traceparent`, so the propagator difference is exercised.
- **Peer arm (optional, open question 3):** On over mTLS with an allowlisted certificate, against a baseline of On over mTLS with a non-allowlisted certificate.

**Layers.** Each layer is reported separately, and a result from one layer is never applied to another.

- **L1, component:** in-process Core dispatch loops, single-threaded, extending the 2026-11-23 harness.
- **L2, HTTP end to end:** loopback HTTPS through `MapOperation`, with a fixed open-loop offered load.
- **L3, GraphQL end to end:** the same through `MapCehpalonGraphQL`, with a fixed two-alias document. Reported per request and per field.

**Protocol gate.** No Lane O run, including an observational one, starts until a separate `PROTOCOL.md` under `internal/evidence/` is reviewed and merged, in the style of the [audit-read deadline protocol](../validation/audit-read-deadline-overhead.md) and the [histogram observation protocol](../evidence/dispatch-lifecycle-metrics/2026-11-23/PROTOCOL.md). It must fix:

- **Host and topology:** the host, OS, CPU and memory, the co-located load-generator tool, and the CPU affinity split between server, load and controller.
- **Build and runtime:** Engine revision, SDK 11.0.100 and runtime 11.0.0, locked packages, Release, and no debugger.
- **Load shape:** offered rates, connection count, budget capacity, maximum outstanding requests, the request timeout, and the rule that any timeout fails the run.
- **L1 sizing:** iterations per batch, batches per process, the warmup count, and one first-use row per process.
- **L2 and L3 timing:** a 60 s warmup and a 180 s measurement per rate.
- **Order and pairing:** no competing owned workload during timing.
  - L2 and L3: Off/On then On/Off, alternating for 5 pairs.
  - L1: rotated Off/Callback/On then On/Callback/Off, for 5 rounds.
  - Peer: alternated with its non-allowlisted baseline, for 5 pairs.
- **Not applicable:** provider and dataset, with fixed synthetic in-memory handlers.
- **Metrics and analysis:**
  - L1: per-dispatch wall time, allocated bytes and GC counts.
  - L2 and L3: scheduled-to-completed latency (p50, p95 and p99 by nearest rank) over every offered request, completed throughput, process CPU time and allocated bytes per request, and GC counts.
  - Report signed paired deltas with the median and full range across pairs: On minus Off for every layer, Callback minus Off for L1, and Peer minus its non-allowlisted baseline.
- **Retention:** source, manifest and lock hashes, all raw results, failed or invalid attempts and preparation failures. A compromised protocol is declared anew and rerun in full.

**Thresholds.** Correctness and completeness are 100%: every response is validated, every completion is counted, and the sink drop counter is zero. A coefficient of variation above 15% in either arm marks the series unstable. An unstable series is reported, and it cannot clear a budget. The user fixes numeric budgets before any Lane O timing (open question 1). They apply only on a qualified reference host. A run elsewhere is a non-qualifying observation, and no favorable local number can clear #18 item 3, #3 or any production gate.

## Out of scope

- Exporters, the OpenTelemetry SDK, collectors, sampling and span export.
- Network or backend cost, and production SLOs or alerting.
- Worker, broker and event carriers.
- Deployment profiles (#19), and real IdP or provider qualification.
- The original W0 and #20 benchmark gates, which are unchanged.

This ADR and any future evidence under it support no overhead, speedup, production or comparative claim beyond the declared layer and host.

### Open questions at acceptance

Answered 2026-12-09, before acceptance on 2026-12-19: (1) the proposed budgets are accepted; (2) Lane S was built first; (3) the Peer arm is deferred until a deployment profile needs trusted-peer trace ingress; (4) Lane O runs on the local host as labelled, non-qualifying observations, and its results never clear a budget.

1. **Budgets.** These are proposed starting values for the user to accept, change or replace before any Lane O timing. They apply only on a reference host.
   - L1, On minus Off only: added time of at most 250 ns median per dispatch, and added allocation of at most 256 B per dispatch.
   - L2 and L3: added p99 latency of at most 5%, and a completed-throughput drop of at most 3% at each declared rate.
2. **Order.** Implement Lane S as Engine contract checks first, since it needs no host. Then write the Lane O `PROTOCOL.md`, then the L1 harness, then L2 and L3.
3. **Peer arm.** Include the mTLS Peer arm in L2 now, or defer it until a deployment profile needs it.
4. **Reference host.** Once budgets and the protocol are fixed, either run Lane O locally as labelled observations or wait for an authorized reference allocation. Neither path can qualify without the reference host.

[Draft contract](../planning/observability-contracts.md) · [Histogram observation](../validation/dispatch-lifecycle-metrics.md) · [Delivery and maturity](../standards/delivery-and-maturity.md) · [ADR-0056](ADR-0056-trusted-peer-trace-ingress.md)
