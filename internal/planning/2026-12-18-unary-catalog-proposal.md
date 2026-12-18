# Proposed unary catalog read for the protected Small API

**18 December 2026 · For review only · M0**

This proposal addresses [step 5.3](2026-12-15-engine-development-plan.md#5-integration-checks) and [REQ-04, REQ-05 and REQ-06](../requirements/coverage.md). [#10](../../tasks/10.md) depends on [#9](../../tasks/9.md), whose test and benchmark gates remain blocked. No host change, provider selection, production limit or transport activation is approved here.

## Current boundary

The [generated host](https://github.com/Cephalon-Labs/Cehpalon-Engine/blob/c71e2500e8db0d11076798affc4a0739741986ac/src/Cehpalon.Engine.Tooling/Templates/SmallApi/FixtureHost.cs.txt) listens on loopback with TLS and HTTP/1. The [template inventory](https://github.com/Cephalon-Labs/Cehpalon-Engine/blob/c71e2500e8db0d11076798affc4a0739741986ac/src/Cehpalon.Engine.Tooling/SmallApiTemplateFiles.cs) treats gRPC and SSE as unsupported. Keep the [existing rejection and zero-activation checks](../memory/2026-12-15-keycloak-and-isolation.md) in place. The following design requires review of the host integration under #9 before enabling a new capability.

## Candidate wire contract

Expose only one unary method, `/cehpalon.fixture.v1.Catalog/Get`, bound explicitly to `catalog.get`. This example illustrates a possible schema for the [existing catalog records](https://github.com/Cephalon-Labs/Cehpalon-Engine/blob/c71e2500e8db0d11076798affc4a0739741986ac/src/Cehpalon.Engine.Tooling/Templates/SmallApi/Catalog.cs.txt).

```proto
syntax = "proto3";
package cehpalon.fixture.v1;

service Catalog {
  rpc Get (GetRequest) returns (GetReply);
}

message GetRequest {
  string tenant = 1;
  int32 id = 2;
}

message GetReply {
  string tenant = 1;
  int32 id = 2;
  string label = 3;
  int32 revision = 4;
  int64 amount_minor_units = 5;
}
```

Keep generated messages inside the transport adapter. Copy decoded values into an immutable `GetItem` and call `Bindings.Get`. The fixture accepts `tenant-a` or `tenant-b` and a positive ID. Absent fields that decode to an empty tenant or zero ID fail validation. Preserve signed 64-bit minor units on the response. Before implementation, specify and test how the chosen decoder handles unknown fields and repeated singular fields. Use one decoded snapshot for validation and dispatch.

## Host integration for review

1. Compile the immutable plan before opening listeners. A future opt-in gRPC entrypoint would depend on shared host support. Register its services and map the typed method only when enabled. Do not infer RPC exposure from registry membership.
2. Consider a shared TLS listener offering HTTP/2 and HTTP/1 via ALPN only for the opt-in profile. This keeps one authority and admission pipeline but also exposes existing routes to HTTP/2 in mixed mode. Test those routes explicitly. A dedicated HTTP/2 listener would isolate protocol negotiation at the cost of another endpoint, route isolation and shutdown checks. Keep the current baseline unchanged when gRPC is absent.
3. Require negotiated HTTP/2 for the method. Apply the existing host JWT policy and configured subject rate policy before dispatch. Reject unauthenticated traffic. Treat the tenant field only as the requested target. Metadata cannot grant identity, override tenant membership or select a handler.
4. Follow [ADR-0008](../adr/ADR-0008-protected-http-graphql-adapters.md) through `ITransportOperationDispatcher`, the generated `GetGateway` and a fresh `TenantOperationDispatcher` check on every call. Preserve current identity, membership, resource ownership, policy and store scope checks. Share configured concurrency budgets across transports. Do not add retries or a second catalog implementation.
5. Propagate call cancellation through validation, authority resolution and handler work. Respect the earlier of the incoming deadline and the configured operation budget without extending either. Keep the original cancellation sources distinguishable. Await cleanup and release permits before declaring completion. Follow the [JSON-RPC proposal](../adr/ADR-0059-protected-jsonrpc-catalog-get.md) for caller-abort precedence and redaction, with gRPC-specific outcomes below.

## Proposed conformance matrix

Record host admission, transport dispatch, handler creation, store reads, writes, disposal and terminal client observations separately. For an RPC that reaches the adapter, return one success or one fixed public failure when the stream remains writable. A host rejection or closed stream may prevent RPC trailers. Retain the actual host and client observations separately in those cases.

| Case | Expected behavior | Required evidence |
| --- | --- | --- |
| Current profile enables gRPC or SSE | Reject unsupported configuration before activation | No application or listener and all eight existing activation counters at zero |
| Future gRPC off, HTTP enabled | No RPC services, factory, method or protocol change | Existing HTTP read succeeds and the RPC path cannot dispatch |
| All entrypoints off | No host construction | No application, listener, service registration or endpoint |
| Bad certificate, cleartext or HTTP/1 downgrade | Reject before RPC dispatch | No catalog handler or store work |
| Missing, expired or invalid bearer credential | Host challenge | No operation dispatch or result payload |
| Unknown method, list, write or streaming attempt | No callable binding | No fallback, no list or write work |
| Malformed frame or oversized request | Reject at the transport boundary | No operation dispatch, no reflected input or exception detail |
| Invalid tenant syntax or nonpositive ID | `INVALID_ARGUMENT` | Zero dispatch after pure validation |
| Same local ID in A and B, each authorized | `OK` | Compare every field against that tenant's `POST /api/catalog/get` result. One read per request and zero writes |
| Foreign tenant, lost membership, wrong owner or missing policy | `PERMISSION_DENIED` | Recheck on the same connection. No business handler or store read. Spoofed metadata changes nothing |
| Authorized missing item | `NOT_FOUND` | Only after successful authorization. Use the same ID across a foreign route and require denial |
| Host rate limit or operation capacity exhausted | Host rejection for rate limiting, `RESOURCE_EXHAUSTED` for operation capacity | No handler work. Confirm shared admission with concurrent HTTP calls and permit recovery |
| Caller abort before entry or during a blocked read | Propagate cancellation and suppress late success | Synchronize on handler entry for the second case. Observe cancellation and disposal without a store read |
| Incoming deadline or cooperative operation expiry | `DEADLINE_EXCEEDED` when observable | Test each source independently, both orderings and concurrent abort. No late success |
| Unexpected exception, unrelated timeout or cleanup failure | Redacted `INTERNAL` while writable | Preserve execution and cleanup failures internally. No tenant details, stack, vendor text or success payload |
| Reply exceeds the reviewed bound | Fail without delivering a partial item | Observe completed read and cleanup separately from response failure |

## Before enabling the experiment

Review the listener choice, service dependencies, protobuf compatibility policy and host rejection behavior. Pin the build tools and runtime packages in a locked candidate. Declare finite request, response, metadata and deadline limits before testing. Define compression handling and exercise each size limit just below, at and above its boundary. Preserve disabled-mode and invalid-plan checks on the same candidate.

Run a generated client and host over real TLS on Windows and Linux. Compare the authorized read with HTTP, recheck GraphQL and JSON-RPC, and record startup, shutdown, cancellation and cleanup failures. Keep credentials and raw requests out of reports. Streaming, SSE, provider qualification and the original performance workload remain separate. This document contains no runtime test results.
