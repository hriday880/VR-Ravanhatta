---
type: component
layer: recording
color: "#F72585"
source_files:
  - VRRavanhatta/Assets/Scripts/AvatarCameraRecorder.cs
language: C#
tags:
  - layer/recording
  - component/unity-runtime
up: "[[MOC - Recording & Media]]"
---

# AvatarCameraRecorder

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/AvatarCameraRecorder.cs` (699 lines) runs at `[DefaultExecutionOrder(500)]` to power the in-VR 3rd-person avatar camera, live preview monitor (`15 fps`), and zero-GC hardware-accelerated MP4 recorder (`960x544 @ 24 fps`) without dropping Quest's 72Hz VR frame rate.

## Key Features

- `AvatarCamAngle`: `Off = 0`, `FrontThreeQuarter = 1`, `CloseUp = 2`, `SideStage = 3`, `Orbit = 4`.
- **Overlay Isolation**: Uses `OverlayLayer = 30` and `CamRigLayer = 31` (`SyncOverlayLayers()`, `SetLayerRecursive()`) so holographic UI/guides can be excluded or toggled (`ToggleIncludeOverlaysInRecording()`) from cinematic recordings.
- **Zero-GC Frame Pipeline**: Captures via Unity `AsyncGPUReadback` / `NativeArray` directly into native memory pointers managed by [[QuestVideoRecorder (Android Plugin)]], avoiding `byte[]` heap allocations.
- **Controls**: Exposed via [[RavanhattaLearnController]] pads (`CycleCameraMode`, `ToggleRecordAvatar`, `ToggleRecordOverlays`).

## Graph Connections

- **Domain MOC**: [[MOC - Recording & Media]]
- **Depends On**: [[RavanhattaInstrument]], [[GajBowController]], [[RajasthaniAvatarController]], [[RavanhattaVRSceneBuilder]], [[QuestVideoRecorder (Android Plugin)]]
- **Used By**: [[RavanhattaLearnController]], [[RavanhattaVRSceneBuilder]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[Network & IPC Protocols]]
