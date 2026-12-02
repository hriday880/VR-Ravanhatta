#!/usr/bin/env python3
"""
Convert exact Indian harmonium Sargam notations for Shiv Tandav Stotram
into a 100% PURE SOLO RAVANHATTA performance (zero drums / zero backing instruments),
matched to the warm, singing lead timbre and breathing poetic pace of:
  https://www.youtube.com/watch?v=jYnubAMWWs0 (minus drums).
"""

import argparse
import math
import re
import wave
from pathlib import Path
from typing import Dict, List, Tuple

import numpy as np
from scipy import signal

SAMPLE_RATE = 48000
SONG_INTRO_SEC = 0.35  # Matches GajBowController.SongIntroSec exactly
REPO_ROOT = Path(__file__).resolve().parent
VIOLIN_DIR = REPO_ROOT / "VRRavanhatta" / "Assets" / "Resources" / "ViolinAudio"
RAVAN_DIR = REPO_ROOT / "VRRavanhatta" / "Assets" / "Resources" / "RavanhattaAudio"
BHOPA_DIR = REPO_ROOT / "VRRavanhatta" / "Assets" / "Resources" / "BhopaRavanhattaAudio"
OUT_WAV = REPO_ROOT / "shiv_tandav_audio.wav"
OUT_TIMELINE = REPO_ROOT / "shiv_tandav_timeline.tsv"

# Base Sa = D3 (146.832 Hz), matching Ravanhatta's Mandra Sa (P = A3 = 220.00 Hz)
SA_BASE_HZ = 146.83238

SWARA_SEMITONES: Dict[str, int] = {
    "p": -5,
    "d(k)": -4,
    "d": -3,
    "n(k)": -2,
    "n": -1,
    "S": 0,
    "R(k)": 1,
    "R": 2,
    "G(k)": 3,
    "G": 4,
    "m": 5,
    "M": 6,
    "P": 7,
    "D(k)": 8,
    "D": 9,
    "N(k)": 10,
    "N": 11,
    "S'": 12,
    "R'(k)": 13,
    "R'": 14,
    "G'(k)": 15,
    "G'": 16,
    "m'": 17,
    "M'": 18,
    "P'": 19,
}

VIOLIN_SPECS = [
    ("Violin_Fsharp3_Ga_184Hz.wav", 183.71),
    ("Violin_A3_Pa_220Hz.wav", 220.72),
    ("Violin_D4_Sa_294Hz.wav", 294.06),
]

RAVAN_SPECS = [
    ("Pa_Mandra_165Hz.wav", 164.06),
    ("Sa_Madhya_294Hz.wav", 293.70),
]

# Exact 13-note period-locked Option 1 Bhopa Authentic Ravanhatta bank (matching RavanhattaInstrument.BuildMultiSampleBank)
BHOPA_SPECS = [
    ("Bhopa_G2_98Hz.wav", 97.92),
    ("Bhopa_A2_110Hz.wav", 110.14),
    ("Bhopa_C3_131Hz.wav", 131.08),
    ("Bhopa_D3_Sa_147Hz.wav", 147.12),
    ("Bhopa_E3_Re_165Hz.wav", 165.34),
    ("Bhopa_F3_ga_177Hz.wav", 176.54),
    ("Bhopa_Fs3_Ga_184Hz.wav", 183.90),
    ("Bhopa_G3_Ma_196Hz.wav", 196.16),
    ("Bhopa_A3_Pa_220Hz.wav", 220.68),
    ("Bhopa_Bb3_DhaK_234Hz.wav", 233.80),
    ("Bhopa_Cs4_Ni_277Hz.wav", 277.18),
    ("Bhopa_D4_Sa_294Hz.wav", 294.24),
    ("Bhopa_F4_GaK_349Hz.wav", 349.23),
]
BHOPA_DRONE_FILE = "Bhopa_Drone_SaPa_147Hz.wav"
BHOPA_TARAB_FILE = "Bhopa_Tarab_Shimmer_294Hz.wav"

# Exact 17-line harmonium notation transcribed verbatim from user input
VERSE_LINES: List[Tuple[str, str]] = [
    ("Jatatavigalajjala pravahapavitasthale",
     "P.P. P.P. P.P. P.P. P.P. P.P. P.m. P.D(K)."),
    ("Galeavalambya lambitam bhujangatungamalikam",
     "P.N. N.N. N.D(K). D(K).D(K). D(K).D(K).  D(K).D(K). D(K).m. D(K).P."),
    ("Damad damad damaddama ninadavadamarvayam",
     "P.P. P.P. P.P. P.P. P.P. P.P. P.m. P.D(K)."),
    ("Chakara chandtandavam tanotu nah shivah shivam",
     "P.N. N.N. N.D(K). D(K).D(K). D(K).D(K).  D(K).D(K). P.m..D(K).P.."),
    ("Jata kata hasambhrama bhramanilimpanirjhari",
     "P.P. P.P. P.P. P.P. P.P. P.P. P.m. P.D(K)."),
    ("Vilolavichivalarai virajamanamurdhani",
     "P.N. N.N. N.D(K). D(K).D(K). D(K).D(K).  D(K).D(K). D(K).m. D(K).P."),
    ("Dhagadhagadhagajjva lalalata pattapavake",
     "P.P. P.P. P.P. P.P. P.P. P.P. P.m. P.D(K)."),
    ("Kishora chandrashekhare ratih pratikshanam mama",
     "P.N. N.N. N.D(K). D(K).D(K). D(K).D(K). D(K).D(K). P.m..D(K).P.."),
    ("Dharadharendrana ndinivilasabandhubandhura",
     "P.N. N.N. N.S’. S’.S’. S’.G'(K). G'(K).G'(K). R’.S’. G'(K).R’."),
    ("Sphuradigantasantati pramodamanamanase",
     "N.N. N.N. N.D(K). D(K).D(K). D(K).D(K). D(K).D(K). D(K).P. P.P."),
    ("Krupakatakshadhorani nirudhadurdharapadi",
     "P.N. N.N. N.S’. S’.S’. S’.G'(K). G'(K).G'(K). R’.S’. G'(K).R’."),
    ("Kvachidigambare manovinodametuvastuni",
     "P.N. N.N. N.D(K). D(K).D(K). D(K).D(K). D(K).D(K). D(K).m. D(K).P."),
    ("Jata bhujan gapingala sphuratphanamaniprabha",
     "P.N. N.N. N.S’. S’.S’. S’.G'(K). G'(K).G'(K). R’.S’ .G'(K).R’.."),
    ("Kadambakunkuma dravapralipta digvadhumukhe",
     "N.N. N.N. N.D(K). D(K).D(K). D(K).D(K). D(K).D(K). D(K).P. P.P."),
    ("Madandha sindhu rasphuratvagutariyamedure",
     "P.N. N.N. N.S’. S’.S’. S’.G'(K). G'(K).G'(K). R’.S’. G'(K).R’."),
    ("Mano vinodamadbhutam bibhartu bhutabhartari",
     "P.N. N.N. N.D(K). D(K).D(K). D(K).D(K). D(K).D(K). D(K).m. D(K).P."),
]

CLOSING_LINE = ("Om namah shivaay", "P..D(K).D(K)..P.m..P..")

_TOKEN_RE = re.compile(r"([SRGPDNmpdn]'?(?:\([kK]\))?)(\.*)")


def normalize_swara_token(raw: str) -> str:
    return raw.replace("’", "'").replace("‘", "'").replace("(K)", "(k)")


def swara_to_hz(swara: str) -> float:
    norm = normalize_swara_token(swara)
    if norm not in SWARA_SEMITONES:
        raise ValueError(f"Unknown harmonium swara token: '{swara}' (normalized '{norm}')")
    return SA_BASE_HZ * (2.0 ** (SWARA_SEMITONES[norm] / 12.0))


def parse_notation_line(notation: str) -> List[Tuple[str, float, int]]:
    clean = notation.replace("’", "'").replace("‘", "'")
    out: List[Tuple[str, float, int]] = []
    for m in _TOKEN_RE.finditer(clean):
        tok = m.group(1)
        dots = len(m.group(2))
        out.append((normalize_swara_token(tok), swara_to_hz(tok), dots))
    if not out:
        raise ValueError(f"No swaras parsed from line: {notation}")
    return out


def build_solo_events(tempo_scale: float = 1.0, repeats: int = 1) -> List[Tuple[float, float, float, float, bool]]:
    """
    Unhurried, breathing Panchachamara phrasing so every Sanskrit word speaks clearly:
      - laghu (short syllable): 0.19s, guru (long syllable): 0.27s
      - 0.13s breath pause mid-line (after 8th note)
      - 0.28s pause after odd lines, 0.50s after even lines, 0.78s after each 4-line shloka
      - Expressive '..' sustains and spacious 'Om namah shivaay' finale
    """
    inv_tempo = 1.0 / max(0.25, tempo_scale)
    laghu = 0.19 * inv_tempo
    guru = 0.27 * inv_tempo
    mid_breath = 0.13 * inv_tempo
    odd_pause = 0.28 * inv_tempo
    even_pause = 0.50 * inv_tempo
    shloka_pause = 0.78 * inv_tempo

    events: List[Tuple[float, float, float, float, bool]] = []
    t = SONG_INTRO_SEC

    parsed_verses = [(lyr, parse_notation_line(not_str)) for lyr, not_str in VERSE_LINES]
    for idx, (lyr, notes) in enumerate(parsed_verses):
        if len(notes) != 16:
            raise AssertionError(f"Verse line {idx + 1} ({lyr}) expected 16 notes, got {len(notes)}")

    closing_notes = parse_notation_line(CLOSING_LINE[1])
    if len(closing_notes) != 6:
        raise AssertionError(f"Closing line expected 6 notes, got {len(closing_notes)}")

    for _ in range(max(1, repeats)):
        for line_idx, (_, notes) in enumerate(parsed_verses):
            n_count = len(notes)
            for i, (_, hz, dots) in enumerate(notes):
                base_dur = laghu if (i % 2 == 0) else guru
                is_last = (i == n_count - 1)
                if dots >= 2:
                    dur = base_dur * (2.65 if is_last else 1.85)
                    is_hold = True
                elif is_last:
                    # Slight natural poetic dwell at end of every line
                    dur = base_dur * 1.25
                    is_hold = False
                else:
                    dur = base_dur
                    is_hold = False

                vel = 1.04 if (i % 2 == 1 or is_hold) else 0.88
                events.append((t, dur, hz, vel, is_hold))
                t += dur

                # Natural poetic breath between the two 8-syllable halves of each line
                if i == 7:
                    t += mid_breath

            if line_idx % 4 == 3:
                t += shloka_pause
            elif line_idx % 2 == 1:
                t += even_pause
            else:
                t += odd_pause

        t += 0.30 * inv_tempo

    # Spacious, soulful closing: "Om namah shivaay" -> P.. D(K). D(K).. P. m.. P..
    closing_durs = (0.95, 0.38, 0.95, 0.42, 1.05, 2.80)
    for (_, hz, dots), c_dur in zip(closing_notes, closing_durs):
        dur = c_dur * inv_tempo
        is_hold = dots >= 2
        vel = 1.05 if is_hold else 0.90
        events.append((t, dur, hz, vel, is_hold))
        t += dur

    return events


def load_seamless_loop(path: Path, i0_frac: float, i1_frac: float) -> Tuple[int, np.ndarray]:
    with wave.open(str(path), "rb") as wf:
        sr = wf.getframerate()
        nch = wf.getnchannels()
        nfr = wf.getnframes()
        raw = np.frombuffer(wf.readframes(nfr), dtype=np.int16).astype(np.float32) / 32768.0
    mono = raw.reshape(-1, nch).mean(axis=1)
    i0 = int(nfr * i0_frac)
    i1 = int(nfr * i1_frac)
    seg = mono[i0:i1].copy()

    xf = min(int(0.12 * sr), len(seg) // 3)
    if xf > 64:
        u = np.linspace(0.0, 1.0, xf, dtype=np.float32)
        head = seg[:xf].copy()
        tail = seg[-xf:].copy()
        seg[:xf] = head * np.sin(0.5 * math.pi * u) + tail * np.cos(0.5 * math.pi * u)
        seg = seg[:-xf]

    rms = float(np.sqrt(np.mean(seg ** 2)))
    if rms > 1e-5:
        seg *= 0.25 / rms
    return sr, seg.astype(np.float32)


def load_exact_loop(path: Path) -> Tuple[int, np.ndarray]:
    """Load an already period-locked WAV loop without destructive end crossfading."""
    with wave.open(str(path), "rb") as wf:
        sr = wf.getframerate()
        nch = wf.getnchannels()
        nfr = wf.getnframes()
        raw = np.frombuffer(wf.readframes(nfr), dtype=np.int16).astype(np.float32) / 32768.0
    mono = raw.reshape(-1, nch).mean(axis=1).astype(np.float32)
    rms = float(np.sqrt(np.mean(mono ** 2)))
    if rms > 1e-5:
        mono *= 0.25 / rms
    return sr, mono


def tile_loop_resampled(path: Path, n_samples: int) -> np.ndarray:
    """Resample a seamless loop to SAMPLE_RATE and tile it cleanly to n_samples."""
    sr, loop = load_exact_loop(path)
    if sr != SAMPLE_RATE:
        ratio = SAMPLE_RATE / float(sr)
        out_len = max(1, int(round(len(loop) * ratio)))
        x_old = np.linspace(0.0, 1.0, len(loop), endpoint=False)
        x_new = np.linspace(0.0, 1.0, out_len, endpoint=False)
        loop = np.interp(x_new, x_old, loop).astype(np.float32)
    reps = (n_samples // len(loop)) + 1
    return np.tile(loop, reps)[:n_samples].astype(np.float32)


def pick_nearest(bank: List[Tuple[float, int, np.ndarray]], target_hz: float) -> Tuple[float, int, np.ndarray]:
    return min(bank, key=lambda item: abs(math.log2(max(20.0, target_hz) / item[0])))


def sample_loop_pitch(
    bank: List[Tuple[float, int, np.ndarray]],
    hz_arr: np.ndarray,
    ref_hz: float,
    phase_offset_frac: float,
) -> np.ndarray:
    f0, sr_s, loop = pick_nearest(bank, ref_hz)
    l_len = len(loop)
    phase = (phase_offset_frac * l_len + np.cumsum((sr_s / SAMPLE_RATE) * (hz_arr / f0))) % l_len
    i0 = np.floor(phase).astype(np.int64)
    fr = (phase - i0).astype(np.float32)
    i1 = (i0 + 1) % l_len
    return loop[i0] * (1.0 - fr) + loop[i1] * fr


def jawari_harmonic_voice(hz_arr: np.ndarray, seed: float) -> np.ndarray:
    """
    Rich singing Rudraveena / Electric-Ravanhatta harmonic sustain (H1..H9) matching
    the exact harmonic balance measured from yt_ref.m4a (strong H2 + H5..H8 singing formants).
    """
    ph = seed * 2.0 * math.pi + np.cumsum(2.0 * math.pi * hz_arr / SAMPLE_RATE)
    # Weights tuned so H1..H8 match yt_ref's warm body + 1.5-1.8 kHz vocal shimmer
    weights = (
        (1, 0.44), (2, 0.56), (3, 0.26), (4, 0.20),
        (5, 0.22), (6, 0.16), (7, 0.24), (8, 0.22), (9, 0.08)
    )
    out = np.zeros(len(hz_arr), dtype=np.float32)
    for k, w in weights:
        out += (w * np.sin(ph * k)).astype(np.float32)
    rms = float(np.sqrt(np.mean(out ** 2)))
    if rms > 1e-5:
        out *= 0.25 / rms
    return out


def apply_biquad_peaking(sig: np.ndarray, f0: float, q: float, gain_db: float) -> np.ndarray:
    a = 10.0 ** (gain_db / 40.0)
    w0 = 2.0 * math.pi * f0 / SAMPLE_RATE
    alpha = math.sin(w0) / (2.0 * q)
    cos_w0 = math.cos(w0)
    b0 = 1.0 + alpha * a
    b1 = -2.0 * cos_w0
    b2 = 1.0 - alpha * a
    a0 = 1.0 + alpha / a
    a1 = -2.0 * cos_w0
    a2 = 1.0 - alpha / a
    b = np.array([b0 / a0, b1 / a0, b2 / a0], dtype=np.float64)
    a_coef = np.array([1.0, a1 / a0, a2 / a0], dtype=np.float64)
    return signal.lfilter(b, a_coef, sig, axis=0).astype(np.float32)


def synthesize_performance_wav(
    events: List[Tuple[float, float, float, float, bool]],
    out_wav: Path,
    bank: str = "bhopa",
    label: str = "RavanhattaSolo",
    glide_hold_sec: float = 0.110,
    glide_norm_sec: float = 0.045,
    vib_cents: float = 16.0,
    vib_rate_hz: float = 5.0,
) -> float:
    """
    Shared pure-solo Ravanhatta synthesis engine (zero drums / zero external instruments).
    Supports:
      - bank='bhopa'  : 13-clip period-locked BhopaRavanhattaAudio + Joda drone + Tarab shimmer
      - bank='legacy' : earlier Violin + Raw Ravanhatta + Jawari harmonic blend
    """
    if bank == "bhopa" and not BHOPA_DIR.is_dir():
        raise FileNotFoundError(f"Missing BhopaRavanhattaAudio directory: {BHOPA_DIR}")

    last_end = max(t0 + d for t0, d, _, _, _ in events)
    tail_sec = 1.85
    total_dur = last_end + tail_sec
    n_samples = int(round(total_dur * SAMPLE_RATE))

    print(f"[{label}] Synthesizing {len(events)} pure solo notes (bank={bank}, dur={total_dur:.2f}s)...")

    if bank == "bhopa":
        bhopa_bank = [(f0, *load_exact_loop(BHOPA_DIR / fn)) for fn, f0 in BHOPA_SPECS]
    else:
        violins = [(f0, *load_seamless_loop(VIOLIN_DIR / fn, 0.18, 0.82)) for fn, f0 in VIOLIN_SPECS]
        ravans = [(f0, *load_seamless_loop(RAVAN_DIR / fn, 0.14, 0.86)) for fn, f0 in RAVAN_SPECS]

    solo_buf = np.zeros(n_samples, dtype=np.float32)
    bow_activity = np.zeros(n_samples, dtype=np.float32)

    for idx, (t0, dur, hz, vel, is_hold) in enumerate(events):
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
            glide_sec = min(glide_hold_sec if is_hold else glide_norm_sec, play_dur * 0.28)
            u_g = np.clip(t_local / max(0.015, glide_sec), 0.0, 1.0)
            s_g = u_g * u_g * (3.0 - 2.0 * u_g)
            hz_arr = prev_hz * ((hz / prev_hz) ** s_g)

        if (is_hold or play_dur >= 0.34) and play_dur >= 0.30:
            vib_env = np.clip((t_local - 0.10) / 0.16, 0.0, 1.0)
            cents = vib_cents * vib_env * np.sin(2.0 * math.pi * vib_rate_hz * t_local)
            hz_arr *= 2.0 ** (cents / 1200.0)

        seed = (idx * 0.217) % 1.0
        if bank == "bhopa":
            note_wave = sample_loop_pitch(bhopa_bank, hz_arr, hz, seed)
        else:
            v_sig = sample_loop_pitch(violins, hz_arr, hz, seed)
            r_sig = sample_loop_pitch(ravans, hz_arr, hz, (seed + 0.37) % 1.0)
            j_sig = jawari_harmonic_voice(hz_arr, seed)
            note_wave = 0.42 * v_sig + 0.23 * r_sig + 0.35 * j_sig

        atk_n = max(16, int(min(0.018, play_dur * 0.14) * SAMPLE_RATE))
        rel_n = max(24, int(min(0.024 if contiguous_next else (0.065 if not is_hold else 0.16), play_dur * 0.30) * SAMPLE_RATE))
        env = np.ones(cnt, dtype=np.float32)
        env[:atk_n] = np.sin(0.5 * math.pi * np.linspace(0.0, 1.0, atk_n, dtype=np.float32))
        env[-rel_n:] = np.cos(0.5 * math.pi * np.linspace(0.0, 1.0, rel_n, dtype=np.float32))

        solo_buf[i0:i0 + cnt] += (note_wave * env * vel).astype(np.float32)
        bow_activity[i0:i0 + cnt] = np.maximum(bow_activity[i0:i0 + cnt], env * vel)

    if bank == "bhopa":
        # Smooth bow-coupled resonance envelope for Joda Sa+Pa drone & Tarab sympathetic shimmer
        sos_env = signal.butter(1, 3.8, btype="lowpass", fs=SAMPLE_RATE, output="sos")
        sym_env = np.clip(signal.sosfilt(sos_env, bow_activity), 0.0, 1.15).astype(np.float32)

        drone_sig = tile_loop_resampled(BHOPA_DIR / BHOPA_DRONE_FILE, n_samples)
        tarab_sig = tile_loop_resampled(BHOPA_DIR / BHOPA_TARAB_FILE, n_samples)
        raw_mix = solo_buf + (0.16 * sym_env * drone_sig) + (0.20 * sym_env * tarab_sig)

        warm = (np.tanh(raw_mix * 1.18) * 0.72 + raw_mix * 0.28).astype(np.float32)
        sos_hp = signal.butter(2, 95.0, btype="highpass", fs=SAMPLE_RATE, output="sos")
        sos_lp = signal.butter(4, 4200.0, btype="lowpass", fs=SAMPLE_RATE, output="sos")
        dry = signal.sosfilt(sos_lp, signal.sosfilt(sos_hp, warm)).astype(np.float32)
        # Preserve Bhopa goat-skin warmth + nasal vocal presence without harsh shrillness
        dry = apply_biquad_peaking(dry, 440.0, 1.2, 1.8)
        dry = apply_biquad_peaking(dry, 1120.0, 1.4, 2.2)
    else:
        warm = (np.tanh(solo_buf * 1.42) * 0.65 + solo_buf * 0.35).astype(np.float32)
        sos_hp = signal.butter(2, 115.0, btype="highpass", fs=SAMPLE_RATE, output="sos")
        sos_lp = signal.butter(4, 2400.0, btype="lowpass", fs=SAMPLE_RATE, output="sos")
        dry = signal.sosfilt(sos_lp, signal.sosfilt(sos_hp, warm)).astype(np.float32)
        dry = apply_biquad_peaking(dry, 220.0, 1.1, 2.0)
        dry = apply_biquad_peaking(dry, 440.0, 1.2, 2.8)
        dry = apply_biquad_peaking(dry, 850.0, 1.3, -3.5)
        dry = apply_biquad_peaking(dry, 1620.0, 2.0, 11.5)

    # Rich ambient stage hall reverb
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
    with wave.open(str(out_wav), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(pcm.tobytes())

    rms = float(np.sqrt(np.mean(stereo ** 2)))
    peak = float(np.max(np.abs(stereo)))
    print(f"[{label}] Saved -> {out_wav} ({out_wav.stat().st_size} bytes, dur={n_samples/SAMPLE_RATE:.2f}s, rms={rms:.4f}, peak={peak:.4f})")
    return total_dur


def render_audio(tempo_scale: float = 1.0, repeats: int = 1, bank: str = "bhopa") -> None:
    events = build_solo_events(tempo_scale=tempo_scale, repeats=repeats)
    total_dur = synthesize_performance_wav(
        events=events,
        out_wav=OUT_WAV,
        bank=bank,
        label="RavanhattaSolo",
    )
    export_timeline_tsv(events, total_dur)


def finger_for_hz(hz: float) -> str:
    if hz <= 236.0:
        return "Index"
    if hz <= 298.0:
        return "Middle"
    return "Ring"


def export_timeline_tsv(events: List[Tuple[float, float, float, float, bool]], total_dur: float) -> None:
    """
    Write shiv_tandav_timeline.tsv so RenderShivTandavSimulation.cs drives the avatar's
    left-hand fingers and right-hand Gaj bow in exact millisecond sync with shiv_tandav_audio.wav.
    Columns: duration_sec\thz\tbow_dir\tfinger\tghungroo\tlyric
    """
    rows: List[str] = []
    bow_dir = 1
    for i, (t0, dur, hz, _, is_hold) in enumerate(events):
        if i + 1 < len(events):
            slot_dur = max(0.05, events[i + 1][0] - t0)
        else:
            slot_dur = max(dur, total_dur - 0.42 - t0)
        finger = finger_for_hz(hz)
        gh = "1" if is_hold else "0"
        rows.append(f"{slot_dur:.5f}\t{hz:.2f}\t{bow_dir}\t{finger}\t{gh}\tShiv Tandav")
        bow_dir = -bow_dir
    OUT_TIMELINE.write_text("\n".join(rows) + "\n", encoding="utf-8")
    print(f"[RavanhattaSolo] Exported synced Unity animation timeline -> {OUT_TIMELINE} ({len(rows)} notes)")


def main() -> int:
    parser = argparse.ArgumentParser(description="Convert Shiv Tandav harmonium Sargam notations to pure solo Ravanhatta audio.")
    parser.add_argument("--tempo", type=float, default=1.0, help="Tempo multiplier (1.0 = natural breathing pace, >1.0 faster, <1.0 slower).")
    parser.add_argument("--repeats", type=int, default=1, help="Number of times to repeat the 16 verse lines before 'Om namah shivaay' (default: 1).")
    parser.add_argument("--bank", choices=("bhopa", "legacy"), default="bhopa", help="Sample bank: bhopa (Option 1 BhopaRavanhattaAudio) or legacy (Violin+Jawari).")
    args = parser.parse_args()
    render_audio(tempo_scale=args.tempo, repeats=args.repeats, bank=args.bank)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
