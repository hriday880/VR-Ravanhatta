---
type: component
layer: instrument
color: "#FF595E"
source_files:
  - VRRavanhatta/Assets/Scripts/GajBowController.cs
language: C#
tags:
  - layer/instrument
  - component/unity-runtime
up: "[[MOC - Core Instrument & Physics]]"
---

# GajBowController

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/GajBowController.cs` (~2,389 lines) orchestrates bow control, hand/controller tracking ingestion, bow-hair-to-string acoustic excitation, wrist-mounted *ghungroo* bell synthesis, and deterministic song/simulation playback.

## Key Types & Parameters

- `SongNote` (`duration`, `hz`, `lyric`, `bowDir`, `finger`, `phraseEndGhungroo`, `verseLine`): Atomic note unit shared with [[RavanhattaSongLibrary]].
- `vrInputMode`: `VRInputMode` (`Auto`, `BareHandsOnly`, `TapedControllers`) bridged via [[QuestHandTrackingBridge]].
- `bowHairFrog`, `bowHairTip`, `contactRadius` (`0.17f`), `desktopBowSweepAmplitude` (`0.20f`).
- **Ghungroo Settings**: `jerkThreshold` (`14.0f`), `ghungrooCooldown` (`0.22f`), `IsGhungrooRinging`, synthesized via `SetupGhungrooAudio()` / `BuildGhungrooClip()`.
- **Pinch Thresholds**: `pinchToggleThreshold` (`0.025f`), `openPinchDistance` (`0.075f`), `closedPinchDistance` (`0.018f`).

## Responsibilities

1. **Multi-Modal Input Fusion**: Supports bare-hand optical tracking (via [[QuestHandTrackingBridge]] + [[ProceduralHandMesh]]), taped VR controllers (with `CalibrateTapedWristZero()`), and desktop keyboard/mouse simulation.
2. **Bow-String Excitation**: Resolves bow-hair segment (`ResolveHairEndpoints()`) against [[RavanhattaInstrument]] *baaj* and *joda* strings, computing bow velocity, direction (`bowDir` `+1`/`-1`), and string contact energy.
3. **Ghungroo Bell Percussion**: Detects wrist jerk spikes above `jerkThreshold` (or `phraseEndGhungroo` cues during performances) to trigger procedural metallic *ghungroo* bell chimes.
4. **Offline & Render Simulation**: Provides `SetOfflineBareHandSimulation(bool)`, `EnsureInitializedForRender()`, and `UpdateHandForearmAnchors()` so [[RajasthaniAvatarController]] and batch video renderers can drive exact hand/bow/forearm IK poses deterministically.

## Graph Connections

- **Domain MOC**: [[MOC - Core Instrument & Physics]]
- **Depends On**: [[RavanhattaInstrument]], [[RavanhattaPhysicsSolver]], [[QuestHandTrackingBridge]], [[ProceduralHandMesh]], [[RavanhattaSongLibrary]]
- **Used By**: [[RavanhattaVRSceneBuilder]], [[RavanhattaLearnController]], [[RavanhattaRhythmHighway]], [[RajasthaniAvatarController]], [[AvatarCameraRecorder]], [[RavanhattaRemoteUpdater]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[Audio Synthesis & Swara Architecture]]
