# 2026-12-08 #18 trusted-peer trace ingress ADR (Proposed)

- Request: after [the Small API rate-limit handoff](2026-12-08-small-api-rate-limit.md),
  the user chose "Trusted-peer ADR draft" as the next slice.
- Delivery: [ADR-0056](../adr/ADR-0056-trusted-peer-trace-ingress.md), Status
  Proposed. It is not accepted, and no Engine code changed. The draft
  [observability contract](../planning/observability-contracts.md) gets one
  sentence linking it.
- What it proposes:
  - Keep `LocalRootIngressPropagator` (Engine #70) for every request.
  - Peer identity is a handshake TLS client certificate under
    `RequireCertificate` or `AllowCertificate`, a host-owned chain and
    revocation policy, and a per-request allowlist of thumbprints or SPKI pins.
    No `DelayCertificate`, no placement, headers or end-user claims.
  - Only peers that start the trace or strip and replace `traceparent` qualify.
  - One `TraceParent.ParseOrNull` value; flags from local policy; continuity
    independent of sampling; no `tracestate`, baggage or echo.
  - Two candidate mechanisms: A, an `OnActivityImport` pre-start hook (needs a
    spike on remote marking and sampling order), or B, a post-authentication
    step that starts its own activity (two-span shape).
- Review: three read-only rounds. Round 1 found 6 defects, round 2 found 3, and
  the final pass was APPROVE. Its two optional items were applied: an
  allowlist-removal evidence check and deployment-profile wording that does not
  depend on #19.
- Open for the user before any implementation: mechanism A or B, how to treat
  other `OnActivityImport` subscribers, a fixture with client certificates and
  HTTP/2, and whether service-credential peers come later.
- Not changed: no task mirror, no Engine code, no tracking sync. #18 stays In
  Progress and M0. The 12 evidence checks are declared, not run.
