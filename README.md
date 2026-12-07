# Nmkoder 2

A modernized fork of [Nmkoder](https://github.com/n00mkrad/nmkoder) by **n00mkrad**: a video encoding, muxing and analysis GUI for Windows built around FFmpeg, FFprobe and av1an.
Nmkoder 1.10 (2022) was the last upstream release. This fork brings it up to date with current FFmpeg, current av1an, GPU encoders on all three vendors and a resizable, high DPI interface.

## What's new in 2.x

**Interface**
* Resizable and maximizable window that remembers its size, sharp at any display scaling (per monitor DPI aware)
* Segoe UI throughout, new dark palette, dark title bar, monospace log
* Drop files anywhere on the window

**Encoding**
* Hardware encoders: AV1 NVENC (RTX 40+), Intel Quick Sync H.264 / HEVC / AV1, AMD AMF H.264 / HEVC / AV1, next to the existing H.264 / HEVC NVENC
* Nmkoder tests which GPU encoders actually work on the PC and only lists those (right click the codec box to rescan)
* One click presets (Remux, Discord under 10 MB, High quality H.264, Fast GPU HEVC / AV1, Archive AV1, Small HEVC) plus your own saved presets
* **Compare before / after:** encodes 2 seconds around any point with the current settings and shows source and result with a draggable divider, zoom and pan
* **Estimate output size:** a few short sample encodes predict the final size before you start
* Works with current FFmpeg (tested against the 9.0 option set) and still with the bundled 4.4

**AV1AN**
* Works with av1an 0.5 and VapourSynth R72; progress, speed, ETA and projected size show inside Nmkoder

**Updaters**
* `Update-FFmpeg.ps1` downloads a current FFmpeg build (BtbN, GPL) into `bin`
* `Update-Av1an.ps1` installs the newest av1an plus portable VapourSynth R72 with the L-SMASH, FFMS2 and BestSource plugins
* Both keep backups of whatever they replace

See [CHANGELOG.md](CHANGELOG.md) for the full list.

## Install

1. Start from an existing Nmkoder 1.10 folder (it provides `bin` with FFmpeg, mkvtoolnix and av1an).
2. Extract the Nmkoder 2 release zip into it and let it overwrite `Nmkoder.exe`. Settings in `data` carry over.
3. Optional: run `Update-FFmpeg.ps1` and `Update-Av1an.ps1` (right click, Run with PowerShell).

Requires .NET Framework 4.8, included with Windows 10 1903+ and Windows 11.

## Building

* **Visual Studio 2022:** open `ff-utils-winforms/ff-utils-winforms.sln`, restore NuGet packages and build `Release`. Costura embeds the libraries into the exe.
* **Linux / CI (how the 2.x releases are built):** `tools/build-mono.sh` compiles with the Roslyn compiler from the .NET SDK against Mono's .NET Framework 4.8 reference assemblies and places the libraries in a `lib` folder next to the exe. See the script header for requirements.

## Credits and license

Nmkoder was created by [n00mkrad](https://github.com/n00mkrad); all original code and design are theirs. This fork is distributed under the same **GNU GPL v3.0** license (see [LICENSE](LICENSE)).
Third party tools used at runtime (FFmpeg, av1an, VapourSynth, mkvtoolnix and the encoders) are separate projects under their own licenses.

---

# Original README (Nmkoder 1.x)

Video encoding, muxing, and analysis GUI in Winforms, built around FFmpeg, FFprobe, and av1an.

![](https://i.imgur.com/c8XtSlG.png)



## Features

#### Input

- Supports all formats that ffmpeg can decode
- Either use **"Muxing Mode"** to either convert a single file or merge multiple files into one, or **"Batch Processing Mode"** to run an action on each file 
- Supports image sequence inputs (PNG/WEBP/JPEG/BMP) without requiring sequential filenames (FPS needs to be set manually)

#### Track List

- View codec, language, title and more (depending on stream type) of selected media stream
- Enable or disable streams with checkboxes - Disabled streams will not be included when encoding/muxing
- Re-order streams

#### Convert (FFmpeg)

- Encode video using ffmpeg and its encoder plugins
- Video Formats: **H264 (x264 or NVENC), H265 (x265 or NVENC), VP9, AV1**
- Image Formats: Animated **GIF**, **PNG** Sequence, **JPEG** Sequence
- Audio Formats: **AAC, Opus, Vorbis, E-AC-3, MP3, FLAC**
- Text-based Subtitle Formats: Mov_Text for MP4/MOV, SRT for MKV, WebVTT for WEBM
- All media types also have the option to **strip** (remove) or **copy** (mux without re-encoding) instead of encoding
- Set metadata (title and language) for each track
- Encoder Options: Set quality and speed/effort aka preset, set color format
- Quality Modes: Either use a **constant quality**, target **bitrate**, or target **filesize**
- Video Options: Resample frame rate, **resize** either using absolute or relative numbers, manually or **automatically crop** black bars
- Audio Options: Set quality and channels/layout
- Subtitle Options: Optionally **burn in** a subtitle track

#### AV1AN Chunked Encoding

- Encode video using [av1an](https://github.com/master-of-zen/Av1an) and supported encoders
- Video Formats: **H265 (x265), VP9 (VPX), AV1 (AOM or SVT-AV1)**
- Quality Modes: Either use a **constant quality** or target a **VMAF** score (experimental)
- Same audio and video options as FFmpeg encoding
- Set AV1 film **grain synthesis** (disabled for H265/VP9 as this is exclusive to AV1)
- Av1an Options: Change splitting method, chunk creation method, amount of workers, and more
- Encodes can be stopped and resumed at any time

#### Utilities

- Utilities are "shortcuts" for actions that normally require long (and/or multiple) CLI commands
- Read Bitrates: Calculates stream size and average bitrate for each stream
- Get Metrics: Calculate quality metrics like **VMAF**, SSIM, PSNR
- Transfer Color Metadata: Copy color properties and HDR metadata from one file to another (e.g. from Bluray Remux to an encode)
- Concatenate Into Single MKV: Merge any amount of any compatible video format into a single MKV (e.g. for chunked encoding)
- Show Bitrate Chart: Samples the bitrate across the entire video and shows a graph allowing you to see where bitrate is higher or lower

## Compatibility

- Tested on and intended for Windows 10 64-bit. Windows 11 should work as well.
- .NET Framework 4.7.2 is required which should be pre-installed.
- There is no native Linux or Mac port and I don't plan on making one as Linux users constantly tell me how much they love their CLI. However, if you still want to run this on Linux, use WINE, it should work without problems. 

## Setup
Run Nmkoder-Setup-Check.exe from the same folder as the program. It shows what is missing and has a button to get each item.
