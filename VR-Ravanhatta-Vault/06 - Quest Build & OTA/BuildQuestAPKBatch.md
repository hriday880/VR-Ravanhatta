---
type: component
layer: build-ota
color: "#4361EE"
source_files:
  - VRRavanhatta/Assets/Editor/BuildQuestAPKBatch.cs
language: C#
tags:
  - layer/build-ota
  - component/unity-editor
up: "[[MOC - Quest Build & OTA]]"
---

# BuildQuestAPKBatch

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Editor/BuildQuestAPKBatch.cs` (158 lines) compiles the standalone Meta Quest ARM64 IL2CPP APK (`Builds/VRRavanhatta-Quest.apk`) headlessly via `-executeMethod BuildQuestAPKBatch.RunBatch`.

## Build Pipeline Steps

1. `ConfigureQuestXRPlugin()` & `UpdateOculusSettingsAsset()` — Ensures `XRGeneralSettingsPerBuildTarget` for `BuildTargetGroup.Android` has `InitManagerOnStart = true` and assigns `OculusLoader` (`Assets/XR/Loaders/OculusLoader.asset`).
2. `ExecuteBuild(bool exitOnFinish)` — Compiles `Assets/Scenes/SampleScene.unity` for `BuildTarget.Android`, logging progress to `unity_apk_build.log` and invoking [[QuestHandTrackingManifestPostProcessor]] during Gradle generation.

## Graph Connections

- **Domain MOC**: [[MOC - Quest Build & OTA]]
- **Depends On**: [[InputSystem Actions & XR Config]], [[SampleScene & URP Settings]], [[QuestHandTrackingManifestPostProcessor]]
- **Used By**: [[Build & Push Quest APK Script]], [[AgentScripts Automation Suite]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]]
