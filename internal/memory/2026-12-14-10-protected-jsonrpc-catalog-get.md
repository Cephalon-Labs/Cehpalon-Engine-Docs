# 2026-12-14 #10 protected JSON-RPC catalog read

## Facts

- The [Small API guide](../../public/guides/experimental-small-api-cli.md) now documents opting in to the single authenticated method, reply behavior and the loopback fixture command. [ADR-0059](../adr/ADR-0059-protected-jsonrpc-catalog-get.md) links to this handoff. The [memory index](README.md) lists it.
- Run 101 QA round 2 used .NET SDK 11.0.100. Independently checked Windows evidence recorded 1,827/1,827 contract checks. Ubuntu 22.04.5 WSL2 recorded 1,824/1,824. Three Windows-only extended-path checks account for the difference. Both platforms recorded 16/16 JSON-RPC and 39/39 existing Small API checks.
- The first Ubuntu restore changed lockfile line endings. A clean copy repeated the build and generated-consumer checks. Run 97 STOP and QA round 1 BLOCKED are retained. The local Step 5 report identifies the exact source and evidence.

## Decisions and open work

- [Engine #10](https://github.com/Cephalon-Labs/Cehpalon-Engine/issues/10) has scoped local M0 evidence for the generated catalog-read fixture with synthetic authority and data. ADR-0059 remains Proposed. The existing Samples consumer proof covers an earlier Small API fixture. Evidence for this slice comes from the generated Engine fixture.
- See the [integration handoff](2026-12-15-small-api-integration.md) for subsequent checks. Wider protocol conformance, #9 integration, gRPC, SSE, streaming, live providers, benchmarks and production qualification remain open.
