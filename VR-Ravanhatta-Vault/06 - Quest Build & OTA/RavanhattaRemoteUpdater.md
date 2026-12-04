---
type: component
layer: build-ota
color: "#4361EE"
source_files:
  - VRRavanhatta/Assets/Scripts/RavanhattaRemoteUpdater.cs
language: C#
tags:
  - layer/build-ota
  - component/unity-runtime
up: "[[MOC - Quest Build & OTA]]"
---

# RavanhattaRemoteUpdater

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/RavanhattaRemoteUpdater.cs` (250 lines) is the in-app OTA client running on the headset/desktop. It discovers the host OTA server via UDP broadcast (`5006`), downloads `manifest.json` (`8090`), hot-patches instrument/learn parameters at runtime, and optionally fetches updated Quest APKs.

## Protocol & Hot-Patch Fields (`RemoteManifest`)

- **Network Endpoints**:
  - UDP discovery listener on `discoveryUdpPort = 5006` (`StartDiscoveryListener()`, `PollDiscoveryBeacon()`).
  - HTTP `UnityWebRequest` manifest fetch (`manifestUrl = "http://127.0.0.1:8090/manifest.json"`, `CheckManifestCoroutine()`).
- **Live-Patched Parameters** (`ApplyManifestJson()`):
  - Acoustic tuning: `madhyaSaHz` (`294.24f`), `mandraSaHz` (`147.12f`), `droneLevel`, `tarabLevel`, `useViolinSound` -> [[RavanhattaInstrument]]
  - Ergonomics: `shoulderRestMode`, `shoulderPitch`, `shoulderYaw`, `shoulderRoll`
  - Learning defaults: `learnModeEnabled`, `defaultStage`, `defaultMelodyIndex` -> [[RavanhattaLearnController]]
  - Binary update: `apkUrl` -> `DownloadAndInstallQuestApk()`

## Graph Connections

- **Domain MOC**: [[MOC - Quest Build & OTA]]
- **Depends On**: [[OTA Update Server & Manifest]]
- **Used By**: [[RavanhattaVRSceneBuilder]], [[RavanhattaInstrument]], [[GajBowController]], [[RavanhattaLearnController]]
- **Related Flows**: [[Network & IPC Protocols]], [[End-to-End Content & Release Pipeline]]
