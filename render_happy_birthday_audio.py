#!/usr/bin/env python3
"""
Render a 100% pure solo Ravanhatta performance of "Happy Birthday" (zero drums / zero backing),
using the app's new Option 1 BhopaRavanhattaAudio bank + bow-coupled Joda drone + Tarab shimmer,
plus a zero-drift animation timeline (happy_birthday_timeline.tsv).
"""

import argparse
from pathlib import Path
from typing import List, Tuple

from render_shiv_tandav_video import (
    SONG_INTRO_SEC,
    finger_for_hz,
    synthesize_performance_wav,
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


def render_audio(bpm: float = 92.0, repeats: int = 2, bank: str = "bhopa") -> None:
    rich_events = build_happy_birthday_events(bpm=bpm, repeats=repeats)
    synth_events = [(t0, dur, hz, vel, is_hold) for t0, dur, hz, vel, is_hold, _ in rich_events]
    total_dur = synthesize_performance_wav(
        events=synth_events,
        out_wav=OUT_WAV,
        bank=bank,
        label="HappyBirthdaySolo",
        glide_hold_sec=0.095,
        glide_norm_sec=0.042,
        vib_cents=14.0,
        vib_rate_hz=5.1,
    )
    export_timeline_tsv(rich_events, total_dur)


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate pure solo Ravanhatta audio & synced timeline for Happy Birthday.")
    parser.add_argument("--bpm", type=float, default=92.0, help="Tempo in BPM (default: 92.0).")
    parser.add_argument("--repeats", type=int, default=2, help="Number of chorus repeats (default: 2).")
    parser.add_argument("--bank", choices=("bhopa", "legacy"), default="bhopa", help="Sample bank: bhopa (Option 1 BhopaRavanhattaAudio) or legacy (Violin+Jawari).")
    args = parser.parse_args()
    render_audio(bpm=args.bpm, repeats=args.repeats, bank=args.bank)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
