---
type: script
layer: build-ota
color: "#4361EE"
source_files:
  - build_and_push_quest_apk.sh
language: Bash
tags:
  - layer/build-ota
  - component/cli-script
up: "[[MOC - Quest Build & OTA]]"
---

# Build & Push Quest APK Script

> [!abstract] Component Summary
> `build_and_push_quest_apk.sh` (31 lines) is the one-command macOS shell pipeline that verifies Unity `6000.6.6f1` Android build support, runs a throttled `-batchmode` Quest APK build, and optionally deploys over Wi-Fi ADB.

## Execution Flow

1. Checks `/Applications/Unity/Hub/Editor/6000.6.6f1/PlaybackEngines/AndroidPlayer` and installs the Android module if missing.
2. Clears `VRRavanhatta/Temp/UnityLockfile` and launches Unity at `nice -n 10` with throttled worker counts (`-job-worker-count 2 -background-job-worker-count 1`) and `GRADLE_OPTS="-Xmx2048m -Dorg.gradle.daemon=false -Dorg.gradle.workers.max=2"`, calling `-executeMethod BuildQuestAPKBatch.RunBatch` and logging to `unity_apk_build.log`.
3. If `--adb <QUEST_IP>` is passed, invokes `python3 ota_update_server.py --push-adb <QUEST_IP>` to push `Builds/VRRavanhatta-Quest.apk` wirelessly.

## Graph Connections

- **Domain MOC**: [[MOC - Quest Build & OTA]]
- **Depends On**: [[BuildQuestAPKBatch]], [[OTA Update Server & Manifest]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]]
