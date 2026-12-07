<#
  Nmkoder 2: updates bin\ffmpeg.exe and bin\ffprobe.exe to a current FFmpeg build
  (BtbN GPL build from GitHub: includes NVENC, Quick Sync, AMF, SVT-AV1, x264, x265, libaom, Opus).
  The current files are backed up to bin\ffmpeg-backup-<date> first, so you can roll back.

  Usage (right click > Run with PowerShell, or from a terminal in the Nmkoder folder):
    powershell -ExecutionPolicy Bypass -File .\Update-FFmpeg.ps1
    powershell -ExecutionPolicy Bypass -File .\Update-FFmpeg.ps1 -Version 9.0
#>
param(
    [string]$Version = "9.0"
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$bin = Join-Path $root "bin"
if (-not (Test-Path (Join-Path $root "Nmkoder.exe"))) { throw "Run this script from the Nmkoder folder (next to Nmkoder.exe)." }
New-Item -ItemType Directory -Force -Path $bin | Out-Null

if (Get-Process -Name "Nmkoder" -ErrorAction SilentlyContinue) { throw "Please close Nmkoder first." }

$name = "ffmpeg-n$Version-latest-win64-gpl-$Version"
$url = "https://github.com/BtbN/FFmpeg-Builds/releases/download/latest/$name.zip"
$tmp = Join-Path $env:TEMP "nmkoder-ffmpeg-update"
Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
$zip = Join-Path $tmp "$name.zip"

Write-Host "Downloading FFmpeg $Version from $url"
$ProgressPreference = "SilentlyContinue"   # makes Invoke-WebRequest much faster
Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing

Write-Host "Extracting..."
Expand-Archive -Path $zip -DestinationPath $tmp -Force
$newBin = Get-ChildItem -Path $tmp -Recurse -Filter "ffmpeg.exe" | Select-Object -First 1 | ForEach-Object { $_.DirectoryName }
if (-not $newBin) { throw "ffmpeg.exe was not found in the downloaded archive." }

$backup = Join-Path $bin ("ffmpeg-backup-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
New-Item -ItemType Directory -Force -Path $backup | Out-Null
foreach ($f in "ffmpeg.exe", "ffprobe.exe") {
    $cur = Join-Path $bin $f
    if (Test-Path $cur) { Copy-Item $cur $backup }
    Copy-Item (Join-Path $newBin $f) $bin -Force
}

Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
& (Join-Path $bin "ffmpeg.exe") -hide_banner -version | Select-Object -First 1
Write-Host ""
Write-Host "Done. Old files backed up to: $backup"
Write-Host "Nmkoder will re-detect your GPU encoders on next start."
Write-Host "Note: the old avcodec/avformat DLLs in bin are left in place in case av1an uses them."
