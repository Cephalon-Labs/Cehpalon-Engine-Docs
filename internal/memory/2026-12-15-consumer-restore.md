# 2026-12-15 · Checked-in and generated consumer restore

The owner requested a [development plan](../planning/2026-12-15-engine-development-plan.md) and delivery of the first verified change. Use multiple agents for each assignment and English for project documentation. This handoff covers [#20](../../tasks/20.md) and regression checks related to [#8](../../tasks/8.md) and [#11](../../tasks/11.md). All runtime features remain M0.

## Observations and changes

The initial checkout used Engine `32911f2cfb994ae1b9a25935b311e858a6457b1b` and Samples `037da26188dd6c990a6cd70f1a74ef786a18f8f7`. The results below include local edits. Neither base revision contains the complete fix.

NuGet audit blocked the locked restore of three checked-in applications with NU1903. A separately generated Small API also failed its first restore. Their application graphs resolved Microsoft.Bcl.Cryptography 10.0.2 even though the Engine already selected 10.0.16. See the [advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg) and the original [Engine dependency decision proposal](../adr/ADR-0058-patched-cryptography-package-resolution.md).

- Engine now checks the cryptography version in the Small API source policy and emits a direct 10.0.16 reference in the generated project. An outdated policy must return `source.packages` before any files are published. The portable profile retains its own policy.
- Samples pins that dependency in Small API and Security API. Audit Outbox inherits it through Security API. NuGet regenerated three locks. No other resolved package version changed. The two verifiers check the resolved version in the actual application locks. The build workflow now includes top-level application project and lock changes on pushes to main and pull requests targeting main.
- The [build guide](../../public/guides/dotnet11-ga-builds.md) explains how to update an existing consumer without overwriting its source.

## Local verification

Windows x64, SDK 11.0.100. NuGet audit and warnings as errors remained enabled. The local verification folders are ignored by Git. They include the original failures. Do not publish private fixture material.

| Run | Evidence and boundary |
| --- | --- |
| Initial Samples checkout | `.local/review-1215-32911f2/restore.log` records the solution failure. `.local/ce15-gen-before/consumer-restore.txt` records the generated application failure. |
| Samples worktree, `.local/r1` | Forced locked restore preserved all three lockfile hashes. Debug build succeeded without warnings or errors. The launch verifier passed 74 checks, including the resolved versions. Portable Core passed 5, Tenant Identity 10, Small API 40 and Security API 651. Benchmark startup ran correctness checks only. Audit Outbox verified setup and input handling only. |
| Small API launches | The separate launcher passed 26 checks across default, explicit and invalid invocations. Its three successful launches each ran the same 40 checks. |
| Generated Small API | `gen/manifest.json` records 154 verifier checks and 39 self-test checks. Initial and locked restore preserved the same graph. Release build, HTTPS with supplied credentials, both cross-tenant denials, disabled GraphQL and listener cleanup passed. |
| Engine first attempt | `.local/w1-a` retained one failing Tooling case. The negative test wrote an XML byte order mark, causing a parse rejection before the expected package diagnostic. The fixture now writes UTF-8 without a byte order mark. Production parsing and error expectations are unchanged. |
| Contract export first attempt | `contracts/schema-wire-proof.json` recorded 24 passes and one failure. The verifier was given a bare executable name. Its child interpreted that name as a file under the helper directory and failed to start the exporter. The permission-denial check requires an absolute executable path. |
| Engine after the fixture correction | `.local/w1-b/manifest.json` records a successful locked Release build, 1,823 checks in 22 suites and a separate compiler fixture. The 244 Tooling checks include the expected `source.packages` rejection with no publication. All 162 inventoried source hashes matched the worktree after execution. |
| Contract export with the absolute SDK host path | `contracts-b/manifest.json` records 158 verifier checks and 25 passing differential checks. These cover actual HTTP response shapes, GraphQL schema equivalence, tenant denial and cleanup after a denied export. The verifier and thresholds were unchanged. |

The three restored asset graphs contained Microsoft.Bcl.Cryptography 10.0.16 and Microsoft.IdentityModel.Tokens 8.19.2. The generated Small API and checked-in Small API lockfiles were byte-identical. In separate temporary copies, reverting just the resolved cryptography field to 10.0.2 in each of the three locks caused the launch verifier to stop before running an application. A static workflow check covered all six project files and their six locks for push and pull request events.

## Clean revisions and hosted checks

[Engine #90](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/90) merged as `ade2047dda52797c7fb1a236b92f9243c14ed1b3`. The clean PR head passed W1 again in `.local/w1-commit`. The merge tree matched the tested head. The [contract suite](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49504796921) and [platform checks](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49504797042) passed on main. The optional native dispatch job was outside this run.

[Samples #10](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/pull/10) pins that Engine revision in the build workflow, all three current tooling locks and the HTTPS drain proof. The correlation and drain probes disable runtime roll-forward for the proof process so receipts identify .NET 11.0.0 even on a host with multiple runtime patches. Application deployment policy is unchanged.

| Local result against the clean Engine merge | Evidence under Samples `.local` |
| --- | --- |
| Portable generator, 70 checks | `p1/manifest.json` |
| Generated Small API, 156 checks plus 39 self-tests | `g1/manifest.json` |
| Contract export, 160 checks plus 25 differential checks | `c1/manifest.json` |
| Dispatch correlation and graceful HTTPS drain, including 18 drain cases, 14 completions and 20 histograms | `t1/trace-results.json` and `d1/drain-results.json` |

The [Windows build and restore workflow](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49505101502) passed Visual Studio MSBuild recovery, consumer launches and both generated profiles. The [continuation workflow](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49505101506) passed HTTPS drain on Ubuntu and Windows. The PostgreSQL overlapping-order job passed on its independent, unchanged Engine pin. It covers a different application from Audit Outbox. Samples main advanced to the tested commit `7c891e3e51a651eb3eaa2d86bfdd81a678e4f9cf` by fast-forward. The [main build](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/actions/runs/49506587895) records the separate push run.

## Tracking

The [reviewed sync](../standards/tracking-sync-usage.md) updated five issue bodies. It recorded the consumer work in #8, #11 and #20 and restored the missing references for Engine #86 in #7 and Engine #87 in #18. Readback verified all 23 mirrors and six milestones. The task mirrors cover all 134 commits reachable from the Engine merge. #7, #8, #18 and #20 remain in progress. #11 remains blocked. These checks cover only part of each issue's acceptance criteria. Project status and milestone assignments stayed unchanged.

### Local reproduction

Run the following from the Samples checkout with the clean Engine revision above in a sibling directory. Install the exact GA runtime for the correlation and drain probes. Use a fresh output directory for each attempt.

```powershell
$dotnet = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
$out = ".local/$([guid]::NewGuid())"
dotnet restore Cehpalon.Samples.slnx --force --locked-mode --configfile NuGet.Config
dotnet build Cehpalon.Samples.slnx -c Debug --no-restore -warnaserror
python tools/verify_sample_launches.py --output "$out/launch"
python tools/verify_small_api_launch.py --assembly small-api/bin/Debug/net11.0/SmallApi.Consumer.dll --output "$out/small"
$revision = git -C ../Cehpalon-Engine rev-parse HEAD
python tools/verify_tooling.py --dotnet $dotnet --engine-root ../Cehpalon-Engine --output "$out/portable"
python tools/verify_tooling_small_api.py --dotnet $dotnet --engine-root ../Cehpalon-Engine --output "$out/gen"
python tools/verify_tooling_contracts.py --dotnet $dotnet --engine-root ../Cehpalon-Engine --output "$out/contracts"
python tooling-small-api/dispatch-correlation/verify.py --dotnet $dotnet --engine-root ../Cehpalon-Engine --engine-revision $revision --output "$out/trace"
python tooling-small-api/dispatch-correlation/verify.py --dotnet $dotnet --engine-root ../Cehpalon-Engine --engine-revision $revision --output "$out/drain" --drain
Set-Location ../Cehpalon-Engine
python tools/verify_w1.py --dotnet $dotnet --output "$out/w1"
```

## Next steps

Keep historical benchmark evidence and provider pins intact. Recheck package emission and tooling tests when integrating Engine PRs #88 and #89. The next proposed proof exercises cross-tenant replay under [#7](../../tasks/7.md).

No external identity provider, live PostgreSQL Audit Outbox, reference benchmark or production acceptance is claimed. Actual person-hours are unknown.
