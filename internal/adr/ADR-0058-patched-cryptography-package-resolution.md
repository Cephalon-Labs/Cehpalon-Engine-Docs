# ADR-0058: Patched cryptography package resolution

**Status:** Proposed. **Date:** 2026-12-11.
**Tracking:** [Engine #18](https://github.com/Cephalon-Labs/Cehpalon-Engine/issues/18).

## Context

At Engine `279cf23f04d2fa07065b31c82fa197b208e705cd`, ShutdownVisibility passed 16 executable checks locally, including the expected failure of the no-overlap control. Solution build and the W1 verifier stopped during restore on NU1903. The lock graph resolves `Microsoft.Bcl.Cryptography` 10.0.2 through `Microsoft.IdentityModel.Tokens` 8.19.2. [GHSA-jhxf-6qff-p2jg](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) lists 10.0.16 as the first patched 10.x version. See the [build handoff](../memory/2026-12-11-cold-http-histogram.md).

## Decision

Resolve `Microsoft.Bcl.Cryptography` to 10.0.16 with the smallest compatible package input change where IdentityModel enters the affected graphs. Prefer one shared input where existing project configuration supports it. Regenerate affected lockfiles through NuGet. Keep audit enabled and locked restore as the verification path. Preserve the existing IdentityModel version and Engine behavior within this scope. Bring back the resolution evidence for review if the patched version requires a wider upgrade or a behavior change.

## Alternatives

- Upgrade IdentityModel or move the cryptography dependency to 11.x. Either widens compatibility work for this delivery.
- Suppress NU1903 or disable audit. Either leaves the affected version eligible for restore.

## Consequences

The package and lockfile diff must be reviewed for unintended dependency changes and JWT/JWE compatibility. SDK, deployment runtime and packaged-artifact qualification require separate evidence. Engine maturity remains M0. The existing cold-start fixture and [ADR-0057](ADR-0057-telemetry-overhead-and-shutdown-visibility-gates.md) retain their scope. This remediation requires no new Samples proof or benchmark.

## Verification plan

1. Inspect every resolved graph containing the package, including AuthProfile, Jwe, KeyRing, JwtBearer and PlatformQualification. Confirm 10.0.16 wherever it resolves and inspect the lockfile diff.
2. Restore the full solution in locked mode with audit enabled and verify that NU1903 for this advisory is absent. Build Release and run `tools/verify_w1.py`, including the identity suites and HTTP fixture.
3. Run ShutdownVisibility directly and retain its JSON summary and the expected named `cold-overlap` failure from the no-overlap control. Retain restore, build and W1 logs tied to the exact Engine revision. Record that revision and the results in the #18 mirror and handoff.
4. Require both hosted workflows on the delivery revision at the later publish gate.
