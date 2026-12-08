# 2026-12-08 #18 Small API per-subject rate limit

- Request: the user said "ต่อไปเลย" ("keep going"), under the standing
  authorization to merge, sync and continue. This follows
  [the local-root ingress handoff](2026-12-08-local-root-ingress.md).
- Why this slice: I checked the other open issues first.
  - #7's remaining negative cases need capabilities that do not exist yet: cache
    (#13), workers (#14) and retrieval (#16).
  - #8 needs real IdP and sample paths.
  - #20's remaining item is a generated-consumer E2E, and its body is at
    65,075 characters.
  - #12 needs a provider choice.
  - #18's second item, rate budgets on supported paths, extended directly to the
    generated Small API, which already had opt-in concurrency budgets.
- Engine #71 `85e43453936c6137009c6d65ed79a238a8758eb5`:
  - `--max-requests-per-minute-per-subject <positive-int>` on `--serve` adds
    ASP.NET Core's limiter to the enabled HTTP and GraphQL entrypoints.
  - It uses a fixed one-minute window with no queue and an explicit 429.
  - The key is the length-prefixed, single-valued, validated JWT `iss` and
    `sub`.
  - Unauthenticated callers get no limiter, so they keep their 401. This was a
    review suggestion: a shared anonymous bucket would let floods turn an
    expired-token client's 401 into 429.
  - Without the option, endpoints map exactly as before.
  - A new `--self-test-rate-limit` was added, and a Tooling check pins the
    wiring.
- Evidence:
  - Review: APPROVE on `885e3cf`; its suggestion and nits were applied in
    `45ff830`.
  - A consumer generated from `45ff830` passed `--self-test-rate-limit` 3/3. The
    existing self-test, capacity, tenant-capacity, drain and live-metrics
    self-tests also passed.
  - Local W1 at `45ff830` passed 1,768. Hosted runs 47975078398 and
    47975078379. The squash tree equals the tested head.
  - W1 and CI do not run the generated self-tests. That proof is local and
    manual, the same as the existing self-tests.
- Sync: plan `05bbf2124cf7b927ec301b60dcdb1ccd3b4db5802fea7a6bbabeb3d69dda7c20`
  had one #18 body operation: the live body plus 7 added lines, none removed.
  After the dry run it was applied under the standing authorization. The live
  body equals the mirror: 53,162 characters, 40 CRLF lines unchanged.
  `pull --check` verified 23 mirrors. Artifacts are in `.local/sync-18-71`.
- Not proven: throughput, fairness, distributed or multi-instance limits,
  `Retry-After`, and real IdP paths. #18 stays In Progress and M0. #20's mirror
  was not touched, because of its body limit.
- Next: the remaining #18 items need either a trusted-peer identity design or
  benchmark gates for overhead and shutdown visibility. The other open issues
  need capabilities, providers or decisions first.
