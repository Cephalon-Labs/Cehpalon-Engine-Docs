# 2026-12-07 Issue #3 closed-status wording

- The user asked to fix stale "#3 Blocked" wording. Engine issue #3 (.NET 11
  GA SDK/provider compatibility) closed as completed on 2026-11-23. Hosted
  Windows Server 2025 x64 and WSL Ubuntu 22.04.5 passed 14/14 with SDK
  11.0.100, runtime 11.0.0, PostgreSQL 18.6 and RabbitMQ 4.4.0. Living
  documents still called it Blocked.
- Only current-status statements changed. Each keeps that the closure
  qualifies no component, transport, provider adapter, sample or benchmark,
  and that every feature remains M0. Dated records were not touched: ADRs,
  dated memory, planning, validation, evidence and dated task sections.
  - Engine PR #63, squash-merged as
    `a3be4b7cd8f04b7ef44e0b3928be62be546e0c84`, changed nine READMEs. It also
    corrected the Identity.Contracts claim that hosted CI was unpassed;
    `w1-contracts` passes on `main`. The SHA is journaled in `tasks/3.md`.
  - Samples PR #7 changed twelve READMEs with CRLF preserved.
  - Docs PR #7 changed `internal/requirements/coverage.md`, the memory
    index, eight public docs, the `## Validation` lines of tasks 3, 7, 8, 9,
    11 and 18, and added the `tasks/3.md` journal section.
- An independent read-only review ran before the PRs opened. It found an
  overclaim ("does not qualify ... providers" contradicted #3's provider
  checks; now "provider adapters") and three missed lines, all fixed. Engine
  CI passed (SDK and driver smoke and portable-contracts on ubuntu-24.04 and
  windows-2025; owned native providers is skipped on pull requests). Samples
  `windows-build-restore` passed.
- With the user's approval, the three PRs merged. The Engine SHA journal
  commit replaced pre-merge plan `2bc935a1...` with reviewed plan
  `e33f0cc04bc41514ed5d88185f00c421d793b5f75502b40a330a8c4abe8a443f`, which
  applied six body operations to #3, #7, #8, #9, #11 and #18 at
  2026-12-06T18:55Z (UTC). Readback matched each live body to its mirror byte
  for byte (CR counts 16, 36, 36, 0, 0 and 40). `pull_tracking.py --check`
  verified 23 live issues and 6 milestones with no drift. The snapshot diff
  touches only those six issues and `observed_at_utc`. Project fields, status
  and maturity are unchanged.

Not done or not proven: this was documentation only, and no Engine tests or
benchmarks were rerun. Code, generator and data strings still say #3 is open:
`SmallApiTemplateFiles.cs:209` (scaffolded README text),
`Tests/Composition.ContractTests/Program.cs:504`, Samples
`tools/benchmark_tooling.py:296`, `tools/probe_small_api_collector.py:183` and
`engine-lock.json` scope strings. Hosted-CI payment-limit claims also remain in
Samples READMEs and tasks 5, 6, 9, 11 and 23. A separate session took that
follow-up. `tasks/7.md` has about 1,068 characters of issue-body headroom left.
