---
type: moc
layer: build-ota
color: "#4361EE"
tags:
  - layer/build-ota
  - moc/domain
up: "[[VR Ravanhatta Architecture]]"
---

# MOC - Quest Build & OTA

> [!abstract] Domain Overview
> The **Quest Build & OTA** layer automates headless Unity Android ARM64 IL2CPP APK builds (`Builds/VRRavanhatta-Quest.apk`), injects Meta Quest hand-tracking permissions into Gradle, and enables wireless OTA tuning and APK delivery over LAN.

## Components in This Cluster

- [[BuildQuestAPKBatch]] — Unity Editor batch builder (`RunBatch()`) configuring Oculus XR Loader and compiling the ARM64 IL2CPP Quest APK.
- [[QuestHandTrackingManifestPostProcessor]] — Gradle post-processor (`IPostGenerateGradleAndroidProject`) injecting Quest V2 high-frequency hand-tracking XML permissions and 8GB-safe Gradle JVM limits.
- [[Build & Push Quest APK Script]] — `build_and_push_quest_apk.sh` orchestrating throttled headless Unity compilation and optional wireless ADB installation.
- [[RavanhattaRemoteUpdater]] — In-app Quest client listening for UDP `:5006` LAN beacons and fetching `manifest.json` / APK updates over HTTP `:8090`.
- [[OTA Update Server & Manifest]] — `ota_update_server.py` + `ota_bundle/manifest.json` broadcasting UDP `:5006` beacons, serving HTTP `:8090` manifests/APKs, and pushing via wireless ADB.

## Cluster Interactions

```mermaid
flowchart LR
    SH["[[Build & Push Quest APK Script]]"] --> BQ["[[BuildQuestAPKBatch]]"]
    BQ --> QMP["[[QuestHandTrackingManifestPostProcessor]]"]
    SH -- "--adb" --> OTA["[[OTA Update Server & Manifest]]"]
    OTA <-- "UDP :5006 + HTTP :8090" --> RU["[[RavanhattaRemoteUpdater]]"]
```

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Related Flows**: [[Network & IPC Protocols]], [[End-to-End Content & Release Pipeline]]
