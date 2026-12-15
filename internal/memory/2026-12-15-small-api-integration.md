# 15 December 2026 · Small API and configuration guidance

The owner requested integration of outstanding branches into main. [Engine #91](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/91) brought [#89](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/89) and [#88](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/88) together at `9962820255fb5865b8f23976a55de4a374ba803a`. The merge retained the shared cryptography version and strict project and policy checks from [#90](https://github.com/Cephalon-Labs/Cehpalon-Engine/pull/90).

- [#10](../../tasks/10.md) now has a generated, opt-in [JSON-RPC catalog read](../../public/guides/experimental-small-api-cli.md). The fixture uses the existing tenant dispatch boundary. The default configuration leaves JSON-RPC off.
- [#20](../../tasks/20.md) now explains the exact top-level configuration key for `CFG_SECTION`. The [portable CLI guide](../../public/guides/experimental-portable-cli.md#fix-a-missing-configuration-section) covers both profiles.

## Evidence

Windows x64, SDK 11.0.100, runtime 11.0.1. A clean checkout passed 1,843 checks in the W1 suite. The manifest is in `.local/miw1/manifest.json`. A fresh Small API scaffold produced sixteen files. The initial restore selected Microsoft.Bcl.Cryptography 10.0.16. Locked restore retained the same lockfile hash and the Release build passed with warnings treated as errors.

Run the generated application from a fresh directory after building it as described in the Small API guide. The integrated local run used the name `MyApi` and saved the reports under `.local/merge-proof` in the Engine checkout.

| Command | Passed |
| --- | ---: |
| `dotnet bin/Release/net11.0/PortableConsumer.MyApi.dll --self-test-jsonrpc --output ../self-test-jsonrpc.json` | 16 |
| `dotnet bin/Release/net11.0/PortableConsumer.MyApi.dll --self-test --output ../self-test.json` | 39 |

The combined PR passed [portable contracts](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49512801251) and [SDK and driver smoke checks](https://github.com/Cephalon-Labs/Cehpalon-Engine/actions/runs/49512801370) on Windows and Ubuntu. The native provider job requires a separate dispatch. Samples continues to verify its pinned Engine #90 revision.

## Remaining work

The fixture uses synthetic authority and loopback HTTPS. [ADR-0059](../adr/ADR-0059-protected-jsonrpc-catalog-get.md) remains proposed. Runtime maturity stays at M0. Keep #9 integration, wider adapter conformance, gRPC, SSE, streaming, real providers and benchmarks open. Actual person-hours remain unknown.
