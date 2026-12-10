# 2026-12-11 #18 cold HTTP histogram build handoff

- Engine `279cf23f04d2fa07065b31c82fa197b208e705cd` adds two fresh-child rows to the existing Lane S executable. The first observes the real loopback HTTP adapter using one dispatcher and budget. Completion/point counts at the four stages are 0/0, 1/0, 2/1 and 3/2. The second omits overlap and must fail at `cold-overlap` after host cleanup.
- Locked fixture restore, Release fixture build and all 16 executable checks passed locally. The solution build and exact-head W1 verifier stopped at NuGet audit (NU1903, Microsoft.Bcl.Cryptography 10.0.2, GHSA-jhxf-6qff-p2jg). The build step preserves the required audit and dependency graph. Hosted gates on this revision remain pending.
- Scope is HTTP loopback and M0. GraphQL cold-start coverage, host-stop wiring, transport-backed recovery and timing remain open. No runtime or benchmark changes. Build evidence and exact commands are in the OpenBot run report.
