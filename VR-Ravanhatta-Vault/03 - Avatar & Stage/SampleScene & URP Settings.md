---
type: config
layer: stage-avatar
color: "#FF9F1C"
source_files:
  - VRRavanhatta/Assets/Scenes/SampleScene.unity
  - VRRavanhatta/Assets/Settings/Mobile_RPAsset.asset
  - VRRavanhatta/Assets/Settings/Mobile_Renderer.asset
  - VRRavanhatta/Assets/Settings/PC_RPAsset.asset
  - VRRavanhatta/Assets/Settings/PC_Renderer.asset
  - VRRavanhatta/Assets/Settings/DefaultVolumeProfile.asset
  - VRRavanhatta/Assets/Settings/SampleSceneProfile.asset
  - VRRavanhatta/Assets/Settings/UniversalRenderPipelineGlobalSettings.asset
language: YAML
tags:
  - layer/stage-avatar
  - component/config
up: "[[MOC - Avatar & Stage]]"
---

# SampleScene & URP Settings

> [!abstract] Component Summary
> The primary Unity scene (`Assets/Scenes/SampleScene.unity`) and Universal Render Pipeline (`17.6.0`) configuration profiles separating Quest Mobile VR performance settings from high-fidelity PC/Cinema rendering.

## Asset Breakdown

- `SampleScene.unity` — Single active scene containing `VRStageManager` ([[RavanhattaVRSceneBuilder]]), `Ravanhatta`, and `Gaj_Bow`, built and saved by [[AgentScripts Automation Suite]].
- `Mobile_RPAsset.asset` & `Mobile_Renderer.asset` — Tuned for standalone Meta Quest 72Hz VR rendering.
- `PC_RPAsset.asset` & `PC_Renderer.asset` — High-quality desktop URP asset used during Editor previews and headless batch video rendering (supports MSAA, shadows, and post-processing).
- `DefaultVolumeProfile.asset` & `SampleSceneProfile.asset` — ACES tonemapping, bloom, and color grading volume profiles augmented dynamically by [[RenderCinematicVideos (Editor)]].
- `UniversalRenderPipelineGlobalSettings.asset` — Project-wide URP global shader/stripping settings.

## Graph Connections

- **Domain MOC**: [[MOC - Avatar & Stage]]
- **Used By**: [[RavanhattaVRSceneBuilder]], [[BuildQuestAPKBatch]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]], [[AgentScripts Automation Suite]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]]
