# ADR-0056 mechanism B spike: post-authentication step

M0 spike evidence for [ADR-0056](../../../adr/ADR-0056-trusted-peer-trace-ingress.md), mechanism B, which the user chose on 2026-12-08 after the [mechanism A spike](../2026-12-08/README.md). It is throwaway code, not Engine code, and supports no qualification, benchmark, overhead or production claim.

## What ran

- [Program.cs](Program.cs) uses the same loopback HTTPS, client-certificate fixture and probe as the A spike. One host registers Engine `LocalRootIngressPropagator` and the step; a control host keeps the default propagator and has no step.
- The step is middleware that runs before endpoint execution. For an allowlisted SHA-256 thumbprint and one value accepted by `TraceParent.ParseOrNull`, it starts an activity from a host-named source (`Cehpalon.Spike.TrustedPeer`) whose parent is `ActivityContext(trace, span, flags, isRemote: true)`.
  - The parent's flags come from the local decision for hosting's request activity, read from `IHttpActivityFeature.Activity`: `Recorded` if that activity is recorded, `None` otherwise or when there is none. The caller's flags are never used.
  - The step's own listener is parent-based on those flags and never returns less than `PropagationData`.
  - In `finally`, the step stops its activity, records what `Activity.Current` is at that moment, and restores the previous current activity.
- Hosting sampling modes: `AllDataAndRecorded`, `PropagationData`, and `None`. Logging providers are cleared and no `DiagnosticListener` subscriber exists, so under `None` hosting creates no activity at all.
- Run: Windows 11 (10.0.26300), .NET 11.0.0 GA SDK, ASP.NET Core 11.0.0, Engine `85e43453936c6137009c6d65ed79a238a8758eb5`. There are 65 probe results, plus run-level claims and 65 step records keyed by mode and case, in [windows-results.json](windows-results.json).

Reproduce from an Engine checkout at that commit:

```
dotnet build -c Release -p:ProbeEngineRoot=<engine-root>
dotnet bin/Release/net11.0/TrustedPeerSpikeB.dll <output.json>
```

## Findings

1. **The parent is remote.** All 24 continued requests had `HasRemoteParent = true`, the caller's trace ID and parent span ID, and the step's source. That is 6 from the sampling modes, 16 over HTTP/2 and 2 before allowlist removal. The condition that A failed holds.
2. **Sampling sees the continued parent.** The step's sampler always saw the caller's trace ID as a remote parent. Its flags were `Recorded` when the outer hosting activity was recorded and `None` otherwise, whatever the caller sent.
3. **Flags stay local.** Caller flags `00` and `01` gave the same egress flags: `01` under hosting `AllDataAndRecorded`, `00` under `PropagationData` and `None`.
4. **Continuity does not depend on sampling.** Under hosting `None` there was no hosting activity, yet the step's activity still continued the trace, unrecorded.
5. **Two spans, as the ADR expects.** Whenever hosting created an activity, it stayed a local root with a different trace ID. The step's activity had no in-process `Parent`.
6. **Lifecycle.** Each of the 26 step activities (the 24 continued probes, the fault and the client abort) gave exactly one stop notification, including on an endpoint exception (`InvalidOperationException`, 500) and a client abort (`TaskCanceledException` in the handler).
   - Inside the step, right after `Stop()`, `Activity.Current` was in all 26 cases the activity that was current before the step started: hosting's activity, or none under hosting `None`. This held even though the step's activity had no `Parent`. It was observed on .NET 11.0.0 and is not a documented contract.
   - The restore cannot be observed from outside an async step, because the step's `AsyncLocal` writes never flow back to its caller. A single stop notification also cannot reveal a second `Stop()` call, which does nothing.
7. **Fallbacks stayed local**, with no caller trace ID in the handler or in egress: missing, comma-joined duplicate, malformed and version-`ff` values from an allowlisted peer; a valid-chain certificate that is not allowlisted, with or without forwarded and client-certificate headers; and no client certificate. Under hosting `None`, these requests had no activity at all.
8. **HTTP/2.** 16 streams on one allowlisted connection each continued only their own value. 16 streams on a non-allowlisted connection stayed local. The server saw a peak of 32 requests in flight.
9. **Allowlist removal** took effect on the next request on the same connection, over both HTTP/1.1 and HTTP/2.
10. **Handshake refusal.** A self-signed client certificate was refused during the handshake, and no request was processed.
11. **No echo.** No response carried `traceparent`, `tracestate`, `baggage` or `traceresponse`.
12. **Control.** The default-propagator host adopted the caller's parent.

## Not covered

- Only Windows was run, and only over loopback.
- There was no `UseAuthentication`, exception-handling middleware, GraphQL adapter, Engine dispatcher or completion callback.
- No OpenTelemetry package was used.
- Logging-enabled hosting was not exercised.
- Separate duplicate header fields were not sent.
- Revocation was not checked.
- Whether to link the outer local root to the step's activity is still open.
