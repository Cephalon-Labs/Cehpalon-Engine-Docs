# 2026-12-08 #18 adapter sentinel leak checks

- Request: after Engine #72, the user asked to keep going on a long run ("ต่อเลย
  ยาวๆไป"). This slice takes the draft contract's proposed synthetic-sentinel
  check on successful, rejected, canceled and faulted paths, for Engine-owned
  adapter outputs only.
- Delivery: Engine #74 (`b55bdbd`) is test-only and adds one Http and one
  GraphQL check.
  - Host: Kestrel loopback, a real Core dispatcher, the completion-log
    projection with IDs permitted, `LocalRootIngressPropagator`, a recorded
    hosting activity, and a `MeterListener` on `Cehpalon.Engine*` meters
    (double, long and int).
  - Sentinels: body or variable values, query string, a custom header,
    `X-Forwarded-For` (Http only), a cookie, `tracestate`, `baggage`, caller
    trace and span IDs, and the fixture principal. A receipt middleware proves
    that all nine requests carried them.
  - Paths: success, failure, fault, validation, malformed, 415, 413 with a
    declared length and 413 chunked, and client abort. The validator and fault
    messages copy request input, so those paths can show a leak.
- Result: no response, projected log field or Engine metric tag carries a
  sentinel, the caller's IDs or the operation ID. Completions carry local trace
  IDs, and each outcome appears in the dispatch histogram. Log and metric scans
  are regression guards over fixed vocabularies; local trace IDs are the live
  assertion.
- Review: REQUEST CHANGES (10 findings) on `dcfa033`; all fixed in `8e8b3ee`,
  then APPROVE, and a wording nit was applied in `ff3af71`. Exact-head W1 passed
  (1,784), and both hosted workflows passed.
- Not covered: hosting's activity tags, ASP.NET logging, exporters and buffers
  (none exist), and the anonymous 401 path over the wire. Handler-authored
  failures with non-reserved codes reach clients as written, by design.
  Windows only, M0.
- Next #18 candidates: overhead and shutdown visibility, which need benchmark
  gates. Other open issues need capabilities, providers or decisions.
