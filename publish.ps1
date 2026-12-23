# Runs the checks, builds the WebAssembly version and copies it into a website.
#   ./publish.ps1 ../my-site/public/hairpin
param([Parameter(Mandatory)][string]$Target)
# Resolved before Set-Location, so a relative target means relative to where you are.
$Target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Target)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

if (-not ((dotnet --list-sdks) -match '^10\.')) {
    throw '.NET 10 SDK not found. Get it from https://dotnet.microsoft.com/download'
}

dotnet run --project Tests -c Release
if ($LASTEXITCODE) { throw 'Checks failed' }
dotnet publish Browser -c Release
if ($LASTEXITCODE) { throw 'Publish failed' }

# Only the framework folder is replaced, so files from an older runtime do not pile up.
New-Item -ItemType Directory -Force $Target | Out-Null
$framework = Join-Path $Target '_framework'
if (Test-Path $framework) { Remove-Item $framework -Recurse -Force }
Copy-Item Browser/bin/Release/net10.0/publish/wwwroot/_framework $Target -Recurse
Copy-Item Browser/wwwroot/worker.js $Target -Force

# The .NET runtime ships inside the build, so its licences travel with it.
$assets = Get-Content Browser/obj/project.assets.json -Raw | ConvertFrom-Json
$pack = $assets.project.frameworks.'net10.0'.downloadDependencies | Where-Object name -eq 'Microsoft.NETCore.App.Runtime.Mono.browser-wasm'
$version = $pack.version.Split(',')[0].TrimStart('[')
$runtime = Join-Path $assets.project.restore.packagesPath "microsoft.netcore.app.runtime.mono.browser-wasm/$version"
Copy-Item "$runtime/LICENSE.TXT", "$runtime/THIRD-PARTY-NOTICES.TXT" $Target -Force
Write-Host "Published to $Target"
