---
type: tool
layer: assets-blender
color: "#9B5DE5"
source_files:
  - start_blender_mcp.py
  - blender-mcp/main.py
  - blender-mcp/addon.py
  - blender-mcp/src/blender_mcp/server.py
language: Python
tags:
  - layer/assets-blender
  - component/mcp-bridge
up: "[[MOC - Asset & Audio Pipelines]]"
---

# Blender MCP Bridge & Server

> [!abstract] Component Summary
> `start_blender_mcp.py` (112 lines) together with the vendored `blender-mcp/` package runs a background-pump Blender socket addon on `127.0.0.1:9876` and an MCP server (`blender_mcp/server.py`) connecting Blender 4.2, Python asset generators, and Unity MCP.

## Architecture

- `start_blender_mcp.py`: Loads `addon.py` inside Blender, patches screenshot handling (`patch_screenshot()`), starts the TCP server on port `9876`, and pumps Blender timers cleanly in background mode (`blender_mcp_boot.log`).
- `blender-mcp/src/blender_mcp/`: Full MCP Python package (`server.py`, `addon_manager.py`, `blender_scripts.py`, `safe_mode.py`, `generation.py`, `trajectory.py`) with automated tests under `blender-mcp/tests/`.
- **Dual Consumers**: Driven directly by [[Blender Ravanhatta Builder]] over raw TCP JSON and by Unity's `ImportFromBlender` via `MCPForUnity`'s `BlenderBridgeTool` ([[AgentScripts Automation Suite]]).

## Graph Connections

- **Domain MOC**: [[MOC - Asset & Audio Pipelines]]
- **Used By**: [[Blender Ravanhatta Builder]], [[AgentScripts Automation Suite]]
- **Related Flows**: [[Network & IPC Protocols]], [[End-to-End Content & Release Pipeline]]
