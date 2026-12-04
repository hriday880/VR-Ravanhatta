---
type: component
layer: cinema-automation
color: "#8AC926"
source_files:
  - VRRavanhatta/Assets/Editor/RenderShivTandavSimulation.cs
language: C#
tags:
  - layer/cinema-automation
  - component/unity-editor
up: "[[MOC - Offline Cinema & Automation]]"
---

# RenderShivTandavSimulation (Editor)

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Editor/RenderShivTandavSimulation.cs` (736 lines) renders clean, HUD-free dual-camera MP4 videos (`shiv_tandav_vr_pov.mp4` and `shiv_tandav_avatar_cam.mp4`) synced frame-by-frame to `shiv_tandav_audio.wav` and `shiv_tandav_timeline.tsv`.

## Pipeline Behavior

- **Entrypoint**: `RunBatch()` / `ExecuteRender()` invoked via Unity `-batchmode`.
- **Dual Camera Outputs**:
  1. First-person seated VR-POV (`RenderCameraFrame()`).
  2. 3rd-person "Record Yourself" Rajasthani avatar view (`PositionAvatarCamera()`, supporting `auto`, `front`, `close`, `side`, and `orbit` via `EvaluateAutoMovementPose()`, `EvaluateTransitionPose()`, `EvaluateSingleAnglePose()`).
- **URP Post-Processing & Clean Stripping**: Creates `ShivTandavCinemaVolume` (ACES Tonemapping, warm Bloom, ColorAdjustments, WhiteBalance, Vignette), configures `ConfigureUrpCameraData()` with HDR + `4x` MSAA (`rt.antiAliasing = 4`), tightens `desktopBowSweepAmplitude = 0.130f` for the `0.04m` IK cap, disables Learn Mode first, and destroys `SwaraMarkers`, `LeftHandFingerGuide`, `FingerContactRing`, and `fingerIndicator` (`DestroyImmediateIfFound`).
- **Zero-Drift Audio Sync**: Reads exact duration from WAV (`ReadWavDurationSeconds()`), steps `shiv_tandav_timeline.tsv`, pipes pixels directly to FFmpeg (`StartFfmpegPipe()`, `BuildVideoCodecArgs()` supporting `libx264`, `nvenc`, `videotoolbox`), and saves QA PNG snapshots (`BuildQaFrameMap()` -> `qa_shiv_tandav/`).

## Graph Connections

- **Domain MOC**: [[MOC - Offline Cinema & Automation]]
- **Depends On**: [[SampleScene & URP Settings]], [[RavanhattaVRSceneBuilder]], [[RajasthaniAvatarController]], [[GajBowController]], [[RavanhattaInstrument]], [[RavanhattaLearnController]], [[RavanhattaRhythmHighway]], [[RavanhattaSongLibrary]], [[AvatarCameraRecorder]], [[Offline Audio & Timeline Renderers]]
- **Used By**: [[Cross-Platform Render Launchers]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]]
