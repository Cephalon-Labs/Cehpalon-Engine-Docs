# Lane O readiness checklist

**Engine #18, acceptance item 3.** ADR-0057 was accepted on 2026-12-19; no reference host is chosen yet. The Owner accepted the numeric budgets for a qualified reference host and deferred the Peer arm until a deployment profile needs trusted-peer trace ingress. Maturity remains M0.

[ADR-0057](../adr/ADR-0057-telemetry-overhead-and-shutdown-visibility-gates.md) · [Declared local protocol](../evidence/telemetry-overhead/2026-12-09/PROTOCOL.md) · [Local attempt 1 report](telemetry-overhead-lane-o.md)

## Evidence already on record

- [Docs PR #31](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/pull/31) records the reviewed local protocol. [Docs PR #42](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/pull/42) records the attempt and [Docs PR #43](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/pull/43) records the tracking readback. Attempt 1 completed valid on the developer desktop and is final under that protocol. Competing local workload was unverified, and L2 at 2,000 requests/s had 24% Off p99 CV. The run remains non-qualifying for ADR-0057, #18 item 3, #3 and production.
- Lane S correctness evidence covers opt-in host stop and budget drain ([Engine PR #81](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/81)), single-field GraphQL loopback coverage for cold dispatch histogram publication, with a control that must fail when the overlapping field is omitted, closing the previous HTTP-only coverage gap ([Engine PR #83](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/83)), recovery through loopback HTTP ([Engine PR #84](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/84)) and recovery through loopback GraphQL ([Engine PR #85](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/85)). [Docs PR #53](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/pull/53) records the GraphQL recovery journal and [Docs PR #54](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/pull/54) records its readback. These fixtures establish scoped behavior. Lane O timing requires its own evidence.

## Before a qualifying run

- [ ] Verify the allocation and qualification of the reference host. Record CPU topology, placement of server, load generator and controller, and effective affinity, priority and runtime configuration. Exclude competing builds, tests and agent workloads during timing and verify host conditions.
- [ ] Review and merge a new qualifying protocol before any timing. Freeze the workload, connection and admission limits, warmup, measurement windows, order, percentile estimator and analysis. Declare a separate workload that reaches saturation before evaluating the completed-throughput budget. Keep Peer deferred.
- [ ] Pin immutable Engine and Docs revisions and record checkout cleanliness, harness and package-lock hashes, exact SDK and .NET runtime 11.0.0. Require locked restore, Release binaries and no debugger. Record hashes of the same binaries before and after the attempt. Retain the command, manifest and raw output.

## Measurement and validity

| Layer | Repetitions and analysis | Budget and stability |
| --- | --- | --- |
| L1 component | Five rounds. Odd rounds use Off / Callback / On and even rounds use On / Callback / Off. Report median and full range of paired On minus Off and Callback minus Off per dispatch. | Median paired On minus Off is at most 250 ns and 256 B per dispatch. Compute time CV across rounds for each arm. |
| L2 HTTPS and L3 GraphQL | Five pairs per layer at each declared offered rate. Odd pairs use Off / On and even pairs use On / Off. Report paired median percentage changes and full ranges. Measure nearest-rank p99 from scheduled send through completion. | At each rate p99 may increase by at most 5%. Completed throughput may drop by at most 3% under a suitable separately declared saturation workload. Compute per-arm CV for p99 and throughput. Fixed offered load below saturation provides descriptive throughput only. |

- [ ] Report each decision series with its per-arm coefficient of variation (CV). A decision-metric CV above 15% in either arm bars passage for that series.
- [ ] Validate every response and expected completion. Require zero drops, rejections and invalid points. For L1, every dispatch completes synchronously with the expected result, Callback and On each count every completion, and On records every histogram point. Off has zero observed completions and points.
- [ ] For L2/L3, verify handled dispatches equal offered requests times executed fields per request (one for HTTP and two for the declared GraphQL fixture), plus one primer. On completions and histogram points each match that count. Off has zero of both. Verify the resolved propagator, one On hosting activity per request, On activity in every handled field, and no handler activity in Off. Neither arm adopts incoming trace context as a parent.
- [ ] Treat timeout, transport error, backlog-limit breach, wrong or missing responses, failed counts or arm proof, and mismatched provenance as invalid. Preserve raw output and manifests for all attempts, including failures. Follow the predeclared whole-attempt policy with no isolated layer, rate or pair retries, no outlier removal and no threshold changes. The valid local attempt 1 has no attempt 2.

## Runtime delivery gates

[ADR-0058](../adr/ADR-0058-patched-cryptography-package-resolution.md) remains Proposed. Preserve Microsoft.Bcl.Cryptography 10.0.16 and Microsoft.IdentityModel.Tokens 8.19.2. For a runtime change, require audited locked restore of the solution and standalone PlatformQualification, Release build, W1 and ShutdownVisibility on the exact reviewed Engine SHA, and both hosted Engine workflows on the candidate publish SHA. This checklist supplies documentation only. It carries no new benchmark, provider qualification, maturity promotion or release evidence.
