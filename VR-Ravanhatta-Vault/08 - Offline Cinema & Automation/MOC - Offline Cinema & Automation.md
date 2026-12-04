---
type: moc
layer: cinema-automation
color: "#8AC926"
tags:
  - layer/cinema-automation
  - moc/domain
up: "[[VR Ravanhatta Architecture]]"
---

# MOC - Offline Cinema & Automation

> [!abstract] Domain Overview
> The **Offline Cinema & Automation** layer renders studio-grade 1080p30+ / 720p24 MP4 performance videos headlessly via Unity URP + FFmpeg, synthesizes solo Ravanhatta audio/animation timelines in Python, and exposes Unity-MCP `AgentScripts` automation hooks.

## Components in This Cluster

- [[RenderCinematicVideos (Editor)]] — 1080p30+ photorealistic multi-angle URP batch renderer (`master` 7-angle Director's Cut & `closeup` macro reels) with ACES tonemapping, Bokeh DoF, Bloom, and SMAA+4xMSAA.
- [[RenderShivTandavSimulation (Editor)]] — Portable headless batch renderer outputting clean `shiv_tandav_vr_pov.mp4` and `shiv_tandav_avatar_cam.mp4` synced to `shiv_tandav_audio.wav` & `shiv_tandav_timeline.tsv` plus QA PNGs.
- [[Offline Audio & Timeline Renderers]] — Python synthesizers (`render_shiv_tandav_video.py`, `render_happy_birthday_audio.py`, `render_red_river_valley_video.py`) producing 48kHz solo Ravanhatta WAVs and zero-drift animation `.tsv` timelines.
- [[Cross-Platform Render Launchers]] — `render_shiv_tandav.py`, `.sh`, `.ps1`, `.bat`, and `render_cinematic_videos_win.ps1` auto-detecting Unity, FFmpeg, and NVENC/VideoToolbox/libx264 encoders.
- [[AgentScripts Automation Suite]] — `VRRavanhatta/AgentScripts/` C# automation triggers (`ImportFromBlender`, `SetupVRScene`, `TriggerAndVerifyPlayMode`, `BuildQuestAPK`, `RenderRedRiverValleyVideo`).

## Cluster Interactions

```mermaid
flowchart LR
    LAUNCH["[[Cross-Platform Render Launchers]]"] --> AUD["[[Offline Audio & Timeline Renderers]]"]
    LAUNCH --> CINE["[[RenderCinematicVideos (Editor)]]"]
    LAUNCH --> SHIV["[[RenderShivTandavSimulation (Editor)]]"]
    AUD --> CINE
    AUD --> SHIV
    AG["[[AgentScripts Automation Suite]]"] --> SB["[[RavanhattaVRSceneBuilder]]"]
```

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]], [[Audio Synthesis & Swara Architecture]]
