---
type: component
layer: stage-avatar
color: "#FF9F1C"
source_files:
  - VRRavanhatta/Assets/Scripts/RavanhattaVRSceneBuilder.cs
language: C#
tags:
  - layer/stage-avatar
  - component/unity-runtime
up: "[[MOC - Avatar & Stage]]"
---

# RavanhattaVRSceneBuilder

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/RavanhattaVRSceneBuilder.cs` (1,836 lines) is the central runtime and editor-time scene orchestrator (`BuildSceneNow()`). It constructs the Rajasthani Haveli courtyard and `ElevatedTakhtStage`, applies photoreal PBR materials, wires all runtime controllers, and builds the spatial HUD and VR camera rig.

## Key Types & Responsibilities

- `RavanhattaVRSceneBuilder`: Bootstraps the entire experience in `Start()` / `BuildSceneNow()`:
  - `EnsurePhotorealPBRMaterials()` — Generates coconut, parchment, leather, bamboo, bamboo node, and rosewood PBR materials (`MaterialPattern`).
  - `EnsureInstrumentAndBowPose()`, `EnsureStagePedestal()`, `EnsurePhotorealLightingAndPost()`, `EnsureVRCamera()`.
  - `EnsureRemoteUpdater()`, `EnsurePhysicsSolver()`, `EnsureRajasthaniAvatars()`, `EnsureAvatarCameraRecorder()`, `EnsureLearnController()`, `EnsureHUD()`.
- **5 Toggleable Stage Lights** (controllable via [[RavanhattaLearnController]] holographic pads):
  - `ToggleKeyLight()`, `ToggleStageSpotlight()`, `ToggleWarmRimLight()`, `ToggleDiyaGlow()` (`HaveliBackGlow`), `ToggleCoolFillLight()`, plus `RefreshAmbientFromLights()`.
- **Helper Components** in the same file:
  - `DesktopCameraLook`: Mouse-look and desktop camera navigation when testing without a Quest headset.
  - `QuestXRHeadSync`: Synchronizes Unity camera / XR head pose for seated Quest play, exposing `IsFloorOriginActive` and `LastRawHmdY`, requesting `TrackingOriginModeFlags.Floor`, and re-anchoring once Quest tracking settles (`_trackedFramesSinceStart == 8`).

## Graph Connections

- **Domain MOC**: [[MOC - Avatar & Stage]]
- **Depends On**: [[RavanhattaInstrument]], [[GajBowController]], [[RavanhattaPhysicsSolver]], [[RajasthaniAvatarController]], [[RavanhattaLearnController]], [[AvatarCameraRecorder]], [[RavanhattaRemoteUpdater]], [[RavanhattaSongLibrary]], [[SampleScene & URP Settings]], [[InputSystem Actions & XR Config]], [[3D Models, Prefabs & Stage Art]]
- **Used By**: [[AgentScripts Automation Suite|SetupVRScene]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[End-to-End Content & Release Pipeline]]
