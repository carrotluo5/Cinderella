$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

Write-Host '[build] Check LauncherKit submodule state...'
& (Join-Path $root 'shared\launcher-kit\scripts\check-kit-sync.ps1') -RepoRoot $root -SkipFetch
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '[build] Frontend tests and build...'
Push-Location (Join-Path $root 'frontend')
try {
    npm.cmd test
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    npm.cmd run build
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
} finally {
    Pop-Location
}

Write-Host '[build] Verify zero backdrop-blur/backdrop-filter in frontend/src...'
& (Join-Path $root 'shared\launcher-kit\scripts\check-no-backdrop-filter.ps1') -Paths (Join-Path $root 'frontend\src')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$outDir = Join-Path $root 'Cinderella\'
$outExe = Join-Path $outDir 'Cinderella.exe'
if (Get-Process -Name Cinderella -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $outExe }) {
    throw "$outExe is in use. Close the test build before rebuilding."
}
Write-Host '[build] Build Cinderella.sln (Release x64 -> Cinderella)...'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
dotnet build (Join-Path $root 'Cinderella.sln') -c Release -p:Platform=x64 "-p:CinderellaOutputPath=$outDir"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host '[build] Run Cinderella.Core.Tests...'
dotnet test (Join-Path $root 'src\Cinderella.Core.Tests\Cinderella.Core.Tests.csproj') -c Release -p:Platform=x64 --no-build
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$hostBin = Join-Path $root 'src\Cinderella.Host\bin'
if (Test-Path -LiteralPath $hostBin) {
    Write-Error "Unexpected build directory left behind: $hostBin"
    exit 1
}

Write-Host "[build] Done. Executable: $(Join-Path $outDir 'Cinderella.exe')"
