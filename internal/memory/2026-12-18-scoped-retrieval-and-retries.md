# 18 December 2026 · Tenant-scoped Qwen retrieval and order retries

The [integration plan](../planning/2026-12-15-engine-development-plan.md#6-follow-up-after-16-december) defines these two consumer experiments. Both use clean Linux checkouts, .NET SDK 11.0.100 and [Engine c71e2500e8db0d11076798affc4a0739741986ac](https://github.com/Cephalon-Labs/Cehpalon-Engine/tree/c71e2500e8db0d11076798affc4a0739741986ac). All runtime edits were in Samples. Scope remains M0. The evidence directory contains synthetic observations and file digests. It excludes credentials, private endpoints, model files and vectors.

## Qwen and Qdrant · #7, #16 and #17

[Samples #17](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/17) merged at `9d0974ed278bf6fa702ac873a0ccaf441cd3a300`. Use the [joined runner](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/9d0974ed278bf6fa702ac873a0ccaf441cd3a300/ai-retrieval#join-embeddings-to-scoped-qdrant-search) from a clean checkout with a fresh output directory. The [local Qwen report](../evidence/joined-1218/qwen.json) identifies the pinned Qwen3-Embedding-0.6B Q8_0 weights, llama.cpp server and 1,024-dimensional output. The [scripted report](../evidence/joined-1218/scripted.json) comes from hosted CI. Both modes use a disposable Qdrant 1.20.0 instance with a tenant keyword index. A setup check denied anonymous access and a write attempted with the reader key.

The fixture embedded six English policies for A and six Thai policies for B. Both reuse local IDs 1–6. The two questions ask about leave. For each authorized request, the checked dispatcher supplied the scope. The consumer submitted only the question for embedding. The observer required the exact vector returned by the adapter, the checked tenant in a mandatory match filter, exact search, a limit of five and the named vector. It forwarded the validated query under the Qdrant read-only key. That key alone can read both tenants.

For all six searches the observer ranked the tenant's six vectors independently by cosine similarity, with ascending local ID as the tie rule. It rejected any adjacent score gap at or below 0.00002 and any absolute score error above 0.00001. All five IDs and payloads matched for each search. The consumer validated complete batches before releasing passages.

| Mode | A, local IDs | B, local IDs |
| --- | --- | --- |
| Local Qwen | 1, 4, 2, 5, 6 | 1, 6, 2, 4, 3 |
| Scripted embedding | 6, 1, 3, 4, 2 | 3, 4, 1, 2, 5 |

The following counts exclude document preparation. Twenty controls passed in each mode.

| Cases | Query tokenizations | Query embeddings | Searches | Outcome |
| --- | ---: | ---: | ---: | --- |
| Disabled, pre-cancelled, two foreign routes, missing identity, lost policy, two filter faults, revoked membership | 0 | 0 | 0 | No provider calls |
| Two authorized routes | 2 | 2 | 2 | Five scoped results each |
| Oversized rendered input | 1 | 0 | 0 | Rejected before inference |
| Injected timeout, wrong dimension and nonfinite value | 0 | 0 | 0 | Three in-process HTTP simulations, no external requests |
| Cancel after embedding | 1 | 1 | 0 | No search |
| Cancel after search | 1 | 1 | 1 | No returned passages |
| Foreign final hit, foreign citation and duplicate ID | 3 | 3 | 3 | Whole batch rejected after injection |
| **Total** | **8** | **7** | **6** | |

All 27 offline tests passed on Windows and Linux. The [PR](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/50217439564) and [main](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/50217610256) ran the scripted embedding path with live Qdrant plus the original retrieval, Qdrant, Keycloak and corpus checks. The scripted observations matched the local run after excluding the temporary PR checkout revision. A second clean local Qwen run at the order commit below matched the first report except for that revision. The fixed-vector Qdrant baseline also passed all eleven checks there.

Fixture identity, deterministic cancellation boundaries and simulated transport failures leave live identity integration, cancellation during inference and real service timeout behavior open. These synthetic policy IDs test retrieval wiring. The [bilingual workload](../validation/ai-retrieval-workload.md) still requires human review, frozen inputs and the Tier R environment before measuring quality.

## Durable order creation · #15

[Samples #18](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/18) merged at `7d2c594b8f4ccf21705d93e896a5b3d28f9bb9c6`. Run the [order-retry scenario](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/7d2c594b8f4ccf21705d93e896a5b3d28f9bb9c6/multitenant-business/order-replay-proof) with a new private output directory. It uses Keycloak 26.8.1, loopback HTTPS and PostgreSQL 18.6 with a restricted runtime role and forced row security. This scenario starts no broker. The existing broker recovery scenarios run separately.

The API accepts one fixed order key and SKU. The order and outbox share a transaction. A duplicate insert observes the original event and verifies that the stored order agrees with it. A matching quantity returns the original success status, location and key. A different quantity returns 409 without disclosing a success location. The server checks the authenticated subject against the provisioned route membership before entering the handler.

1. A committed two units. The API exited with code 78 before sending a response. The client observed a disconnect. An independent SQL query already saw the order and event.
2. A fresh process handled A's retry and returned 201. B created three units using the same local key. Replays returned 201 and conflicts returned 409 for both tenants.
3. Missing or wrong keys, a duplicate JSON field and an attempted tenant override returned 400. Both foreign routes and A's retry after session deletion returned 403. None of those rejected inputs entered the handler or opened the store.
4. Fourteen requests and two setup reads produced sixteen SQL checkpoints. The final state contained one pending order and one unpublished event per tenant. Both revisions stayed at zero, stocks stayed at 10 and 20 and the inbox stayed empty. Both listeners closed. The database container, volume and network were removed.

The [order report](../evidence/joined-1218/order-retry.json) retains the [main results](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/50217962920). The [PR results](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/50217639929), local Linux and main matched after excluding the synthetic PR revision, host, Docker version and execution binary hashes. All 28 source digests matched their Git blobs and appear as path and SHA-256 pairs. The offline Linux controller suite passed twelve tests. The experiment covers sequential submissions. Overlapping writers, termination before commit, outbox retention and post-publication replay remain open.

## Host proposal and tracking · #9 and #10

The [unary proposal](../planning/2026-12-18-unary-catalog-proposal.md) maps an example protobuf service to the existing protected catalog read. The example compiled with libprotoc 30.0. Decoding the descriptor confirmed the unary Get request and reply types. This is a syntax check only. The proposal leaves listener choice, host budgets and activation pending. The existing generated host still rejects gRPC and SSE.

Project 4 retains the existing milestones, statuses and gates. #9 remains Blocked. #7, #10, #15, #16 and #17 remain In Progress. The [next steps](../planning/2026-12-15-engine-development-plan.md#7-results-and-follow-up-on-18-december) cover live identity, concurrent retry and host review. Actual person-hours remain unknown.
