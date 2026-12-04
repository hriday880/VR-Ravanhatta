---
type: moc
layer: vr-input
color: "#00D2FF"
tags:
  - layer/vr-input
  - moc/domain
up: "[[VR Ravanhatta Architecture]]"
---

# MOC - VR Input & Hands

> [!abstract] Domain Overview
> The **VR Input & Hands** layer bridges Meta Quest optical hand tracking (`OVRPlugin`) and Unity XR / InputSystem into smoothed 24-bone skeletons (`OneEuroFilter3`) and skin-shaded procedural 3D hand meshes.

## Components in This Cluster

- [[QuestHandTrackingBridge]] — Polls native Meta Quest `OVRPlugin` APIs (`ovrp_GetHandTrackingEnabled`, `ovrp_GetHandState`, `ovrp_GetSkeleton`, `ovrp_SetSimultaneousHandsAndControllersEnabled`), applies `OneEuroFilter3` smoothing, and extracts pinch/curl/velocity metrics.
- [[ProceduralHandMesh]] — Constructs a real-time skin-shaded 3D hand mesh from 24 tracked OVR bone positions (+ forearm and palm midpoints) using 12-sided lofted tubes.
- [[InputSystem Actions & XR Config]] — Unity `InputSystem_Actions.inputactions`, `OculusLoader.asset`, `OculusSettings.asset`, `XRGeneralSettingsPerBuildTarget.asset`, and `Packages/manifest.json` package lock.

## Cluster Interactions

```mermaid
flowchart LR
    XR["[[InputSystem Actions & XR Config]]"] --> QHT["[[QuestHandTrackingBridge]]"]
    QHT --> PHM["[[ProceduralHandMesh]]"]
    QHT --> GBC["[[GajBowController]]"]
```

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[Network & IPC Protocols]]
