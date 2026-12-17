<#
.SYNOPSIS
    Starts NovelForgeEngine.API in Development mode on a temporary local port,
    fetches /openapi/v1.json, writes it to docs/openapi.json, and stops the server.

.PARAMETER OutputPath
    Destination file path. Defaults to '<repoRoot>\docs\openapi.json'.

.PARAMETER Port
    Temporary localhost port to bind during export. Defaults to 5197.

.PARAMETER NoBuild
    Skip building NovelForgeEngine.API before launching.
#>
[CmdletBinding()]
param(
    [string]$OutputPath,
    [int]$Port = 5197,
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$apiProj = Join-Path $repoRoot 'src\NovelForgeEngine.API\NovelForgeEngine.API.csproj'
$apiDll = Join-Path $repoRoot 'src\NovelForgeEngine.API\bin\Release\net11.0\NovelForgeEngine.API.dll'

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $repoRoot 'docs\openapi.json'
}
$OutputPath = [System.IO.Path]::GetFullPath($OutputPath)

if (-not $NoBuild -or -not (Test-Path $apiDll)) {
    Write-Host 'Building NovelForgeEngine.API (Release)...' -ForegroundColor Cyan
    dotnet build $apiProj -c Release -warnaserror
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Add-Type -AssemblyName System.Net.Http
$client = New-Object System.Net.Http.HttpClient

$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = 'dotnet'
$psi.Arguments = "`"$apiDll`""
$psi.WorkingDirectory = $repoRoot
$psi.UseShellExecute = $false
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
$psi.EnvironmentVariables['ASPNETCORE_URLS'] = "http://127.0.0.1:$Port"

$proc = $null
try {
    Write-Host "Starting NovelForgeEngine.API (Development) on http://127.0.0.1:$Port..." -ForegroundColor Cyan
    $proc = [System.Diagnostics.Process]::Start($psi)

    $ready = $false
    for ($i = 0; $i -lt 50; $i++) {
        try {
            $resp = $client.GetAsync("http://127.0.0.1:$Port/api/health").GetAwaiter().GetResult()
            if ($resp.IsSuccessStatusCode) {
                $ready = $true
                break
            }
        }
        catch {
            Start-Sleep -Milliseconds 200
        }
    }

    if (-not $ready) {
        throw "NovelForgeEngine.API failed to respond on http://127.0.0.1:$Port/api/health"
    }

    $openapiJson = $client.GetStringAsync("http://127.0.0.1:$Port/openapi/v1.json").GetAwaiter().GetResult()
    $destDir = Split-Path -Parent $OutputPath
    if (-not (Test-Path $destDir)) {
        New-Item -ItemType Directory -Path $destDir -Force | Out-Null
    }

    [System.IO.File]::WriteAllText($OutputPath, $openapiJson, (New-Object System.Text.UTF8Encoding($false)))
    $bytes = (Get-Item $OutputPath).Length
    Write-Host "Exported OpenAPI spec -> $OutputPath ($bytes bytes)" -ForegroundColor Green
}
finally {
    if ($proc -and -not $proc.HasExited) {
        $proc.Kill()
        $proc.WaitForExit()
    }
    $client.Dispose()
}
