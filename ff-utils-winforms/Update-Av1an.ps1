<#
  Nmkoder 2: updates the AV1AN tab's tools in bin\av1an

    av1an.exe      newest Windows build from github.com/rust-av/Av1an (the "latest" release)
    vsynth\        portable VapourSynth R72 with Python, plus the L-SMASH, FFMS2 and BestSource source plugins
                   (av1an does not work with VapourSynth R73 yet, so this pins R72)

  Everything replaced is kept: av1an.exe goes to bin\av1an\backup-<date>, the old vsynth folder is renamed to vsynth-old-<date>.
  The encoders in bin\av1an\enc are left as they are; the new av1an still supports older SVT-AV1 / aomenc builds.

  Usage (from the Nmkoder folder, Nmkoder closed):
    powershell -ExecutionPolicy Bypass -File .\Update-Av1an.ps1
    powershell -ExecutionPolicy Bypass -File .\Update-Av1an.ps1 -SkipVapourSynth     # only av1an.exe
#>
param(
    [switch]$SkipVapourSynth,
    [int]$VapourSynthVersion = 72
)

$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$ProgressPreference = "SilentlyContinue"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not (Test-Path (Join-Path $root "Nmkoder.exe"))) { throw "Run this script from the Nmkoder folder (next to Nmkoder.exe)." }
if (Get-Process -Name "Nmkoder", "av1an" -ErrorAction SilentlyContinue) { throw "Please close Nmkoder (and any running av1an) first." }

$av1anDir = Join-Path $root "bin\av1an"
New-Item -ItemType Directory -Force -Path $av1anDir | Out-Null
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$tmp = Join-Path $env:TEMP "nmkoder-av1an-update"
Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $tmp | Out-Null

# 1. Visual C++ runtime (av1an.exe needs VCRUNTIME140.dll)
if (-not (Test-Path "$env:SystemRoot\System32\vcruntime140.dll")) {
    Write-Host "The Microsoft Visual C++ runtime is missing; av1an needs it." -ForegroundColor Yellow
    Write-Host "  winget install --id Microsoft.VCRedist.2015+.x64 -e"
    if (Get-Command winget -ErrorAction SilentlyContinue) {
        if ((Read-Host "Install it now with winget? (y/n)") -eq "y") { winget install --id Microsoft.VCRedist.2015+.x64 -e }
    }
}

# 2. av1an.exe
Write-Host "Downloading the latest av1an.exe..."
$newExe = Join-Path $tmp "av1an.exe"
Invoke-WebRequest -Uri "https://github.com/rust-av/Av1an/releases/download/latest/av1an.exe" -OutFile $newExe -UseBasicParsing
if ((Get-Item $newExe).Length -lt 1MB) { throw "The downloaded av1an.exe looks wrong (too small). Nothing was changed." }

$curExe = Join-Path $av1anDir "av1an.exe"
if (Test-Path $curExe) {
    $backup = Join-Path $av1anDir "backup-$stamp"
    New-Item -ItemType Directory -Force -Path $backup | Out-Null
    Copy-Item $curExe $backup
    Write-Host "  Old av1an.exe backed up to $backup"
}
Copy-Item $newExe $curExe -Force

# 3. VapourSynth (portable, inside bin\av1an\vsynth, which Nmkoder puts on av1an's PATH)
if (-not $SkipVapourSynth) {
    $vs = Join-Path $av1anDir "vsynth"
    if (Test-Path $vs) {
        $old = "vsynth-old-$stamp"
        Rename-Item $vs $old
        Write-Host "  Old VapourSynth kept as bin\av1an\$old"
    }

    Write-Host "Installing portable VapourSynth R$VapourSynthVersion (downloads Python too, this takes a minute)..."
    $installer = Join-Path $tmp "Install-Portable-VapourSynth.ps1"
    Invoke-WebRequest -Uri "https://github.com/vapoursynth/vapoursynth/releases/download/R$VapourSynthVersion/Install-Portable-VapourSynth-R$VapourSynthVersion.ps1" -OutFile $installer -UseBasicParsing
    & powershell -NoProfile -ExecutionPolicy Bypass -File $installer -TargetFolder $vs -Unattended
    if (-not (Test-Path (Join-Path $vs "VSScript.dll"))) { throw "VapourSynth did not install correctly (VSScript.dll missing). Your old copy is in bin\av1an\vsynth-old-$stamp." }

    $ErrorActionPreference = "Continue"   # native tools write progress to stderr; that is not a failure
    Write-Host "Installing source plugins (L-SMASH, FFMS2, BestSource)..."
    $py = Join-Path $vs "python.exe"
    $vsrepo = Join-Path $vs "vsrepo.py"
    Push-Location $vs   # vsrepo keeps its package list in the working directory
    & $py $vsrepo update
    & $py $vsrepo install lsmas ffms2 bs
    Remove-Item (Join-Path $vs "vspackages3.json") -ErrorAction SilentlyContinue
    Pop-Location
    Remove-Item -Recurse -Force (Join-Path $vs "vs-temp-dl") -ErrorAction SilentlyContinue
}

# 4. Report (Windows PowerShell 5.1 turns redirected stderr of native tools into errors, so do not stop on them here)
$ErrorActionPreference = "Continue"
Write-Host ""
Write-Host "av1an:" -NoNewline; & $curExe --version 2>&1 | Select-Object -First 1
$enc = Join-Path $av1anDir "enc"
if (Test-Path $enc) {
    Write-Host "Encoders in bin\av1an\enc (left unchanged):"
    foreach ($e in "SvtAv1EncApp.exe", "aomenc.exe", "vpxenc.exe", "x265.exe", "rav1e.exe") {
        $p = Join-Path $enc $e
        if (Test-Path $p) { Write-Host ("  {0,-17} {1}" -f $e, ((& $p --version 2>&1 | Out-String).Trim().Split("`n")[0])) }
    }
    Write-Host "  To update an encoder, drop a newer .exe with the same name into that folder."
}

Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
Write-Host ""
Write-Host "Done." -ForegroundColor Green
Write-Host "Tip: Target VMAF mode now uses FFmpeg's libvmaf, so run Update-FFmpeg.ps1 too if you have not yet."
