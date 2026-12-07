# 2026-12-08 #18 metric census, HTTP/GraphQL rate budgets and #7/#8 card status

- Request: continue the long autonomous run on #18. The user authorized merging
  green slices, applying reviewed sync plans and moving on without asking, and
  asked to keep card status and Project 4 in step.
- Engine slices, all experimental (M0):
  - #67 `488ff9f365eb56854f11811a3cabebb33fd0dc97`: `Tests/Telemetry.ContractTests`
    takes an in-process census of Engine metric instruments against the draft
    label budget. It observes 19 series (the default-meter native bound is 21; the
    ceiling is 42), pins tags, gauge label sets and values, and scans `src` for the
    10 instrument declarations. Local W1 passed 1,758.
  - #68 `061615fc3d86718932f14bf123f97e5cf3e9603c`: HTTP `MapOperation` composed
    with ASP.NET Core's built-in rate limiter. A spent permit returns 429 before
    body validation, dispatcher resolution and dispatch. The README states the
    ordering, the explicit 429 (the default is 503), partition sources and the
    separation from `OperationConcurrencyBudget`. Review: CHANGES REQUESTED on
    the README, fixed, then APPROVE with wording nits, applied. Local W1 passed
    1,761 at `a9b323c`. Hosted runs 47908492661 and 47908492561.
  - #69 `555d7368286ebd70a7d9adf80a88721d01e0d48f`: the same composition for
    `MapCehpalonGraphQL`. The limiter counts HTTP requests, not aliased fields,
    and returns 429 before the adapter guard. The adapter's 401 runs after the
    limiter, so a sample policy gives anonymous callers their own partition.
    Review: APPROVE, and its wording nits were applied. Local W1 passed 1,764
    at `e5d421c`. Hosted runs 47909709682 and 47909709811.
  - Each squash tree equals its tested head, and only `main` remains on the
    Engine remote.
- Docs:
  - The draft bound sentence in
    [observability-contracts](../planning/observability-contracts.md) now
    separates the default-meter bound (21) from the two-meter worst case (23).
  - `tasks/18.md` journals all three SHAs.
  - To make room, six SHA-free 2026-11-21 outbox/audit sections were moved
    byte-for-byte to
    `../evidence/task-body-archive/2026-12-08/task18-2026-11-21-outbox-audit-continuations.md`
    and replaced with a pointer section.
- Card status:
  - #7 and #8 move from Blocked to In Progress, because the blocker named on
    their cards, #3, closed on 2026-11-23. Their dependencies are unchanged:
    #7 still depends on #5 and #2, and #8 on #5 and #7.
  - Open acceptance items, gates, M0 and unknown actual hours are unchanged.
  - #9 and #11 stay Blocked, because reference qualification is outstanding.
  - #18 stays In Progress. Its rate-budget acceptance item stays unticked,
    because supported paths are not qualified.
- Sync: plan `313862c1b90d7c5ee74e52da39e2ac5039c7509e6d93c826b3a4ad2546d2ec1c`
  had five operations: the #7, #8 and #18 bodies and the Project Status of #7
  and #8. Before the dry run, each body was checked: its before-image equals the
  live body, and its after-image equals the mirror. The lines removed from #18
  are byte-identical to the archive file. Under the standing authorization it
  was applied on 2026-12-08. On readback the live bodies equal the plan:
  #7 has 64,692 characters, #8 61,310 and #18 51,556, with CRLF counts 36, 36
  and 40 unchanged. `pull --check` verified 23 mirrors, and the snapshot is
  updated. Artifacts are in the Docs worktree `.local/sync-18-69`.
- Not proven: throughput, fairness, exporter behavior, overhead, a
  `traceparent` ingress trust policy, and shutdown/recovery visibility.
- Next #18 candidates: the host ingress trust policy for `traceparent`, and the
  overhead and shutdown-visibility items (those need benchmark gates).
