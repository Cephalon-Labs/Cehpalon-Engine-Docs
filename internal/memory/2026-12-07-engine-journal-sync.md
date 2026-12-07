# 2026-12-07 Engine journal sync for 2026-11-25 to 2026-12-02

- The user asked to bring Docs up to date with Engine commits that had no
  journal entry. Engine `main` was at
  `fe6d72e747fd166752a90fa3ee6b104f7317d9bd`. The 37 squash-merged commits after
  `5e92ac1c7fa1e150e7e97de6d68e94b31ffba053` (PRs #24 to #61, excluding open
  PR #31) were in neither the task mirrors nor the issue bodies.
- Every PR except #24 states `Refs #18` or `Refs #20`; #24 links #20 by URL.
  The split is 17 commits for #18 (traceparent, cooperative deadlines and
  HTTP/GraphQL deadline, budget and completion tests) and 20 for #20 (CLI help,
  diagnostics and scaffold contracts). Both hosted workflows passed on `main`
  for all 37 commits. PR bodies record exact-head local W1 passes, except
  #24 (hosted W1 and a local Tooling suite). Independent reviews are recorded
  for #24 and from #32 on (#57, #60 and #61 name the reviewer without a
  verdict); #25 to #30 record an orchestrator re-run instead.
- `tasks/18.md` and `tasks/20.md` were near the 65,536-character issue body
  limit (65,454 and 64,605 characters), and the new sections would have
  exceeded it. One contiguous SHA-free, LF-only prose block per card moved
  byte-for-byte to `internal/evidence/task-body-archive/2026-12-07/`, and a
  pointer replaced it. #18 moved its 2026-11-20 identity/audit continuations;
  #20 moved its 2026-10-30 trace continuation. Each card gained a dated section
  with full-SHA journal lines. Existing CRLF bytes and all prior journal SHAs
  are unchanged.
- After Docs PR #5 merged, the user approved publishing. Reviewed plan
  `b821010eeb5d0d97b432ea29cbee431fe460735b6a510aa7b254999272931978` applied
  its two body operations to #18 and #20 at 2026-12-06T18:09Z (UTC).
  Readback matched both live bodies to their mirrors exactly (CRLF counts 40
  and 53). All 37 SHAs are live, and `pull_tracking.py --check` reported no
  drift. Project fields, status (In Progress) and maturity (M0) are unchanged.

Not done or not proven: this sync ran no Engine tests or benchmarks. The
`#3 Blocked` wording in coverage, the guide and other task bodies is stale and
still needs its own reviewed correction. Open PRs #31 (tenant deadlines) and #62
(portable plan factory boundary) are not journaled because they are not merged.
