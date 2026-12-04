#!/usr/bin/env bash
# Double-clickable macOS launcher: renders bella_ciao_performance.mp4
# (standing Rajasthani avatar playing Bella Ciao, no app UI, synced Bhopa Ravanhatta audio).
# Options (env vars): BELLA_CIAO_WIDTH/HEIGHT/FPS, BELLA_CIAO_ANGLE (auto|front|pov|close|threeq|side|handL|handR),
#                     BELLA_CIAO_POSTURE (stand|sit), BELLA_CIAO_ENCODER (videotoolbox|libx264), UNITY_BIN, BELLA_CIAO_FFMPEG
set -euo pipefail

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="${REPO_ROOT}/VRRavanhatta"
LOG_FILE="${REPO_ROOT}/unity_bella_ciao_render.log"
PREFERRED_UNITY_VER="$(sed -n 's/^m_EditorVersion: //p' "${PROJECT_DIR}/ProjectSettings/ProjectVersion.txt" 2>/dev/null || true)"

pause_if_tty() { if [ -t 0 ]; then echo ""; read -r -p "Press Enter to close..." _ || true; fi; }
trap 'pause_if_tty' EXIT

find_unity() {
    if [ -n "${UNITY_BIN:-}" ] && [ -x "${UNITY_BIN}" ]; then echo "${UNITY_BIN}"; return; fi
    local pref="/Applications/Unity/Hub/Editor/${PREFERRED_UNITY_VER}/Unity.app/Contents/MacOS/Unity"
    if [ -n "${PREFERRED_UNITY_VER}" ] && [ -x "${pref}" ]; then echo "${pref}"; return; fi
    ls -d /Applications/Unity/Hub/Editor/6000.*/Unity.app/Contents/MacOS/Unity 2>/dev/null | sort -V | tail -1
}

UNITY="$(find_unity)"
if [ -z "${UNITY}" ] || [ ! -x "${UNITY}" ]; then
    echo "[ERROR] Unity 6000.x not found. Install it via Unity Hub or set UNITY_BIN." >&2; exit 1
fi
if [ -z "${BELLA_CIAO_FFMPEG:-}" ]; then
    for c in "$(command -v ffmpeg || true)" "${HOME}/.local/bin/ffmpeg" /opt/homebrew/bin/ffmpeg /usr/local/bin/ffmpeg; do
        if [ -n "$c" ] && [ -x "$c" ]; then export BELLA_CIAO_FFMPEG="$c"; break; fi
    done
fi
if [ -z "${BELLA_CIAO_FFMPEG:-}" ]; then echo "[ERROR] ffmpeg not found (brew install ffmpeg)." >&2; exit 1; fi
if pgrep -f "Unity.app.*-projectPath.*VRRavanhatta" >/dev/null 2>&1; then
    echo "[ERROR] Unity is already open on this project. Close it first." >&2; exit 1
fi
rm -f "${PROJECT_DIR}/Temp/UnityLockfile"

export BELLA_CIAO_WIDTH="${BELLA_CIAO_WIDTH:-1920}"
export BELLA_CIAO_HEIGHT="${BELLA_CIAO_HEIGHT:-1080}"
export BELLA_CIAO_FPS="${BELLA_CIAO_FPS:-30}"
export BELLA_CIAO_ANGLE="${BELLA_CIAO_ANGLE:-auto}"
export BELLA_CIAO_POSTURE="${BELLA_CIAO_POSTURE:-stand}"
export BELLA_CIAO_ENCODER="${BELLA_CIAO_ENCODER:-videotoolbox}"
export BELLA_CIAO_OUT_DIR="${BELLA_CIAO_OUT_DIR:-${REPO_ROOT}}"
export BELLA_CIAO_AUDIO_WAV="${REPO_ROOT}/bella_ciao_audio.wav"
export BELLA_CIAO_TIMELINE_TSV="${REPO_ROOT}/bella_ciao_timeline.tsv"
unset BELLA_CIAO_QA_TIMES || true

echo "Unity   : ${UNITY}"
echo "ffmpeg  : ${BELLA_CIAO_FFMPEG} (${BELLA_CIAO_ENCODER})"
echo "Video   : ${BELLA_CIAO_WIDTH}x${BELLA_CIAO_HEIGHT}@${BELLA_CIAO_FPS} camera=${BELLA_CIAO_ANGLE} posture=${BELLA_CIAO_POSTURE}"
echo "Log     : ${LOG_FILE}"
echo "[START] Rendering (first run imports assets for a few minutes)..."

set +e
"${UNITY}" -batchmode -quit -projectPath "${PROJECT_DIR}" \
    -executeMethod RenderBellaCiaoVideo.RunBatch -logFile "${LOG_FILE}"
CODE=$?
set -e
grep -E "\[BellaCiaoRender\]|error CS" "${LOG_FILE}" | grep -v "Frame " || true
if [ ${CODE} -ne 0 ]; then echo "[FAILED] Unity exited with ${CODE}. See ${LOG_FILE}" >&2; exit ${CODE}; fi
if [ "$BELLA_CIAO_ANGLE" = "auto" ]; then OUTN=bella_ciao_performance.mp4; else OUTN="bella_ciao_${BELLA_CIAO_ANGLE}.mp4"; fi
echo "[DONE] ${BELLA_CIAO_OUT_DIR}/${OUTN}"
