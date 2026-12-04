---
type: script
layer: assets-blender
color: "#9B5DE5"
source_files:
  - build_ravanhatta_in_blender.py
  - ravanhatta.blend
  - Ravanhatta.fbx
  - Gaj_Bow.fbx
  - blender_ravanhatta_preview.png
  - blender_ravanhatta_angle.png
language: Python
tags:
  - layer/assets-blender
  - component/blender-pipeline
up: "[[MOC - Asset & Audio Pipelines]]"
---

# Blender Ravanhatta Builder

> [!abstract] Component Summary
> `build_ravanhatta_in_blender.py` (424 lines) connects via TCP (`127.0.0.1:9876`) to [[Blender MCP Bridge & Server]] and executes `BLENDER_BUILD_CODE` inside Blender to procedurally sculpt and export `Ravanhatta.fbx` and `Gaj_Bow.fbx` along with `ravanhatta.blend`.

## Pipeline Details

- **Transport**: `send_cmd(cmd_type, params)` streams JSON payloads over TCP socket `127.0.0.1:9876` to the running Blender MCP addon.
- **Procedural Modeling**: Clears the Blender scene and builds the coconut resonator (*katori*), parchment membrane, bamboo neck (*dandi*), tuning pegs, bridge, strings, and curved *Gaj* bow with horsehair and *ghungroo* bells using `bpy`, `bmesh`, and PBR materials (`make_pbr_mat()`).
- **Outputs**: Saves `ravanhatta.blend`, exports `Ravanhatta.fbx` and `Gaj_Bow.fbx`, and captures preview renders (`blender_ravanhatta_preview.png`, `blender_ravanhatta_angle.png`).

## Graph Connections

- **Domain MOC**: [[MOC - Asset & Audio Pipelines]]
- **Depends On**: [[Blender MCP Bridge & Server]]
- **Used By**: [[3D Models, Prefabs & Stage Art]], [[AgentScripts Automation Suite]]
- **Related Flows**: [[Network & IPC Protocols]], [[End-to-End Content & Release Pipeline]]
