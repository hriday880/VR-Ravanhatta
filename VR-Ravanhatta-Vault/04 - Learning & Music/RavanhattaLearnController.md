---
type: component
layer: learning
color: "#2EC4B6"
source_files:
  - VRRavanhatta/Assets/Scripts/RavanhattaLearnController.cs
language: C#
tags:
  - layer/learning
  - component/unity-runtime
up: "[[MOC - Learning & Music]]"
---

# RavanhattaLearnController

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/RavanhattaLearnController.cs` (2,139 lines) implements a 4-stage progressive Ravanhatta coach with 3D on-instrument guides, pitch-tolerance grading (`45f` cents, `0.45f` s hold), and 19 hands-free 3D `HolographicPad` actions operable by poking with the bow tip or bare fingers.

## Curriculum & Practice Modes

- `LearnStage`:
  1. `Stage1_PostureAndBow` — Wrist cradle level (`-18..18 deg`) and bow rest on bridge.
  2. `Stage2_SwaraStopping` — 8-step `Stage2Swaras` drill from `Sa (D3 Open)` (`147.12 Hz`) to `Taar Sa (D4)` (`294.24 Hz`).
  3. `Stage3_RajasthaniTechniques` — Ornamental techniques (`Stage3DrillPrompts`).
  4. `Stage4_SongMastery` — Guided full-song performance using [[RavanhattaSongLibrary]] and [[RavanhattaRhythmHighway]].
- `SongPracticePhase`: `WaitForMe = 0`, `TempoFlow = 1`, `InstructorDemo = 2` (with adjustable `SpeedMultiplier`, default `0.75f`).
- **3D Guide Synchronization**: `SetSwaraMarkersVisible(bool)` (`_cachedSwaraMarkersGo`) hides on-neck `SwaraMarkers` whenever the 3D Rhythm Highway is active (`!highwayVisible`) and restores them when Learn Mode is disabled (`!LearnModeEnabled`).

## Hands-Free 3D Holographic Controls (`PadAction` — 19 Actions)

- **Learning**: `ToggleLearnMode`, `CycleStage`, `PrevSong`, `NextSong`, `CyclePhase`, `CycleSpeed`
- **Ergonomics & Input**: `ToggleHold`, `CycleInputMode`, `ToggleMoveMode`, `ResetPosition`, `CalibrateWrist`, plus 3 `AxisJoystick3D` widgets
- **Camera & Recording**: `CycleCameraMode`, `ToggleRecordAvatar`, `ToggleRecordOverlays`
- **Stage Lighting**: `ToggleKeyLight`, `ToggleSpotlight`, `ToggleWarmRim`, `ToggleDiyaGlow`, `ToggleCoolFill`

## Graph Connections

- **Domain MOC**: [[MOC - Learning & Music]]
- **Depends On**: [[RavanhattaInstrument]], [[GajBowController]], [[RavanhattaRhythmHighway]], [[RavanhattaSongLibrary]], [[AvatarCameraRecorder]], [[RavanhattaVRSceneBuilder]]
- **Used By**: [[RavanhattaVRSceneBuilder]], [[RavanhattaRemoteUpdater]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]], [[AgentScripts Automation Suite]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[Audio Synthesis & Swara Architecture]]
