<#
.SYNOPSIS
    Runs the full local verification harness for NovelForge Engine:
    1. Clean Release build (enforces latest-recommended Roslyn analyzers & code style via Directory.Build.props)
    2. xUnit v3 test suite
    3. NativeAOT publish check (verifies zero trim/AOT warnings)
#>
[CmdletBinding()]
param(
    [switch]$SkipAot,
    [string]$Backend = 'cpu'
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    Write-Host "`n[1/3] Building solution (Release + Roslyn analyzers, backend=$Backend)..." -ForegroundColor Cyan
    dotnet build NovelForgeEngine.slnx -c Release --no-incremental -p:OnnxRuntimeBackend=$Backend -warnaserror
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host "`n[2/3] Running xUnit v3 test suite..." -ForegroundColor Cyan
    dotnet test --project tests/NovelForgeEngine.AI.Tests/NovelForgeEngine.AI.Tests.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    if (-not $SkipAot) {
        Write-Host "`n[3/3] Verifying NativeAOT publish (backend=$Backend)..." -ForegroundColor Cyan
        $aotOut = Join-Path ([System.IO.Path]::GetTempPath()) "novelforge-aot-check"
        if (Test-Path $aotOut) { Remove-Item -Recurse -Force $aotOut }
        dotnet publish src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -c Release -p:OnnxRuntimeBackend=$Backend -o $aotOut -warnaserror
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Remove-Item -Recurse -Force $aotOut
    }

    Write-Host "`nAll verification checks passed!" -ForegroundColor Green
}
finally {
    Pop-Location
}
