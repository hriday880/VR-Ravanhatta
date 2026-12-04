---
type: flow
layer: flows
color: "#A8DADC"
tags:
  - layer/flows
  - architecture/network-ipc
up: "[[VR Ravanhatta Architecture]]"
---

# Network & IPC Protocols

> [!abstract] Cross-Cutting Flow
> Catalogs every network socket, HTTP endpoint, native Android JNI ring buffer, and Blender/Unity IPC bridge used across runtime, OTA deployment, and asset authoring.

## Protocol Topology

```mermaid
flowchart LR
    GYRO["External Gyroscope"] -- "UDP :5005" --> RI["[[RavanhattaInstrument]]"]
    OTA["[[OTA Update Server & Manifest]]"] -- "UDP Broadcast :5006" --> RU["[[RavanhattaRemoteUpdater]]"]
    RU -- "HTTP GET :8090 /manifest.json & /Builds/*.apk" --> OTA
    BLPY["[[Blender Ravanhatta Builder]]"] -- "TCP JSON :9876" --> MCP["[[Blender MCP Bridge & Server]]"]
    AG["[[AgentScripts Automation Suite]]"] -- "BlenderBridgeTool :9876" --> MCP
    ACR["[[AvatarCameraRecorder]]"] -- "JNI IntPtr 3-Slot DirectByteBuffer" --> QVR["[[QuestVideoRecorder (Android Plugin)]]"]
```

## Transport Matrix

| Channel | Protocol / Port | Producer | Consumer | Purpose |
| :--- | :--- | :--- | :--- | :--- |
| External Gyro | UDP `:5005` | External sensor | [[RavanhattaInstrument]] | Optional external orientation feed (`gyroUdpPort = 5005`) |
| OTA Discovery | UDP `:5006` | [[OTA Update Server & Manifest]] | [[RavanhattaRemoteUpdater]] | Broadcasts `RAVANHATTA_OTA:http://<LAN_IP>:8090/manifest.json` every `2.5s` |
| OTA HTTP | HTTP `:8090` | [[OTA Update Server & Manifest]] | [[RavanhattaRemoteUpdater]] | Serves `ota_bundle/manifest.json` and `Builds/VRRavanhatta-Quest.apk` |
| Wireless ADB | TCP `:5555` | [[OTA Update Server & Manifest]] (`--push-adb`) | Meta Quest | Installs APK wirelessly (`adb install -r`) |
| Blender MCP | TCP `:9876` | [[Blender Ravanhatta Builder]] / [[AgentScripts Automation Suite]] | [[Blender MCP Bridge & Server]] | Executes `bpy` build commands inside live Blender 4.2 |
| Quest Video | JNI `IntPtr` Ring Pool | [[AvatarCameraRecorder]] | [[QuestVideoRecorder (Android Plugin)]] | Zero-GC 3-slot `DirectByteBuffer` -> `MediaCodec` H.264 MP4 |

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Domains Involved**: [[MOC - Core Instrument & Physics]], [[MOC - Recording & Media]], [[MOC - Quest Build & OTA]], [[MOC - Asset & Audio Pipelines]], [[MOC - Offline Cinema & Automation]]
- **Key Nodes**: [[RavanhattaInstrument]], [[RavanhattaRemoteUpdater]], [[OTA Update Server & Manifest]], [[Blender MCP Bridge & Server]], [[Blender Ravanhatta Builder]], [[AgentScripts Automation Suite]], [[AvatarCameraRecorder]], [[QuestVideoRecorder (Android Plugin)]]
