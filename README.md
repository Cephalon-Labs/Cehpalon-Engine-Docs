# Cehpalon Engine Docs

MIT-licensed planning and documentation repository. Started on 2026-10-27 (Asia/Bangkok).

This is a new baseline. Historical project notes are context only; they do not establish current implementation, CI results, maturity, or remote task IDs.

- [Current development plan and acceptance checks](internal/planning/2026-12-15-engine-development-plan.md)
- [Original program plan](internal/planning/2026-10-27-program-plan.md)
- [Current .NET 11 GA baseline and historical RC boundary](internal/adr/ADR-0044-dotnet11-ga-baseline.md)
- [Optional cooperative outbox relay budget](internal/adr/ADR-0045-cooperative-outbox-relay-budget.md)
- [Bounded manual multi-batch outbox delivery](internal/adr/ADR-0046-bounded-outbox-drain.md)
- [Optional total cooperative drain budget](internal/adr/ADR-0047-total-outbox-drain-budget.md)
- [Optional exact audit receipt lookup](internal/adr/ADR-0048-exact-audit-receipt-lookup.md)
- [Optional exact resource history and typed continuation](internal/adr/ADR-0049-exact-resource-history-query.md)
- [Optional PostgreSQL indexed audit storage profile](internal/adr/ADR-0050-optional-indexed-audit-storage.md)
- [Optional cooperative audit read budget](internal/adr/ADR-0051-optional-audit-read-budget.md)
- [Optional protected audit receipt lookup transports](internal/adr/ADR-0052-protected-audit-receipt-transports.md)
- [Optional protected audit resource history transports](internal/adr/ADR-0053-protected-audit-resource-history-transports.md)
- [W0 selected providers, workloads and ADRs](internal/planning/w0-decisions.md)
- [Experimental portable CLI/scaffolding continuation](internal/planning/portable-cli-scaffolding.md)
- [Experimental Small API CLI profile continuation](internal/planning/small-api-cli-profile.md)
- [Offline Small API transport contract export](internal/planning/tooling-contract-export.md)
- [Bounded tooling observations and fixed protocol](internal/planning/tooling-benchmark.md)
- [Same-process tooling wait diagnosis and frozen-source audit](internal/planning/tooling-waits.md)
- [Tooling JIT/GC/scheduler/IO trace investigation](internal/planning/tooling-traces.md)
- [Tooling variance investigation and retained negative outcomes](internal/planning/tooling-variance.md)
- [Current Small API collector readiness and complete canonical04](internal/planning/w2-small-api-collector-readiness.md)
- [Prior Small API startup/variance tuning and canonical03](internal/planning/w2-small-api-tuning.md)
- [Prior Small API conformance and benchmark observations](internal/planning/w2-small-api-conformance-benchmark.md)
- [Protected HTTP/GraphQL and Small API proof](internal/planning/w2-transports-small-api.md)
- [Current W1 tenant/identity contracts and cross-tenant proof](internal/planning/w1-tenant-identity.md)
- [W1 Core/Composition and code-generation snapshot](internal/planning/w1-core-composition-codegen.md)
- [W0 SDK/artifact and two-way sync qualification snapshot](internal/planning/w0-qualification-and-sync.md)
- [Requirements coverage](internal/requirements/coverage.md)
- [Research and reference comparison](internal/research/2026-10-27-reference-study.md)
- [Delivery and maturity standard](internal/standards/delivery-and-maturity.md)
- [Persistent memory and handoff](internal/memory/README.md)
- [Shared AI skill](skills/cehpalon-engine/SKILL.md)
- [Task mirrors](tasks/README.md)
- [Developer documentation boundary](public/README.md)

GitHub issues and milestones belong to [Engine](https://github.com/Cephalon-Labs/Cehpalon-Engine). Docs stores requirements, decisions, evidence and one Markdown mirror per Engine issue. [Samples](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples) owns executable consumer proofs when implemented.

- [Optional shared audit-read admission](internal/planning/audit-read-admission.md) - experimental total/per-tenant capacity across HTTPS HTTP/GraphQL.

- [Offline audit-read contracts](internal/planning/audit-contract-export.md) - selected OpenAPI/SDL from shared runtime bindings, experimental metadata and real tenant proof.
