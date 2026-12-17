<#
.SYNOPSIS
    Downloads prebuilt ONNX model weights from Hugging Face (https://huggingface.co/ngcsontrh)
    into the local models/ directory without requiring Python.

.PARAMETER Model
    Model preset ('hachimi60' or 'hachimi40') or a full Hugging Face repo ID
    (e.g. 'ngcsontrh/HachimiMT-60-QT-ONNX'). Defaults to 'hachimi60'.

.PARAMETER Dtype
    Model precision subfolder to download: 'fp32' or 'int8'. Defaults to 'fp32'.

.PARAMETER Revision
    Hugging Face branch, tag, or commit hash. Defaults to 'main'.

.PARAMETER OutputDir
    Local destination directory.
    Defaults to '<repoRoot>\models\<RepoName>\<dtype>'.

.PARAMETER HfToken
    Optional Hugging Face access token (falls back to $env:HF_TOKEN).

.PARAMETER Force
    Re-download files even if they already exist locally.

.EXAMPLE
    .\scripts\download-model.ps1
    Downloads ngcsontrh/HachimiMT-60-QT-ONNX (fp32) to models\HachimiMT-60-QT-ONNX\fp32.

.EXAMPLE
    .\scripts\download-model.ps1 -Model hachimi40 -Dtype fp32
    Downloads ngcsontrh/HachimiMT-40-QT-ONNX (fp32) to models\HachimiMT-40-QT-ONNX\fp32.
#>
[CmdletBinding()]
param(
    [Alias('RepoId')]
    [string]$Model = 'hachimi60',
    [ValidateSet('fp32', 'int8')]
    [string]$Dtype = 'fp32',
    [string]$Revision = 'main',
    [string]$OutputDir,
    [string]$HfToken,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot

$presetMap = @{
    'hachimi60' = 'ngcsontrh/HachimiMT-60-QT-ONNX'
    'hachimi40' = 'ngcsontrh/HachimiMT-40-QT-ONNX'
}

$modelKey = $Model.ToLowerInvariant()
$repoId = if ($presetMap.ContainsKey($modelKey)) { $presetMap[$modelKey] } else { $Model }
$repoName = ($repoId -split '/')[-1]

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path (Join-Path (Join-Path $repoRoot 'models') $repoName) $Dtype
}
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)

$token = if (-not [string]::IsNullOrWhiteSpace($HfToken)) { $HfToken } else { $env:HF_TOKEN }

$requiredFiles = @(
    'encoder_model.onnx',
    'decoder_model.onnx',
    'decoder_with_past_model.onnx',
    'config.json',
    'vocab.json',
    'source.spm',
    'target.spm'
)

Add-Type -AssemblyName System.Net.Http

$handler = New-Object System.Net.Http.HttpClientHandler
$handler.AllowAutoRedirect = $true
$httpClient = New-Object System.Net.Http.HttpClient($handler)
$httpClient.Timeout = [System.TimeSpan]::FromMinutes(30)
$httpClient.DefaultRequestHeaders.UserAgent.ParseAdd('NovelForgeEngine-Downloader/1.0')
if (-not [string]::IsNullOrWhiteSpace($token)) {
    $httpClient.DefaultRequestHeaders.Authorization =
        New-Object System.Net.Http.Headers.AuthenticationHeaderValue('Bearer', $token)
}

function Download-FileStream {
    param(
        [Parameter(Mandatory = $true)][System.Net.Http.HttpClient]$Client,
        [Parameter(Mandatory = $true)][string]$Url,
        [Parameter(Mandatory = $true)][string]$Destination,
        [string]$DisplayName
    )

    $tempFile = "$Destination.part"
    if (Test-Path $tempFile) {
        Remove-Item -Path $tempFile -Force
    }

    $response = $Client.GetAsync(
        $Url,
        [System.Net.Http.HttpCompletionOption]::ResponseHeadersRead
    ).GetAwaiter().GetResult()

    try {
        if (-not $response.IsSuccessStatusCode) {
            throw "HTTP $([int]$response.StatusCode) ($($response.ReasonPhrase)) downloading $Url"
        }

        $totalBytes = $response.Content.Headers.ContentLength
        $inStream = $response.Content.ReadAsStreamAsync().GetAwaiter().GetResult()
        $outStream = [System.IO.File]::Create($tempFile)
        try {
            $buffer = New-Object byte[] 65536
            [long]$downloaded = 0
            $lastReport = [System.Diagnostics.Stopwatch]::StartNew()

            while (($read = $inStream.Read($buffer, 0, $buffer.Length)) -gt 0) {
                $outStream.Write($buffer, 0, $read)
                $downloaded += $read

                if ($totalBytes -and $totalBytes -gt 0 -and $lastReport.ElapsedMilliseconds -ge 250) {
                    $pct = [int]([math]::Min(100, ($downloaded * 100.0) / $totalBytes))
                    $dlMb = [math]::Round($downloaded / 1MB, 1)
                    $totMb = [math]::Round($totalBytes / 1MB, 1)
                    Write-Progress -Activity "Downloading $DisplayName" -Status "$dlMb MB / $totMb MB ($pct%)" -PercentComplete $pct
                    $lastReport.Restart()
                }
            }
            Write-Progress -Activity "Downloading $DisplayName" -Completed
        }
        finally {
            $outStream.Dispose()
            $inStream.Dispose()
        }

        Move-Item -Path $tempFile -Destination $Destination -Force
    }
    catch {
        if (Test-Path $tempFile) {
            Remove-Item -Path $tempFile -Force -ErrorAction SilentlyContinue
        }
        throw
    }
    finally {
        $response.Dispose()
    }
}

try {
    Write-Host "Repository : https://huggingface.co/$repoId (revision: $Revision)" -ForegroundColor Cyan
    Write-Host "Variant    : $Dtype" -ForegroundColor Cyan
    Write-Host "Target Dir : $OutputDir`n" -ForegroundColor Cyan

    $treeUrl = "https://huggingface.co/api/models/$repoId/tree/$Revision/$Dtype"
    Write-Host "[1/2] Fetching file list from Hugging Face..." -ForegroundColor Cyan

    $treeResponse = $httpClient.GetAsync($treeUrl).GetAwaiter().GetResult()
    try {
        if (-not $treeResponse.IsSuccessStatusCode) {
            throw "Failed to list '$Dtype/' in '$repoId' (HTTP $([int]$treeResponse.StatusCode)). Verify the repo and '$Dtype/' subfolder exist on Hugging Face."
        }
        $treeJson = $treeResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    }
    finally {
        $treeResponse.Dispose()
    }

    $entries = $treeJson | ConvertFrom-Json
    $files = @($entries | Where-Object { $_.type -eq 'file' })
    if ($files.Count -eq 0) {
        throw "No files found under '$repoId/$Dtype' (revision '$Revision')."
    }

    New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null

    Write-Host "[2/2] Downloading $($files.Count) file(s)..." -ForegroundColor Cyan
    foreach ($entry in $files) {
        $relPath = $entry.path
        $fileName = Split-Path -Leaf $relPath
        $destPath = Join-Path $OutputDir $fileName
        $expectedSize = [long]$entry.size

        if (-not $Force -and (Test-Path $destPath)) {
            $existingSize = (Get-Item $destPath).Length
            if ($expectedSize -le 0 -or $existingSize -eq $expectedSize) {
                $sizeMb = [math]::Round($existingSize / 1MB, 2)
                Write-Host "  [skip] $fileName ($sizeMb MB, already present)" -ForegroundColor DarkGray
                continue
            }
        }

        $downloadUrl = "https://huggingface.co/$repoId/resolve/$Revision/$relPath"
        $sizeLabel = if ($expectedSize -gt 0) { "$([math]::Round($expectedSize / 1MB, 2)) MB" } else { 'unknown size' }
        Write-Host "  [get ] $fileName ($sizeLabel)..." -ForegroundColor White
        Download-FileStream -Client $httpClient -Url $downloadUrl -Destination $destPath -DisplayName $fileName
    }

    $missing = @($requiredFiles | Where-Object { -not (Test-Path (Join-Path $OutputDir $_)) })
    if ($missing.Count -gt 0) {
        throw "Download finished, but required model files are missing: $($missing -join ', ')"
    }

    Write-Host "`nModel ready at: $OutputDir" -ForegroundColor Green
}
finally {
    $httpClient.Dispose()
    $handler.Dispose()
}
