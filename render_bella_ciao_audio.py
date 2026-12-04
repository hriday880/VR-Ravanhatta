#!/usr/bin/env python3
"""
Render a pure solo Ravanhatta performance of "Bella Ciao" (zero drums / zero backing)
using the app's BhopaRavanhattaAudio bank, plus a zero-drift animation timeline
(bella_ciao_timeline.tsv) that RenderBellaCiaoVideo.cs uses to drive the avatar's
fingers and bow in exact sync with bella_ciao_audio.wav.

Notes mirror RavanhattaSongLibrary.BuildBellaCiaoNotes() (user Sargam chart, SA = C4,
A minor, 4/4 @ 120 BPM, 3 verses x 11 bars).
"""

import argparse
from pathlib import Path
from typing import List, Tuple

from render_shiv_tandav_video import SONG_INTRO_SEC, synthesize_performance_wav

REPO_ROOT = Path(__file__).resolve().parent
OUT_WAV = REPO_ROOT / "bella_ciao_audio.wav"
OUT_TIMELINE = REPO_ROOT / "bella_ciao_timeline.tsv"

# Exact app constants (RavanhattaSongLibrary.cs) so samples / finger positions match the instrument
E3 = 165.34   # Ga  (low)
A3 = 220.68   # Dha (low)
B3 = 248.27   # Ni  (low)
C4 = 264.82   # SA
D4 = 294.24   # RE
E4 = 330.29   # GA
F4 = 349.23   # MA

# (hz list, beats list) per melodic line; last note of each line = phrase end (ghungroo + hold)
OPEN = ([E3, A3, B3, C4, A3, E3, A3, B3, C4, A3], [0.5, 0.5, 0.5, 0.5, 2, 0.5, 0.5, 0.5, 0.5, 2])
CIAO = ([E3, A3, B3, C4, B3, A3, C4, B3, A3, E4, E4, E4], [0.5, 0.5, 0.5, 2.5, 0.5, 0.5, 3, 0.5, 0.5, 1.5, 1.5, 4])
RISE = ([D4, E4, F4, F4, F4, E4, D4, F4, E4], [0.5, 0.5, 0.5, 2.5, 0.5, 0.5, 0.5, 0.5, 2])
FALL = ([E4, D4, C4, B3, E4, C4, B3, C4, B3, A3], [0.5, 0.5, 0.5, 0.5, 2, 1, 1, 1, 1, 4])

CIAO_SYLS = ["Oh", "bel-", "-la", "ciao", "bel-", "-la", "ciao", "bel-", "-la", "ciao", "ciao", "ciao"]

VERSES = [
    (
        ["Que-", "-sta", "mat-", "-ti-", "-na", "mi", "son", "sve-", "-glia-", "-ta"],
        ["Que-", "-sta", "mat-", "-ti-na", "mi", "son", "sve-", "-glia-", "-ta"],
        ["E", "ho", "tro-", "-va-", "-to", "l'in-", "~", "-va-", "~", "-sor"],
    ),
    (
        ["Oh", "par-", "-ti-", "-gia-", "-no", "por-", "-ta-", "-mi", "vi-", "-a"],
        ["Oh", "par-", "-ti-", "-giano", "por-", "-ta-", "-mi", "vi-", "-a"],
        ["Che", "mi", "sen-", "-to", "di", "mo-", "~", "~", "~", "-rir"],
    ),
    (
        ["E", "se", "muo-", "-io", "da", "par-", "-ti-", "-gia-", "~", "-no"],
        ["E", "se", "muo-", "-io", "da", "par-", "-ti-", "-gia-", "-no"],
        ["Tu", "mi", "de-", "-vi", "sep-", "-pel-", "~", "~", "~", "-lir"],
    ),
]


def finger_for_hz(hz: float) -> str:
    # Same rule as BuildBellaCiaoNotes(): >= RE -> Ring, >= Ni -> Middle, else Index
    if hz >= D4 - 2.0:
        return "Ring"
    if hz >= B3 - 2.0:
        return "Middle"
    return "Index"


def build_events(bpm: float = 120.0) -> List[Tuple[float, float, float, float, bool, str]]:
    beat = 60.0 / max(40.0, bpm)
    events: List[Tuple[float, float, float, float, bool, str]] = []
    t = SONG_INTRO_SEC

    def add_line(line: Tuple[List[float], List[float]], syls: List[str]) -> None:
        nonlocal t
        hzs, beats = line
        n = min(len(hzs), len(beats), len(syls))
        for i in range(n):
            dur = beats[i] * beat
            is_hold = i == n - 1
            vel = 1.05 if is_hold else (0.98 if beats[i] >= 1.0 else 0.86)
            events.append((t, dur, hzs[i], vel, is_hold, syls[i]))
            t += dur

    for open_syls, rise_syls, fall_syls in VERSES:
        add_line(OPEN, open_syls)
        add_line(CIAO, CIAO_SYLS)
        add_line(RISE, rise_syls)
        add_line(FALL, fall_syls)
    return events


def export_timeline_tsv(events: List[Tuple[float, float, float, float, bool, str]], total_dur: float) -> None:
    """Columns: duration_sec, hz, bow_dir, finger, ghungroo, lyric (same format as shiv_tandav_timeline.tsv)."""
    rows: List[str] = []
    bow_dir = 1
    for i, (t0, dur, hz, _, is_hold, lyric) in enumerate(events):
        if i + 1 < len(events):
            slot_dur = max(0.05, events[i + 1][0] - t0)
        else:
            slot_dur = max(dur, total_dur - 0.42 - t0)
        gh = "1" if is_hold else "0"
        rows.append(f"{slot_dur:.5f}\t{hz:.2f}\t{bow_dir}\t{finger_for_hz(hz)}\t{gh}\t{lyric}")
        bow_dir = -bow_dir
    OUT_TIMELINE.write_text("\n".join(rows) + "\n", encoding="utf-8")
    print(f"[BellaCiaoSolo] Exported synced timeline -> {OUT_TIMELINE} ({len(rows)} notes)")


def render_audio(bpm: float = 120.0, bank: str = "bhopa") -> None:
    rich = build_events(bpm=bpm)
    synth_events = [(t0, dur, hz, vel, hold) for t0, dur, hz, vel, hold, _ in rich]
    total_dur = synthesize_performance_wav(
        events=synth_events,
        out_wav=OUT_WAV,
        bank=bank,
        label="BellaCiaoSolo",
        glide_hold_sec=0.085,
        glide_norm_sec=0.035,
        vib_cents=13.0,
        vib_rate_hz=5.4,
    )
    export_timeline_tsv(rich, total_dur)


def main() -> int:
    parser = argparse.ArgumentParser(description="Generate pure solo Ravanhatta audio & synced timeline for Bella Ciao.")
    parser.add_argument("--bpm", type=float, default=120.0, help="Tempo in BPM (default: 120).")
    parser.add_argument("--bank", choices=("bhopa", "legacy"), default="bhopa", help="Sample bank (default: bhopa).")
    args = parser.parse_args()
    render_audio(bpm=args.bpm, bank=args.bank)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
