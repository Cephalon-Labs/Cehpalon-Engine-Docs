# 2026-12-11 #18 module recovery visibility over HTTP

## Facts
- Engine #84 (`a95eb47`) adds a transport-backed variant of the Lane S recovery row. The middle module of the plan (core, api, graphql) is a loopback HTTP host that serves the core module's budget and dispatcher, and the last activation faults.
- Rollback stops the HTTP host while the core budget is still open (`transport-order`), then the budget drains. A request to the stopped host gets no response (connection error only) and adds no completion or point.
- A fresh activation serves again. After lease disposal its host gives no response and its budget is closed. The 3 served requests leave exactly 3 success completions and 3 histogram points, and the lifecycle sequence matches the in-process row.
- There are 2 controls. A leaked first host answers with a 503 from the closed budget and trips `transport-rollback`. Draining the core before the host stops trips `transport-order`. ShutdownVisibility now has 28 checks.
- The review took 2 rounds. Round 1 found the order claimed but not asserted, the no-response check too broad, and cleanup on failure missing; all were fixed and then approved. The exact-head W1 at `535c22a` passed 1,816 checks, and both hosted workflows passed.

## Open
- GraphQL, Worker and other transports during recovery are not covered, and budget state is read by snapshot.
- Timing (Lane O qualifying run) remains open for #18 item 3. M0 is unchanged.
