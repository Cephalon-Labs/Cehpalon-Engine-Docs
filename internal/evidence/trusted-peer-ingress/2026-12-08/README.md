# ADR-0056 mechanism A spike: `OnActivityImport` hook

M0 spike evidence for [ADR-0056](../../../adr/ADR-0056-trusted-peer-trace-ingress.md), candidate mechanism A. It is throwaway code, not Engine code, and supports no qualification, benchmark, overhead or production claim.

## What ran

- [Program.cs](Program.cs) starts three Kestrel hosts on loopback HTTPS (HTTP/1.1 and HTTP/2, `AllowCertificate`). Certificates come from an in-process fixture CA, and the chain is checked in `ClientCertificateValidation`. The fixture CA has no revocation data, so the spike uses `RevocationMode.NoCheck`.
- Two hosts register Engine `LocalRootIngressPropagator`, and one keeps the default propagator as the control.
- The hook subscribes to the `Microsoft.AspNetCore` `DiagnosticListener` with `onActivityImport`. Its `isEnabled` predicate enables only `Microsoft.AspNetCore.Hosting.HttpRequestIn`. For an allowlisted SHA-256 certificate thumbprint and one value accepted by `TraceParent.ParseOrNull`, it calls `Activity.SetParentId` with the local `Recorded` bit only.
- Sampling modes:
  - no `ActivityListener` (`diag-only`);
  - listeners returning `AllDataAndRecorded`;
  - the same while reading `options.TraceId`, as a ratio sampler does, with and without the flag mask;
  - `PropagationData`;
  - `None`, with and without a second listener on the empty-name source.
- Run: Windows 11 (10.0.26300), .NET 11.0.0 GA SDK, ASP.NET Core 11.0.0, Engine `85e43453936c6137009c6d65ed79a238a8758eb5`. 101 probe results and three run-level claims are in [windows-results.json](windows-results.json).

Reproduce from an Engine checkout at that commit:

```
dotnet build -c Release -p:ProbeEngineRoot=<engine-root>
dotnet bin/Release/net11.0/TrustedPeerSpike.dll <output.json>
```

## Findings

1. **Continuation works mechanically.** Allowlisted peers with one valid value were continued in all seven sampling modes: the handler activity is hosting's `HttpRequestIn` activity, with the caller's trace ID and parent span ID.
2. **The parent cannot be marked remote.** `HasRemoteParent` stayed `false` on every continued activity. In the control, where hosting itself adopts the parent, it is `true`. In .NET 11.0.0, `Activity` has no public API that sets it after creation. The ADR's remote-parent rule therefore cannot hold under mechanism A.
3. **Sampling runs before the hook, as a parentless root.** Every sampler callback saw a default parent. When the sampler read `options.TraceId`, the activity already had that ID before the hook, and `SetParentId` still replaced it. A trace-ID-ratio sampler therefore decides on an ID that is then discarded.
4. **Flags stay local.** Caller flags `00` and `01` gave the same local flags and egress flags in every masked mode (`01` when recorded, `00` otherwise). The hook masks the flags to `Recorded`. In the recorded `all+traceid+unmasked` mode, the local random-trace-ID bit went out with the caller's ID (egress `03`).
5. **Continuity without sampling depends on the hook's own subscription.**
   - Under `None`, the activity still existed and was continued, because the enabled `DiagnosticListener` makes hosting create an `Activity` with no source.
   - That activity is never offered to a `Microsoft.AspNetCore` source sampler. A listener on the empty-name source, as legacy-activity support uses, saw all 9 of its starts.
   - Under `PropagationData`, the activity came from the `Microsoft.AspNetCore` source and was unrecorded.
6. **Fallbacks stayed local roots**, with no caller trace ID in the handler or in egress: missing, comma-joined duplicate, malformed and version-`ff` values from an allowlisted peer; a valid-chain certificate that is not allowlisted, with or without `X-Forwarded-For`, `X-Forwarded-Proto`, `X-Forwarded-Client-Cert` and `X-Client-Cert`; and no client certificate. For the duplicate case, every value sent was checked.
7. **HTTP/2.** 16 streams on one allowlisted connection each continued only their own value. 16 streams on one non-allowlisted connection all stayed local. The handler held each request for 200 ms, and the server saw a peak of 32 requests in flight.
8. **Allowlist removal** took effect on the next request on the same HTTP/1.1 keep-alive connection.
9. **Handshake refusal.** A self-signed client certificate was refused during the handshake (`IOException`), and no request was processed.
10. **Subscriber order decides silently.** Observed on .NET 11.0.0 with one request per order, and not a documented contract: the subscriber registered later ran first. Whichever called `SetParentId` first won, and the other call was ignored without an exception.
11. **No echo.** No response carried `traceparent`, `tracestate`, `baggage` or `traceresponse`.
12. **Control.** The default-propagator host adopted the caller's parent with `HasRemoteParent = true`, so the probe can detect adoption.

## Not covered

- Only Windows was run, and only over loopback.
- Logging providers were cleared, so hosting's logging-enabled creation path was not exercised.
- `HttpClient` folds repeated `traceparent` values into one comma-joined line. Separate header fields were not sent.
- Allowlist removal was shown on HTTP/1.1 only.
- No OpenTelemetry package, GraphQL adapter, Engine dispatcher or completion callback was involved.
- Mechanism B was not exercised.
- Revocation was not checked.
