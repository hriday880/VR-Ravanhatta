---
type: flow
layer: flows
color: "#A8DADC"
tags:
  - layer/flows
  - architecture/pipeline
up: "[[VR Ravanhatta Architecture]]"
---

# End-to-End Content & Release Pipeline

> [!abstract] Cross-Cutting Flow
> Connects offline Blender 3D modeling and CoreAudio DLS synthesis to Unity scene assembly, PlayMode verification, standalone Meta Quest APK delivery, and 1080p offline cinema video production.

## Pipeline Flowchart

```mermaid
flowchart TD
    subgraph S1["1. Asset & Audio Authoring (#9B5DE5)"]
        B1["[[Blender Ravanhatta Builder]]"] --> M1["[[3D Models, Prefabs & Stage Art]]"]
        B2["[[Blender Ramdev Avatar Dresser]]"] --> M1
        A1["[[Violin & Ravanhatta Audio Banks]]"]
    end

    subgraph S2["2. Scene Assembly & QA (#FF9F1C / #8AC926)"]
        M1 --> AG["[[AgentScripts Automation Suite]]"]
        AG --> SB["[[RavanhattaVRSceneBuilder]]"]
        SB --> SC["[[SampleScene & URP Settings]]"]
    end

    subgraph S3["3A. Meta Quest Release (#4361EE)"]
        SC --> SH["[[Build & Push Quest APK Script]]"]
        SH --> BQ["[[BuildQuestAPKBatch]]"]
        BQ --> MP["[[QuestHandTrackingManifestPostProcessor]]"]
        MP --> APK["Builds/VRRavanhatta-Quest.apk"]
        APK --> OTA["[[OTA Update Server & Manifest]]"]
        OTA --> RU["[[RavanhattaRemoteUpdater]]"]
    end

    subgraph S4["3B. Offline Cinema Reels (#8AC926)"]
        A1 --> PY["[[Offline Audio & Timeline Renderers]]"]
        SC --> LN["[[Cross-Platform Render Launchers]]"]
        PY --> LN
        LN --> R1["[[RenderCinematicVideos (Editor)]]"]
        LN --> R2["[[RenderShivTandavSimulation (Editor)]]"]
    end
```

## Stage Summary

1. **Authoring**: [[Blender MCP Bridge & Server]], [[Blender Ravanhatta Builder]], and [[Blender Ramdev Avatar Dresser]] produce FBX meshes and PBR textures; [[Violin & Ravanhatta Audio Banks]] extracts and synthesizes 9-note audio loops.
2. **Integration**: [[AgentScripts Automation Suite]] (`ImportFromBlender`, `SetupVRScene`, `TriggerAndVerifyPlayMode`) imports assets into [[3D Models, Prefabs & Stage Art]], builds `SampleScene.unity` via [[RavanhattaVRSceneBuilder]], and validates PlayMode behavior.
3. **Quest Shipping**: [[Build & Push Quest APK Script]] runs [[BuildQuestAPKBatch]] + [[QuestHandTrackingManifestPostProcessor]] under 8GB-safe Gradle caps (`-Xmx2048M`) and deploys via [[OTA Update Server & Manifest]] / [[RavanhattaRemoteUpdater]].
4. **Cinema Video Production**: [[Cross-Platform Render Launchers]] pair [[Offline Audio & Timeline Renderers]] WAV/TSV tracks with [[RenderCinematicVideos (Editor)]] and [[RenderShivTandavSimulation (Editor)]] to output FFmpeg-encoded MP4s.

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Domains Involved**: [[MOC - Asset & Audio Pipelines]], [[MOC - Avatar & Stage]], [[MOC - VR Input & Hands]], [[MOC - Recording & Media]], [[MOC - Quest Build & OTA]], [[MOC - Offline Cinema & Automation]]
- **Key Nodes**: [[Blender Ravanhatta Builder]], [[Blender Ramdev Avatar Dresser]], [[Blender MCP Bridge & Server]], [[Violin & Ravanhatta Audio Banks]], [[3D Models, Prefabs & Stage Art]], [[AgentScripts Automation Suite]], [[RavanhattaVRSceneBuilder]], [[SampleScene & URP Settings]], [[InputSystem Actions & XR Config]], [[Build & Push Quest APK Script]], [[BuildQuestAPKBatch]], [[QuestHandTrackingManifestPostProcessor]], [[OTA Update Server & Manifest]], [[RavanhattaRemoteUpdater]], [[Cross-Platform Render Launchers]], [[Offline Audio & Timeline Renderers]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]], [[QuestVideoRecorder (Android Plugin)]]
