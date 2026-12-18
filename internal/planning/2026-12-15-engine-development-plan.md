# Engine development plan for 15 December 2026

The [consumer restore handoff](../memory/2026-12-15-consumer-restore.md) records the results for steps 1 and 2. The [worker isolation and shutdown handoff](../memory/2026-12-15-worker-isolation-and-shutdown.md) records the first results and remaining identity work for step 3. Runtime features remain [M0](../standards/delivery-and-maturity.md).

## 1. Restore checked-in and generated consumers

NuGet audit stopped the locked restore of Small API, Security API and Audit Outbox with NU1903. Initial restore also failed for a freshly generated Small API. Each consumer resolves its own packages, and the generated project explicitly disables central package management. Fix these paths first so subsequent tenant and identity tests can exercise the applications.

Apply the approach in [proposed ADR-0058](../adr/ADR-0058-patched-cryptography-package-resolution.md) to the affected consumers. Keep SDK 11.0.100, IdentityModel versions, NuGet audit and warnings as errors unchanged. Resolve `Microsoft.Bcl.Cryptography` to 10.0.16. Review every dependency change and preserve historical evidence.

| Work | Acceptance checks |
| --- | --- |
| Checked-in Samples under [#8](../../tasks/8.md) and [#11](../../tasks/11.md) | Regenerate the three affected locks through NuGet. Restore the full solution in locked mode and build all six consumers. Run the launch verifier with expected counts of 5 for Portable Core, 10 for Tenant Identity, 40 for Small API and 651 for Security API. Check the benchmark startup smoke and Audit Outbox setup guidance separately. PostgreSQL requires its own fixture. |
| Generated Small API under [#20](../../tasks/20.md) | Change the emitted project and add a regression check. Run Engine W1 and the [scaffold protocol](../validation/small-api-cli-protocol.md). Generate into a fresh directory, inspect the initial lock, repeat locked restore without changing it, then build and run the consumer. Verify HTTPS, cross-tenant denial before business work, disabled GraphQL registration and mapping, and cleanup. |

## 2. Align continuous integration

Include active consumer project files and locks in both push and pull request filters for the Samples build and restore workflow. Recheck the template and tooling tests when integrating the independent Engine PRs #88 and #89.

Align the Samples build workflow, the three current tooling locks and the HTTPS drain proof to the verified Engine merge revision. Verify both generated profiles, the contract export and the Visual Studio restore path against that revision. Keep local integration results and hosted results separate. Use the [tracking workflow](../standards/tracking-sync-usage.md) to journal Engine commits on their existing issues.

## 3. Extend the highest-priority runtime proofs

The tenant replay and shutdown scenarios passed for their bounded fixtures. The worker checks session status on each reservation. The [original client](../memory/2026-12-15-worker-isolation-and-shutdown.md#keycloak-compatibility-check) still fails the required `nbf` check. The [issuer mapper and live session proof](../memory/2026-12-15-keycloak-and-isolation.md) now cover protected dispatch, key rotation and revocation separately from the durable worker.

1. **[#7](../../tasks/7.md) · P0 · Tenant isolation.** Extend the [business replay fixture](../memory/2026-11-24-business-replay-ga.md) with two tenants sharing an order ID. Deliver a message whose target differs from the worker's authorized tenant. Require zero unauthorized changes to orders and inventory. Replay the valid message and verify exactly one business effect. Check both tenants independently.
2. **[#8](../../tasks/8.md) · P0 · Identity lifecycle.** Reuse that tenant boundary with an isolated [Keycloak profile](../adr/ADR-0003-multitenant-business-profile.md). Exercise valid access, denied tenant selection, key rollover and [session revocation](../adr/ADR-0037-session-status-boundary.md). Document when each change takes effect and verify that denied operations never enter business handlers.
3. **[#18](../../tasks/18.md) · P1 · Shutdown ordering.** Extend [GraphQL host-stop coverage](../memory/2026-12-13-18-lane-s-graphql-host-stop.md) with a barrier that keeps a dispatch active after web shutdown. Require the host recipe to await drain and the `NotAwaited` control to fail specifically at the drain-before-stop assertion.

Keep [Lane O timing](../validation/telemetry-overhead-lane-o-readiness.md) pending a qualified host and a new reviewed protocol. The [Small API reference workload](small-api-w0-machine-allocation.md) separately requires two dedicated Linux application CPUs, a 2 GiB limit and an independent load driver. Consumer correctness alone cannot establish performance or production readiness.

## 4. Combine the independently verified boundaries

The [live worker and Qdrant handoff](../memory/2026-12-15-live-worker-and-qdrant.md) records the joined session experiment and the shared collection test with fixed vectors. Both are M0. The live provider checks run separately. Neither measures the full reference workload.

1. **Identity and orders, #7 and #8.** Use the live API introspection client for the existing worker replay. Revoke after the pending order read and before the reservation dispatch. Require a fresh lookup, no new store transaction and no stock change. Repeat with a new login and check that redelivery commits one reservation. Keep credentials and raw tokens out of messages, traces and artifacts.
2. **Cache and retrieval, #7 and [#17](../../tasks/17.md).** The Valkey and scripted retrieval checks cover membership loss independently. Reuse their duplicate IDs and deny-before-I/O assertions when testing the next provider. Separate deterministic controls from the [bilingual evaluation protocol](../validation/ai-retrieval-workload.md). Record the corpus and gold set before measuring quality.
3. **Transport integration, [#10](../../tasks/10.md).** Keep explicit gRPC and SSE activation unavailable until the host integration in [#9](../../tasks/9.md) is specified. Start with a typed, authenticated unary operation over TLS and HTTP/2. Require cancellation, bounded messages and error mapping before adding a streaming path. Define disconnect and backpressure behavior before enabling SSE.

### Worker experiment protocol

Use a separate scenario alongside the [synthetic replay](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/f6b030be73846f19f28518336479593a77eeac1a/multitenant-business/order-replay-proof). The existing replay and Keycloak runners pin different Engine commits. Select one verified revision, repeat both baselines against it and keep their original reports before combining them.

| Boundary | Independent observations required |
| --- | --- |
| Wrong tenant | Provision B separately. Confirm B can inspect its own order. Deliver A's event to the B worker and require active introspection followed by denial. |
| Session loss | Read A's pending order with a live A session. Pause before reserve, delete that session through the controller and resume with the same unexpired access token. Require successful JWT authentication followed by inactive introspection. |
| After each denial | Require zero reserve handler entries and no additional store opens. Verify pending orders at revision zero, stock 10 and 20, empty inbox, one unpublished A event, one ready delivery and zero unacknowledged deliveries. |
| Fresh login | Commit the original redelivery with a new A login before publisher retry. Require A stock 8, revision one, one inbox row and unchanged B. After restart and duplicate delivery require the same ledger and an empty queue. |

The controller owns the admin credential and the worker receives only its scoped inputs. Treat timeout, invalid introspection responses, token expiry and failed cleanup as experiment failures. Keep session interruption after admission outside this experiment.

## 5. Integration checks

1. **Orders and identity.** Check the API that accepts the order with a trusted subject-to-membership mapping. Exercise invalid audience, revoked session and unavailable introspection independently. Require no order or outbox writes on rejection. Keep worker authentication independent of the incoming request.
2. **Retrieval.** Preserve the fixed-vector control. Add a versioned corpus and a separate [#16](../../tasks/16.md) embedding adapter before evaluating recall against human-labelled results. Distinguish incorrect ranking from a missing tenant filter. Retain per-query provider counts and verify cancellation before returning passages.
3. **Transport parity.** Bind a unary catalog read to the existing checked operation first. Compare authorized responses, cross-tenant denial, invalid input, cancellation and disabled registration against the protected HTTP fixture. Keep streaming and SSE outside this first check.

## 6. Follow-up after 16 December

The [order and embedding handoff](../memory/2026-12-16-orders-and-embeddings.md) records the results of steps 5.1 and 5.2 for the fixed order, the candidate corpus and one local adapter. Step 5.3 remains open.

1. **Retrieval integration, [#16](../../tasks/16.md) and [#17](../../tasks/17.md).** Use a small synthetic fixture separate from the candidate evaluation set. Keep the fixed-vector control. Exercise real document and rendered query embeddings against the scoped Qdrant reader. Require zero embedding and search calls on denied dispatch, count authorized calls separately, verify scoped citations and test cancellation between the two calls. Keep ranking metrics out of the isolation check.
2. **Business recovery, [#15](../../tasks/15.md).** Specify the order retry contract for a lost creation response. Test duplicate submission and a conflicting payload independently, including a second tenant reusing a local ID. Require one durable order and outbox transition per authorized business key.
3. **Evaluation.** Obtain bilingual review of the candidate labels and negative controls. Freeze the approved hashes and provider templates before running the [workload](../validation/ai-retrieval-workload.md). Record the environment, order and all attempts separately from adapter checks.

### Proposed retrieval integration controls

Use the [existing retrieval handler](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/blob/15e60d68ad7e99209019c495818cfa6289a64bae/ai-retrieval/Retrieval.cs) and [Qdrant reader](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/blob/15e60d68ad7e99209019c495818cfa6289a64bae/ai-retrieval/QdrantIndex.cs) as the baseline. Keep six fixture records per tenant and reuse local IDs across tenants. Seed document vectors before serving requests. Derive the query filter from the authorized context and keep the mandatory tenant condition in the outgoing request. Validate the full batch against the seeded records before returning any passage.

Count query embedding attempts and Qdrant search attempts per dispatch. Record tokenization, setup writes and independent control reads separately. Use deterministic synchronization points for cancellation and keep the first experiment free of retries.

| Case | Embeddings | Searches | Required outcome |
| --- | ---: | ---: | --- |
| Missing identity, revoked membership, foreign route or invalid filter | 0 | 0 | Deny without returning text |
| Already cancelled | 0 | 0 | Propagate cancellation |
| Authorized A and B, each | 1 | 1 | Five distinct hits with matching scoped text and citations |
| Overlength rendered query | 0 | 0 | Reject after tokenization and before inference |
| Embedding timeout, wrong dimension or nonfinite response | 1 | 0 | Fail without submitting a search |
| Cancellation after embedding and before search | 1 | 0 | Propagate cancellation |
| Cancellation after search and before returning results | 1 | 1 | Propagate cancellation without returning text |
| Foreign final hit, mismatched citation or duplicate local ID | 1 | 1 | Reject the whole batch |

Compare the observed search payload and result IDs against an independent scoped cosine calculation over the same vectors. Declare a tie policy before running. Keep the fixed-vector ranking checks in their original scenario. Report any mismatch separately from the authorization checks. This proposed integration uses fixture identity and cannot satisfy the Tier R environment or evaluation gates.

## 7. Results and follow-up on 18 December

The [delivery record](../memory/2026-12-18-scoped-retrieval-and-retries.md) covers the joined retrieval fixture and sequential retry experiment in steps 6.1 and 6.2. The [unary catalog proposal](2026-12-18-unary-catalog-proposal.md) specifies the host decisions needed for step 5.3. Keep the current gRPC and SSE rejection behavior pending review.

1. **Retrieval identity.** Reuse the isolated Keycloak realm and the two authorized subjects from order retry. Run the same bilingual question under both tenants. Confirm a new lookup on every dispatch and zero query tokenization, embedding and search calls after revoking the session or failing introspection. Keep the current deterministic filter and cancellation controls. Use the isolated fixture until the candidate dataset has completed step 6.3.
2. **Order concurrency.** Synchronize two authenticated callers before competing inserts for the same tenant and key. Use distinct connections. Check equal inputs and conflicting quantities independently. Accept either winner in the conflict case, then verify that the committed order and event match the winner and that the loser cannot change either record. Cover rollback before commit separately from response loss after commit.
3. **Transport.** Resolve the HTTP/2 listener, host admission, deadlines and protobuf field policy with [#9](../../tasks/9.md) before adding a binding in [#10](../../tasks/10.md). Preserve the original HTTP workload and its qualification gates.
