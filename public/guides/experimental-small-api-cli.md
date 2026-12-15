# Experimental Small API CLI profile

The source-checkout CLI can generate a fixture-backed protected HTTPS Small API using existing Core, Composition, generated typed gateways, tenant dispatch and HTTP/GraphQL adapters. It is an experimental local development profile with synthetic memberships and in-memory data. Real IdP/provider integration and production qualification remain separate.

```text
dotnet cehpalon.dll new --profile small-api --name MyApi --output <new-directory> --engine-root <Engine-checkout>
dotnet cehpalon.dll validate --profile small-api --config <generated-directory>/appsettings.json
```

If validation reports `CFG_SECTION`, follow the [configuration section guidance](experimental-portable-cli.md#fix-a-missing-configuration-section), then rerun the Small API validation command above.

The CLI writes a fixed set of files, including the [offline contract exporter](experimental-contract-export.md), performs no restore/build/install/network operation and preserves the no-overwrite/path safeguards of the [portable CLI](experimental-portable-cli.md). The source hashes describe the checkout at generation time. Use trusted source/output parents and inherited SDK/MSBuild policy. The default profile remains `portable-request-reply` when `--profile` is omitted.

The emitted Web project has API-only configuration by default. `appsettings.graphql.json` enables API+GraphQL, `appsettings.graphql-only.json` enables only GraphQL and `appsettings.off.json` disables all entrypoints. Configuration compiles before activation. Unsupported Worker/database/cache/broker/AI/retrieval selections reject before host work. Disabled GraphQL skips vendor service registration and endpoint mapping; its packages may still exist on disk. All-off creates no host/store/listener and reads no credential files.

Build `Consumer.csproj` deliberately with the pinned SDK. The following commands run the standard fixture or serve the application with caller-provided credentials.

```text
dotnet PortableConsumer.MyApi.dll --self-test --output <new-result.json>
dotnet PortableConsumer.MyApi.dll --serve --config appsettings.json --certificate <server.pfx> --public-key <RSA-public.pem> --ready <new-ready.json>
```

Self-test creates temporary localhost TLS/JWT fixtures and sends real HTTPS requests. Serve requires your certificate/private key in PFX and an RSA public PEM, with PFX password supplied through `CEHPALON_TLS_PASSWORD`. It binds loopback on an assigned port and publishes a new readiness file without credentials. It does not implicitly generate a serving identity or issue client tokens. Type `stop` then Enter, or use Ctrl+C, to await owned cleanup. All-off skips credential access; failed readiness publication cleans up an already-started host and reports its actual counters.

JWT must match the documented fixture issuer/audience, RS256 signature, access-token type, lifetime and unambiguous claims. The fresh membership fixture grants Alice only tenant-a and Bob only tenant-b; identical resource IDs are isolated. Request headers and tenant DTO fields never grant authority. Replace these fixture authority/data implementations with properly qualified sources before using protected business data; do not loosen signature validation to make a demo request work.

## Experimental JSON-RPC catalog read

In a generated Small API configuration with the host enabled, set `Cehpalon.Modules.jsonrpc.Enabled` to `true`, then start the app with that configuration. The module is off by default. When enabled it exposes authenticated `POST /jsonrpc` with the single case-sensitive method `catalog.get`. Send one UTF-8 `application/json` request object up to 16 KiB. Use named parameters with a tenant string and a positive integer item ID.

```json
{"jsonrpc":"2.0","method":"catalog.get","params":{"tenant":"tenant-a","id":7},"id":"request-1"}
```

Use the existing JWT authentication and tenant authorization rules. The tenant parameter selects the resource to check. For an RPC reply, inspect `result` or `error` even when HTTP returns 200. The reply preserves a string, number or explicit null request ID. A valid request envelope without an ID is a notification and returns empty HTTP 204 if the request reaches RPC handling and completes. Authentication and HTTP request rejections retain their HTTP behavior. Batches are unsupported.

The public RPC codes for operation outcomes are `-32001` for a cooperative deadline, `-32002` for access denial, `-32003` for temporary capacity exhaustion, and `-32603` for an unexpected failure. The adapter sends fixed messages without internal details. Caller cancellation takes precedence over the operation deadline.

Run the generated loopback fixture with `dotnet PortableConsumer.MyApi.dll --self-test-jsonrpc --output <new-report.json>`. This check covers the experimental catalog read using synthetic authority and data. See [ADR-0059](../../internal/adr/ADR-0059-protected-jsonrpc-catalog-get.md) for the full error mapping and scope.

The [generated consumer proof](https://github.com/Cephalon-Labs/Cehpalon-Engine-Samples/tree/7c891e3e51a651eb3eaa2d86bfdd81a678e4f9cf/tooling-small-api) covers tenant and disabled-module cases on the Engine #90 revision. For JSON-RPC, use the generated fixture above and the [integration results](../../internal/memory/2026-12-15-small-api-integration.md).

This profile remains M0. Full transport-schema generation, tooling performance, packaging, global-tool installation, AOT, trimming and production readiness require separate evidence. The .NET 11 compatibility task #3 closed on 2026-11-23.
