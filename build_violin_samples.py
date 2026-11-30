#!/usr/bin/env python3
"""Build a studio-quality 9-note seamless ViolinAudio bank in Unity Resources."""

import math
import os
import re
import struct
import wave

DLS_PATH = "/System/Library/Components/CoreAudio.component/Contents/Resources/gs_instruments.dls"
OUT_DIR = "/Users/admin/Downloads/vr ravanhatta/VRRavanhatta/Assets/Resources/ViolinAudio"
SAMPLE_RATE = 44100
DURATION_SEC = 3.0

TARGET_NOTES = [
    ("Violin_G2_98Hz.wav", 97.92, "VIOLN68"),
    ("Violin_A2_110Hz.wav", 110.14, "VIOLN68"),
    ("Violin_C3_131Hz.wav", 131.08, "VIOLN68"),
    ("Violin_D3_Sa_147Hz.wav", 147.12, "VIOLN68"),
    ("Violin_E3_Re_165Hz.wav", 165.34, "VIOLN68"),
    ("Violin_F3_ga_177Hz.wav", 176.54, "VIOLN68"),
    ("Violin_Fsharp3_Ga_184Hz.wav", 183.90, "VIOLN68"),
    ("Violin_A3_Pa_220Hz.wav", 220.68, "VIOLN70"),
    ("Violin_D4_Sa_294Hz.wav", 294.24, "VIOLN76"),
]


def load_dls_waves(dls_path):
    """Extract named PCM wavetables and wsmp loop metadata from macOS DLS bank."""
    data = open(dls_path, "rb").read()
    waves = {}
    for m in re.finditer(b"LIST....wave", data, re.S):
        wpos = m.start()
        wsz = struct.unpack("<I", data[wpos + 4 : wpos + 8])[0]
        chunk = data[wpos : wpos + 8 + wsz]
        inam = re.search(b"INAM....", chunk, re.S)
        if not inam:
            continue
        isz = struct.unpack("<I", chunk[inam.start() + 4 : inam.start() + 8])[0]
        name = chunk[inam.start() + 8 : inam.start() + 8 + isz].decode("ascii", "ignore").strip("\x00")
        if name not in {"VIOLN68", "VIOLN70", "VIOLN76", "VIOLN80", "CELLL64", "STRNG52B"}:
            continue
        wsmp = chunk.find(b"wsmp")
        dck = chunk.find(b"data")
        if wsmp == -1 or dck == -1:
            continue
        unity, fine, _, _, nloops = struct.unpack("<HhIII", chunk[wsmp + 12 : wsmp + 28])
        lstart, llen = (0, 0)
        if nloops > 0:
            _, _, lstart, llen = struct.unpack("<IIII", chunk[wsmp + 28 : wsmp + 44])
        dsz = struct.unpack("<I", chunk[dck + 4 : dck + 8])[0]
        raw = chunk[dck + 8 : dck + 8 + dsz]
        samples = [(b - 128) / 128.0 for b in raw]
        waves[name] = {
            "samples": samples,
            "unity": unity,
            "fine": fine,
            "lstart": lstart,
            "llen": llen,
        }
    return waves


def dft_harmonics(cycle, max_harmonics=32):
    """Extract harmonic magnitudes and phases from a single-cycle loop."""
    n = len(cycle)
    harmonics = []
    for k in range(1, max_harmonics + 1):
        re_sum = 0.0
        im_sum = 0.0
        step = 2.0 * math.pi * k / n
        for i, s in enumerate(cycle):
            ang = step * i
            re_sum += s * math.cos(ang)
            im_sum -= s * math.sin(ang)
        amp = math.hypot(re_sum, im_sum) * (2.0 / n)
        phase = math.atan2(im_sum, re_sum)
        harmonics.append((amp, phase))
    return harmonics


def cremonese_body_formant(freq_hz):
    """14-mode acoustic violin body transfer curve (A0, B1-, B1+, wood modes, bridge hill)."""
    def lorentz(f, center, bw, peak):
        x = (f - center) / (bw * 0.5)
        return peak / (1.0 + x * x)

    gain = 0.22
    gain += lorentz(freq_hz, 275.0, 42.0, 1.05)    # A0 f-hole air mode
    gain += lorentz(freq_hz, 465.0, 68.0, 0.72)    # B1- corpus bending
    gain += lorentz(freq_hz, 548.0, 74.0, 0.92)    # B1+ main corpus resonance
    gain += lorentz(freq_hz, 980.0, 180.0, 0.42)   # Lower wood formant
    gain += lorentz(freq_hz, 1420.0, 240.0, 0.36)  # Warm chest cavity resonance
    gain += lorentz(freq_hz, 2380.0, 520.0, 0.80)  # Bridge hill presence
    gain += lorentz(freq_hz, 2950.0, 440.0, 0.38)  # Upper air sparkle
    if freq_hz > 4200.0:
        gain *= math.exp(-(freq_hz - 4200.0) / 2000.0)
    return gain


def synthesize_violin_wav(out_path, target_hz, dls_wave, string_bed):
    """Synthesize a seamless 44.1 kHz 16-bit mono Cremonese solo violin note."""
    lstart = dls_wave["lstart"]
    llen = dls_wave["llen"]
    cycle = dls_wave["samples"][lstart : lstart + llen]
    if len(cycle) < 16:
        cycle = dls_wave["samples"][-100:]
    dls_harmonics = dft_harmonics(cycle, max_harmonics=32)

    harm_weights = []
    max_harm = min(32, int((SAMPLE_RATE * 0.44) / target_hz))
    for k in range(1, max_harm + 1):
        h_freq = target_hz * k
        helmholtz = 1.0 / (k ** 1.12)
        dls_amp, dls_phase = dls_harmonics[k - 1]
        body = cremonese_body_formant(h_freq)
        amp = (0.58 * helmholtz + 1.35 * dls_amp) * body
        harm_weights.append((k, amp, dls_phase * 0.35))

    total_samples = int(SAMPLE_RATE * DURATION_SEC)
    exact_cycles = max(1, round(DURATION_SEC * target_hz))
    period_locked_hz = exact_cycles / DURATION_SEC

    s_start = string_bed["lstart"]
    s_len = max(1000, string_bed["llen"])
    bed_samples = string_bed["samples"][s_start : s_start + s_len]
    bed_len = len(bed_samples)

    seed = int(target_hz * 100) & 0xFFFFFFFF
    lp_noise = 0.0
    bp_prev = 0.0

    buf = [0.0] * total_samples
    two_pi = 2.0 * math.pi
    base_inc = two_pi * period_locked_hz / SAMPLE_RATE
    bed_step = (22050.0 / SAMPLE_RATE) * (target_hz / 219.11)

    peak = 1e-6
    for i in range(total_samples):
        t = i / SAMPLE_RATE
        bow_mod = 1.0 + 0.038 * math.sin(two_pi * (t / DURATION_SEC) * 3.0)
        phase = i * base_inc

        val = 0.0
        for k, amp, ph in harm_weights:
            dyn = 1.0 + (0.045 if k >= 3 else 0.0) * math.sin(two_pi * (t / DURATION_SEC) * (k % 4 + 1))
            val += amp * dyn * math.sin(k * phase + ph)

        bpos = (i * bed_step) % bed_len
        bi = int(bpos)
        bf = bpos - bi
        bed_val = bed_samples[bi] * (1.0 - bf) + bed_samples[(bi + 1) % bed_len] * bf

        # Silky bow-hair rosin whisper around 2.4 kHz
        seed = (1664525 * seed + 1013904223) & 0xFFFFFFFF
        white = (seed / 2147483648.0) - 1.0
        lp_noise = lp_noise * 0.85 + white * 0.15
        rosin = (lp_noise - bp_prev) * 0.042
        bp_prev = lp_noise * 0.68 + bp_prev * 0.32

        sample = (val * 0.88 + bed_val * 0.14) * bow_mod + rosin
        buf[i] = sample
        a = abs(sample)
        if a > peak:
            peak = a

    norm = 0.82 / peak
    pcm = bytearray()
    for s in buf:
        v = max(-32767, min(32767, int(round(s * norm * 32767.0))))
        pcm.extend(struct.pack("<h", v))

    with wave.open(out_path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(pcm)
    return peak, len(harm_weights)


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    waves = load_dls_waves(DLS_PATH)
    string_bed = waves["STRNG52B"]
    for fname, hz, dls_key in TARGET_NOTES:
        out_path = os.path.join(OUT_DIR, fname)
        peak, nharm = synthesize_violin_wav(out_path, hz, waves[dls_key], string_bed)
        size = os.path.getsize(out_path)
        print(f"Wrote {fname:28s} ({hz:6.2f} Hz, harmonics={nharm}, bytes={size})")


if __name__ == "__main__":
    main()
