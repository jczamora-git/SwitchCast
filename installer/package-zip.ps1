param(
    [string]$Version = "1.5.0"
)

$ErrorActionPreference = "Stop"
$repoRoot = (Resolve-Path "$PSScriptRoot\..").Path
$publishDir = Join-Path $repoRoot "publish"
$releasesDir = Join-Path $repoRoot "releases"

if (-not (Test-Path $releasesDir)) {
    New-Item -ItemType Directory -Path $releasesDir -Force | Out-Null
}

$zipName = "SwitchCast-v$Version-win-x64.zip"
$zipPath = Join-Path $releasesDir $zipName
$shaName = "SwitchCast-v$Version-win-x64.sha256"
$shaPath = Join-Path $releasesDir $shaName

Write-Host "Creating standalone release archive: $zipPath..." -ForegroundColor Cyan
if (Test-Path $zipPath) {
    Remove-Item $zipPath -Force
}

Compress-Archive -Path "$publishDir\*" -DestinationPath $zipPath -CompressionLevel Optimal -Force

$hash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash
Set-Content -Path $shaPath -Value "$hash  $zipName" -Encoding ASCII

$sizeMB = [Math]::Round(((Get-Item $zipPath).Length / 1048576.0), 2)
Write-Host "Archive created successfully: $zipName ($sizeMB MB)" -ForegroundColor Green
Write-Host "SHA-256: $hash" -ForegroundColor Green
