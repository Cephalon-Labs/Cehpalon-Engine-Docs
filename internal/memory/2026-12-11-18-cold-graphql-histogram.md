# 2026-12-11 #18 cold GraphQL dispatch histogram coverage

## Facts
- Engine #83 (`2ceff3c`) extends the ShutdownVisibility cold-start probe from HTTP to single-field GraphQL documents. It uses the same fixture, listener and gates as the HTTP probe; only the request and the exact body check differ.
- While the first publication of the Core dispatch histogram is held, a second GraphQL field returns its exact body with 1 completion and 0 points. After release the counts are 2/1, and a third field gives 3/2, the same as HTTP. The control without the overlap fails only at `cold-overlap`.
- The independent review approved in 1 round, leaving cosmetic nits only. The exact-head W1 at `f164261` passed 1,813 checks, and both hosted workflows passed.

## Open
- Multi-field documents and other transports are not covered.
- Transport-backed recovery and timing remain open for #18 item 3. M0 is unchanged.
