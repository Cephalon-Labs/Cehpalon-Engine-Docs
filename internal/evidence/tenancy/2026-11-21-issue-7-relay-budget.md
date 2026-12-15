## Optional cooperative outbox relay budget - 2026-11-21

Add distinct ActivateWithBudget with an explicit nullable project-selected relayTimeout; retain original Activate signature and null legacy token/fault semantics. Disabled skips validation/factories. Configured positive<=1minute system timer begins before claim and lasts through final completion; claim/sink/ack use linked cancellation while release retains its independent5second budget. Existing lease/authority checks and stored/fenced receipt semantics remain. No new work timer for null policy; original cleanup timer remains.

Observed caller cancellation takes precedence and retains the original caller token. Private expiry becomes generic TimeoutException, with raw inner diagnostics for trusted-host use only. Preserve unrelated provider faults, acknowledged count and independent release failure. Release a known late claim; reject late null. Pre-handle claim recovery remains provider-owned. Sink invocation may already have delivered even if ackcount0; no automatic retry/drop/renewal or rollback claim. Uncooperative I/O remains awaited, so no hard elapsed-time guarantee.

Retain focused01/02/03 test-only coverage strengthening and the failed consumer01 (80/81main, restartNotRun), corrected watchdog/pre-caller assertions and successful02. Development source had two CRLF terminators normalized by existing C# Git attributes at commit; frozen raw stays intact, and final clean Windows/WSL executes exact LF source. Rootdriver01's Linux Git alternates CRLF control-file failure occurs before WSL consumer execution; corrected02 changes only that file to LF and runs the missing WSL lanes. No product/policy/threshold weakening or favorable performance selection.

Runtime remains in Audit.cs, packages/locks and fixed17/32 source input counts unchanged. Fresh protected generated tenant/service dispatch applies to every supported provider/relay path; caller metadata/DTOs grant no authority. No real IdP/all-provider/supported-host/production or original benchmark qualification. #3 Blocked/M0 and #20 complete row/criteria/flags/GC/concurrency, all metadata/unknown hours and milestones remain unchanged. Project4 readback verifies23cards x11fields; body-only updates here/#7/#8/#18 preserve the other20 complete rows/tasks.

- [Relay budget decision](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/adr/ADR-0045-cooperative-outbox-relay-budget.md)
- [Validation and retained evidence](https://github.com/Cephalon-Labs/Cehpalon-Engine-Docs/blob/main/internal/planning/relay-budget.md)

---

The passage above preserves the original [Engine issue #7](https://github.com/Cephalon-Labs/Cehpalon-Engine/issues/7) entry as it appeared before the 15 December 2026 update. Its tracking counts describe the historical run.
