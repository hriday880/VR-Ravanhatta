#!/usr/bin/env bash
set -euo pipefail

# Double-clickable macOS launcher for Photorealistic Multi-Angle Ravanhatta Cinema Render
# (Both "Shiv Tandav Stotram" and "Happy Birthday" synced to BhopaRavanhattaAudio).

REPO_ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="${REPO_ROOT}/VRRavanhatta"
BHOPA_DIR="${PROJECT_DIR}/Assets/Resources/BhopaRavanhattaAudio"
TANDAV_WAV="${REPO_ROOT}/shiv_tandav_audio.wav"
TANDAV_TSV="${REPO_ROOT}/shiv_tandav_timeline.tsv"
BDAY_WAV="${REPO_ROOT}/happy_birthday_audio.wav"
BDAY_TSV="${REPO_ROOT}/happy_birthday_timeline.tsv"
LOG_FILE="${REPO_ROOT}/unity_cinematic_render.log"

PREFERRED_UNITY_VER="6000.6.6f1"

# === Configurable Defaults (override via env vars or CLI flags) ===
SONG="${CINEMATIC_SONG:-both}"
REELS="${CINEMATIC_REELS:-master,closeup}"
WIDTH="${CINEMATIC_WIDTH:-1920}"
HEIGHT="${CINEMATIC_HEIGHT:-1080}"
FPS="${CINEMATIC_FPS:-30}"
DURATION="${CINEMATIC_DURATION:--1}"
ENCODER="${CINEMATIC_ENCODER:-auto}"
OUT_DIR="${CINEMATIC_OUT_DIR:-${REPO_ROOT}/CinematicVideos}"
QA_DIR="${CINEMATIC_QA_DIR:-}"
EXPLICIT_UNITY="${UNITY_BIN:-}"
EXPLICIT_FFMPEG="${FFMPEG_BIN:-}"
DRY_RUN=0

pause_if_tty() {
    if [ -t 0 ]; then
        echo ""
        read -r -p "Press Enter to close..." _ || true
    fi
}

to_lower() {
    printf '%s' "$1" | tr '[:upper:]' '[:lower:]'
}

usage() {
    cat <<'EOF'
Usage: ./RENDER_CINEMATIC_VIDEOS_MAC.command [options]
  --song <both|shiv_tandav|happy_birthday>   Default: both
  --reels <csv>                              master, closeup, pov, low_hero, ots_pov, crane_sweep (default: master,closeup)
  --width <px>                               Default: 1920
  --height <px>                              Default: 1080
  --fps <n>                                  Default: 30
  --duration <sec>                           Override duration (default: WAV length)
  --encoder <auto|videotoolbox|libx264>      Default: auto
  --out-dir <dir>                            Default: ./CinematicVideos
  --qa-dir <dir>                             Optional PNG QA frames folder
  --unity <path>                             Explicit Unity binary path
  --ffmpeg <path>                            Explicit ffmpeg binary path
  --dry-run                                  Validate paths and print exact command without launching Unity
EOF
}

while [ $# -gt 0 ]; do
    case "$1" in
        --song) SONG="$2"; shift 2 ;;
        --reels) REELS="$2"; shift 2 ;;
        --width) WIDTH="$2"; shift 2 ;;
        --height) HEIGHT="$2"; shift 2 ;;
        --fps) FPS="$2"; shift 2 ;;
        --duration) DURATION="$2"; shift 2 ;;
        --encoder) ENCODER="$2"; shift 2 ;;
        --out-dir) OUT_DIR="$2"; shift 2 ;;
        --qa-dir) QA_DIR="$2"; shift 2 ;;
        --unity) EXPLICIT_UNITY="$2"; shift 2 ;;
        --ffmpeg) EXPLICIT_FFMPEG="$2"; shift 2 ;;
        --dry-run) DRY_RUN=1; shift ;;
        -h|--help) usage; exit 0 ;;
        *) echo "[ERROR] Unknown argument: $1" >&2; usage; pause_if_tty; exit 2 ;;
    esac
done

SONG="$(to_lower "$SONG")"
REELS="$(to_lower "$REELS")"
ENCODER="$(to_lower "$ENCODER")"

case "$SONG" in
    both|all|shiv_tandav|happy_birthday) ;;
    *) echo "[ERROR] Invalid --song '$SONG'. Expected both, shiv_tandav, or happy_birthday." >&2; pause_if_tty; exit 1 ;;
esac

# Validate project & assets
if [ ! -d "$PROJECT_DIR" ]; then
    echo "[ERROR] Unity project folder not found: $PROJECT_DIR" >&2
    pause_if_tty
    exit 1
fi
if [ ! -d "$BHOPA_DIR" ]; then
    echo "[WARN] BhopaRavanhattaAudio folder not found at '$BHOPA_DIR' — Unity will fall back to synthesized/legacy audio."
fi

SONG_KEYS=()
if [ "$SONG" = "both" ] || [ "$SONG" = "all" ] || [ "$SONG" = "shiv_tandav" ]; then
    if [ ! -f "$TANDAV_WAV" ] || [ ! -f "$TANDAV_TSV" ]; then
        echo "[ERROR] Missing shiv_tandav_audio.wav or shiv_tandav_timeline.tsv in $REPO_ROOT" >&2
        pause_if_tty
        exit 1
    fi
    SONG_KEYS+=("shiv_tandav")
fi
if [ "$SONG" = "both" ] || [ "$SONG" = "all" ] || [ "$SONG" = "happy_birthday" ]; then
    if [ ! -f "$BDAY_WAV" ] || [ ! -f "$BDAY_TSV" ]; then
        echo "[ERROR] Missing happy_birthday_audio.wav or happy_birthday_timeline.tsv in $REPO_ROOT" >&2
        pause_if_tty
        exit 1
    fi
    SONG_KEYS+=("happy_birthday")
fi

REEL_LIST=()
OLD_IFS="$IFS"
IFS=','
for raw_reel in $REELS; do
    r="$(printf '%s' "$raw_reel" | tr -d '[:space:]')"
    [ -z "$r" ] && continue
    case "$r" in
        master|closeup|pov|low_hero|ots_pov|crane_sweep) REEL_LIST+=("$r") ;;
        *) IFS="$OLD_IFS"; echo "[ERROR] Unsupported reel '$r'. Supported: master, closeup, pov, low_hero, ots_pov, crane_sweep." >&2; pause_if_tty; exit 1 ;;
    esac
done
IFS="$OLD_IFS"
if [ "${#REEL_LIST[@]}" -eq 0 ]; then
    REEL_LIST=("master" "closeup")
fi

# Find Unity Editor on macOS
find_unity() {
    if [ -n "$EXPLICIT_UNITY" ] && [ -x "$EXPLICIT_UNITY" ]; then
        printf '%s' "$EXPLICIT_UNITY"
        return 0
    fi
    local pref="/Applications/Unity/Hub/Editor/${PREFERRED_UNITY_VER}/Unity.app/Contents/MacOS/Unity"
    if [ -x "$pref" ]; then
        printf '%s' "$pref"
        return 0
    fi
    local newest=""
    local d
    for d in /Applications/Unity/Hub/Editor/*/Unity.app/Contents/MacOS/Unity; do
        if [ -x "$d" ]; then
            newest="$d"
        fi
    done
    if [ -n "$newest" ]; then
        printf '%s' "$newest"
        return 0
    fi
    return 1
}

# Find ffmpeg on macOS
find_ffmpeg() {
    if [ -n "$EXPLICIT_FFMPEG" ] && [ -x "$EXPLICIT_FFMPEG" ]; then
        printf '%s' "$EXPLICIT_FFMPEG"
        return 0
    fi
    if command -v ffmpeg >/dev/null 2>&1; then
        command -v ffmpeg
        return 0
    fi
    local fb
    for fb in "$HOME/.local/bin/ffmpeg" "/opt/homebrew/bin/ffmpeg" "/usr/local/bin/ffmpeg" "/usr/bin/ffmpeg"; do
        if [ -x "$fb" ]; then
            printf '%s' "$fb"
            return 0
        fi
    done
    return 1
}

if ! UNITY_BIN="$(find_unity)"; then
    echo "[ERROR] Could not locate Unity Editor (${PREFERRED_UNITY_VER} or Hub install). Pass --unity or set UNITY_BIN." >&2
    pause_if_tty
    exit 1
fi

if ! FFMPEG_BIN="$(find_ffmpeg)"; then
    echo "[ERROR] Could not locate ffmpeg. Install via Homebrew ('brew install ffmpeg') or pass --ffmpeg." >&2
    pause_if_tty
    exit 1
fi

# Resolve encoder
if [ "$ENCODER" = "auto" ]; then
    if "$FFMPEG_BIN" -hide_banner -loglevel error -f lavfi -i color=c=black:s=256x256:d=0.1 -c:v h264_videotoolbox -f null - >/dev/null 2>&1; then
        ENCODER="videotoolbox"
    else
        ENCODER="libx264"
    fi
fi

# Lockfile check
LOCKFILE="${PROJECT_DIR}/Temp/UnityLockfile"
if [ -f "$LOCKFILE" ]; then
    if pgrep -f "Unity.app/Contents/MacOS/Unity" >/dev/null 2>&1; then
        if [ "$DRY_RUN" -eq 1 ]; then
            echo "[WARN] Unity Editor appears to be open; close it before rendering."
        else
            echo "[ERROR] Unity Editor is currently open. Close Unity first so batch render does not collide." >&2
            pause_if_tty
            exit 1
        fi
    elif [ "$DRY_RUN" -eq 0 ]; then
        rm -f "$LOCKFILE"
        echo "[INFO] Cleared stale UnityLockfile."
    fi
fi

REELS_JOINED="$(IFS=','; echo "${REEL_LIST[*]}")"
OUT_LIST=()
for sk in "${SONG_KEYS[@]}"; do
    for rl in "${REEL_LIST[@]}"; do
        OUT_LIST+=("${OUT_DIR}/${sk}_cinematic_${rl}.mp4")
    done
done

echo ""
echo "============================================================"
echo "  Photorealistic Multi-Angle Ravanhatta Cinema Renderer (Mac)"
echo "============================================================"
echo "Unity    : ${UNITY_BIN}"
echo "Project  : ${PROJECT_DIR}"
echo "ffmpeg   : ${FFMPEG_BIN} (encoder=${ENCODER})"
echo "Songs    : ${SONG_KEYS[*]}"
echo "Reels    : ${REELS_JOINED}"
echo "Video    : ${WIDTH}x${HEIGHT} @ ${FPS} fps (ACES + Bokeh DOF + SMAA + 4x MSAA)"
echo "Log      : ${LOG_FILE}"
for o in "${OUT_LIST[@]}"; do
    echo "Output   : ${o}"
done

if [ "$DRY_RUN" -eq 1 ]; then
    echo ""
    echo "[DRY RUN] Command:"
    echo "\"${UNITY_BIN}\" -batchmode -quit -buildTarget OSXUniversal -projectPath \"${PROJECT_DIR}\" -executeMethod RenderCinematicVideos.RunBatch -logFile \"${LOG_FILE}\""
    exit 0
fi

mkdir -p "$OUT_DIR"
rm -f "$LOG_FILE"

export CINEMATIC_SONG="$SONG"
export CINEMATIC_REELS="$REELS_JOINED"
export CINEMATIC_WIDTH="$WIDTH"
export CINEMATIC_HEIGHT="$HEIGHT"
export CINEMATIC_FPS="$FPS"
export CINEMATIC_DURATION="$DURATION"
export CINEMATIC_ENCODER="$ENCODER"
export CINEMATIC_TANDAV_WAV="$TANDAV_WAV"
export CINEMATIC_TANDAV_TSV="$TANDAV_TSV"
export CINEMATIC_BDAY_WAV="$BDAY_WAV"
export CINEMATIC_BDAY_TSV="$BDAY_TSV"
export CINEMATIC_OUT_DIR="$OUT_DIR"
export CINEMATIC_FFMPEG="$FFMPEG_BIN"
export CINEMATIC_QA_DIR="$QA_DIR"

echo ""
echo "[START] Launching Unity URP Photorealistic Cinema Render..."
START_TS="$(date +%s)"

"$UNITY_BIN" \
    -batchmode \
    -quit \
    -buildTarget OSXUniversal \
    -projectPath "$PROJECT_DIR" \
    -executeMethod RenderCinematicVideos.RunBatch \
    -logFile "$LOG_FILE" &
UNITY_PID=$!

LAST_LINES=0
while kill -0 "$UNITY_PID" >/dev/null 2>&1; do
    sleep 1
    if [ -f "$LOG_FILE" ]; then
        CUR_LINES="$(wc -l < "$LOG_FILE" | tr -d '[:space:]')"
        if [ "${CUR_LINES:-0}" -gt "$LAST_LINES" ]; then
            sed -n "$((LAST_LINES + 1)),${CUR_LINES}p" "$LOG_FILE" | grep -E '\[CinematicRender\]|error CS|Exception|Shader compiler' || true
            LAST_LINES="$CUR_LINES"
        fi
    fi
done

set +e
wait "$UNITY_PID"
UNITY_EXIT=$?
set -e

if [ -f "$LOG_FILE" ]; then
    CUR_LINES="$(wc -l < "$LOG_FILE" | tr -d '[:space:]')"
    if [ "${CUR_LINES:-0}" -gt "$LAST_LINES" ]; then
        sed -n "$((LAST_LINES + 1)),${CUR_LINES}p" "$LOG_FILE" | grep -E '\[CinematicRender\]|error CS|Exception' || true
    fi
fi

ELAPSED="$(( $(date +%s) - START_TS ))"
if [ "$UNITY_EXIT" -ne 0 ]; then
    echo ""
    echo "[ERROR] Unity exited with code ${UNITY_EXIT} after ${ELAPSED}s. Check log: ${LOG_FILE}" >&2
    pause_if_tty
    exit "$UNITY_EXIT"
fi

for o in "${OUT_LIST[@]}"; do
    if [ ! -s "$o" ]; then
        echo ""
        echo "[ERROR] Expected MP4 output missing or empty: $o" >&2
        pause_if_tty
        exit 1
    fi
done

echo ""
echo "[SUCCESS] Rendered ${#OUT_LIST[@]} cinematic videos in ${ELAPSED}s:"
for o in "${OUT_LIST[@]}"; do
    echo "  -> $o"
done

open -R "${OUT_LIST[0]}" >/dev/null 2>&1 || true
pause_if_tty
exit 0
