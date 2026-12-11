# 2026-12-11 #18 ADR-0057 Lane O attempt 1 (non-qualifying)

## Facts
- On 2026-12-09 the user answered ADR-0057 Q1, Q3 and Q4, relayed through another Claude session. The proposed budgets are accepted, the Peer arm is deferred, and Lane O runs on the local host as labelled, non-qualifying observations.
- Docs #31 (`8e2808c`) declared `internal/evidence/telemetry-overhead/2026-12-09/PROTOCOL.md` with its harness (`Program.cs`, `run.py`, `build-windows.ps1`) and preparation smokes. The independent review took 2 rounds, then approved.
- Attempt 1 ran valid from 2026-12-09 02:58 to 05:40 UTC on Engine `66aa6bf`. Raw output is in `attempt-1/`, and the report is `internal/validation/telemetry-overhead-lane-o.md`.
- **L1, On minus Off:** +224 ns and +144 B per dispatch, stable. The callback projection accounts for +193 ns of it.
- **L2 and L3:** On allocates about 1.42 KB more per HTTP request and 1.04 KB more per GraphQL field. On also ran far more gen 1 collections, as expected from the harness sink. p99 deltas are inconsistent in sign and not attributable, and L2 at 2,000/s is unstable. Throughput is bounded by construction.

## Decisions
- The attempt policy allows at most 2 full attempts. Attempt 1 was valid, so there is no attempt 2.
- ADR-0057 stays Proposed, and M0 is unchanged.

## Open
- A qualifying Lane O run needs a reference host and a new declaration.
- Testing throughput would need a separately declared saturation step.
- The Peer arm waits for a deployment profile.
- Whether the host was free of other local agent workload during timing is unverified.
