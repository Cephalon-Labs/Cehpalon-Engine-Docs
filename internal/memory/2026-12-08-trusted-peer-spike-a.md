# 2026-12-08 #18 ADR-0056 mechanism A spike

- Request: the user chose "Spike mechanism A" after
  [the trusted-peer ADR handoff](2026-12-08-trusted-peer-adr.md).
- Delivery: [spike evidence](../evidence/trusted-peer-ingress/2026-12-08/README.md)
  (throwaway `Program.cs`, results JSON) and a "Spike result" bullet in
  [ADR-0056](../adr/ADR-0056-trusted-peer-trace-ingress.md). The ADR stays
  Proposed. No Engine code changed.
- Result: mechanism A continues allowlisted parents mechanically, but neither
  spike condition holds.
  - `HasRemoteParent` stays `false` after `SetParentId`.
  - Samplers run first and see a parentless root, so a ratio sampler decides on
    a trace ID that is then replaced.
- Also found:
  - The hook must mask flags to `Recorded`. Otherwise the local random-trace-ID
    bit is carried onto the caller's ID.
  - Under a `None` sampler, the hook's own subscription makes hosting create an
    `Activity` with no source. Only listeners on the empty-name source see it.
  - Another `OnActivityImport` subscriber can pre-empt the hook silently.
- What held: fallbacks, spoofed headers, HTTP/2 isolation (16+16 streams, peak
  32 in flight), allowlist removal on an HTTP/1.1 keep-alive connection, handshake refusal, no echo, and
  the control.
- Scope: Windows only, loopback only, Engine `85e4345`, .NET 11.0.0 GA. Not
  covered: OpenTelemetry, GraphQL, dispatcher completions, logging-enabled
  hosting, separate duplicate header fields, revocation, and mechanism B. M0.
- Next, for the user: relax the remote-parent rule (and accept root-ID
  sampling) for A, or choose B. #18 stays In Progress. No task mirror changed.
