# Changelog

## 2.1.0

**New**
* Compare before / after window (Quick Convert, Video tab): 2 second sample around a chosen position, split view with draggable divider, zoom 100 to 400%, pan, swap sides
* Estimate output size (Quick Convert, Video tab): sample based for constant quality, calculated for target bitrate / target size; marks itself outdated when settings change
* AV1AN progress, speed, ETA and projected size read from av1an's `done.json`, compatible with av1an 0.3 and 0.5
* `Update-Av1an.ps1`: newest av1an, portable VapourSynth R72, L-SMASH / FFMS2 / BestSource plugins

**Fixed**
* Layout did not scale with the display DPI (text overlapped and clipped at 125% and above); all windows now scale once, verified, at startup
* AV1AN chunk method list showed every entry twice
* Presets could leave the audio bitrate box showing a stale value
* Taskbar progress errors can no longer interrupt a task

## 2.0.0

**Interface**
* Resizable, maximizable main window with saved size and state; per monitor V2 DPI awareness
* Segoe UI, new dark theme, dark title bar, accent Start button, monospace log
* Drag and drop anywhere on the window

**Encoding**
* GPU encoders: AV1 NVENC, H.264 / HEVC / AV1 Quick Sync, H.264 / HEVC / AV1 AMF, with per PC detection and a rescan option
* Built in and user saved presets (`data\presets.json`)
* FFmpeg 5+ compatibility: no more `-vsync` on new builds, CRF rate control for SVT-AV1
* `Update-FFmpeg.ps1` updater

**Fixed**
* "YUV 4:2:2 8 bit" was sent to FFmpeg as 10 bit
* Nmkoder 1.x encoder choice is migrated to the new settings format

**Under the hood**
* Targets .NET Framework 4.8; PowerShell and WPF dependencies removed
