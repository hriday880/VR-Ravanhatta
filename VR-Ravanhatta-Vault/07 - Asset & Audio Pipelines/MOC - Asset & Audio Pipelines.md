---
type: moc
layer: assets-blender
color: "#9B5DE5"
tags:
  - layer/assets-blender
  - moc/domain
up: "[[VR Ravanhatta Architecture]]"
---

# MOC - Asset & Audio Pipelines

> [!abstract] Domain Overview
> The **Asset & Audio Pipelines** layer generates all 3D models, PBR cloth/skin textures, Unity prefabs, and studio-quality seamless audio loops from Blender scripts and macOS CoreAudio DLS wavetables.

## Components in This Cluster

- [[Blender Ravanhatta Builder]] — `build_ravanhatta_in_blender.py` sending procedural geometry scripts to Blender over TCP `:9876` to craft `ravanhatta.blend`, `Ravanhatta.fbx`, and `Gaj_Bow.fbx`.
- [[Blender Ramdev Avatar Dresser]] — `dress_ramdev_avatar.py` dressing the base Ramdev character in Rajasthani *pagdi*, *angarkha*, *dhoti*, *taveez*, and *mojari* with synthesized PBR textures (`RajasthaniAvatar.fbx`).
- [[Blender MCP Bridge & Server]] — `start_blender_mcp.py` + vendored `blender-mcp/` server providing a TCP `:9876` execution bridge between Blender 4.2, Python builders, and Unity MCP.
- [[Violin & Ravanhatta Audio Banks]] — `build_bhopa_ravanhatta_samples.py` (15-clip Option 1 `BhopaRavanhattaAudio` bank), `build_violin_samples.py` (`ViolinAudio`), `RavanhattaAudio` loops, `Ravanahatha_Math_Report.json`, and `sound_palette_tests/`.
- [[3D Models, Prefabs & Stage Art]] — Imported FBX assets, Unity prefabs (`Ravanhatta.prefab`, `Gaj_Bow.prefab`), and `Resources/StageArt/art_1..6.jpg`.

## Cluster Interactions

```mermaid
flowchart LR
    MCP["[[Blender MCP Bridge & Server]]"] --> RB["[[Blender Ravanhatta Builder]]"]
    RB --> MOD["[[3D Models, Prefabs & Stage Art]]"]
    AD["[[Blender Ramdev Avatar Dresser]]"] --> MOD
    AUD["[[Violin & Ravanhatta Audio Banks]]"] --> RI["[[RavanhattaInstrument]]"]
    MOD --> SB["[[RavanhattaVRSceneBuilder]]"]
```

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Related Flows**: [[Audio Synthesis & Swara Architecture]], [[Network & IPC Protocols]], [[End-to-End Content & Release Pipeline]]
