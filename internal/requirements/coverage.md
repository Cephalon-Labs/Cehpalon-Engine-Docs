# Requirement-to-task map

Source: [preserved user request](2026-10-27-user-request.md) and [2026-10-27 clarifications](../memory/2026-10-27-program-bootstrap.md). This map is planning coverage, not implementation coverage. All runtime capabilities start at M0.

The [2026-11-21 GA correction](2026-11-21-dotnet11-ga.md) updates REQ-02/#3 current builds and scaffolds to SDK 11.0.100/runtime 11.0.0 under [ADR0044](../adr/ADR-0044-dotnet11-ga-baseline.md). Historical RC evidence retains its original versions; GA availability does not close the supported-host/provider gate or requalify #20 benchmarks.

The [optional relay budget continuation](2026-11-21-relay-budget.md) extends REQ-10/#18 cancellation/deadline handling, with REQ-05/#7/#8 tenant/identity regressions under [ADR0045](../adr/ADR-0045-cooperative-outbox-relay-budget.md). It preserves original activation/provider contracts and introduces explicit cooperative work cancellation; full host/provider/benchmark acceptance remains separate.

The [bounded multi-batch continuation](2026-11-21-bounded-drain.md) adds finite sequential delivery and invocation-owned progress under REQ-10/#18 with REQ-05/#7/#8 regressions and [ADR0046](../adr/ADR-0046-bounded-outbox-drain.md). It does not add durable scheduling/poison recovery or change provider/status/schema semantics.

The [optional total drain budget](2026-11-21-total-drain-budget.md), [ADR0047](../adr/ADR-0047-total-outbox-drain-budget.md), bounds cooperative work across those batches without changing the legacy API, authority, provider or schema. Cancellation classification occurs before cleanup; no hard completion deadline or benchmark qualification follows.

The [optional exact receipt lookup](2026-11-21-audit-receipt-lookup.md), [ADR0048](../adr/ADR-0048-exact-audit-receipt-lookup.md), adds tenant-scoped audit history retrieval by a known receipt with current-policy projection. It preserves existing page/storage/delivery APIs and does not establish global existence, snapshot pagination, retention or delivery health.

The [exact resource history query](2026-11-21-resource-history-query.md), [ADR0049](../adr/ADR-0049-exact-resource-history-query.md), adds kind/id selection and typed tenant/filter-bound receipt-key continuation. Page count bounds output; the compatible TEXT provider's scan cost is unmeasured. Chronological/snapshot order and cryptographic cursor authenticity are separate profiles.

The [optional indexed storage profile](2026-11-21-indexed-audit-storage.md), [ADR0050](../adr/ADR-0050-optional-indexed-audit-storage.md), reuses those unchanged Engine ports with atomic metadata+TEXT and exact SQL selection. Actual Composition owns its selected provider. Storage version checks, migration/cutover boundaries and query-plan evidence are explicit; Engine code and original benchmarks remain unchanged.

The [2026-11-20 user refinement](2026-11-20-optional-access-audit.md) adds optional authentication, RBAC/ABAC and operation audit/history under existing REQ-05/#7/#8 and REQ-10/#18. [ADR0033](../adr/ADR-0033-optional-access-and-audit.md) defines the bounded portable/local consumer slice and remaining provider/lifecycle gates.

The subsequent [authentication/tenant refinement](2026-11-20-auth-profiles-tenant-readsets.md) adds consumer-configured algorithm/key profiles, established ticket mapping, checked destination selection and explicitly granted tenant read sets under the same issues. [ADR0034](../adr/ADR-0034-authentication-profiles-tenant-readsets.md) preserves per-tenant boundaries and documents aggregate read/snapshot limits.

The [JWE refinement](2026-11-20-jwe.md) extends REQ-05/#8 with separately selected nested signed encryption, trusted decryption keys and explicit inner/outer validation under [ADR0035](../adr/ADR-0035-nested-signed-jwe.md). #7/#18 retain tenant/audit regression scope; original gates remain intact.

The [local key-ring continuation](2026-11-20-local-keyring.md) addresses the remaining bounded key-lifecycle portion of REQ-05/#8 under [ADR0036](../adr/ADR-0036-local-keyring-lifecycle.md): explicit atomic overlap/retirement/withdrawal with per-validation version/freshness and unchanged tenant/audit boundaries. Real IdP/KMS/session lifecycle remains separate.

W0 refinement has a [decision package with four ADRs and three workload protocols](../planning/w0-decisions.md) and [bounded SDK/artifact qualification](../planning/w0-qualification-and-sync.md). REQ-03/04/13 now have an experimental [W1 Core/Composition/code-generation slice](../planning/w1-core-composition-codegen.md). This is partial implementation coverage, not full requirement acceptance: full transport/provider and identity lifecycle acceptance and all three original lane workloads remain outstanding. #3 (.NET 11 GA SDK/provider compatibility) closed on 2026-11-23; it does not qualify this slice, which remains M0.

| Requirement | Initial Engine issues | First proof / boundary |
| --- | --- | --- |
| REQ-01 — comparative software/kernel/runtime/server/OS/pattern research | #2, #4, #21 | Official-source comparison, scope and predeclared experiments; no exhaustive study or superiority claim |
| REQ-02 — .NET 11 implementation research and .NET 12 horizon | #3 (Done 2026-11-23) | Exact current SDK/provider qualification ([evidence](../validation/windows-native-platform.md)); unstable future APIs remain research |
| REQ-03 — host-agnostic small core and reusable business logic | #5, #6 | No host/provider objects in portable contracts; consumer contract tests |
| REQ-04 — select topology/pattern/architecture/transport via appsettings | #2, #6, #9, #10 | Validated compatible profiles; zero activation when disabled; no universal semantic equivalence |
| REQ-05 — tenancy, identity and security across every supported path | #7, #8, #21 | Real positive/negative isolation and authorization tests per adapter/provider |
| REQ-06 — API, GraphQL, gRPC, JSON-RPC, SSE and Worker | #9, #10, #14 | Per-protocol conformance, streaming/error/cancellation mappings and Worker lifecycle |
| REQ-07 — data/document/database and cache extensibility | #12, #13 | Capability-specific ports; provider/version tests for transactions, query and cache semantics |
| REQ-08 — eventing, scaling, driven architectures and workflow | #2, #14, #15 | Outbox/inbox, duplicate/crash/recovery, ordering and distributed consistency boundaries |
| REQ-09 — AI, agent behavior, retrieval and provider choice | #16, #17 | Model/retrieval/tool capability matrix, tenant scopes, budgets and bounded evaluations |
| REQ-10 — observability, reliability and resource performance | #18, #21 | Traces/logs/metrics, failure visibility, declared fair baseline and raw evidence |
| REQ-11 — server/serverless/edge/container/cloud/proxy/Kubernetes | #19 | Host/version capability matrix; startup/shutdown/health/scaling constraints |
| REQ-12 — small to very large projects, scale/autoscale | #11, #15, #19, #21 | Distinct sample workloads and deployment proofs; no capacity promise without load results |
| REQ-13 — CLI, scaffolding, codegen and less bootstrap code | #20 | Generated consumers build and match selected profile; measure developer steps/code |
| REQ-14 — private MIT repositories, GitHub Project/milestones/tasks | #1, #23 | Metadata and remote readback; native Type, Labels, Priority and Markdown mirrors |
| REQ-15 — per-task person-hours, subtasks, tests, benchmark and M0–M4 | #1, #21, #23 | Estimates separated from null actuals; acceptance checklist and evidence per capability |
| REQ-16 — every Engine commit trace, existing-card revisions, code/docs consistency | #1, #23 | Full Engine-only SHA journal, explicit change history and conflict-aware synchronization |
| REQ-17 — persistent memory and shared AI guidance across vendors | #1, #23 | Canonical SKILL, vendor entry files, current-state handoff; no assumption all tools auto-load it |
| REQ-18 — internal/public docs and future Astro | #22, #23 | Internal evidence separated from tested developer guides; website build is later scope |
| REQ-19 — all three real E2E sample families | #11, #15, #17 | Small API; multitenant API/Worker/SQL; AI/Agent/Retrieval with shared Core |
| REQ-20 — NuGet preparation and long-term evolution | #2, #22 | Local pack/install/upgrade, versioned contracts and migration/deprecation policy; publication is separate |

Issue references above belong to `Cephalon-Labs/Cehpalon-Engine`. Detailed acceptance criteria and estimates are mirrored under `tasks/<issue-number>.md`.

REQ-05 now has a [portable tenant/identity contract slice](../planning/w1-tenant-identity.md) with cross-tenant fixture tests. Its protected HTTP/GraphQL continuation is described below. Real IdP/provider isolation and full #7/#8 acceptance remain outstanding.

REQ-04/05/06/12/19 now also have a bounded [protected HTTP/GraphQL and Small API slice](../planning/w2-transports-small-api.md), using generated Core gateways and shared guarded business handlers. This covers actual localhost JWT/HTTPS fixture requests and disabled-entrypoint checks, not all transports/providers, the original W0 workload, native deployment or supported-Windows proof. #9/#11 remain open for their full gates and overall maturity remains M0.

REQ-04/06/10/12/19 now have a [complete Small API conformance/measurement continuation](../planning/w2-small-api-conformance-benchmark.md): 4000 public-fixture cases per observational host, cancellation/lifecycle/disabled checks, all startup/idle/load and diagnostic attempts retained. This is execution coverage, not full acceptance: absolute startup failed, Engine GraphQL CV12.3681% invalidates the performance series, shared WSL reference preflight remains Blocked. #3 (.NET 11 GA SDK/provider compatibility) closed on 2026-11-23; it does not qualify this workload, which remains M0. The public fixture does not establish tenant/provider/production proof.

REQ-04/06/10/12/19 continuation: [startup/variance tuning and complete attempt03](../planning/w2-small-api-tuning.md) now pass original numerical startup/idle/main/CV gates in a declared native-storage WSL profile; Engine GraphQL CV3.2616%. All12diagnostic attempts retained,11timed plus one HTTP Engine2000/s preflight37drops. These observations do not clear reference qualification or liftM0, and #3 (Done 2026-11-23) does not qualify them; no isolated Engine-code/all-metric speedup or provider/production claim.

Latest REQ-04/06/10/12/19 evidence: [physical collector readiness and complete canonical04](../planning/w2-small-api-collector-readiness.md). All52driver barriers prove128distinct held load TLS responses; failed-phase telemetry and guard rejection are independently exercised. All120startup/20idle/20main/12actuallytimeddiagnostics retained,5.472Mmeasuredcorrect/zeroerrors or drops, original numerical gates pass. Engine GraphQL CV4.769352% is valid but higher than03. Full sequential02 functional matrices pass bothhosts after retaining Windows01's one failed cancellation case. Reference/full9/11 remainBlocked/M0; #3 (Done 2026-11-23) does not qualify them; no provider/production promotion.

REQ-13 portable continuation: [experimental CLI scaffolding](../planning/portable-cli-scaffolding.md) creates one real console consumer using unchanged Core/Composition and generated typed registrations. The bounded proof covers actual consumer builds/runs, disabled/invalid config, lifecycle, failure-safe file publication and name/path collisions. It does not deliver transport schemas, the three provider lanes, distribution or the full tooling benchmark. #20 remains In Progress/M0 with original dependencies/gates; #3 (.NET 11 GA SDK/provider compatibility) closed on 2026-11-23; it does not qualify this scaffolding, which remains M0.

REQ-04/05/06/13/19 continuation: [Small API CLI profile](../planning/small-api-cli-profile.md) generates an actual protected HTTPS consumer through unchanged Core/Composition/codegen and fresh tenant dispatch, with API-only/combined/GraphQL-only/off configuration and real tenant/disabled-module tests. This is a fixture-backed scaffold, separate from real IdP/provider, arbitrary transport-schema generation, all three lane qualification or production hosting. Full #20 gates remain unchanged; #3 (.NET 11 GA SDK/provider compatibility) closed on 2026-11-23; it does not qualify this scaffold, which remains M0.

REQ-04/06/13 continuation: [offline transport contract export](../planning/tooling-contract-export.md) adds selected OpenAPI3.1/JSON shapes from the actual HTTP serializer and SDL from the actual pinned GraphQL schema, sharing the runtime typed catalog and comparing artifacts with HTTPS/schema behavior. Disabled modules produce no artifact/service work. Structural schemas do not replace parser limits, validators or tenant authority. Full #9/#20/platform/provider/distribution gates and M0 remain unchanged; #3 (.NET 11 GA SDK/provider compatibility) closed on 2026-11-23; it does not qualify contract export.

REQ-10/13 observational continuation: [tooling benchmark](../planning/tooling-benchmark.md) measures actual generator plus emit against independently authored typed registration emit, and actual source-checkout CLI new/validate/selected offline export processes. The fixed matrix checks emitted/runtime/output correctness and retains every primer, measurement and failed attempt. Shared-host timing is Observed with descriptive variability flags, not a numerical performance qualification. Full #20 Test/Benchmark Planned and M0 remain unchanged; #3 (Done 2026-11-23) does not qualify these measurements; authoring/IDE/full-build/distribution/provider proof remains separate.

REQ-10/13 [variance investigation](../planning/tooling-variance.md): both full follow-up candidates passed correctness and retained all original criteria, but the variance goal remains unresolved. Final unstable generator counts Windows7/Linux4 and Windows export-off CV16.64% do not establish an improvement. Full gates/M0 remain unchanged; #3 (Done 2026-11-23) does not qualify this investigation; source work reduction and a small recorder allocation saving are separate from timing/GC causality.

REQ-10/13 [process-scoped trace continuation](../planning/tooling-traces.md): fixed75diagnostic targets, positive synthetic collector conformance and independent50target runtime integrity/semantic replay retain all loss/pairing/clock/observer limits. Some slow manual/generated compiler rows overlap GC; no safe Engine optimization is isolated. Selected GraphQL work agrees with module guards. Final unchanged-source original benchmark is observational only; full #20 gates/M0 remain unchanged; #3 (Done 2026-11-23) does not qualify these traces.

REQ-10/13 [same-process wait continuation](../planning/tooling-waits.md): corrected full25targetLinuxlane and852454checkindependentintegrityaudit preserveall306generatorrows/24CLIoutputs andsource/ownership/clocklimits. Observed caller managed waits lieinEmit; noavoidableEngineoperation orspeedup isolated. Lastoriginalbenchmarkunchanged, full#20gates/M0 preserved; #3 (Done 2026-11-23) does not qualify this investigation.

- [Optional session-status continuation](2026-11-20-session-status.md) - ADR0037; #8 with #7/#18 regressions; original gates unchanged.

- [Preserved observation lifetime and configurable audit trails](2026-11-20-observation-audit-trails.md) - ADR0038/0039; #8/#7/#18; original gates unchanged.
- [Audit catalog validation and preparation before effects](2026-11-20-audit-preparation.md) - ADR0040; #18/#7/#8; original gates unchanged.

- [Awaited audit execution](2026-11-21-audit-execution.md) - ADR0041; #18/#7/#8; optional mutation/required-trail flow, original gates unchanged.

- [Optional audit transaction/outbox](2026-11-21-audit-outbox.md) - ADR0042; #18/#7/#8; project-selected provider transaction and explicit tenant relay, original gates unchanged.

- [Optional protected outbox status](2026-11-21-outbox-status.md) - ADR0043; #18/#7/#8; count-only tenant inspection and explicit Project4 field readback, original gates unchanged.

- [Optional cooperative audit read budget](2026-11-21-audit-read-budget.md) - ADR0051; #18/#7/#8; three compatible optional readers, cooperative cancellation and current authority; original gates unchanged.

- [Optional protected audit receipt lookup transports](2026-11-21-audit-receipt-transports.md) - ADR0052; #18/#7/#8; indexed-only HTTPS HTTP/GraphQL with fresh request authority and owned shutdown, original gates unchanged.

- [Protected resource history over HTTPS HTTP/GraphQL](2026-11-22-audit-resource-history-transports.md) - ADR0053; #18/#7/#8; independently selected resource queries/cursors on existing host, cross-tenant proof, original gates unchanged.

- [Optional shared audit-read admission](2026-11-22-audit-read-admission.md) - ADR0054; #18/#7/#8; fresh authorized tenant admission, shared receipt/resource transport limits and joined lifetime; original gates unchanged.

- [Offline audit-read contracts](2026-11-22-audit-contract-export.md) - ADR0055; #18/#7/#8; typed runtime/export parity and targeted16-per-host proof; original gates unchanged.
