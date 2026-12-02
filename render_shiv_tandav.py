#!/usr/bin/env python3
"""
Cross-platform launcher for rendering the Shiv Tandav dual videos synced to
shiv_tandav_audio.wav + shiv_tandav_timeline.tsv:
  1) shiv_tandav_vr_pov.mp4      (First-person seated VR-POV)
  2) shiv_tandav_avatar_cam.mp4  (3rd-person "Record Yourself" Rajasthani avatar view)

Usage examples:
  ./render_shiv_tandav.sh
  ./render_shiv_tandav.sh --encoder nvenc
  ./render_shiv_tandav.sh --mode avatar --angle front --duration 20
  python3 render_shiv_tandav.py --dry-run
"""

import argparse
import glob
import os
import platform
import re
import shutil
import subprocess
import sys
import threading
import time
import wave
from pathlib import Path
from typing import List, Optional, Tuple


PREFERRED_UNITY_VER = "6000.6.6f1"


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Render clean cinematic Shiv Tandav VR-POV and 3rd-person Avatar MP4 videos via Unity GPU batchmode."
    )
    parser.add_argument(
        "--mode",
        choices=("both", "pov", "avatar"),
        default="both",
        help="Which video(s) to render (default: both).",
    )
    parser.add_argument(
        "--angle",
        choices=("auto", "front", "close", "side", "orbit"),
        default="auto",
        help="3rd-person avatar camera framing: auto cycles smoothly across shlokas, or lock front/close/side/orbit (default: auto).",
    )
    parser.add_argument("--width", type=int, default=1280, help="Output video width in pixels (default: 1280).")
    parser.add_argument("--height", type=int, default=720, help="Output video height in pixels (default: 720).")
    parser.add_argument("--fps", type=int, default=24, help="Output frame rate (default: 24).")
    parser.add_argument(
        "--duration",
        type=float,
        default=None,
        help="Override render duration in seconds (default: auto-detected from shiv_tandav_audio.wav).",
    )
    parser.add_argument(
        "--encoder",
        choices=("libx264", "nvenc", "videotoolbox"),
        default="libx264",
        help="ffmpeg H.264 video encoder (default: libx264; use nvenc on NVIDIA GPUs, videotoolbox on Apple Silicon).",
    )
    parser.add_argument("--out-dir", default=None, help="Output directory for MP4 files (default: repo root).")
    parser.add_argument("--qa-dir", default="", help="Optional directory to save PNG QA frames.")
    parser.add_argument("--audio", default=None, help="Path to 48kHz stereo WAV audio (default: <repo>/shiv_tandav_audio.wav).")
    parser.add_argument("--timeline", default=None, help="Path to synced note timeline TSV (default: <repo>/shiv_tandav_timeline.tsv).")
    parser.add_argument("--unity", default=None, help="Explicit path to Unity Editor executable.")
    parser.add_argument("--ffmpeg", default=None, help="Explicit path to ffmpeg executable.")
    parser.add_argument("--log-file", default=None, help="Unity batch log path (default: <repo>/unity_shiv_tandav_render.log).")
    parser.add_argument("--dry-run", action="store_true", help="Validate paths and print exact command without launching Unity.")
    return parser.parse_args()


def _ver_sort_key(path_str: str) -> Tuple[int, ...]:
    nums = [int(n) for n in re.findall(r"\d+", path_str)]
    return tuple(nums)


def detect_unity(explicit: Optional[str]) -> str:
    candidates: List[str] = []
    if explicit:
        candidates.append(explicit)
    env_unity = os.environ.get("UNITY_BIN", "").strip()
    if env_unity:
        candidates.append(env_unity)

    system = platform.system()
    if system == "Darwin":
        candidates.append(f"/Applications/Unity/Hub/Editor/{PREFERRED_UNITY_VER}/Unity.app/Contents/MacOS/Unity")
        found = sorted(
            glob.glob("/Applications/Unity/Hub/Editor/6000.*/Unity.app/Contents/MacOS/Unity"),
            key=_ver_sort_key,
            reverse=True,
        )
        candidates.extend(found)
    elif system == "Windows":
        pf = os.environ.get("ProgramFiles", r"C:\Program Files")
        candidates.append(os.path.join(pf, "Unity", "Hub", "Editor", PREFERRED_UNITY_VER, "Editor", "Unity.exe"))
        found = sorted(
            glob.glob(os.path.join(pf, "Unity", "Hub", "Editor", "6000.*", "Editor", "Unity.exe")),
            key=_ver_sort_key,
            reverse=True,
        )
        candidates.extend(found)
    else:
        home = str(Path.home())
        candidates.append(os.path.join(home, "Unity", "Hub", "Editor", PREFERRED_UNITY_VER, "Editor", "Unity"))
        candidates.append("/opt/unity/Editor/Unity")
        found = sorted(
            glob.glob(os.path.join(home, "Unity", "Hub", "Editor", "6000.*", "Editor", "Unity")),
            key=_ver_sort_key,
            reverse=True,
        )
        candidates.extend(found)

    for c in candidates:
        if c and Path(c).is_file():
            return str(Path(c).resolve())

    raise FileNotFoundError(
        f"Could not locate Unity Editor ({PREFERRED_UNITY_VER} or 6000.*). "
        "Pass --unity <path-to-Unity-binary> or set UNITY_BIN."
    )


def detect_ffmpeg(explicit: Optional[str]) -> str:
    candidates: List[str] = []
    if explicit:
        candidates.append(explicit)
    env_ff = os.environ.get("FFMPEG_BIN", "").strip()
    if env_ff:
        candidates.append(env_ff)
    which_ff = shutil.which("ffmpeg")
    if which_ff:
        candidates.append(which_ff)
    candidates.extend([
        str(Path.home() / ".local" / "bin" / "ffmpeg"),
        "/opt/homebrew/bin/ffmpeg",
        "/usr/local/bin/ffmpeg",
        "/usr/bin/ffmpeg",
    ])
    for c in candidates:
        if c and Path(c).is_file():
            return str(Path(c).resolve())

    raise FileNotFoundError(
        "Could not locate ffmpeg. Install ffmpeg and ensure it is on PATH, or pass --ffmpeg <path>."
    )


def ensure_audio_wav(repo_root: Path, audio_path: Path, dry_run: bool) -> Path:
    if audio_path.is_file() and audio_path.stat().st_size > 44:
        return audio_path

    synth_script = repo_root / "render_shiv_tandav_video.py"
    if dry_run:
        raise FileNotFoundError(
            f"Missing audio WAV at {audio_path}. Run 'python3 \"{synth_script}\"' first to synthesize it."
        )

    if not synth_script.is_file():
        raise FileNotFoundError(f"Missing audio WAV ({audio_path}) and synthesizer ({synth_script}).")

    print(f"[INFO] {audio_path.name} not found; attempting synthesis via {synth_script.name}...")
    res = subprocess.run([sys.executable, str(synth_script)], cwd=str(repo_root))
    if res.returncode != 0 or not audio_path.is_file():
        raise RuntimeError(
            f"Failed to synthesize {audio_path}. Ensure numpy/scipy are installed and run: python3 \"{synth_script}\""
        )
    return audio_path


def read_wav_duration_sec(audio_path: Path) -> float:
    with wave.open(str(audio_path), "rb") as wf:
        sr = wf.getframerate()
        nframes = wf.getnframes()
        if sr <= 0:
            raise ValueError(f"Invalid WAV sample rate in {audio_path}")
        return nframes / float(sr)


def is_unity_editor_running(project_dir: Path) -> bool:
    system = platform.system()
    proj_str = str(project_dir)
    try:
        if system == "Windows":
            out = subprocess.check_output(["tasklist", "/FI", "IMAGENAME eq Unity.exe"], text=True, stderr=subprocess.DEVNULL)
            return "Unity.exe" in out
        out = subprocess.check_output(["ps", "-ax", "-o", "pid=,command="], text=True, stderr=subprocess.DEVNULL)
        for line in out.splitlines():
            low = line.lower()
            if "unity" in low and (proj_str.lower() in low or "unity.app/contents/macos/unity" in low or "/editor/unity" in low):
                return True
    except Exception:
        return False
    return False


def check_lockfile(project_dir: Path, dry_run: bool) -> None:
    lockfile = project_dir / "Temp" / "UnityLockfile"
    if not lockfile.exists():
        return
    if is_unity_editor_running(project_dir):
        msg = (
            f"Unity appears to be running on {project_dir} (lockfile: {lockfile}). "
            "Close the Unity Editor first so batchmode does not collide."
        )
        if dry_run:
            print(f"[WARN] {msg}")
            return
        raise RuntimeError(msg)
    if dry_run:
        print(f"[INFO] Stale UnityLockfile present at {lockfile} (no running Unity detected; will clear on run).")
    else:
        try:
            lockfile.unlink()
            print(f"[INFO] Cleared stale UnityLockfile: {lockfile}")
        except OSError as exc:
            raise RuntimeError(f"Unable to remove stale UnityLockfile {lockfile}: {exc}")


def tail_unity_log(log_path: Path, stop_event: threading.Event) -> None:
    pos = 0
    while not stop_event.is_set():
        if log_path.is_file():
            try:
                with open(log_path, "r", encoding="utf-8", errors="replace") as fh:
                    fh.seek(pos)
                    chunk = fh.read()
                    pos = fh.tell()
                if chunk:
                    for line in chunk.splitlines():
                        if "[ShivTandavRender]" in line or "error CS" in line or "Error:" in line or "Exception" in line:
                            print(line, flush=True)
            except OSError:
                pass
        stop_event.wait(0.75)

    if log_path.is_file():
        try:
            with open(log_path, "r", encoding="utf-8", errors="replace") as fh:
                fh.seek(pos)
                for line in fh.read().splitlines():
                    if "[ShivTandavRender]" in line or "error CS" in line or "Error:" in line or "Exception" in line:
                        print(line, flush=True)
        except OSError:
            pass


def main() -> int:
    args = parse_args()
    repo_root = Path(__file__).resolve().parent
    project_dir = repo_root / "VRRavanhatta"
    if not project_dir.is_dir():
        print(f"[ERROR] Unity project folder not found: {project_dir}", file=sys.stderr)
        return 1

    out_dir = Path(args.out_dir).resolve() if args.out_dir else repo_root
    audio_path = Path(args.audio).resolve() if args.audio else (repo_root / "shiv_tandav_audio.wav")
    timeline_path = Path(args.timeline).resolve() if args.timeline else (repo_root / "shiv_tandav_timeline.tsv")
    log_path = Path(args.log_file).resolve() if args.log_file else (repo_root / "unity_shiv_tandav_render.log")
    qa_dir = str(Path(args.qa_dir).resolve()) if args.qa_dir else ""

    try:
        unity_bin = detect_unity(args.unity)
        ffmpeg_bin = detect_ffmpeg(args.ffmpeg)
        audio_path = ensure_audio_wav(repo_root, audio_path, args.dry_run)
        duration_sec = args.duration if args.duration is not None else read_wav_duration_sec(audio_path)
        check_lockfile(project_dir, args.dry_run)
    except Exception as exc:
        print(f"[ERROR] {exc}", file=sys.stderr)
        return 1

    timeline_info = "none (using built-in library notes)"
    if timeline_path.is_file():
        note_count = sum(1 for line in timeline_path.read_text(encoding="utf-8").splitlines() if line.strip())
        timeline_info = f"{timeline_path} ({note_count} notes)"

    env = os.environ.copy()
    env.update({
        "SHIV_TANDAV_MODE": args.mode,
        "SHIV_TANDAV_AVATAR_ANGLE": args.angle,
        "SHIV_TANDAV_WIDTH": str(args.width),
        "SHIV_TANDAV_HEIGHT": str(args.height),
        "SHIV_TANDAV_FPS": str(args.fps),
        "SHIV_TANDAV_DURATION": f"{duration_sec:.3f}",
        "SHIV_TANDAV_ENCODER": args.encoder,
        "SHIV_TANDAV_AUDIO_WAV": str(audio_path),
        "SHIV_TANDAV_TIMELINE_TSV": str(timeline_path) if timeline_path.is_file() else "",
        "SHIV_TANDAV_OUT_DIR": str(out_dir),
        "SHIV_TANDAV_FFMPEG": ffmpeg_bin,
        "SHIV_TANDAV_QA_DIR": qa_dir,
    })

    # NOTE: No -nographics flag so Unity initializes the GPU for camera rendering
    cmd = [
        unity_bin,
        "-batchmode",
        "-quit",
        "-projectPath", str(project_dir),
        "-executeMethod", "RenderShivTandavSimulation.RunBatch",
        "-logFile", str(log_path),
    ]

    expected_outputs: List[Path] = []
    if args.mode in ("both", "pov"):
        expected_outputs.append(out_dir / "shiv_tandav_vr_pov.mp4")
    if args.mode in ("both", "avatar"):
        expected_outputs.append(out_dir / "shiv_tandav_avatar_cam.mp4")

    print("=== Shiv Tandav Dual-Video Render ===")
    print(f"Unity    : {unity_bin}")
    print(f"Project  : {project_dir}")
    print(f"ffmpeg   : {ffmpeg_bin} (encoder={args.encoder})")
    print(f"Audio    : {audio_path} ({duration_sec:.2f}s)")
    print(f"Timeline : {timeline_info}")
    print(f"Mode     : {args.mode} | Avatar angle: {args.angle}")
    print(f"Video    : {args.width}x{args.height} @ {args.fps} fps | {duration_sec:.2f}s")
    print(f"Log file : {log_path}")
    for out_p in expected_outputs:
        print(f"Output   : {out_p}")

    if args.dry_run:
        print("\n[DRY RUN] Command:")
        print(" ".join(f'"{c}"' if " " in c else c for c in cmd))
        return 0

    out_dir.mkdir(parents=True, exist_ok=True)
    if log_path.exists():
        try:
            log_path.unlink()
        except OSError:
            pass

    start_time = time.monotonic()
    stop_event = threading.Event()
    tail_thread = threading.Thread(target=tail_unity_log, args=(log_path, stop_event), daemon=True)
    tail_thread.start()

    try:
        proc = subprocess.run(cmd, env=env, cwd=str(repo_root))
    finally:
        stop_event.set()
        tail_thread.join(timeout=3.0)

    elapsed = time.monotonic() - start_time
    if proc.returncode != 0:
        print(f"\n[ERROR] Unity exited with code {proc.returncode} after {elapsed:.1f}s.", file=sys.stderr)
        print(f"Inspect full log: {log_path}", file=sys.stderr)
        return proc.returncode

    missing = [p for p in expected_outputs if not p.is_file() or p.stat().st_size == 0]
    if missing:
        print(f"\n[ERROR] Unity exited 0, but expected output(s) missing/empty: {missing}", file=sys.stderr)
        print(f"Inspect full log: {log_path}", file=sys.stderr)
        return 1

    print(f"\n[SUCCESS] Completed in {elapsed:.1f}s:")
    for p in expected_outputs:
        size_mb = p.stat().st_size / (1024.0 * 1024.0)
        print(f"  - {p} ({size_mb:.2f} MB)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
