---
type: component
layer: cinema-automation
color: "#8AC926"
source_files:
  - VRRavanhatta/AgentScripts/ImportFromBlender.cs
  - VRRavanhatta/AgentScripts/SetupVRScene.cs
  - VRRavanhatta/AgentScripts/TriggerAndVerifyPlayMode.cs
  - VRRavanhatta/AgentScripts/BuildQuestAPK.cs
  - VRRavanhatta/AgentScripts/RenderRedRiverValleyVideo.cs
language: C#
tags:
  - layer/cinema-automation
  - component/unity-mcp
up: "[[MOC - Offline Cinema & Automation]]"
---

# AgentScripts Automation Suite

> [!abstract] Component Summary
> `VRRavanhatta/AgentScripts/` contains 5 Unity-MCP executable C# scripts allowing an AI coding agent or editor tool to import Blender FBX assets, assemble `SampleScene.unity`, run automated PlayMode QA assertions, build the Quest APK, and render POV videos.

## Script Inventory

1. `ImportFromBlender.cs` (65 lines) — Connects `MCPForUnity`'s `BlenderBridgeTool` to `/Users/admin/Downloads/vr ravanhatta/blender-mcp` (`127.0.0.1:9876`), importing `Ravanhatta` (`target_size: 0.78`) and `Gaj_Bow` (`target_size: 0.62`) FBXs & prefabs into `Assets/Models/`.
2. `SetupVRScene.cs` (49 lines) — Opens `Assets/Scenes/SampleScene.unity`, instantiates `Ravanhatta.prefab` & `Gaj_Bow.prefab`, attaches `RavanhattaVRSceneBuilder` on `VRStageManager`, invokes `BuildSceneNow()`, and saves the scene.
3. `TriggerAndVerifyPlayMode.cs` (66 lines) — Verifies PlayMode runtime health: cycles `LearnStage` 1–4, selects songs, toggles `shoulderRestMode`, tests `VRInputMode.BareHandsOnly`, and validates `CalibrateTapedWristZero()`.
4. `BuildQuestAPK.cs` (7 lines) — Delegates to `BuildQuestAPKBatch.ExecuteBuild(false)`.
5. `RenderRedRiverValleyVideo.cs` (244 lines) — Renders `PreviewVRPOVFrame()`, `PreviewLearnModeVRPOV()`, `RenderDesktopPOV()`, and `RenderVRPOV()` (`1920x1080 @ 24fps`) for muxing by [[Offline Audio & Timeline Renderers]].

## Graph Connections

- **Domain MOC**: [[MOC - Offline Cinema & Automation]]
- **Depends On**: [[Blender MCP Bridge & Server]], [[3D Models, Prefabs & Stage Art]], [[SampleScene & URP Settings]], [[RavanhattaVRSceneBuilder]], [[RavanhattaLearnController]], [[RavanhattaSongLibrary]], [[GajBowController]], [[BuildQuestAPKBatch]], [[Offline Audio & Timeline Renderers]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]], [[Network & IPC Protocols]]
