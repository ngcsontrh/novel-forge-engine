<#
.SYNOPSIS
    Runs the full local verification harness for NovelForge Engine:
    1. Clean Release build + Desktop Debug build (enforces latest-recommended Roslyn analyzers & code style)
    2. xUnit v3 test suites (AI, CLI, Desktop)
    3. NativeAOT publish checks for API and CLI (verifies zero trim/AOT warnings)
#>
[CmdletBinding()]
param(
    [switch]$SkipAot
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

try {
    Write-Host "`n[1/3] Building solution (Release) & Desktop (Debug) with Roslyn analyzers..." -ForegroundColor Cyan
    dotnet build NovelForgeEngine.slnx -c Release --no-incremental -warnaserror
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet build src/NovelForgeEngine.Desktop/NovelForgeEngine.Desktop.csproj -c Debug --no-incremental -warnaserror
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    Write-Host "`n[2/3] Running xUnit v3 test suites..." -ForegroundColor Cyan
    dotnet test --project tests/NovelForgeEngine.AI.Tests/NovelForgeEngine.AI.Tests.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet test --project tests/NovelForgeEngine.Cli.Tests/NovelForgeEngine.Cli.Tests.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet test --project tests/NovelForgeEngine.Desktop.Tests/NovelForgeEngine.Desktop.Tests.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    dotnet test --project tests/NovelForgeEngine.Updater.Tests/NovelForgeEngine.Updater.Tests.csproj -c Release --no-build
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    if (-not $SkipAot) {
        Write-Host "`n[3/3] Verifying NativeAOT publish (API, CLI & Updater)..." -ForegroundColor Cyan
        $aotOut = Join-Path ([System.IO.Path]::GetTempPath()) "novelforge-aot-check"
        if (Test-Path $aotOut) { Remove-Item -Recurse -Force $aotOut }
        dotnet publish src/NovelForgeEngine.API/NovelForgeEngine.API.csproj -c Release -o $aotOut -warnaserror
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Remove-Item -Recurse -Force $aotOut

        $cliAotOut = Join-Path ([System.IO.Path]::GetTempPath()) "novelforge-cli-aot-check"
        if (Test-Path $cliAotOut) { Remove-Item -Recurse -Force $cliAotOut }
        dotnet publish src/NovelForgeEngine.Cli/NovelForgeEngine.Cli.csproj -c Release -o $cliAotOut -warnaserror
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Remove-Item -Recurse -Force $cliAotOut

        $updaterAotOut = Join-Path ([System.IO.Path]::GetTempPath()) "novelforge-updater-aot-check"
        if (Test-Path $updaterAotOut) { Remove-Item -Recurse -Force $updaterAotOut }
        dotnet publish src/NovelForgeEngine.Updater/NovelForgeEngine.Updater.csproj -c Release -o $updaterAotOut -warnaserror
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Remove-Item -Recurse -Force $updaterAotOut
    }

    Write-Host "`nAll verification checks passed!" -ForegroundColor Green
}
finally {
    Pop-Location
}
