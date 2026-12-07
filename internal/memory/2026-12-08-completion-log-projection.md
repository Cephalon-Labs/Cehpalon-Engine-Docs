# 2026-12-08 #18 completion log projection

- Request: continue Engine development from the plan and open issues. The
  chosen slice is #18's first acceptance item, the trace/log/metric contracts.
  Its reviewed draft, [observability-contracts](../planning/observability-contracts.md),
  called the structured-log fields a proposed host-side projection with no code.
  They were the smallest code-testable part. #20's open items are larger.
- Engine PR #66 adds the experimental (M0) `OperationDispatchCompletionLogRecord`
  to Core.
  - `ProjectOrNull` maps one completion to `event_name`, `timestamp_utc`,
    `severity`, `outcome` and `duration_ms`, plus `trace_id` and `span_id`,
    which are always kept or dropped together.
  - Severity is `info`, `error` or `warn`. `unknown` appears only for an
    undefined enum value.
  - The host supplies the UTC time and the `includeCorrelation` decision; the
    type does not apply the draft's trust rules.
  - A non-UTC or unset timestamp, or a negative duration, makes it return null.
  - It writes and exports nothing. Adapters, templates and dispatch behavior
    are unchanged, and Core stays BCL-only.
- Evidence:
  - Seven new Core checks pin the native outcome enum, the public surface,
    field order, severities, ID pairing, rejection, and a live W3C dispatch
    with private-context sentinels.
  - An independent read-only review (Code Reviewer agent) of `49bef48`
    returned APPROVE. Its non-blocking suggestions were applied in `6310728`.
  - Local W1 at the exact clean head `6310728` passed 1,750 checks (GA SDK
    11.0.100).
  - Both hosted workflows passed on that head: runs 47897421558 and
    47897422184.
  - The user approved the merge. It was squash-merged as
    `99f2e619de1533ad717243b4a193582d5a63de8d`, its tree is identical to the
    tested head, and the branch is deleted.
  - W1 output is kept in
    `D:\Cephalon\.worktrees\obs-log-engine\.local\w1\obs-log-6310728`.
- Not proven: span export, propagation trust policy, any exporter or sink,
  overhead, and retention. #18 stays open and M0. The draft remains a draft.
- `tasks/18.md` journals the squash SHA. The issue body is now 64,777
  characters, which leaves about 750 under the 65,536 limit. The next #18
  entry needs a compaction or a pointer move first, as was done for 2026-12-06.
- Sync: plan `9fc17dcdf31bca446d8af842d6586cf6e6dbb0d349dd4c4ca39a93378f6ab242`
  had one body-only operation on #18. Before the dry run, it was checked as the
  live body plus the new entry. The user approved it, and it was applied on
  2026-12-08. On readback the live body is byte-identical to the mirror: 64,777
  characters with its 40 CRLF lines unchanged. `pull --check` verified 23
  mirrors, and the snapshot is updated. The plan, dry run, apply output, check
  and checkpoint are kept in the Docs worktree `.local/sync-18-66`. Run the
  tool with `PYTHONIOENCODING=utf-8` on Windows, or its console output crashes
  under cp1252.
- Next: the remaining candidate #18 slices are:
  - a host ingress trust policy for `traceparent`
  - the metric label-budget assertion
  - the #18 resilience and overhead items
