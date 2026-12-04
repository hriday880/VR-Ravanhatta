---
type: moc
layer: stage-avatar
color: "#FF9F1C"
tags:
  - layer/stage-avatar
  - moc/domain
up: "[[VR Ravanhatta Architecture]]"
---

# MOC - Avatar & Stage

> [!abstract] Domain Overview
> The **Avatar & Stage** layer procedurally constructs the Rajasthani Haveli courtyard, Takht stage pedestal, 5-light illumination rig, floating HUD/Coach UI, and the animated 1st-person player and companion Guru avatars.

## Components in This Cluster

- [[RavanhattaVRSceneBuilder]] — Master scene bootstrapper (`BuildSceneNow()`) wiring all runtime controllers, PBR materials, Haveli architecture, 5 toggleable lights, HUD, `DesktopCameraLook`, and `QuestXRHeadSync`.
- [[RajasthaniAvatarController]] — Drives both the 1st-person player avatar (with head-mesh splitting for VR camera culling) and companion Guru avatar using analytical two-bone arm IK and URP textile PBR materials.
- [[SampleScene & URP Settings]] — Unity scene (`SampleScene.unity`) and URP Mobile/PC render pipelines, renderers, and post-processing volume profiles.

## Cluster Interactions

```mermaid
flowchart LR
    SB["[[RavanhattaVRSceneBuilder]]"] --> AV["[[RajasthaniAvatarController]]"]
    SB --> URP["[[SampleScene & URP Settings]]"]
    GBC["[[GajBowController]]"] --> AV
    AV --> REC["[[AvatarCameraRecorder]]"]
```

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[End-to-End Content & Release Pipeline]]
