# 15 December 2026 · Signed Keycloak sessions and tenant isolation

## Identity at dispatch

[Samples #12](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/12) at `f6b030be73846f19f28518336479593a77eeac1a` pins Engine `8dd92c618de6e92db392a8f0c964b824972cf1e6`. The [reproduction guide](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/f6b030be73846f19f28518336479593a77eeac1a/multitenant-business/keycloak) covers the JDK 21 mapper build, locked .NET 11.0.100 consumer, disposable HTTPS realm and output checks.

The [initial issuer probe](2026-12-15-worker-isolation-and-shutdown.md#keycloak-compatibility-check) found no numeric `nbf`. [ADR-0033](../adr/ADR-0033-optional-access-and-audit.md) still applies. The selected client now uses a mapper that runs before signing. It chooses the later of issuance and any existing validity start and rejects an empty interval. The baseline token still fails at identity mapping despite successful JWT authentication.

An additional local JDK 21 check invoked `AccessNotBefore.transformAccessToken` directly on `AccessToken` instances using the pinned image jars. The eight inputs below use synthetic numeric dates. A successful mapping must preserve both issuance and expiry. Rejected inputs must throw `IllegalStateException`. These checks ran separately from the 13 hosted dispatch cases.

| Issued | Existing start | Expiry | Result |
| ---: | ---: | ---: | --- |
| 100 | absent | 200 | 100 |
| 100 | 90 | 200 | 100 |
| 100 | 101 | 200 | 101 |
| 100 | 200 | 200 | Reject |
| 100 | 201 | 200 | Reject |
| 200 | absent | 200 | Reject |
| absent | 100 | 200 | Reject |
| 100 | 110 | absent | Reject |

The realm registers two confidential clients. The login client requests the token. The API is its audience and uses a separate credential for introspection. During development, asking the login client to introspect a token intended for the API returned inactive even for a current login. The final fixture verifies that the API receives an active result for the same login before testing revocation. Active responses must match issuer, subject, session, login client, audience and expiry. Transport errors and malformed responses fail the run.

| Scenario | Dispatches | Session lookups | Handler entries |
| --- | ---: | ---: | ---: |
| Unmapped access token and ID token whose audiences include the API | 2 | 0 | 0 |
| Valid login against A and B | 2 | 2 | 1 |
| New signer before publication, overlap, withdrawal and new signer alone | 5 | 3 | 3 |
| Revoked session before and after a new login | 2 | 2 | 0 |
| Fresh login against A and B | 2 | 2 | 1 |
| Total | 13 | 9 | 5 |

The API rejected both wrong-tenant requests despite an active session. Key removal took effect at the next authentication scope after publishing the replacement key set. After session deletion, JWT authentication still succeeded and the [session boundary](../adr/ADR-0037-session-status-boundary.md) denied both attempts on explicit inactive responses. Every tested token still had over ten seconds of validity remaining. The controller verified removal of the owned Docker resources and closure of the loopback port. See the [dispatch report](../evidence/tenant-isolation-1215/keycloak.json).

## Independent tenant and transport checks

[Engine #93](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/93) merged at `c71e2500e8db0d11076798affc4a0739741986ac`. The [Valkey fixture](https://github.com/Cephalon-Labs/Cehpalon-Engine/tree/c71e2500e8db0d11076798affc4a0739741986ac/Tests/Tenancy.ValkeyContractTests) verified 14 checks against Valkey 9.1.3. The same catalog ID retained independent values. Six cross-tenant attempts and three attempts after membership loss all stopped before handler entry and cache I/O. The [trace](../evidence/tenant-isolation-1215/valkey-summary.json) records nine allowed commands. The original [outbox budget history](../evidence/tenancy/2026-11-21-issue-7-relay-budget.md) was archived verbatim to keep the issue body within GitHub's size limit.

The [Tier F retrieval fixture](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/f6b030be73846f19f28518336479593a77eeac1a/ai-retrieval) passed [13 controls](../evidence/tenant-isolation-1215/retrieval.json) with four scripted index calls. Both tenants use the same chunk IDs. B would outrank A in a global search. The fixture checks which candidates were scored, rejects missing or mismatched filters and discards results with a foreign chunk or citation. No external model or paid service was used.

Small API diagnostics reject enabled gRPC and SSE before activation. Explicit off in the all-off profile leaves eight counters at zero. The clean Windows W1 run passed 1,851 checks including 270 Tooling checks. The generated consumer passed 39 controls and 16 JSON-RPC checks. Neither gRPC nor SSE serves traffic.

## Reproduction and scope

- Engine Windows and Ubuntu contracts passed on the [PR](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49531712576) and [main](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49532508513). The [main Valkey job](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49532509138) and [SDK and driver smoke jobs](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49532508953) passed. Optional Windows native providers were skipped.
- Samples passed the Linux [PR checks](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49532959427) and [main checks](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49534504948). The retained reports come from main. The PR tests used GitHub's temporary merge revision. The clean local Linux run produced the same outcomes. Windows build and restore ran [separately](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49534504810).

The [next integration steps](../planning/2026-12-15-engine-development-plan.md#4-combine-the-independently-verified-boundaries) connect live session checks to the durable worker. The current in-memory handler establishes the next dispatch boundary only. In-flight cancellation, automatic key refresh, the combined business workload, real retrieval providers, full protocol conformance and performance budgets remain open. Maturity remains M0. Actual hours are unknown.

## Tracking interpretation

[Project 4](https://github.com/orgs/Cephalon-Labs/projects/4) retains 23 issues across six milestones. #17 moved to In Progress for the scripted work. #7, #8 and #10 remain In Progress. The four issues retain their milestones and planned full gates. W0 has six closed issues and W1 has two open and two closed. GraphQL and individual issue listings agree. The snapshot retains stale REST aggregate counts as diagnostics under the [tracking protocol](../standards/tracking-sync-usage.md).
