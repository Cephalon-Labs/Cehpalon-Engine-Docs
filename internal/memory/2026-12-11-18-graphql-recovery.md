# 2026-12-11 #18 module recovery visibility over GraphQL

## Facts
- Engine #85 (`95bde8c`) runs the transport-backed Lane S recovery row with single-field GraphQL documents. The entry module's host now also maps the GraphQL adapter over the same core budget.
- Rollback stops the host while the core budget is still open. A stopped host gives no response, and a fresh activation serves again. There are exactly 3 completions and 3 points, and the lifecycle sequence matches the in-process row.
- The leaked-host controls now first require the leaked host's own answer through the selected transport: 503 `operation.capacity_exceeded` over HTTP, and 200 with that code as a GraphQL error. They then trip `transport-rollback`. ShutdownVisibility now has 30 checks.
- The review approved in 1 round, and its suggestions were applied before merge. The exact-head W1 at `1c60bff` passed 1,818 checks, and both hosted workflows passed.

## Open
- The GraphQL sub-row has no `transport-order` control of its own, is not rerun under failure isolation, and has no late-listener control.
- Worker and other transports are not covered. Timing remains open. M0 is unchanged.
