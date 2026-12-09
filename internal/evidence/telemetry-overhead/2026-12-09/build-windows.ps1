# Builds the Lane O harness against an exact clean Engine checkout. Run from this folder.
param([Parameter(Mandatory)][string]$Engine, [Parameter(Mandatory)][string]$Artifacts)
$ErrorActionPreference = 'Stop'
$sdk = 'D:/Cephalon/.tools/dotnet11-ga/win-x64/dotnet.exe'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
if ((git -C $Engine status --porcelain) -ne $null) { throw 'The Engine checkout is not clean' }
git -C $Engine rev-parse HEAD | Out-File -Encoding ascii "$Artifacts-engine-head.txt"
$properties = @("-p:EngineSource=$Engine", '--artifacts-path', $Artifacts)
& $sdk restore LaneO.csproj --locked-mode --configfile "$Engine/NuGet.Config" @properties
if ($LASTEXITCODE -ne 0) { throw 'Locked restore failed' }
& $sdk build LaneO.csproj -c Release --no-restore -warnaserror @properties
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
