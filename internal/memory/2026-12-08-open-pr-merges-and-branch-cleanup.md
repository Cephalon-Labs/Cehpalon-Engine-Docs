# 2026-12-08 Open PR merges, docs alignment and branch cleanup

- The user asked to check and merge every open branch in the three repos,
  delete the finished branches, align the docs with the Engine code, and commit
  and push. Before this, three PRs were open: Engine #62 and #31, and Docs
  draft #4. Every other branch was already merged.
- Engine PR #62 (`test/20-portable-plan-factory-boundary`) never had hosted
  runs. `main` (3a3d456) was merged into the branch. At exact head `0905717`
  local W1 passed 1,717 checks, and both hosted workflows passed (runs
  47888473250 and 47888473255). Squash-merged as
  `84ac081241533408de44ea05cf36e93b8cf3fa21` and journaled in `tasks/20.md`.
- Engine PR #31 (`feat/18-tenant-deadline`, opt-in tenant dispatcher
  deadlines) was 32 commits behind and not superseded: `main` had Core and
  transport deadlines, but no tenant dispatcher deadline. The `main` merge had
  no conflicts. At exact head `9896fa7` local W1 passed 1,742 checks, and both
  hosted workflows passed (runs 47888488885 and 47888488965). Squash-merged as
  `9784b6c46674e86eb380498ed75b1460b79fd325` and journaled in `tasks/18.md`.
  Its independent review was on the earlier head `1879388`.
- Combined Engine `main` `9784b6c`: local W1 passed 1,743 checks (GA SDK
  11.0.100). Both hosted workflows passed on `main` for `84ac081` and
  `9784b6c`.
- Engine PR #65: `docs/w0-profiles.md` now says that #3 closed on 2026-11-23
  and qualifies no component. It is docs only; both hosted workflows passed.
  Squash-merged as `ec0f1f75f1773b201144f87ff579b0873f130da6` and journaled in
  `tasks/3.md`.
- Docs PR #4 (#18 observability contracts draft): an independent read-only
  review against Engine `main` found it stale. The fixes are the native
  `canceled` spelling and outcome sets, plus the existing:
  - `OperationDispatchCompletion.EventName`
  - `TraceParent.ParseOrNull`
  - budget meter defaults
  - `OperationDeadline`
  - host correlation ID
  - native series bound

  It moved to `internal/planning/observability-contracts.md`, because it is a
  draft and not an accepted requirement. Docs tests passed 74.
  Squash-merged as `50f87ceb44e8ffe7a512b1220db14a2ee5ddfe7b`. #18 stays open,
  and M0 is unchanged.
- `internal/planning/w0-qualification-and-sync.md` now says that #3 was
  Blocked at that snapshot and later closed. This closes the two items left
  open by [the 2026-12-07 handoff](2026-12-07-issue3-code-and-ci-claims.md).
  The dated ADRs that say "#3 remains Blocked" are decision-time records and
  were left alone.
- Branches: the deletions covered every remote branch whose PR merged at that
  exact head, and every local branch that was merged, contained in `main` or
  patch-equal to it. That is 55 in all: Engine 5 local and 18 remote, Samples
  4 local and 8 remote, Docs 10 local and 10 remote. Local branches still
  checked out in older worktrees under `D:\Cephalon\.worktrees` were kept,
  even though they are merged:
  - Engine `features/*`: 6
  - Samples `features/*`: 19
  - Docs `features/continuation-metrics`
- W1 manifests and logs, without build artifacts, are in
  `D:\Cephalon\Cehpalon-Engine\.local\w1\merges-retained-2026-12-08`.
- Sync plan `a3372e0b84a1415775d13af04bb4e2ca5aa034ea13949adbab814869508a6aba`
  has three body-only operations (#3, #18, #20). Each was checked line by line
  against the live body, and the dry run passed. It was applied with the
  user's approval on 2026-12-08. On readback all three live bodies are
  byte-identical to the task mirrors. `pull_tracking.py` refreshed the snapshot
  (23 issues and 6 milestones; only #3, #18 and #20 changed), and `--check`
  shows no drift. The plan, dry run, apply output and checkpoint are kept in
  `D:\Cephalon\Cehpalon-Engine-Docs\.local\merge-sync-2026-12-08`.
