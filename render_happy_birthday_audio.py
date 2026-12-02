#!/usr/bin/env python3
"""
Render a 100% pure solo Ravanhatta performance of "Happy Birthday" (zero drums / zero backing),
matching the warm singing lead timbre and acoustic hall space of shiv_tandav_audio.wav,
plus a zero-drift animation timeline (happy_birthday_timeline.tsv).
"""

import argparse
import math
import wave
from pathlib import Path
from typing import List, Tuple

import numpy as np
from scipy import signal

from render_shiv_tandav_video import (
    RAVAN_DIR,
    RAVAN_SPECS,
    SAMPLE_RATE,
    SONG_INTRO_SEC,
    VIOLIN_DIR,
    VIOLIN_SPECS,
    apply_biquad_peaking,
    finger_for_hz,
    jawari_harmonic_voice,
    load_seamless_loop,
    sample_loop_pitch,
)

REPO_ROOT = Path(__file__).resolve().parent
OUT_WAV = REPO_ROOT / "happy_birthday_audio.wav"
OUT_TIMELINE = REPO_ROOT / "happy_birthday_timeline.tsv"

# Concert-pitch G Major on Mandra Sa = D3 (146.83238 Hz)
SA_BASE_HZ = 146.83238


def semi_hz(semi: int) -> float:
    return SA_BASE_HZ * (2.0 ** (semi / 12.0))


D3 = semi_hz(0)    # 146.83 Hz
E3 = semi_hz(2)    # 164.81 Hz
FS3 = semi_hz(4)   # 185.00 Hz
G3 = semi_hz(5)    # 196.00 Hz
A3 = semi_hz(7)    # 220.00 Hz
B3 = semi_hz(9)    # 246.94 Hz
C4 = semi_hz(10)   # 261.63 Hz
D4 = semi_hz(12)   # 293.66 Hz

# Exact 25-note Happy Birthday 3/4 waltz melody: (beats, hz, lyric, is_phrase_hold)
PHRASE_NOTES: List[Tuple[float, float, str, bool]] = [
    # Phrase 1: "Happy Birthday to you"
    (0.72, D3, "Hap-", False),
    (0.28, D3, "-py", False),
    (1.00, E3, "Birth-", False),
    (1.00, D3, "-day", False),
    (1.00, G3, "to", False),
    (2.00, FS3, "you", True),
    # Phrase 2: "Happy Birthday to you"
    (0.72, D3, "Hap-", False),
    (0.28, D3, "-py", False),
    (1.00, E3, "Birth-", False),
    (1.00, D3, "-day", False),
    (1.00, A3, "to", False),
    (2.00, G3, "you", True),
    # Phrase 3: "Happy Birthday dear Friend"
    (0.72, D3, "Hap-", False),
    (0.28, D3, "-py", False),
    (1.00, D4, "Birth-", False),
    (1.00, B3, "-day", False),
    (1.00, G3, "dear", False),
    (1.00, FS3, "my", False),
    (1.85, E3, "Friend", True),
    # Phrase 4: "Happy Birthday to you!"
    (0.72, C4, "Hap-", False),
    (0.28, C4, "-py", False),
    (1.00, B3, "Birth-", False),
    (1.00, G3, "-day", False),
    (1.00, A3, "to", False),
    (2.80, G3, "you!", True),
]


def build_happy_birthday_events(
    bpm: float = 92.0,
    repeats: int = 2,
) -> List[Tuple[float, float, float, float, bool, str]]:
    beat_sec = 60.0 / max(40.0, bpm)
    phrase_breath = 0.22
    repeat_pause = 0.72

    events: List[Tuple[float, float, float, float, bool, str]] = []
    t = SONG_INTRO_SEC

    rep_count = max(1, repeats)
    for rep in range(rep_count):
        for i, (beats, hz, lyric, is_hold) in enumerate(PHRASE_NOTES):
            dur = beats * beat_sec
            if rep == rep_count - 1 and i == len(PHRASE_NOTES) - 1:
                dur *= 1.18
            vel = 1.05 if is_hold else (0.98 if beats >= 0.9 else 0.86)
            events.append((t, dur, hz, vel, is_hold, lyric))
            t += dur
            if is_hold and i < len(PHRASE_NOTES) - 1:
                t += phrase_breath
        if rep + 1 < rep_count:
            t += repeat_pause

    return events


def export_timeline_tsv(
    events: List[Tuple[float, float, float, float, bool, str]],
    total_dur: float,
) -> None:
    rows: List[str] = []
    bow_dir = 1
    for i, (t0, dur, hz, _, is_hold, lyric) in enumerate(events):
        if i + 1 < len(events):
            slot_dur = max(0.05, events[i + 1][0] - t0)
        else:
            slot_dur = max(dur, total_dur - 0.42 - t0)
        finger = finger_for_hz(hz)
        gh = "1" if is_hold else "0"
        rows.append(f"{slot_dur:.5f}\t{hz:.2f}\t{bow_dir}\t{finger}\t{gh}\t{lyric}")
        bow_dir = -bow_dir

    OUT_TIMELINE.write_text("\n".join(rows) + "\n", encoding="utf-8")
    print(f"[HappyBirthdaySolo] Exported synced timeline -> {OUT_TIMELINE} ({len(rows)} notes)")


def render_audio(bpm: float = 92.0, repeats: int = 2) -> None:
    events = build_happy_birthday_events(bpm=bpm, repeats=repeats)
    last_end = max(t0 + d for t0, d, _, _, _, _ in events)
    tail_sec = 1.85
    total_dur = last_end + tail_sec
    n_samples = int(round(total_dur * SAMPLE_RATE))

    print(
        f"[HappyBirthdaySolo] Rendering {len(events)} pure solo Ravanhatta notes "
        f"(bpm={bpm:.1f}, repeats={repeats}, dur={total_dur:.2f}s)..."
    )

    violins = [(f0, *load_seamless_loop(VIOLIN_DIR / fn, 0.18, 0.82)) for fn, f0 in VIOLIN_SPECS]
    ravans = [(f0, *load_seamless_loop(RAVAN_DIR / fn, 0.14, 0.86)) for fn, f0 in RAVAN_SPECS]

    solo_buf = np.zeros(n_samples, dtype=np.float32)
    bow_activity = np.zeros(n_samples, dtype=np.float32)

    for idx, (t0, dur, hz, vel, is_hold, _) in enumerate(events):
        prev_hz = events[idx - 1][2] if idx > 0 else hz
        next_gap = (events[idx + 1][0] - (t0 + dur)) if (idx + 1 < len(events)) else 999.0
        contiguous_next = next_gap < 0.025

        play_dur = dur + (0.006 if contiguous_next else 0.015)
        n = int(round(play_dur * SAMPLE_RATE))
        i0 = int(round(t0 * SAMPLE_RATE))
        if i0 >= n_samples or n <= 16:
            continue
        cnt = min(n, n_samples - i0)
        t_local = np.arange(cnt, dtype=np.float64) / SAMPLE_RATE

        hz_arr = np.full(cnt, hz, dtype=np.float64)
        if abs(prev_hz - hz) > 1.0:
            glide_sec = min(0.095 if is_hold else 0.042, play_dur * 0.25)
            u_g = np.clip(t_local / max(0.015, glide_sec), 0.0, 1.0)
            s_g = u_g * u_g * (3.0 - 2.0 * u_g)
            hz_arr = prev_hz * ((hz / prev_hz) ** s_g)

        if (is_hold or play_dur >= 0.48) and play_dur >= 0.34:
            vib_env = np.clip((t_local - 0.12) / 0.18, 0.0, 1.0)
            cents = 14.0 * vib_env * np.sin(2.0 * math.pi * 5.1 * t_local)
            hz_arr *= 2.0 ** (cents / 1200.0)

        seed = (idx * 0.217) % 1.0
        v_sig = sample_loop_pitch(violins, hz_arr, hz, seed)
        r_sig = sample_loop_pitch(ravans, hz_arr, hz, (seed + 0.37) % 1.0)
        j_sig = jawari_harmonic_voice(hz_arr, seed)

        note_wave = 0.42 * v_sig + 0.23 * r_sig + 0.35 * j_sig

        atk_n = max(16, int(min(0.022, play_dur * 0.14) * SAMPLE_RATE))
        rel_n = max(24, int(min(0.024 if contiguous_next else (0.075 if not is_hold else 0.18), play_dur * 0.30) * SAMPLE_RATE))
        env = np.ones(cnt, dtype=np.float32)
        env[:atk_n] = np.sin(0.5 * math.pi * np.linspace(0.0, 1.0, atk_n, dtype=np.float32))
        env[-rel_n:] = np.cos(0.5 * math.pi * np.linspace(0.0, 1.0, rel_n, dtype=np.float32))

        solo_buf[i0:i0 + cnt] += (note_wave * env * vel).astype(np.float32)
        bow_activity[i0:i0 + cnt] = np.maximum(bow_activity[i0:i0 + cnt], env * vel)

    warm = (np.tanh(solo_buf * 1.40) * 0.65 + solo_buf * 0.35).astype(np.float32)
    sos_hp = signal.butter(2, 115.0, btype="highpass", fs=SAMPLE_RATE, output="sos")
    sos_lp = signal.butter(4, 2400.0, btype="lowpass", fs=SAMPLE_RATE, output="sos")
    dry = signal.sosfilt(sos_lp, signal.sosfilt(sos_hp, warm)).astype(np.float32)

    dry = apply_biquad_peaking(dry, 220.0, 1.1, 2.0)
    dry = apply_biquad_peaking(dry, 440.0, 1.2, 2.8)
    dry = apply_biquad_peaking(dry, 850.0, 1.3, -3.5)
    dry = apply_biquad_peaking(dry, 1620.0, 2.0, 11.5)

    sos_rev_hp = signal.butter(2, 210.0, btype="highpass", fs=SAMPLE_RATE, output="sos")
    rev_src = signal.sosfilt(sos_rev_hp, dry).astype(np.float32)
    verb_l = np.zeros(n_samples, dtype=np.float32)
    verb_r = np.zeros(n_samples, dtype=np.float32)
    for d_s, g in ((0.021, 0.16), (0.047, 0.12), (0.089, 0.085), (0.149, 0.055), (0.233, 0.035)):
        ds = int(d_s * SAMPLE_RATE)
        if ds < n_samples:
            verb_l[ds:] += rev_src[:-ds] * g
    for d_s, g in ((0.029, 0.16), (0.059, 0.12), (0.107, 0.085), (0.173, 0.055), (0.267, 0.035)):
        ds = int(d_s * SAMPLE_RATE)
        if ds < n_samples:
            verb_r[ds:] += rev_src[:-ds] * g

    stereo = np.stack([dry + verb_l, dry + verb_r], axis=-1)

    active_mask = bow_activity > 0.05
    cur_rms = float(np.sqrt(np.mean(stereo[active_mask] ** 2))) if np.any(active_mask) else float(np.sqrt(np.mean(stereo ** 2)))
    if cur_rms > 1e-6:
        stereo *= min(2.6, 0.195 / cur_rms)

    abs_s = np.abs(stereo)
    over = abs_s > 0.78
    if np.any(over):
        excess = abs_s[over] - 0.78
        stereo[over] = np.sign(stereo[over]) * (0.78 + 0.12 * np.tanh(excess / 0.25))

    fin = int(0.02 * SAMPLE_RATE)
    fout = int(0.55 * SAMPLE_RATE)
    stereo[:fin] *= np.linspace(0.0, 1.0, fin, dtype=np.float32)[:, None]
    stereo[-fout:] *= np.linspace(1.0, 0.0, fout, dtype=np.float32)[:, None]

    pcm = np.clip(stereo * 32767.0, -32767, 32767).astype("<i2")
    with wave.open(str(OUT_WAV), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(pcm.tobytes())

    rms = float(np.sqrt(np.mean(stereo ** 2)))
    peak = float(np.max(np.abs(stereo)))
    print(f"[HappyBirthdaySolo] Saved pure solo Ravanhatta -> {OUT_WAV} ({OUT_WAV.stat().st_size} bytes, dur={n_samples/SAMPLE_RATE:.2f}s, rms={rms:.4f}, peak={peak:.4f})")
    export_timeline_tsv(events, total_dur)


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate pure solo Ravanhatta audio & synced timeline for Happy Birthday.")
    parser.add_argument("--bpm", type=float, default=92.0, help="Tempo in BPM (default: 92.0).")
    parser.add_argument("--repeats", type=int, default=2, help="Number of chorus repeats (default: 2).")
    args = parser.parse_args()
    render_audio(bpm=args.bpm, repeats=args.repeats)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
