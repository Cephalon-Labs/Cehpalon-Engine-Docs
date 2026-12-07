# 2026-12-08 #18 local-root ingress propagator

- Request: the same autonomous #18 run, which has standing authorization to merge,
  sync and continue. This follows
  [the metric census and rate-budget handoff](2026-12-08-telemetry-census-rate-and-card-status.md).
- Why this slice: the draft's propagation rule says only a configured,
  authenticated internal peer may supply a parent; every other caller gets a
  new local root without a link. The default branch could be tested in code.
  Trusted-peer identification could not, because it needs mTLS or peer
  configuration.
- Engine #70 `257768752667009a6196532c07fce9bb7f9d5907` adds the experimental
  (M0), BCL-only Core `LocalRootIngressPropagator`.
  - Its extraction returns no parent, state or baggage and never reads the
    carrier. Injection is delegated unchanged.
  - Registered as the ASP.NET Core `DistributedContextPropagator` service, it
    governs only hosting's own extraction.
  - The README names the limits: OpenTelemetry ASP.NET Core instrumentation and
    `OnActivityImport` subscribers extract on their own, and without a request
    activity there are no IDs.
- Evidence:
  - Two Core checks. One compares extraction against a runtime-default
    control, with zero getter calls; the other checks that injection is equal.
  - A loopback Http check: the control host adopts the caller trace; the guarded
    host starts a local root, and its completion reports the local trace.
  - Review APPROVE on `3a3f4bc`. The reviewer confirmed that
    `Microsoft.AspNetCore.Hosting` 11.0.0 parses no trace header itself and
    registers with `TryAdd`. Its README and test fixes were applied in `f02f05d`.
  - Local W1 at `f02f05d` passed 1,767. Hosted runs 47913848369 and
    47913848438. The squash tree equals the tested head.
- Docs: the draft propagation paragraph names the type (`2577687`) and its
  limits, and `tasks/18.md` journals the SHA. #18 stays In Progress and M0, and
  its first acceptance item stays unticked, because the trace/log contract is
  still a draft.
- Sync: plan `550f6221e5b3459caecfba948ef48258905ba355facde3d5eb6faa7c36c66d0a`
  had one body operation on #18. It was checked as the live body plus the new
  entry, with no line removed. After the dry run it was applied under the
  standing authorization. The live body equals the mirror: 52,386 characters,
  40 CRLF lines unchanged. `pull --check` verified 23 mirrors. Artifacts are in
  `.local/sync-18-70` in the Docs worktree.
- Not proven: trusted-peer continuation, egress policy, span export, overhead,
  and shutdown/recovery visibility.
- Next #18 candidates: a trusted-peer ingress policy (needs a peer-identity
  design), and the overhead and shutdown-visibility items (benchmark gates).
