---
type: component
layer: cinema-automation
color: "#8AC926"
source_files:
  - VRRavanhatta/Assets/Editor/RenderCinematicVideos.cs
language: C#
tags:
  - layer/cinema-automation
  - component/unity-editor
up: "[[MOC - Offline Cinema & Automation]]"
---

# RenderCinematicVideos (Editor)

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Editor/RenderCinematicVideos.cs` (951+ lines) is a headless URP photorealistic cinema batch renderer (`RunBatch()`) synchronized to the `BhopaRavanhattaAudio` runtime, multi-mesh `*_HiddenHeadSplit` rig, `0.04m` IK cap, and `SwaraMarkers` toggle behavior, producing 1080p30+ MP4 reels for **Shiv Tandav Stotram** and **Happy Birthday** piped directly to FFmpeg (`FfmpegPipe`).

## Cinematic Features & Reels

- **Post-Processing & Lighting**: `ConfigurePhotorealCinemaLighting()` enables ACES Tonemapping, Bokeh Depth of Field (disabled for `pov`), Bloom, Color Grading, SMAA + 4x MSAA, HDR (`72f` FOV on `MainCam`), and warm Haveli courtyard lights.
- **Supported Reel Modes** (`ParseReels()`, `CinemaShot`):
  - `master`: 7-angle Director's Cut (`ShotLowHero`, `ShotMacroBow`, `ShotMacroNeck`, OTS POV, Courtyard Crane, Side-Profile Rim, Regal Orbit Finale).
  - `closeup`: Intimate Macro Performance Reel (Macro Bow, Macro Neck, Portrait, OTS POV).
  - `pov`: First-person seated VR-POV using multi-mesh `*_HiddenHeadSplit` head culling and `inst.CurrentFinger01` gaze-tracked `swayYaw`.
  - `low_hero`, `ots_pov`, `crane_sweep`: Individual standalone reels.
- **Clean Scene Stripping & IK Fit**: `StripNonCinematicSceneObjects()` disables Learn Mode first (which re-enables `SwaraMarkers`), then calls `DestroyImmediateIfFound` on `SwaraMarkers`, `LeftHandFingerGuide`, `FingerContactRing`, and `fingerIndicator`. `desktopBowSweepAmplitude` is set to `0.130f` to stay within the `0.04m` IK forearm stretch cap in [[RajasthaniAvatarController]].

## Graph Connections

- **Domain MOC**: [[MOC - Offline Cinema & Automation]]
- **Depends On**: [[SampleScene & URP Settings]], [[RavanhattaVRSceneBuilder]], [[RajasthaniAvatarController]], [[GajBowController]], [[RavanhattaInstrument]], [[RavanhattaLearnController]], [[RavanhattaRhythmHighway]], [[RavanhattaSongLibrary]], [[AvatarCameraRecorder]], [[Offline Audio & Timeline Renderers]]
- **Used By**: [[Cross-Platform Render Launchers]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]]
