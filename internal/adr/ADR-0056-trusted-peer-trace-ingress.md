# ADR-0056: Trusted-peer trace-context ingress

**Status:** Proposed. It is not accepted. Engine #72 (`79fa639`, M0) implements mechanism B as the experimental opt-in step `TrustedPeerTraceContinuation`. **Date:** 2026-12-08.
**Tracking:** #18, acceptance item 1 (propagation and sensitive-data policy). The identity boundaries of #7 and #8 apply. Maturity stays M0.

## Context

The draft [observability contract](../planning/observability-contracts.md#context-propagation-and-trust-boundaries) has two branches:

- Only a configured, authenticated internal peer in the same approved trust domain may supply a W3C `traceparent` parent.
- Every other caller gets a new local root without a link. Its IDs are neither exported nor echoed.

Engine #70 (`2577687`, M0) implements only the second branch with `LocalRootIngressPropagator`. A host can register it as the ASP.NET Core `DistributedContextPropagator` service, as the Http contract test does. Hosting's own extraction then stops adopting caller context, and dispatch completions carry local IDs. Nothing continues a trusted parent today.

The following facts, constraints and unknowns shape the first branch.

1. **Extraction order.** Hosting extracts trace context before any middleware runs, and passes the request header collection as the carrier. The propagator should not decide trust there: it would have to read ambient request state, which the Engine avoids (the Tenancy README rules out an `AsyncLocal` principal or tenant).
   - Hosting also raises the `OnActivityImport` diagnostic event before its request activity starts, and the `HttpContext` is reachable at that point. This is a supported hook and is weighed below.
   - The order of these calls comes from ASP.NET Core source knowledge. A symbol scan of the 11.0.0 shared framework found `ExtractTraceIdAndState`, `IHeaderDictionary` and `OnActivityImport`, but did not prove the order.
2. **Placement and headers are not identity.** Source IP, listener placement, `X-Forwarded-*` and proxy-forwarded client-certificate headers are caller-controlled or deployment-dependent.
3. **End-user identity is not peer identity.** A validated end-user JWT and its tenant selection do not make the caller a trusted service.
4. **A started activity cannot be re-parented.** An `Activity` takes its W3C parent before it starts, so a later step can only create another activity.
5. **Client-certificate checks happen once per connection, at the TLS handshake.**
   - With `ClientCertificateMode.RequireCertificate` or `AllowCertificate`, Kestrel validates the chain at the handshake, and the certificate is on the connection before any request.
   - A certificate whose chain is invalid is refused at the handshake. Revocation checking is on by default. Such a request never reaches a fallback.
   - The check runs once per connection. A certificate that expires or is revoked later stays accepted for the rest of that connection's life, which with keep-alive or HTTP/2 can span many requests.
   - `DelayCertificate` and `GetClientCertificateAsync` can trigger HTTP/1.1 renegotiation.

## Proposed decision

Keep `LocalRootIngressPropagator` for every request. Add one opt-in, host-owned way to continue a parent, available only for an allowlisted peer.

**Peer identity**

- The first proposed source is a TLS client certificate obtained at the handshake under `RequireCertificate` or `AllowCertificate`.
- The host owns the chain and revocation policy and states it. It also owns an explicit allowlist of certificate identities, such as a SHA-256 thumbprint or SPKI pin, scoped to the internal trust domain.
- `DelayCertificate` and `GetClientCertificateAsync` are not used.
- The host must either cap connection age by a named mechanism, or record in its own configuration (or, later, its #19 deployment profile) that it accepts the exposure window in fact 5.
- The allowlist is checked per request against the connection's handshake certificate, so removing a peer from the allowlist takes effect on its next request. Chain and revocation status are still checked only at the handshake.
- Service credentials are out of scope for the first slice.
- Never use IP addresses, ports, placement, forwarded headers, end-user claims or tenant selection.

**Which peers qualify**

- Certificate trust covers every request on the connection. Allowlist only peers that either start the trace themselves or strip and replace `traceparent` on every request they forward.
- A gateway that multiplexes other callers' traffic onto one trusted connection would otherwise pass on those callers' `traceparent`. Such a gateway must not be allowlisted.

**What continues**

- Continuation needs exactly one `traceparent` value accepted by `TraceParent.ParseOrNull`. Only its trace ID and parent span ID are used. Under mechanism B the parent is marked remote (`ActivityContext` with `IsRemote`). The spike showed that mechanism A cannot do the same (see open question 1).
- Trace flags come from local sampling policy, never from the caller: the caller's sampled bit must not affect the local decision or go out again on egress.
- Trace-ID continuity does not depend on sampling. An allowlisted request that local policy chooses not to record still carries the continued trace ID; it is only unrecorded.
- `tracestate`, `baggage` and custom correlation headers are never applied.

**What falls back, and what never changes**

- A missing, duplicate, malformed or unsupported value, or a valid-chain certificate that is not allowlisted, leaves the local root unchanged.
- No status, error or business result changes either way.
- No trace header is written to the response.
- The mechanism is not a tenant, authorization or authentication authority.

### Candidate mechanisms

**Mechanism B was chosen by the user on 2026-12-08**, after the mechanism A spike. The ADR stays Proposed until the evidence below passes through the Engine adapters.

**A. Pre-start hook through `OnActivityImport`.** A host-registered diagnostic subscriber checks the connection's handshake certificate against the allowlist. For an allowlisted peer, it sets the parent on hosting's not-yet-started request activity from the validated value, with locally decided flags.

- Advantage: there is one request activity, so the two-span shape does not arise.
- Risks:
  - `DiagnosticListener` is process-wide.
  - Its order relative to other subscribers, such as OpenTelemetry instrumentation, is not established.
  - It works only for identity known at the handshake.
  - Its exact semantics in .NET 11 must be confirmed in a spike before acceptance. The spike must show whether:
    - the hook can mark the parent as remote, since `SetParentId` does not set `HasRemoteParent`;
    - sampling runs after the parent is set, or the activity was already sampled as a parentless root before the hook ran.
  - If the spike shows either cannot hold, relax the remote-parent rule for A explicitly or choose B.
- **Spike result (2026-12-08, M0, Windows only).** The [spike evidence](../evidence/trusted-peer-ingress/2026-12-08/README.md) shows that neither condition holds:
  - `HasRemoteParent` stays `false` after `SetParentId`, and in .NET 11.0.0 `Activity` has no public API that sets it.
  - Samplers run first and see a parentless root. A sampler that reads the trace ID decides on an ID that `SetParentId` then replaces.
  - What did hold: continuation itself, local flags (once masked to `Recorded`), fallbacks, spoofed headers, HTTP/2 isolation, allowlist removal on HTTP/1.1, handshake refusal and no echo.
  - Continuity without sampling relies on the hook's own `DiagnosticListener` subscription. Under a `None` sampler, hosting then creates an `Activity` with no source. It is never offered to a source sampler, and only listeners on the empty-name source see it.
  - Another `OnActivityImport` subscriber can pre-empt the hook silently, because the first `SetParentId` wins. On .NET 11.0.0 the subscriber registered later ran first, but that order is not a documented contract.

**B. Post-authentication step.** Middleware placed after exception handling and `UseAuthentication`, and before endpoint execution, starts one request-scoped activity whose remote parent is the validated value.

- Lifecycle requirements:
  - The activity comes from a host-named `ActivitySource`.
  - The step's own listener returns at least `PropagationData` for allowlisted requests. `StartActivity` therefore returns an activity even when local policy does not record it, and continuity does not depend on sampling.
  - The remote parent's flags are the local decision already made for hosting's request activity, read from `IHttpActivityFeature.Activity` rather than from `Activity.Current`: `Recorded` if it is recorded, and `None` otherwise or when there is no hosting activity. Parent-based samplers therefore follow local policy, never the caller's flags.
  - An activity given an explicit parent has no in-process `Parent`. The step saves the previous `Activity.Current`, stops its own activity in `finally`, and then restores the saved current activity. The restore guards any code later in the step and a non-async step. An async step's `AsyncLocal` writes never flow back to its caller.
  - The step must keep no reference to its activity afterwards.
- Consequences:
  - Hosting's local root remains as an outer activity with a different trace ID. The two are nested in time only.
  - Logs written before the step carry local IDs.
- **Spike result (2026-12-08, M0, Windows only).** The [mechanism B spike](../evidence/trusted-peer-ingress/2026-12-08-mechanism-b/README.md) met both conditions that A failed:
  - Every continued request had `HasRemoteParent = true`.
  - The step's sampler saw the caller's trace ID as a remote parent, with locally decided flags.
  - Continuity held even when hosting created no activity.
  - Each of the 26 step activities gave exactly one stop notification, including on an endpoint fault and a client abort.
  - Fallbacks, spoofed headers, HTTP/2 isolation, allowlist removal on HTTP/1.1 and HTTP/2, handshake refusal, no echo and the control all held.
  - On .NET 11.0.0, inside the step and right after `Stop()`, `Activity.Current` was the activity that was current before the step, although the step's activity had no `Parent`. That is undocumented, so the restore stays as a defensive rule.

**Rejected alternatives**

- **Deciding inside the propagator through `IHttpContextAccessor`.** It depends on ambient state.
- **Trusting a dedicated listener or port alone.** That equates placement with identity. A host may still restrict either mechanism to an mTLS-required listener, as defense in depth.
- **Continuing any well-formed parent.** The draft forbids it.

### Open questions for acceptance

1. **Mechanism: decided, B.** The A spike showed that A cannot mark the parent remote and samples a parentless root first, so the user chose B. Suppressing hosting's activity would need trust from placement, which this ADR rejects. **Link: decided, none.** The user chose the two-span shape with no link between hosting's local root and the continued activity (2026-12-08).
2. **Other instrumentation.** OpenTelemetry's ASP.NET Core instrumentation and other `OnActivityImport` subscribers can re-parent independently. The host must disable or align them. **Decided for M0: documented only.** The Http README says so; the Engine does not detect other subscribers.
3. **The fixture.** The protected Small API fixture is HTTP/1.1 only and has server-side TLS only. The evidence below needs client certificates and HTTP/2.
4. **Service-credential peers.** Deferred to a later slice. Engine #72 accepts only handshake client certificates.

## Evidence required before acceptance

Declare the checks before implementation. Run them over loopback HTTPS with real client certificates, through the HTTP and GraphQL adapters and a real Core dispatcher with a completion callback.

1. **Trusted continuation.** An allowlisted peer sending one valid `traceparent`: the continued trace ID appears in the handler and in the completion, and the parent span equals the caller's. `tracestate` and `baggage` are absent.
2. **Local sampling.** Caller flags `00` and `01` produce the same local sampling decision and the same egress flags. An allowlisted peer whose request local policy does not record still has the continued trace ID in its completion.
3. **Fallback cases.** Each of the following stays a local root, with no caller ID in completions:
   - no client certificate under `AllowCertificate`;
   - a valid-chain certificate that is not allowlisted;
   - an allowlisted certificate with a missing, duplicate, malformed, oversize or version-`ff` value.
4. **Handshake refusal.** A certificate with an invalid chain is refused at the handshake, and no request is processed.
5. **Spoofing and placement.** On a connection that is not allowlisted, these have no effect: `X-Forwarded-For`, `X-Forwarded-Client-Cert`, `X-Client-Cert`, forwarded-proto headers and a loopback source address.
6. **End-user identity.** A validated end-user JWT without an allowlisted certificate is not trusted.
7. **HTTP/2.** Several requests on one allowlisted connection each continue only their own value. An allowlisted connection and a non-allowlisted connection running at the same time do not leak context into each other.
8. **GraphQL.** Sibling aliases observe one continued context, and continuation adds no dispatch.
9. **Lifecycle (mechanism B).** Fault, cancellation and client abort each give exactly one stop notification. Inside the step, after `Stop()` and the restore, `Activity.Current` is the previous current activity. Nothing keeps a reference to the step's activity.
10. **Allowlist removal.** After a peer is removed from the allowlist mid-connection, its next request on the same keep-alive or HTTP/2 connection stays a local root.
11. **No echo.** No trace header is written to any response.
12. **Control.** A host with the default propagator and no continuation adopts the caller's parent. This proves the checks can detect adoption.

**Out of scope:** span export, egress allowlists, broker and event carriers, proxies and deployment profiles (#19), and real IdP or service-credential qualification (#8). Neither this ADR nor its future evidence supports any benchmark, overhead or production claim.

### Engine #72 coverage (M0, Windows only)

- Items 1 to 5, 7, 10 and 11 have HTTP checks over loopback HTTPS (HTTP/1.1 and HTTP/2) with real fixture-CA client certificates.
- Item 8 is a GraphQL check over plain HTTP, with a fixture middleware placing a certificate on the connection. TLS itself is covered only by the HTTP checks.
- Item 9: exactly one stop notification on success, fault and client abort is checked. The restore inside the step is not observed.
- Item 6 is only partial: a fixture principal without a certificate stays local, but no JWT or IdP is involved.
- Item 12 rests on the Engine #70 control host. Three local mutations (ignoring the allowlist, caller flags with a local parent, removing the predicate guard) were each caught, and none was committed.
- A throwing allowlist predicate leaves the request local with its status unchanged.
- Listeners the host adds to the step's source may record more than hosting decided.

[Draft contract](../planning/observability-contracts.md) · [Protected adapters](ADR-0008-protected-http-graphql-adapters.md) · [Local-root ingress handoff](../memory/2026-12-08-local-root-ingress.md)
