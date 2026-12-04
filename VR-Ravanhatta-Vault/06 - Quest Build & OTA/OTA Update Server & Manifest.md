---
type: script
layer: build-ota
color: "#4361EE"
source_files:
  - ota_update_server.py
  - ota_bundle/manifest.json
language: Python / JSON
tags:
  - layer/build-ota
  - component/server
up: "[[MOC - Quest Build & OTA]]"
---

# OTA Update Server & Manifest

> [!abstract] Component Summary
> `ota_update_server.py` (97 lines) and `ota_bundle/manifest.json` (v`1.3.0`) form the LAN over-the-air distribution host for live calibration manifests, Quest APK downloads, and wireless ADB deployment.

## Server Architecture

- **HTTP Server (Port `8090`)**: `MultiRootHandler` maps `/Builds/*` to `Builds/` (serving `VRRavanhatta-Quest.apk`) and all other paths to `ota_bundle/` (serving `manifest.json`). Automatically rewrites `apkUrl` with the host's detected LAN IP (`get_lan_ip()`).
- **UDP Discovery Beacon (Port `5006`)**: `beacon_loop()` broadcasts `RAVANHATTA_OTA:http://<LAN_IP>:8090/manifest.json` every `2.5s` to `255.255.255.255:5006`.
- **Wireless ADB Push (`--push-adb <IP>`)**: Runs `adb connect <IP>:5555` and `adb -s <IP>:5555 install -r Builds/VRRavanhatta-Quest.apk`.
- **`ota_bundle/manifest.json`**: Publishes version `1.3.0`, `madhyaSaHz: 294.24`, `mandraSaHz: 147.12`, `droneLevel: 0.28`, `tarabLevel: 0.24`, `useViolinSound: true`, `shoulderRestMode: true`, and `learnModeEnabled: true`.

## Graph Connections

- **Domain MOC**: [[MOC - Quest Build & OTA]]
- **Used By**: [[RavanhattaRemoteUpdater]], [[Build & Push Quest APK Script]]
- **Related Flows**: [[Network & IPC Protocols]], [[End-to-End Content & Release Pipeline]]
