# Current .NET 11 GA source builds

Microsoft released [.NET 11 GA](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) on 2026-11-10: SDK **11.0.100**, .NET and ASP.NET Core **11.0.0**. Current Engine and Samples root `global.json` select that exact SDK, disable roll-forward and disallow prerelease SDKs. JwtBearer and generated Small API projects select **11.0.0**. Use the repository NuGet configuration and locked restore; other provider/package versions have their own compatibility boundaries.

The source-checkout CLI validates the Engine SDK policy before scaffolding. It rejects RC pins, prerelease opt-in or missing prerelease policy, and altered roll-forward policy. Actual generated applications still use Core/Composition and operation code generation. Disabled modules and tenant checks follow the experimental profile guides. Record the runtime patch used for each run separately from the SDK version.

## Restore JWT consumers

Each application resolves its own dependency graph. Small API and Security API reference `Microsoft.Bcl.Cryptography` 10.0.16 directly. Audit Outbox inherits that dependency through Security API. The updated Small API template emits the same direct reference because generated consumers disable central package management.

For an existing generated project that reports NU1903 for version 10.0.2, see the [security advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg). Updating an Engine checkout leaves previously generated projects untouched. In the affected application, add the following reference beside JwtBearer inside the project’s `ItemGroup`.

```xml
<PackageReference Include="Microsoft.Bcl.Cryptography" Version="[10.0.16]" />
```

Run the following in the generated project directory. Keep audit enabled and review the lockfile change before accepting it.

```powershell
dotnet restore Consumer.csproj --configfile NuGet.Config
dotnet restore Consumer.csproj --locked-mode --configfile NuGet.Config
dotnet build Consumer.csproj -c Release --no-restore -warnaserror
```

In `packages.lock.json`, check the `resolved` field under `dependencies.net11.0` for `Microsoft.Bcl.Cryptography`. A lower minimum version listed inside another dependency can still be present. Review the deployment runtime separately.

## Verification and historical results

Use the documented verifier scripts with an explicit GA `--dotnet` path. The current protected Small API consumer records the exact GA Engine revision in `small-api/engine-lock.json`. Security and transaction/outbox consumers retain explicit fresh-tenant authorization; the upgrade does not add authority to caller metadata or enable optional features by default.

Historical portable/tenant/tooling profile locks, dated measurements, frozen source and trace collectors retain their original RC SDK/runtime. Replay them from their recorded original source revision with that private RC SDK. The current root GA selection does not make old RC CoreCLR offsets, GC event mappings or timing results valid on GA. A new GA trace requires separately verified binary/source maps and capture controls. Original benchmark workloads and acceptance criteria remain unchanged; this migration establishes functional regression evidence only.

Local Windows build 26300 is outside the versions listed in the checked Microsoft support table. Windows loopback PostgreSQL proofs use a WSL container; they do not establish native Windows database qualification. Hosted no-server SDK smoke, real provider fixtures, production acceptance and the full supported-host gate remain distinct. #3 (.NET 11 GA SDK/provider compatibility) closed on 2026-11-23; it does not qualify Engine components, provider adapters or production use, and all features remain M0.
