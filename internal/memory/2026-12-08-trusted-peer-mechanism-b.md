# 2026-12-08 #18 ADR-0056: mechanism B chosen and spiked

- Request: after [the mechanism A spike](2026-12-08-trusted-peer-spike-a.md),
  the user answered "Choose mechanism B".
- Delivery:
  - [ADR-0056](../adr/ADR-0056-trusted-peer-trace-ingress.md) records the user's
    choice of B and a B spike result. B also gains a flags rule: the remote
    parent's flags are the local decision for hosting's request activity, from
    `IHttpActivityFeature` (`Recorded` or `None`).
  - [Mechanism B spike evidence](../evidence/trusted-peer-ingress/2026-12-08-mechanism-b/README.md).
  - The ADR stays Proposed until its evidence checks pass through the Engine
    adapters. No Engine code changed.
- Result: B met both conditions that A failed.
  - `HasRemoteParent = true` on all 24 continued requests.
  - The step's sampler saw the caller's ID as a remote parent with local flags.
  - Continuity held when hosting created no activity.
  - Each of the 26 step activities gave exactly one stop notification, including
    on a fault and a client abort.
  - Fallbacks, spoofed headers, HTTP/2 isolation, allowlist removal on HTTP/1.1
    and HTTP/2, handshake refusal, no echo and the control also held.
- Observed on .NET 11.0.0: inside the step, `Activity.Current` after `Stop()`
  was the activity that was current before the step. That is undocumented, so
  the restore stays as a defensive rule. It cannot be seen from outside an async
  step.
- Scope: Windows only, loopback only, Engine `85e4345`, M0. No authentication
  middleware, GraphQL, dispatcher, OpenTelemetry or revocation was exercised.
- Open for the user: keep the two spans unlinked, or add one link; whether the
  Engine checks for other instrumentation or only documents it; a client
  certificate and HTTP/2 fixture for Engine tests; and whether service
  credentials come later.
- Next slice: an opt-in Engine B step behind the HTTP and GraphQL adapters, with
  the ADR's evidence checks as contract tests. #18 stays In Progress. No task
  mirror changed.
