# 2026-12-07 Issue #3 code strings and hosted-CI claims

- Follow-up to [Issue #3 closed-status wording](2026-12-07-issue3-closed-status.md).
  It removes the remaining stale "#3 open/Blocked" claims from code, tools and
  leftover READMEs, and the stale "hosted CI is blocked by payment/spending
  limits" claims. Each corrected sentence keeps that #3 closed on 2026-11-23,
  covers only its SDK/provider criteria, qualifies no component, transport,
  provider adapter, sample or benchmark, and that maturity stays M0.
- Hosted-CI facts checked with `gh`: Engine's last billing rejection was
  2026-11-16 (runs 43788484819/43788484810, 0 steps, billing annotation), and
  all 232 Engine runs from 2026-11-17 to 2026-12-07 succeeded. Engine runs at
  `535e6be` (40830867493/40830867592) and `972522e` (40838078343/40838078446)
  had 0 steps. Docs tracking-tests failed with 0 steps on 2026-10-27
  (40499738170) and has passed on `main` since 2026-11-17 (latest
  45737677005). Among Samples workflows only `build-restore` runs on `main`;
  the others run on pull requests.
- Engine PR #64, squash-merged as `3a3d456e6ae46fd257751f085cfad3675bb826e5`
  (journaled in `tasks/3.md`): the Small API scaffold README template, the
  Composition contract report scope string, and three READMEs that named the
  RC3 SDK (`global.json` pins GA 11.0.100). No test or golden file asserts the
  scaffold README text. Exact-head local W1 passed 1,716 checks in 20 suites
  at `f9c26e1`, whose tree equals the squash commit, and hosted CI passed.
  Use the GA SDK at `D:\Cephalon\.tools\dotnet11-ga\win-x64\dotnet.exe`;
  `D:\Cephalon\.tools\dotnet11` is RC3 and fails `global.json`.
- Samples PR #8, squash-merged as `cb7ede8b847789586d5950402dcdb80989c0467a`:
  scope strings of the living `tooling/` and `tooling-small-api/`
  `engine-lock.json` files (current GA locks used by the verifiers and hosted
  `build-restore`), and the hosted-CI sentences in `README.md`,
  `tooling-small-api/README.md` and `tooling-contracts/README.md`. All hosted
  checks passed at `00b156d`.
- Docs PR #9, squash-merged as `a477edfacf7065fcd3abe5586cef348db18d6978`:
  the Test result lines of tasks 9, 11 and 23, and the `tasks/3.md` journal.
  With the user's approval, reviewed plan
  `5f62f0553cf97dfd01ac06815b9449643131c21128531dfb7e7d8eb23fd4df0c` applied
  four body operations to #3, #9, #11 and #23 at about 2026-12-07T10:30Z
  (UTC). Readback matched each live body to its mirror byte for byte (CR
  counts 16, 0, 0 and 0). `pull_tracking.py --check` verified 23 live issues
  and 6 milestones with no drift. Project fields, status and maturity are
  unchanged.
- Kept as dated records on purpose: `tooling-benchmark/engine-lock.json`
  (frozen RC3/`55c630f` input of the 2026-10-30 Candidate02 attempt; its hash
  is in the retained manifests); `tools/probe_small_api_collector.py:183` (an
  argparse error that is not false; the file is a frozen probe whose hash is
  in about 20 manifests); dated task journal sections; and the "no billing
  changes" lines in tasks 5 and 6. Independent read-only reviews ran for the
  Engine and Samples PRs; their fixes are applied.
- Later the same day the user chose to edit the generator and keep the pin.
  Samples PR #9, squash-merged as `037da26188dd6c990a6cd70f1a74ef786a18f8f7`,
  makes `tools/benchmark_tooling.py` write that #3 closed without qualifying
  the #20 observations. `capture_roslyn_task_lineage.py` `PINS` still holds
  the old hash, so `capture_roslyn_task_lineage.py`,
  `capture_roslyn_scheduler.py`, `capture_roslyn_boundaries.py` and the
  `capture_roslyn_gc_callsite.py` session classes fail closed at HEAD by
  design. Reproduce them from the Samples revision recorded in their
  retained evidence. No workflow runs them.

Docs PR #12 then corrected the issue #3 body sentence that called the
generator string open. Reviewed plan
`f36c19f2f3e94b7c5cc0c21769fff51a3e95549d1d3e3495fc3b39413242c25e` applied one
body operation at about 2026-12-07T12:13Z (UTC); readback matched (CR count
16) and `pull_tracking.py --check` found no drift.

Still open: the preface of
`internal/planning/w0-qualification-and-sync.md` still says "#3 remains
Blocked", and Engine `docs/w0-profiles.md:17` says #3 "owns" qualification.
