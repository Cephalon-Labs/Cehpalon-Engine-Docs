# 2026-12-08 #18 ADR-0057: telemetry overhead and shutdown-visibility gates (Proposed)

- Request: after Engine #74, every remaining #18 item needed a direction
  choice. The user chose "#18 benchmark-gate ADR".
- Delivery: [ADR-0057](../adr/ADR-0057-telemetry-overhead-and-shutdown-visibility-gates.md)
  is Proposed. It declares gates for #18 acceptance item 3 before any
  measurement. No Engine code changed and nothing was measured.
  - **Lane S** (shutdown and recovery visibility) is a correctness gate with
    exact counts.
    - Graceful drain, anchored to the `DrainAsync` task: one completion per
      admitted registered dispatch, a matching histogram outcome multiset, and
      gauge readings at declared collection points.
    - Rejection after close, a mixed two-alias GraphQL row, and an unregistered
      ID expected to produce zero.
    - Forced deadline: 2 s for the drain wait and 2 s after the abort, plus a
      10 s non-cooperative row that is reported, not failed.
    - Recovery after an activation fault and rollback, failure isolation, and a
      breaking control for each item.
    - Fixture rules: a preallocated non-blocking sink with a drop counter,
      named meters, and serialized or per-process isolation.
  - **Lane O** (overhead) is a performance gate.
    - Arms per layer: L1 component Off/Callback/On, L2 HTTP and L3 GraphQL
      Off/On, and an optional mTLS Peer arm.
    - A separate `PROTOCOL.md` covering every item in section 6 of the
      standard must be merged before any run.
    - The user fixes numeric budgets before any timing; they apply only on a
      qualified reference host. Local runs are non-qualifying observations.
- Review: REQUEST CHANGES (14 findings), including a gate anchored to host
  stop, the unregistered-ID case, callback-nested dispatches, an undeclared
  sink, per-field GraphQL counting, an incomplete protocol, and thresholds set
  after results. All were addressed. A second round found 3 small gaps (the
  Composition meter, pairing with three arms, and held units for `active = N`)
  plus a nit; all were fixed, then APPROVE.
- Open for the user: the budgets (proposed: L1 at most 250 ns and 256 B per
  dispatch; L2 and L3 at most +5% p99 and at most -3% throughput), the
  implementation order (Lane S first is proposed), the Peer arm, and the
  reference-host path.
- Next slice once the ADR is accepted: Lane S as Engine contract checks.
  #18 stays In Progress and M0. No task mirror changed.
