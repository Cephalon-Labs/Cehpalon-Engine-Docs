# 2026-12-13 #18 GraphQL during graceful host stop

## Changed files

Engine Run 64 changes the contract fixture and its README under `Tests/ShutdownVisibility.ContractTests`: `HostStop.cs`, `Program.cs`, and `README.md`. This handoff records fixture evidence for [ADR-0057 Lane S](../adr/ADR-0057-telemetry-overhead-and-shutdown-visibility-gates.md). The change adds test coverage to the existing host recipe.

## Validation

- The real loopback GraphQL host holds one authenticated synthetic field across `ApplicationStopping` with budget capacity two. With drain enabled, a new direct dispatch returns `operation.capacity_exceeded` before its handler enters. With drain disabled, the direct probe enters its handler and succeeds, and the control fails at the expected `graphql-stop-closed` assertion.
- Releasing the held field yields HTTP 200 with the expected GraphQL result, one additional successful field completion, one additional dispatch histogram point, and zero active slots and drops. The final counts were also checked after disposal.
- Independent review approved the Engine candidate. QA verified Windows W1 evidence (1,822 passed) and executed Ubuntu 22.04 WSL2 W1 (1,819 passed) for the same candidate. Both passed locked restore, Release build, and all 32 ShutdownVisibility checks. The three extra Windows checks cover Windows-specific paths.

## Assumptions and limits

The evidence is M0 for single-field loopback GraphQL transport and admission with the opt-in host recipe. [Engine PR #81](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/81) supplies separate direct-worker ordering evidence. A GraphQL recipe-wait claim requires a post-web-shutdown barrier that still holds the dispatch active and a NotAwaited control that fails specifically at drain-before-stop. Lane O, reference-host timing, provider qualification, and production readiness are outside this evidence.

## Next work

Publish must verify both hosted Engine workflows against the reviewed and QA-verified candidate. A changed candidate requires fresh review and QA. Record the merged Engine revision through the tracking step after squash merge.
