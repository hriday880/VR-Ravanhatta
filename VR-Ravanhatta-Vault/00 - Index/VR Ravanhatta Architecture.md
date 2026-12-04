---
type: index
layer: index
color: "#FFD166"
source_files:
  - VRRavanhatta/
  - build_ravanhatta_in_blender.py
  - dress_ramdev_avatar.py
  - ota_update_server.py
  - render_shiv_tandav.py
tags:
  - layer/index
  - moc/root
---

# VR Ravanhatta Architecture

> [!abstract] Repository Knowledge Graph
> **VR Ravanhatta** is a Meta Quest VR & desktop Unity 6000.6 (URP) simulation, interactive learning coach, 3D avatar recorder, and photorealistic cinema rendering pipeline for the traditional Rajasthani bowed string instrument **Ravanhatta**. This vault maps every C#, Java, Python, PowerShell, Shell, Blender, audio, and XR/URP configuration component into a color-coded architectural graph.

## Color-Coded Graph Legend

Open Obsidian **Graph View** (`Cmd+G` / `Ctrl+G`) or [[Architecture Map.canvas]] to explore the clusters. Colors are bound in `.obsidian/graph.json` by folder path:

| Cluster | Color | Hex | Domain MOC | Scope |
| :--- | :--- | :--- | :--- | :--- |
| **00 - Index** | Gold | `#FFD166` | [[VR Ravanhatta Architecture]] | Root hub & spatial [[Architecture Map.canvas]] |
| **01 - Core Instrument & Physics** | Coral Red | `#FF595E` | [[MOC - Core Instrument & Physics]] | Instrument acoustics, Gaj bow tracking/ghungroo bells, collision solver |
| **02 - VR Input & Hands** | Electric Cyan | `#00D2FF` | [[MOC - VR Input & Hands]] | OVRPlugin bare-hand tracking, 24-bone procedural hand mesh, XR & InputSystem |
| **03 - Avatar & Stage** | Warm Saffron | `#FF9F1C` | [[MOC - Avatar & Stage]] | Haveli stage builder, lighting, HUD, Rajasthani Ramdev avatar IK, URP settings |
| **04 - Learning & Music** | Emerald Teal | `#2EC4B6` | [[MOC - Learning & Music]] | 4-stage progressive coach, 19 holographic pads, 3D rhythm highway, song library |
| **05 - Recording & Media** | Vivid Magenta | `#F72585` | [[MOC - Recording & Media]] | 3rd-person avatar studio camera & zero-GC Android `MediaCodec` H.264 recorder |
| **06 - Quest Build & OTA** | Royal Blue | `#4361EE` | [[MOC - Quest Build & OTA]] | ARM64 IL2CPP APK build pipeline, AndroidManifest hand-tracking injector, LAN OTA |
| **07 - Asset & Audio Pipelines** | Violet | `#9B5DE5` | [[MOC - Asset & Audio Pipelines]] | Blender MCP geometry/avatar pipelines, DLS violin & Ravanhatta WAV banks, prefabs |
| **08 - Offline Cinema & Automation** | Lime Green | `#8AC926` | [[MOC - Offline Cinema & Automation]] | 1080p URP batch cinema renderers, Python audio/TSV renderers, cross-platform launchers |
| **09 - Architecture & Flows** | Ice Mint | `#A8DADC` | *Cross-Cutting Flows (below)* | Frame loop, audio synthesis, network/IPC ports, end-to-end release pipeline |

## High-Level System Architecture

```mermaid
flowchart LR
    subgraph Assets["07 Assets & Audio (#9B5DE5)"]
        BL["Blender + MCP"] --> FBX["FBX Models & Textures"]
        DLS["CoreAudio DLS"] --> WAV["ViolinAudio & RavanhattaAudio"]
    end

    subgraph Runtime["Unity Quest / Desktop Runtime"]
        IN["02 VR Input & Hands (#00D2FF)"] --> BOW["01 Core Instrument & Physics (#FF595E)"]
        BOW --> STAGE["03 Avatar & Stage (#FF9F1C)"]
        BOW --> LEARN["04 Learning & Music (#2EC4B6)"]
        STAGE --> REC["05 Recording & Media (#F72585)"]
    end

    subgraph Delivery["06 Build & OTA (#4361EE) / 08 Cinema (#8AC926)"]
        APK["Quest ARM64 APK & LAN OTA"]
        CIN["1080p FFmpeg Cinema MP4s"]
    end

    Assets --> Runtime
    Runtime --> Delivery
```

## Domain Clusters (Tier 1 MOCs)

- [[MOC - Core Instrument & Physics]] — Acoustic engine, swara tuning, bow physics, and collider/analytic anti-penetration.
- [[MOC - VR Input & Hands]] — Meta Quest OVRPlugin bare-hand tracking, 1-Euro filtering, procedural skinned hand meshes, and XR configs.
- [[MOC - Avatar & Stage]] — Haveli courtyard builder, lighting/HUD, Ramdev & Guru avatars, two-bone IK, and URP render assets.
- [[MOC - Learning & Music]] — 4-stage pedagogy, hands-free 3D holographic pads, translucent rhythm highway, and song repertoire.
- [[MOC - Recording & Media]] — Zero-GC 3rd-person avatar studio camera and native Android `MediaCodec` + `MediaMuxer` MP4 writer.
- [[MOC - Quest Build & OTA]] — Headless Quest APK compilation, AndroidManifest permission injection, wireless ADB, and LAN OTA server.
- [[MOC - Asset & Audio Pipelines]] — Blender procedural instrument/avatar builders, `blender-mcp` server, DLS sample synthesis, and StageArt.
- [[MOC - Offline Cinema & Automation]] — Headless URP Director's Cut & Shiv Tandav MP4 renderers, Sargam Python synthesizers, and `AgentScripts`.

## Cross-Cutting Architectural Flows (Tier 3)

- [[VR Runtime Frame Loop]] — Exact execution order across XR tracking, bow physics, audio, IK, learning UI, and recording.
- [[Audio Synthesis & Swara Architecture]] — `Sa = 147.12 Hz / 294.24 Hz` tuning, 13 swara/shruti mappings, `BhopaRavanhattaAudio` / `ViolinAudio` / `RavanhattaAudio` banks, tarab, and ghungroo.
- [[Network & IPC Protocols]] — UDP `:5005` gyro, UDP `:5006` OTA beacon, HTTP `:8090` OTA server, TCP `:9876` Blender MCP, and JNI ring pool.
- [[End-to-End Content & Release Pipeline]] — How Blender assets, WAV banks, Unity runtime, Quest APK, and offline cinema videos fit together.

## Spatial Canvas

- [[Architecture Map.canvas]] — Color-grouped spatial architecture board with directional dependency edges.
