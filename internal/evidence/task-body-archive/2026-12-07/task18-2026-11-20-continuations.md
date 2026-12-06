## Optional access/audit continuation - 2026-11-20

User-authorized opt-in authentication, standalone or combined RBAC/ABAC, required operation audit and tenant-scoped history are implemented in the bounded portable/local consumer slice. Fact validity bounds operation leases; protected composition never fails open when security is disabled. History is operation/outcome metadata, not automatic field-value versioning. Durable store, real IdP/session/key lifecycle and original platform/provider acceptance remain open.

- [Decision and configuration boundary](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/adr/ADR-0033-optional-access-and-audit.md)
- [Delivery and exact evidence](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/planning/optional-access-audit.md)
- Benchmark for this slice: Not run; original workload, thresholds and full Planned gates are unchanged. No performance improvement or blanket production acceptance is claimed.

## Configurable authentication and tenant read sets - 2026-11-20

User-authorized refinement adds frozen algorithm/key/metadata profiles and established ticket mapping. Same-login tenant selection validates the destination afresh; no singleton current tenant or wildcard/global-admin bypass. Aggregate reads require a separate trusted principal/operation/resource-bound grant of at most 64 tenants and repeat normal per-tenant authorization. Null selection means every tenant in that grant; explicit subsets cannot expand it. No partial response is returned after denial/fault/cancel; earlier authorized reads may have executed. Parent-linked required audit preserves control-plane versus tenant-history boundaries.

- [Decision](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/adr/ADR-0034-authentication-profiles-tenant-readsets.md)
- [Delivery and limits](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/planning/auth-profiles-tenant-readsets.md)
- No benchmark was run or threshold changed. Real IdP/key/session lifecycle, durable reporting and cross-provider snapshots remain separate qualification. Original dependencies, M0 and all metadata/gates/unknown actual hours remain unchanged; #3 stays Blocked.

## Nested signed JWE continuation - 2026-11-20

User-authorized optional EncryptedSigned profile supports explicit RSA-OAEP or dir with A256CBC-HS512 in the pinned library. Inner signature, key-management and content encryption are independently validated with exact configured algorithms/keys; unsupported GCM/OAEP256 choices reject without fallback. Separate private/symmetric decryption provider, strict envelope/key separation/strength checks, signed inner JWT and unchanged fresh tenant/RBAC/ABAC/read-set/audit boundary. No token/key/plaintext in evidence. Real key lifecycle/KMS/HSM/IdP and original qualification remain open.

- [Decision](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/adr/ADR-0035-nested-signed-jwe.md)
- [Delivery and exact evidence](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/planning/nested-signed-jwe.md)
- Original benchmark workload/thresholds and all metadata/dependencies/gates/M0/unknown actual hours are unchanged; #3 remains Blocked and #20 full row untouched.

## Optional local key-ring lifecycle - 2026-11-20

Opt-in RotatingKeyRing adds atomic complete signing/decryption publications, expected-version updates, overlap/retirement, withdrawal/disposal and bounded UTC/monotonic expiry. Each validation pins one version with request-owned keys and isolated standard crypto factories; incompatible signature override hooks fail closed. Final completion gate rejects intervening key changes. Already completed/cached tickets and admitted business work are outside this gate. Static/metadata modes remain available; no real IdP/KMS/HSM, durable key-change audit or production acceptance is inferred.

- [Decision](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/adr/ADR-0036-local-keyring-lifecycle.md)
- [Delivery and exact evidence](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/planning/local-keyring-lifecycle.md)
- No benchmark/performance improvement claim. Original dependencies, #3 Blocked, #20 entire row, M0, Planned gates and actual hours unchanged.

## Optional fresh session-status boundary - 2026-11-20

Opt-in SessionValidatingIdentitySource checks a trusted principal/scheme/session-bound status port on every protected identity resolution, including cached host tickets and each read-set child. Explicit JWT or established cookie/custom mapping supplies immutable bounded SessionId metadata; read sets pin/preserve it. Missing/inactive/misbound/expired status denies, cancellation/faults retain their distinct audit outcomes. Observation budget consumes lookup time and returned UTC validity; it is not an I/O timeout or atomic/end-to-end revocation/admission deadline. Cached host authentication and already admitted work may remain; providers own unique login IDs/tombstones/timeouts/distributed consistency and session-management audit.

- [Decision](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/adr/ADR-0037-session-status-boundary.md)
- [Delivery and exact evidence](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/planning/session-status-boundary.md)
- Original dependencies, #3 Blocked, #20 entire row, metadata/M0/Planned gates/unknown actual hours and benchmark criteria unchanged. No performance improvement or real provider acceptance claim.

