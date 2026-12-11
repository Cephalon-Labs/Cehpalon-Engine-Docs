# 2026-12-11 #18 host-stop budget drain recipe (ADR-0057 Lane S gap)

## Facts
- Engine #81 (`faa8d63`) closes the Lane S gap "drain is not wired to host stop" with a documented host recipe. It adds no library API. The HTTP adapter README section "Draining the budget on host stop" describes `DrainOnHostStop`, an `IHostedLifecycleService`:
  - `StoppingAsync` calls `DrainAsync`, which closes admission.
  - `StopAsync` awaits that task, bounded by the host's shutdown token.
- ShutdownVisibility gained 3 rows and 4 controls on a loopback `WebApplication`, for 23 checks in all. The rows:
  - Nothing new is admitted during stop. A late request gets no response or a budget 503, a worker dispatch gets `operation.capacity_exceeded`, and the held unit completes once with 200.
  - Stop returns only after an admitted worker unit's completion and histogram point exist.
  - A 1 s `ShutdownTimeout` ends the recipe's wait without faulting stop. Admission stays closed, and the unit completes once after release.
- The controls are: no recipe (`stop-closed`), concurrent service stop (`server-first`), a recipe that skips the wait (`drain-before-stop`), and a recipe that ignores the token (`timeout-stop`).
- Finding, asserted on .NET 11 GA: `WebApplicationBuilder` appends the web server's hosted service in `Build()`, so the server's graceful wait runs before the recipe's `StopAsync`. Closing admission in `StoppingAsync` is what stops new work.
- The independent review took 2 rounds. Round 1 found the stop order claimed but not asserted, plus doc and comment drift. All were fixed, then approved. The exact-head W1 at `a02e66d` passed 1,810 checks, and both hosted workflows passed.

## Decisions
- The adapter stays free of hosted services. The drain is a host pattern, not a library type.

## Open
- Worker hosting, GraphQL during stop, other host builders and the tenant budget variant are not covered.
- Transport-backed recovery and timing remain open for #18 item 3. M0 is unchanged.
