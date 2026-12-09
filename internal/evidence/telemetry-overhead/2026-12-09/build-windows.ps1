# Builds the Lane O harness against an exact clean Engine checkout. Run from this folder.
param([Parameter(Mandatory)][string]$Engine, [Parameter(Mandatory)][string]$Artifacts)
$ErrorActionPreference = 'Stop'
$sdk = 'D:/Cephalon/.tools/dotnet11-ga/win-x64/dotnet.exe'
$expected = '66aa6bf2da4fd8fc9f0693b8bc932681dc2438d9'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
if ($null -ne (git -C $Engine status --porcelain)) { throw 'The Engine checkout is not clean' }
if ((git -C $Engine rev-parse HEAD) -ne $expected) { throw "The Engine checkout is not $expected" }
if ((& $sdk --version) -ne '11.0.100') { throw 'The SDK is not 11.0.100' }
$properties = @("-p:EngineSource=$Engine", '--artifacts-path', $Artifacts)
& $sdk restore LaneO.csproj --locked-mode --configfile "$Engine/NuGet.Config" @properties
if ($LASTEXITCODE -ne 0) { throw 'Locked restore failed' }
& $sdk build LaneO.csproj -c Release --no-restore -warnaserror @properties
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
