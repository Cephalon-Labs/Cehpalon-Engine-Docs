# ADR-0057 Lane O telemetry overhead: attempt 1 (non-qualifying)

Attempt 1 is a **non-qualifying local observation**. It ran on a developer desktop, not a reference host, so nothing here clears an ADR-0057 budget, #18 item 3, #3 or any production gate. It does not support a performance claim, and maturity stays M0.

It ran the [declared protocol](../evidence/telemetry-overhead/2026-12-09/PROTOCOL.md) (Docs #31, `8e2808c`) exactly once, from 2026-12-09 02:58:53 to 05:40:22 UTC.
- **Outcome:** valid. Every response was validated, every completeness and arm-proof check held, and the binaries did not change. Under the attempt policy there is no attempt 2.
- **Provenance:** the [manifest](../evidence/telemetry-overhead/2026-12-09/attempt-1/manifest.json) records Engine `66aa6bf` (clean checkout), SDK 11.0.100, and source hashes equal to the merged protocol files. Raw stdout and stderr for every harness process are in [attempt-1](../evidence/telemetry-overhead/2026-12-09/attempt-1/). The controller writes nothing to stdout on a valid run, so `controller.log` is 0 bytes. The controller's stderr was not captured separately.
- **Concurrent work:** no Engine or Docs PR was opened or merged in the window. Local activity by other agent sessions was not instrumented, so whether the host was free of competing workload is **unverified**.

Engine `main` has moved on since then. For example, Engine #76 added a cold-start histogram overlap check. These figures describe `66aa6bf` only.

## L1, component (5 rounds, stable)

Values are medians across rounds, with the full range in brackets.

| Arm | ns per dispatch | B per dispatch | CV of ns |
| --- | --- | --- | --- |
| Off | 63.7 | 104 | 0.031 |
| Callback | 254.3 | 248 | 0.014 |
| On | 287.5 | 248 | 0.018 |

- **On minus Off:** +224.0 ns [216.9, 231.2] and +144 B [144, 144] per dispatch, plus 11.2 extra gen 0 collections per million dispatches.
- **Callback minus Off:** +193.1 ns [187.8, 196.4] and +144 B.

So most of the L1 cost is the completion callback and its record projection. The aggregating listener adds about 31 ns by paired deltas (223.95 − 193.08), or 33 ns by arm medians. Against the proposed L1 budgets (at most 250 ns and 256 B), the observed distance is about 26 ns and 112 B under. On this host that distance clears nothing.

## L2 HTTP and L3 GraphQL (5 pairs per rate)

Values are On minus Off medians across pairs, with the full range in brackets. CV is the coefficient of variation per arm.

| Layer and rate | p50 µs | p99 µs | p99 % | Server B per request | Stable? |
| --- | --- | --- | --- | --- | --- |
| L2, 1,000/s | +10 [4, 23] | +16 [-9, 48] | +3.27 [-1.71, 10.81] | +1,424 [1,423, 1,426] | yes |
| L2, 2,000/s | +13 [6, 24] | -114 [-332, 80] | -16.45 [-35.55, 16.26] | +1,425 [1,424, 1,426] | **no** (Off p99 CV 0.24) |
| L3, 1,000/s | +6 [-13, 8] | -51 [-86, 40] | -9.39 [-14.60, 8.33] | +2,086 [2,055, 2,255] | yes |
| L3, 2,000/s | +4 [-28, 9] | -52 [-133, 9] | -9.35 [-21.42, 1.81] | +2,089 [2,088, 2,090] | yes |

Reading these results:

- **Allocation and GC are consistent.** The On arm allocates about 1.42 KB more per HTTP request, and about 1.04 KB more per GraphQL field (2.09 KB per two-field request). The L2 and L3 2,000/s ranges are within a few bytes; L3 at 1,000/s spans 2,055 to 2,255 B. These figures cover the whole server process: the hosting activity, the propagator, the completion record, the ring sink and the arm-proof counters. They are not the Engine telemetry contract's cost alone.
- **GC changes over each 180 s window.** On minus Off medians, with ranges:

  | Layer and rate | Gen 0 | Gen 1 | Gen 2 |
  | --- | --- | --- | --- |
  | L2, 1,000/s | +714 [344, 842] | +213 [208, 214] | +4 [4, 5] |
  | L2, 2,000/s | +1,699 [1,142, 1,894] | +424 [412, 434] | +9 [8, 12] |
  | L3, 1,000/s | −438 [−574, −65] | +91 [89, 92] | +8 [8, 8] |
  | L3, 2,000/s | −628 [−752, −269] | +184 [181, 186] | +17 [16, 17] |

  Off runs 0 or 1 gen 1 collections. The gen 1 and gen 2 increases fit the declared harness cost, the ring sink keeping up to 65,536 live records, so they are attributed to the harness retention, not to the Engine contract alone. On L3 the On arm also runs fewer gen 0 collections. The two arms collect garbage differently, and that can move tail latency either way.
- **p99 deltas are inconsistent in sign and not attributable.** 13 of 20 pairs have a negative p99 delta (On faster than Off). Off p99 at L2 2,000/s has a CV of 0.24, so that series is unstable under the declared 15% rule. Telemetry is not expected to make requests faster, but the different GC patterns mean that cannot be ruled out. These deltas are not attributed to telemetry. The maximum scheduler lag (up to about 27 ms) is large in both arms and its On minus Off deltas cross zero, so it is context, not proof of host contamination.
- **p50** moves by +4 to +13 µs on the median, with ranges that cross zero on L3.
- **Server CPU per request** ranges widely across pairs (for example L2 at 2,000/s: +24.5 µs [-42.7, 165.0]), so the medians carry little weight.
- **Throughput** was within 0.0003% of the offered rate in every run. As declared, it is bounded by construction and cannot test the -3% budget.
- **Distance from the p99 budget (+5%):**
  - The only stable series with a positive median, L2 at 1,000/s, is +3.27%, which is 1.73 points under the budget. One of its five pairs exceeded the budget (+10.81%).
  - Single pairs also exceeded +5% at L2 at 2,000/s (+16.26%, an unstable series) and L3 at 1,000/s (+8.33%).
  - The other medians are negative.

  On this host the p99 distance is not attributable to telemetry, and it clears nothing.

## What this does not show

This observation does not cover:
- a reference host;
- exporters, the OpenTelemetry SDK, collectors or sampling;
- network or backend cost;
- tenant authority, since the bridge uses the plain Core dispatcher;
- the trusted-peer arm, which is deferred;
- Worker and broker carriers;
- saturation throughput;
- any comparison with another framework or host.

[ADR-0057](../adr/ADR-0057-telemetry-overhead-and-shutdown-visibility-gates.md) · [Protocol](../evidence/telemetry-overhead/2026-12-09/PROTOCOL.md) · [Delivery and maturity](../standards/delivery-and-maturity.md)
