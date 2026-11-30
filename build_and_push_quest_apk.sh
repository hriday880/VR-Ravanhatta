#!/usr/bin/env bash
set -euo pipefail

PROJECT_DIR="/Users/admin/Downloads/vr ravanhatta/VRRavanhatta"
APK_OUT="/Users/admin/Downloads/vr ravanhatta/Builds/VRRavanhatta-Quest.apk"
UNITY_VER="6000.6.6f1"
UNITY_BIN="/Applications/Unity/Hub/Editor/${UNITY_VER}/Unity.app/Contents/MacOS/Unity"
ANDROID_ENGINE="/Applications/Unity/Hub/Editor/${UNITY_VER}/PlaybackEngines/AndroidPlayer"

if [[ ! -d "${ANDROID_ENGINE}" ]]; then
  echo "[1/3] Installing Unity ${UNITY_VER} Android Build Support + SDK/NDK + OpenJDK..."
  unity editors module add "${UNITY_VER}" -m android --child-modules --accept-eula --non-interactive
fi

echo "[2/3] Building Meta Quest 6DoF VR ARM64 IL2CPP APK (Oculus XR Loader, 8GB-safe throttled)..."
rm -f "${PROJECT_DIR}/Temp/UnityLockfile"
nice -n 10 env -u CPLUS_INCLUDE_PATH -u C_INCLUDE_PATH -u CPATH -u SDKROOT \
  GRADLE_OPTS="-Xmx2048m -Dorg.gradle.daemon=false -Dorg.gradle.workers.max=2" \
  "${UNITY_BIN}" -batchmode -nographics -quit \
  -projectPath "${PROJECT_DIR}" \
  -buildTarget Android \
  -job-worker-count 2 -background-job-worker-count 1 -asset-garbage-collectors 1 \
  -executeMethod BuildQuestAPKBatch.RunBatch \
  -logFile "/Users/admin/Downloads/vr ravanhatta/unity_apk_build.log"

if [[ "${1:-}" == "--adb" && -n "${2:-}" ]]; then
  echo "[3/3] Pushing APK wirelessly to Meta Quest at ${2}..."
  python3 "/Users/admin/Downloads/vr ravanhatta/ota_update_server.py" --push-adb "${2}"
else
  echo "[3/3] VR APK ready at ${APK_OUT}. Run: python3 '/Users/admin/Downloads/vr ravanhatta/ota_update_server.py' to serve OTA updates on LAN!"
fi
