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

The tenant replay and shutdown scenarios below passed for their bounded fixtures. The worker now also checks session status on each reservation. The tested Keycloak client issued a signed token without the required `nbf` claim. Verify a compatible issuer profile before testing protected dispatch and signing-key rotation. See the [compatibility check](../memory/2026-12-15-worker-isolation-and-shutdown.md#keycloak-compatibility-check).

1. **[#7](../../tasks/7.md) · P0 · Tenant isolation.** Extend the [business replay fixture](../memory/2026-11-24-business-replay-ga.md) with two tenants sharing an order ID. Deliver a message whose target differs from the worker's authorized tenant. Require zero unauthorized changes to orders and inventory. Replay the valid message and verify exactly one business effect. Check both tenants independently.
2. **[#8](../../tasks/8.md) · P0 · Identity lifecycle.** Reuse that tenant boundary with an isolated [Keycloak profile](../adr/ADR-0003-multitenant-business-profile.md). Exercise valid access, denied tenant selection, key rollover and [session revocation](../adr/ADR-0037-session-status-boundary.md). Document when each change takes effect and verify that denied operations never enter business handlers.
3. **[#18](../../tasks/18.md) · P1 · Shutdown ordering.** Extend [GraphQL host-stop coverage](../memory/2026-12-13-18-lane-s-graphql-host-stop.md) with a barrier that keeps a dispatch active after web shutdown. Require the host recipe to await drain and the `NotAwaited` control to fail specifically at the drain-before-stop assertion.

Keep [Lane O timing](../validation/telemetry-overhead-lane-o-readiness.md) pending a qualified host and a new reviewed protocol. The [Small API reference workload](small-api-w0-machine-allocation.md) separately requires two dedicated Linux application CPUs, a 2 GiB limit and an independent load driver. Consumer correctness alone cannot establish performance or production readiness.
