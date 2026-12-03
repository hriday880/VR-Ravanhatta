#!/usr/bin/env bash
set -euo pipefail

# Double-clickable macOS companion to RENDER_SHIV_TANDAV_WINDOWS.bat
# Renders shiv_tandav_vr_pov.mp4 and shiv_tandav_avatar_cam.mp4 in the repo root.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

pause_if_tty() {
    if [ -t 0 ]; then
        echo ""
        read -r -p "Press Enter to close..." _ || true
    fi
}

HAS_ENCODER=0
IS_DRY_RUN=0
for arg in "$@"; do
    case "$arg" in
        --encoder|--encoder=*) HAS_ENCODER=1 ;;
        --dry-run) IS_DRY_RUN=1 ;;
    esac
done

EXTRA_ARGS=()
if [ "$HAS_ENCODER" -eq 0 ]; then
    FF_BIN=""
    if command -v ffmpeg >/dev/null 2>&1; then
        FF_BIN="$(command -v ffmpeg)"
    else
        for fb in "$HOME/.local/bin/ffmpeg" "/opt/homebrew/bin/ffmpeg" "/usr/local/bin/ffmpeg"; do
            if [ -x "$fb" ]; then
                FF_BIN="$fb"
                break
            fi
        done
    fi
    if [ -n "$FF_BIN" ] && "$FF_BIN" -hide_banner -loglevel error -f lavfi -i color=c=black:s=256x256:d=0.1 -c:v h264_videotoolbox -f null - >/dev/null 2>&1; then
        EXTRA_ARGS+=(--encoder videotoolbox)
    else
        EXTRA_ARGS+=(--encoder libx264)
    fi
fi

set +e
"${SCRIPT_DIR}/render_shiv_tandav.sh" "${EXTRA_ARGS[@]}" "$@"
EXIT_CODE=$?
set -e

if [ "$EXIT_CODE" -eq 0 ] && [ "$IS_DRY_RUN" -eq 0 ]; then
    if [ -s "${SCRIPT_DIR}/shiv_tandav_vr_pov.mp4" ]; then
        open -R "${SCRIPT_DIR}/shiv_tandav_vr_pov.mp4" >/dev/null 2>&1 || true
    elif [ -s "${SCRIPT_DIR}/shiv_tandav_avatar_cam.mp4" ]; then
        open -R "${SCRIPT_DIR}/shiv_tandav_avatar_cam.mp4" >/dev/null 2>&1 || true
    fi
fi

if [ "$IS_DRY_RUN" -eq 0 ]; then
    pause_if_tty
fi
exit "$EXIT_CODE"
