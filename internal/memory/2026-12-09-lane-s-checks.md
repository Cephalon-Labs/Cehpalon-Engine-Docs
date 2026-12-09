# 2026-12-09 #18 ADR-0057 Lane S shutdown and recovery visibility checks

- Request: the user chose "Yes, build Lane S" after ADR-0057 was proposed.
  That accepts the proposed order (Lane S first). The Lane O budgets, the
  Peer arm and the reference-host path are still open.
- Delivery: Engine [#75](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/75)
  (`66aa6bf`) adds the `ShutdownVisibility.ContractTests` process.
  - It is registered in the solution, `tools/verify_w1.py` and the W1
    workflow paths.
  - It has 14 checks: 5 gate rows and 9 controls. Each control is a broken
    fixture that must fail with a named marker. M0 only.
- What it proves on loopback HTTP and GraphQL, with one Core dispatcher and
  one budget:
  - **Graceful drain:** every completion and histogram point arrives while
    the budget still holds an admission. Exactly 6 completions match 6
    points, the gauges read (6,1) and then (0,1), and post-close and
    unregistered rows leave nothing.
  - **Forced deadline:** cooperative units complete once, as `canceled`,
    within 2 s of the abort. A 250 ms deadline row gives a 504 and
    `canceled`. A separate non-cooperative row completes exactly once and
    reports its delay.
  - **Recovery:** after an activation fault and rollback, a fresh activation
    is observed.
  - **Isolation:** throwing observers leave the drain, forced and recovery
    summaries unchanged.
  - **Teardown:** nothing arrives after a check has counted.
- Finding: Core publishes its dispatch histogram on the first registered
  dispatch, and dispatches that race that publication record no point, which
  Core documents. The first drain saw 4 or 5 points for 6 completions. The
  process now does one warm-up dispatch, and the report lists the race under
  `notCovered`. It stays an open Core question for a restarted process.
- Deviations from the ADR's fixture rules:
  - Recovery dispatches in process without a transport and reads budget
    state by snapshot, not gauges.
  - Callback-nested dispatches are left to the Core checks.
  - Drain is still not wired to host stop.
- Review: three rounds. Round 1 requested changes on 12 findings: ordering
  proven too weakly, isolation covering step 1 only, an isolation control
  that did not exercise the comparison, a sink read race, coarse markers,
  and others. Round 2 found a dropped deadline-outcome assertion and a
  near-vacuous teardown check. Round 3 approved, with two README nits that
  were fixed.
- Gates: an exact-head local W1 pass (1,798 at `50aa88e`) and both hosted workflows.
- Next: the user still has to fix the Lane O budgets before any timing, then
  `PROTOCOL.md`. #18 stays In Progress and M0.
