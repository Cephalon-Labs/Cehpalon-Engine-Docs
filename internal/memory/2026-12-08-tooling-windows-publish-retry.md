# 2026-12-08 #20 Windows publish retry for the Tooling suite

- Request: a session delegated this fix because a pre-existing Windows flake in
  `Tests/Tooling.ContractTests` blocked the exact-head W1 gate for Engine PR #72
  (ADR-0056 trusted-peer step). It follows
  [the ADR-0056 mechanism B handoff](2026-12-08-trusted-peer-mechanism-b.md).
- Symptom: on the development Windows 11 machine, with Defender real-time
  protection on, unchanged `main` 85e4345 failed 0 to 3 random checks per run.
  Each failure was a scaffold call that returned `path.io`.
- Root cause: a temporary, uncommitted diagnostic logged the exception behind the
  `path.io` catch-all. In every failing run the only unexpected exception was
  `Directory.Move(stage, destination)` throwing `IOException` with HResult
  0x80070005 on the freshly written `.cehpalon-stage-*` directory. Windows
  refuses to rename a directory while another process briefly holds a file
  inside it open. All the other logged exceptions came from expected
  negative-path checks.
- Engine #73 `6d3d6c114bf7b41312dae5439efd28b978be53c9`:
  - `CliApplication.Publish` retries only on Windows, and only for
    `ERROR_ACCESS_DENIED` and `ERROR_SHARING_VIOLATION`.
  - It makes at most `PublishAttempts` (10) attempts, with 50 ms × attempt
    delays, about 2.25 s in the worst case.
  - Plain ancestors and destination absence are re-checked before every
    attempt. stderr is unchanged.
  - Other operating systems fail at once, because there the same HRESULT means a
    real EACCES/EPERM. That was a review suggestion.
  - Four new checks (243 in total) cover transient, persistent and rechecked
    collision cases, with per-platform expectations.
  - The suite removes its `%TEMP%\cehpalon-tooling-contracts-*` run root when
    every check passes, keeps it on failure, and reports `fixtureCleanup`.
- Evidence:
  - 7 consecutive clean standalone runs at the tested head `2e7187c`.
  - An instrumented build logged 8 real access-denied publications in 6 runs,
    each absorbed on the second attempt.
  - Local W1 at `2e7187c` passed 1,772.
  - Hosted runs 48013197332 and 48013197425 passed.
  - Code Reviewer: APPROVE on `a4f76a9`. Its suggestion was applied in
    `2e7187c`, which was re-reviewed: APPROVE.
  - The 44 stale fixture directories left by earlier runs were removed from this
    machine's `%TEMP%`.
- Sync: plan `279aa335079b8613873e703bbdf58e057245bcae347754b29807948b7652c3d6`
  had one #20 body operation: the live body plus the 756-character entry, with
  nothing removed. After the dry run it was applied under the standing
  authorization. The live body equals the mirror: 64,873 characters, 53 CRLF
  lines unchanged, about 660 characters left under the 65,536 limit.
  `pull --check` verified 23 mirrors, and the 74 Docs tests passed. Artifacts
  are in `.local/sync-20-73`.
- Not proven: behaviour under other antivirus or indexer products, and the
  non-Windows branch outside the hosted Ubuntu jobs. Persistent ACL denials on
  Windows now take about 2.25 s to report. #20 stays M0, and full acceptance is
  unchanged.
- Next: re-run the exact-head W1 for Engine PR #72 after merging `main`.
