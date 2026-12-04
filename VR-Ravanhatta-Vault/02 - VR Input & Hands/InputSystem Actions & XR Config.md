---
type: config
layer: vr-input
color: "#00D2FF"
source_files:
  - VRRavanhatta/Assets/InputSystem_Actions.inputactions
  - VRRavanhatta/Assets/XR/Loaders/OculusLoader.asset
  - VRRavanhatta/Assets/XR/OculusSettings.asset
  - VRRavanhatta/Assets/XR/Settings/OculusSettings.asset
  - VRRavanhatta/Assets/XR/XRGeneralSettingsPerBuildTarget.asset
  - VRRavanhatta/Packages/manifest.json
language: JSON / YAML
tags:
  - layer/vr-input
  - component/config
up: "[[MOC - VR Input & Hands]]"
---

# InputSystem Actions & XR Config

> [!abstract] Component Summary
> Declarative input bindings, Unity Package Manager dependencies, and Meta Quest XR Plug-in Management assets powering desktop InputSystem controls and standalone Android/Quest VR initialization.

## Configuration Inventory

| Asset | Purpose |
| :--- | :--- |
| `Assets/InputSystem_Actions.inputactions` | Action maps for desktop keyboard/mouse testing and XR bindings (`com.unity.inputsystem` `1.20.0`). |
| `Assets/XR/Loaders/OculusLoader.asset` | `OculusLoader` ScriptableObject bound to Android XR Plug-in Management. |
| `Assets/XR/Settings/OculusSettings.asset` | Oculus XR plugin settings (`com.unity.xr.oculus` `4.5.5`) updated automatically during Quest APK builds. |
| `Assets/XR/XRGeneralSettingsPerBuildTarget.asset` | Per-target XR initialization (`InitManagerOnStart = true` for `BuildTargetGroup.Android`). |
| `Packages/manifest.json` | Declares `com.unity.render-pipelines.universal` (`17.6.0`), `com.unity.xr.management` (`4.7.0`), `com.unity.xr.oculus` (`4.5.5`), `com.unity.inputsystem` (`1.20.0`), `com.unity.ugui` (`2.6.0`), `com.coplaydev.unity-mcp`, and `com.unity.ai.*`. |

## Graph Connections

- **Domain MOC**: [[MOC - VR Input & Hands]]
- **Used By**: [[QuestHandTrackingBridge]], [[RavanhattaVRSceneBuilder]], [[BuildQuestAPKBatch]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[End-to-End Content & Release Pipeline]]
