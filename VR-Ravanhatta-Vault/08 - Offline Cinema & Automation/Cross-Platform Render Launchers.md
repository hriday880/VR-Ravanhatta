---
type: script
layer: cinema-automation
color: "#8AC926"
source_files:
  - render_shiv_tandav.py
  - render_shiv_tandav.sh
  - render_shiv_tandav_win.ps1
  - render_shiv_tandav.bat
  - RENDER_SHIV_TANDAV_WINDOWS.bat
  - render_cinematic_videos_win.ps1
  - RENDER_CINEMATIC_VIDEOS_WINDOWS.bat
language: Python / Bash / PowerShell / Batch
tags:
  - layer/cinema-automation
  - component/cli-script
up: "[[MOC - Offline Cinema & Automation]]"
---

# Cross-Platform Render Launchers

> [!abstract] Component Summary
> Cross-platform CLI and double-click launchers (macOS/Linux Python + Bash, Windows PowerShell + `.bat`) that locate Unity `6000.6.6f1` and FFmpeg, generate missing WAV/TSV tracks, select GPU encoders (`nvenc`, `videotoolbox`, or `libx264`), and invoke headless Unity batch rendering.

## Launcher Matrix

| Launcher | Target Renderer | Platform |
| :--- | :--- | :--- |
| `render_shiv_tandav.py` / `render_shiv_tandav.sh` | [[RenderShivTandavSimulation (Editor)]] | macOS / Linux / Windows |
| `render_shiv_tandav_win.ps1` / `RENDER_SHIV_TANDAV_WINDOWS.bat` / `render_shiv_tandav.bat` | [[RenderShivTandavSimulation (Editor)]] | Windows (NVENC / auto) |
| `render_cinematic_videos_win.ps1` / `RENDER_CINEMATIC_VIDEOS_WINDOWS.bat` | [[RenderCinematicVideos (Editor)]] | Windows (1080p30 NVENC) |

## Capabilities

- Auto-detects Unity Editor binaries (`detect_unity()`), FFmpeg (`detect_ffmpeg()`), and checks `Temp/UnityLockfile` before running.
- `render_cinematic_videos_win.ps1` / `RENDER_CINEMATIC_VIDEOS_WINDOWS.bat` verify `Assets\Resources\BhopaRavanhattaAudio` and validate `$ValidReels` (`master`, `closeup`, `pov`, `low_hero`, `ots_pov`, `crane_sweep`).
- Ensures `shiv_tandav_audio.wav` / `shiv_tandav_timeline.tsv` exist (`ensure_audio_wav()`) by invoking [[Offline Audio & Timeline Renderers]] if absent.
- Supports `--mode both|pov|avatar`, `--angle auto|front|close|side|orbit`, `--width`, `--height`, `--fps`, `--duration`, `--encoder`, `--qa-dir`, and `--dry-run`.

## Graph Connections

- **Domain MOC**: [[MOC - Offline Cinema & Automation]]
- **Depends On**: [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]], [[Offline Audio & Timeline Renderers]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]]
