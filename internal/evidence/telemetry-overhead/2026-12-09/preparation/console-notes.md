# Preparation console notes (not observations)

These harness checks ran before PROTOCOL.md was declared. Their printed values were not saved to files, so they are
transcribed here. They are preparation output, not Lane O observations, and nothing in this folder may be reported
as a timing result.

1. L1 smoke at 1,000 warmup and 2 × 5,000 dispatches per arm, affinity 3F, before pinning at creation: all three arms
   valid; Off 0 completions and 0 points, Callback 11,001 completions, On 11,001 completions and 11,001 points, 0 drops.
2. smoke-1796783728: L2 On at 1,000/s recorded 14,993 points for 15,000 dispatches. Core's lazy histogram publication
   raced the first concurrent dispatches (the Lane S finding). Before smoke2, the server gained one priming dispatch, and
   the controller began pinning each child at creation. In smoke1 the children report 8 processors, inherited from the
   controller's mask; from smoke2 on they report the mask they were given.
3. smoke2-1796783807: L2 Off at 4,000/s was invalid (35,888 requests over the 1,024 outstanding limit; the load
   generator's scheduler lagged by up to 2.6 s). Pinning was already in place.
4. Two printed-only capacity probes, L2 Off, 3 s warmup and 5 s measure, 64 connections: at 2,000/s all 10,000
   valid, load-generator CPU about 14.4 s; at 4,000/s all 20,000 valid, load-generator CPU about 15.1 s. The rates were
   then fixed at 1,000/s and 2,000/s, well under the observed load-generator capacity.
5. smoke3-1796783930: L3 Off at 2,000/s was invalid (419 requests over the 1,024 limit during a stall). The limit was
   raised to 4,096, the budget capacity to 8,192, and every child now runs at High priority.
6. smoke4-1796784073: all layers and both rates valid with 1 round or pair and 5 s + 10 s phases. That binary already
   set High priority but predates the `priority` field in the environment row, so smoke4 does not validate the
   declared harness.
7. After the independent review, the harness gained runtime arm proofs (propagator, hosting activities and
   remote-parent counts), a manifest, an attempt policy, failure reasons and process watchdogs.
   smoke5-1796784793 ran that final source (built with `build-windows.ps1`) on every layer and both rates: valid,
   priority High, and the arm proofs held. smoke5's manifest hashes `PROTOCOL.md` as it stood before the review fixes
   to the text; the harness source has not changed since.
