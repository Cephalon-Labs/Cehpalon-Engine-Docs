# 2026-12-08 #18 ADR-0056 mechanism B: Engine M0 step

- Request: after [the mechanism B spike](2026-12-08-trusted-peer-mechanism-b.md),
  the user answered "No link, build it".
- Delivery: Engine #72 (`79fa639`) adds `TrustedPeerTraceContinuation` and
  `UseTrustedPeerTraceContinuation` to the Http transport. It is opt-in and M0.
  - For an allowlisted handshake client certificate and exactly one valid
    `traceparent`, it starts one server activity. The caller's trace and span
    become a remote parent, and the flags are hosting's local decision.
  - Every other request passes through, so the host pairs the step with
    `LocalRootIngressPropagator`. No link, state, baggage or echo.
  - A throwing allowlist predicate keeps the request local with its status
    unchanged.
  - It must never run behind `UseCertificateForwarding`.
- Evidence: 9 Http checks over loopback HTTPS (HTTP/1.1 and HTTP/2) with
  fixture-CA client certificates, and 1 GraphQL check over plain HTTP with a
  fixture-placed certificate. [ADR-0056](../adr/ADR-0056-trusted-peer-trace-ingress.md)
  maps its 12 evidence items. Item 6 (JWT) is only partial, and the restore
  inside the step is not observed.
- Decisions: no link (user). Other instrumentation such as OpenTelemetry is
  documented, not detected. Service credentials come in a later slice.
- Gate: W1 on #72 was first blocked by a pre-existing Tooling flake, fixed in
  Engine #73. The exact-head W1, both hosted workflows and an independent review
  are in the PR body.
- Scope: Windows only, M0. The ADR stays Proposed. No qualification, overhead or
  production claim. #18 stays In Progress.
