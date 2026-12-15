# 15 December 2026 · Worker isolation and GraphQL shutdown

The owner requested continued development against the [Engine plan](../planning/2026-12-15-engine-development-plan.md). All observations below are M0. The work adds checks to disposable consumer and host fixtures. The runtime API and production policies are unchanged.

## Tenant and session boundaries

[Samples #11](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/11) merged at `35c14622af4bf23826bf385843d43164d7366f15`. Both scenarios use Engine `9962820255fb5865b8f23976a55de4a374ba803a`, SDK 11.0.100, runtime 11.0.0, PostgreSQL 18.6 and RabbitMQ 4.4.0. The [runner instructions](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/35c14622af4bf23826bf385843d43164d7366f15/multitenant-business/order-replay-proof) describe the exact phase order and commands.

The order ID and SKU are identical across A and B. A's immutable event supplies the requested tenant. The worker selects the login independently. Before either denial the worker successfully reads its own pending order. Each reservation resolves session status afresh through the [session boundary](../adr/ADR-0037-session-status-boundary.md).

| Worker isolation checkpoint | Independent PostgreSQL and broker observations |
| --- | --- |
| B receives A's confirmed event | Both orders pending at revision zero, stocks 10 and 20, empty inbox, one ready message after requeue |
| A's login is revoked after its read | Same durable rows, same unpublished event, one ready message and zero unacknowledged deliveries |
| A fresh A login commits and exits before ACK | A reserved once at revision one, stock 8, one inbox marker, outbox still unmarked. B unchanged |
| Publisher retries, worker processes both copies, broker restarts | A's single outbox row marked, same inventory and inbox, B pending with stock 20, empty queue |

Both denials returned `access.denied` with zero reservation handler entries and zero additional store opens during the denied dispatch. The new scenario delays republishing until the authorized commit so that the redelivered original is unambiguous. The recovery scenario retains the original publisher-first ordering.

| Hosted main receipts | Phases | SQL checkpoints | Broker restarts |
| --- | ---: | ---: | ---: |
| [Recovery](../evidence/business-replay-ga/2026-12-15/recovery-hosted-ubuntu.json) | 6 | 9 | 3 |
| [Worker isolation](../evidence/business-replay-ga/2026-12-15/worker-isolation-hosted-ubuntu.json) | 8 | 11 | 3 |

The [PR run](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49517969802), [main run](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49518542961) and local Ubuntu WSL runs agree on all phase receipts, checkpoints, restarts, cleanup and 16 source hashes. Both fixtures verified removal of their containers, volumes and network and closure of the loopback listeners. The first local attempt stopped before starting providers because sparse checkout omitted the root SDK file. Repeating with the root files present used the same checks. The Windows locked Release build also passed. The separate benchmark job built the fixture without measuring performance.

## Keycloak compatibility check

A separate local Ubuntu WSL probe used the pinned Keycloak 26.8.1 Linux amd64 image from the [container manifest](../evidence/w0/artifacts/container-manifests.json). The [sanitized receipt](../evidence/business-replay-ga/2026-12-15/keycloak-claim-presence.json) records claim presence only. No login materials, token or private key are included.

The first two starts exited before a token could be issued. Diagnostics on the second identified a mismatch between the realm name and import filename. With the matching filename the probe verified the loopback TLS hostname, discovery issuer, expected audience and RS256 signature. Its JWT header type was `JWT`. The access token carried `iss`, `sub`, `iat`, `exp` and `sid`. It lacked `nbf`.

To repeat this diagnostic in an isolated fixture, import a fresh realm using a filename of `<realm>-realm.json`. Use the [W0 client and audience mapper](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/blob/35c14622af4bf23826bf385843d43164d7366f15/qualification/qualify_providers.py) with a synthetic user and the fixture-only direct grant. Require TLS, disable the HTTP listener, publish HTTPS on loopback only and trust the temporary certificate only in the probe. Match the issuer and JWKS endpoint to the realm, verify the signature and audience, then record only claim presence and type. Remove the owned container, network and temporary keys and verify the listener is closed.

[ADR-0033](../adr/ADR-0033-optional-access-and-audit.md) requires a unique numeric `nbf`. The integrated W1 run separately passed the [missing-nbf rejection case](https://github.com/Cephalon-Labs/Cehpalon-Engine/blob/8dd92c618de6e92db392a8f0c964b824972cf1e6/Tests/Access.ContractTests/Program.cs#L204). The observed token shape therefore fails the existing mapping contract. No live token was dispatched through Engine. Keep the current rejection and require an issuer profile with a signed validity window before testing protected handlers, signing-key rollover and live session revocation. This finding is scoped to the tested realm and client.

## GraphQL shutdown ordering

[Engine #92](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/92) merged at `8dd92c618de6e92db392a8f0c964b824972cf1e6`. The [fixture](https://github.com/Cephalon-Labs/Cehpalon-Engine/tree/8dd92c618de6e92db392a8f0c964b824972cf1e6/Tests/ShutdownVisibility.ContractTests) separates web request completion from the lifetime of the admitted dispatch. The test bridge ends its wait on abort, retains the held task and joins it on cleanup. The [original successful request](2026-12-13-18-lane-s-graphql-host-stop.md) remains in the suite.

After web shutdown, admission was closed with one active operation, zero completions and zero histogram points. The awaited recipe stayed pending until release and returned with one completion, one point, no timeout and no drops. The skip-wait control returned with zero of each and failed specifically at `drain-before-stop`. This behavior belongs to the test bridge. It makes no assumption that ordinary GraphQL requests detach their handlers.

The clean local W1 run passed 1,845 checks in 22 suites including all 34 shutdown checks, plus the compiler fixture. See the [PR contracts](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49517754367) and [main contracts](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49518638293) for Windows and Ubuntu. The optional native provider job was outside this run.

## Proof limits and follow-up

[Tenant isolation](../../tasks/7.md) remains open for other execution paths. [Identity](../../tasks/8.md) uses a synthetic worker session and proves denial at the next lookup. Live provider revocation, key rollover and interrupting an already admitted operation require separate tests. [Shutdown visibility](../../tasks/18.md) leaves the Lane O timing budget and production export durability open. Actual person-hours remain unknown.
