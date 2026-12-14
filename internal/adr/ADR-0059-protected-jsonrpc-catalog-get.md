# ADR-0059: Protected JSON-RPC 2.0 catalog.get over HTTP

**Status:** Proposed. The scoped M0 fixture implementation passed local review and QA. See the [delivery handoff](../memory/2026-12-14-10-protected-jsonrpc-catalog-get.md) for evidence and remaining gates. **Date:** 2026-12-14.
**Tracking:** [Engine #10](https://github.com/Cephalon-Labs/Cehpalon-Engine/issues/10), [REQ-06](../requirements/coverage.md).

## Context

[ADR-0008](ADR-0008-protected-http-graphql-adapters.md) established the protected Small API fixture. Its HTTP and GraphQL responses cannot define JSON-RPC correlation, notifications or public error codes. This proposal covers one read on the existing generated consumer using the [JSON-RPC 2.0 specification](https://www.jsonrpc.org/specification) as the envelope reference.

## Decision

Opt in explicitly to one bounded HTTP POST endpoint. Disabled configuration skips JSON-RPC registration, mapping and activation. Preserve host authentication challenges and admission controls before RPC dispatch. Accept one request object with `jsonrpc` exactly `"2.0"` and a string method. Exclude batches. Match only `catalog.get` with ordinal case-sensitive equality. An unavailable method on an enabled endpoint cannot fall through to another handler.

Bind named parameters to `GetItem(string Tenant, int Id)` using the fixture's JSON names. For example:

```json
{"jsonrpc":"2.0","method":"catalog.get","params":{"tenant":"tenant-a","id":7},"id":"r1"}
```

Require unambiguous fields and run the existing pure `Bindings.Get` validator before dispatch. Reject missing, positional, duplicated, extra or mistyped binding fields. Keep the envelope id separate from the positive integer item id. Use the existing `GetGateway` and `TenantOperationDispatcher` with fresh identity, membership, resource and policy checks. The tenant parameter selects a requested resource and grants no authority.

For a completed RPC reply use HTTP 200 with `jsonrpc: "2.0"`, the original string, number or explicit null id without coercion, and exactly one of `result` (the fixture Item) or `error` (integer code and fixed message only). Use null when the id cannot be established. A valid envelope without an id is a notification. Apply the same checks and dispatch valid calls once, suppressing all RPC replies including errors. Malformed requests do not gain notification semantics by omitting an id.

| Condition | Code | Message |
| --- | ---: | --- |
| Malformed JSON | -32700 | Parse error |
| Invalid request envelope or id | -32600 | Invalid Request |
| Unknown or disabled method | -32601 | Method not found |
| Invalid catalog parameters | -32602 | Invalid params |
| `operation.deadline_exceeded` | -32001 | The operation deadline expired. |
| `access.denied` | -32002 | Access denied. |
| `operation.capacity_exceeded` | -32003 | Operation capacity is temporarily unavailable. |
| Unexpected or unmapped failure | -32603 | Internal error |

Never include error data, exception text, tenant, policy or quota details. No retries. Propagate caller abort through authority checks and handler work. Abort wins over a concurrent deadline and suppresses the response. Only translate the existing cooperative deadline outcome after cleanup. Add no timer. Preserve unrelated timeout and cleanup faults internally and redact them at the boundary.

## Alternatives

Automatic routing from the operation registry would expose unrelated capabilities. Reusing HTTP problem details would lose JSON-RPC id and error semantics. A second timeout would race the dispatcher during cleanup.

## Consequences

Clients must inspect the envelope even on HTTP 200. Notifications provide no completion evidence. Core and existing adapters remain unchanged. This M0 proposal leaves #9 integration, broader conformance, gRPC, SSE, streaming and W1 performance gates open.

## Verification plan

- Exercise the generated fixture over loopback. Compare all Item fields with the authorized reference read. Count one target invocation and zero list or write invocations. Check string, large numeric and explicit null ids plus absent-id success and error cases.
- Cover every error row, wrong-case and disabled methods, invalid fields and malformed bodies. Assert zero dispatch for rejected inputs, no endpoint or activation when off, exact redacted errors and no mixed result/error replies.
- Distinguish a host challenge from authenticated cross-tenant denial. Exercise capacity exhaustion, cooperative expiry, unrelated timeout and cleanup failure. Verify cancellation before and during work, including concurrent expiry, cleanup completion and no reply after abort.
- Recheck existing HTTP and GraphQL behavior on the same candidate revision. Record independent review and Windows/Ubuntu QA separately. No benchmark or production conclusion follows.
