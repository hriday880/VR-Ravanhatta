#!/usr/bin/env python3
"""Generate the 15-clip period-locked Option 1 ('Bhopa Authentic') Ravanhatta
multi-sample + Joda drone + Tarab sympathetic shimmer bank for Unity Resources.
"""

import math
import os
import wave
import numpy as np
from scipy import signal

SR = 44100
DURATION_SEC = 3.0
OUT_DIR = "/Users/admin/Downloads/vr ravanhatta/VRRavanhatta/Assets/Resources/BhopaRavanhattaAudio"

# Measured H1..H16 spectral harmonic weight profile aggregated from 6 solo YouTube Bhopa Ravanhattas
YT_MEASURED_H16 = [
    0.30, 0.45, 1.00, 0.40,
    0.12, 0.13, 0.09, 0.07,
    0.04, 0.02, 0.01, 0.01,
    0.008, 0.006, 0.004, 0.003,
]

MELODY_NOTES = [
    ("Bhopa_G2_98Hz.wav",        97.92),
    ("Bhopa_A2_110Hz.wav",      110.14),
    ("Bhopa_C3_131Hz.wav",      131.08),
    ("Bhopa_D3_Sa_147Hz.wav",   147.12),
    ("Bhopa_E3_Re_165Hz.wav",   165.34),
    ("Bhopa_F3_ga_177Hz.wav",   176.54),
    ("Bhopa_Fs3_Ga_184Hz.wav",  183.90),
    ("Bhopa_G3_Ma_196Hz.wav",   196.16),
    ("Bhopa_A3_Pa_220Hz.wav",   220.68),
    ("Bhopa_Bb3_DhaK_234Hz.wav",233.80),
    ("Bhopa_Cs4_Ni_277Hz.wav",  277.18),
    ("Bhopa_D4_Sa_294Hz.wav",   294.24),
    ("Bhopa_F4_GaK_349Hz.wav",  349.23),
]


def lorentz(f, center, bw, peak):
    x = (f - center) / (bw * 0.5)
    return peak / (1.0 + x * x)


def bhopa_body_transfer(freq):
    """Coconut Katori cavity + stretched goat-skin membrane formants (Option 1 Bhopa Authentic)."""
    g = 0.16
    g += lorentz(freq, 290.0, 65.0, 0.48)     # Coconut cavity air mode
    g += lorentz(freq, 440.0, 95.0, 0.92)     # Goat-skin primary drum mode
    g += lorentz(freq, 640.0, 130.0, 0.74)    # Katori shell warmth
    g += lorentz(freq, 1120.0, 240.0, 0.88)   # Signature Ravanhatta nasal formant
    g += lorentz(freq, 1740.0, 320.0, 0.64)   # Upper goat-skin membrane vocal peak
    g += lorentz(freq, 2320.0, 420.0, 0.36)   # Soft bridge presence (tamed below violin glare)
    if freq > 2800.0:
        g *= math.exp(-(freq - 2800.0) / 1150.0)
    return g


def circular_bandpass_noise(n, f_lo, f_hi, seed):
    """FFT-domain circularly filtered noise so sample[n-1] wraps seamlessly into sample[0]."""
    rng = np.random.default_rng(seed)
    white = rng.standard_normal(n)
    spec = np.fft.rfft(white)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    bp = np.zeros_like(freqs)
    mask = (freqs >= f_lo * 0.65) & (freqs <= f_hi * 1.45)
    for i in np.where(mask)[0]:
        f = freqs[i]
        lo_g = 1.0 / (1.0 + (f_lo / max(1.0, f)) ** 4)
        hi_g = 1.0 / (1.0 + (f / f_hi) ** 4)
        bp[i] = lo_g * hi_g
    out = np.fft.irfft(spec * bp, n=n)
    out /= float(np.std(out)) + 1e-12
    return out


def write_wav_mono(path, samples, target_peak=0.80):
    x = np.asarray(samples, dtype=np.float64)
    x -= float(np.mean(x))
    pk = float(np.max(np.abs(x))) + 1e-12
    x *= target_peak / pk
    pcm = np.clip(np.round(x * 32767.0), -32767, 32767).astype(np.int16)
    with wave.open(path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())
    return float(np.max(np.abs(x))), float(np.sqrt(np.mean(x * x)))


def synthesize_bhopa_note(target_hz, seed):
    n = int(round(DURATION_SEC * SR))
    exact_cycles = max(1, round(DURATION_SEC * target_hz))
    locked_hz = exact_cycles / DURATION_SEC
    phase = 2.0 * math.pi * locked_hz * (np.arange(n, dtype=np.float64) / SR)
    u = np.arange(n, dtype=np.float64) / n  # 0..1 exact integer-cycle cyclic envelope

    y = np.zeros(n, dtype=np.float64)
    for k in range(1, 17):
        hk_freq = target_hz * k
        if hk_freq > SR * 0.43:
            break
        yt_amp = YT_MEASURED_H16[k - 1]
        model_amp = (1.0 / (k ** 1.28)) * bhopa_body_transfer(hk_freq)
        amp = 0.38 * yt_amp + 0.62 * model_amp
        # Cyclic integer-period partial shimmer so start and end phase & derivative match 100%
        cyc_mult = (k % 3) + 1
        h_mod = 1.0 if k <= 3 else (0.90 + 0.10 * np.sin(2.0 * math.pi * cyc_mult * u))
        ph_jit = 0.25 * math.sin(k * 1.37)
        y += amp * h_mod * np.sin(k * phase + ph_jit)

    # Subtle goat-skin nonlinear membrane warmth (same recipe as Option 1)
    y = np.tanh(y * 1.15) * 0.88 + 0.06 * np.tanh(y * y * np.sign(y))

    # Cyclic organic horsehair stick-slip micro-grain (950-2400 Hz, seamless circular wrap)
    rosin = circular_bandpass_noise(n, 950.0, 2400.0, seed)
    bow_mod = 1.0 + 0.045 * np.sin(2.0 * math.pi * 2.0 * u)
    # Match Option 1 bow noise proportion cleanly (~5.5% of sustained body rms)
    body_rms = float(np.sqrt(np.mean(y * y))) + 1e-12
    mix = y * bow_mod + rosin * (body_rms * 0.065)
    return mix, locked_hz


def synthesize_joda_drone(base_hz=147.12, seed=404):
    """Warm open Sa+Pa goat-skin Joda drone loop aligned seamlessly over 3.0s."""
    n = int(round(DURATION_SEC * SR))
    t = np.arange(n, dtype=np.float64) / SR
    u = np.arange(n, dtype=np.float64) / n

    sa_cyc = max(1, round(DURATION_SEC * base_hz))
    sa_hz = sa_cyc / DURATION_SEC
    pa_cyc = max(1, round(DURATION_SEC * (base_hz * 1.5)))
    pa_hz = pa_cyc / DURATION_SEC

    drone = (
        0.55 * np.sin(2.0 * math.pi * sa_hz * t)
        + 0.28 * np.sin(2.0 * math.pi * (2.0 * sa_hz) * t)
        + 0.16 * np.sin(2.0 * math.pi * pa_hz * t)
        + 0.09 * np.sin(2.0 * math.pi * (3.0 * sa_hz) * t)
        + 0.05 * np.sin(2.0 * math.pi * (2.0 * pa_hz) * t)
    )
    drone = np.tanh(drone * 0.95) * 0.90
    breath = 0.88 + 0.12 * np.sin(2.0 * math.pi * 1.0 * u)
    rosin = circular_bandpass_noise(n, 600.0, 1600.0, seed) * 0.025
    return drone * breath + rosin


def synthesize_tarab_shimmer(sa_hz=294.24, seed=707):
    """Resonant sympathetic Tarab steel-wire shimmer bed aligned seamlessly over 3.0s."""
    n = int(round(DURATION_SEC * SR))
    t = np.arange(n, dtype=np.float64) / SR
    u = np.arange(n, dtype=np.float64) / n

    # Open Tarab tuning cluster around Sa, Ga, Pa, Dha(K), Ni, Sa'
    ratios = [0.5, 0.75, 1.0, 1.125, 1.25, 1.3333, 1.5, 1.589, 1.884, 2.0]
    shimmer = np.zeros(n, dtype=np.float64)
    for idx, r in enumerate(ratios):
        cyc = max(1, round(DURATION_SEC * (sa_hz * r)))
        f_lock = cyc / DURATION_SEC
        w = 1.0 / (1.0 + 0.22 * idx)
        lfo = 0.75 + 0.25 * np.sin(2.0 * math.pi * ((idx % 3) + 1) * u + idx * 0.7)
        shimmer += w * lfo * (
            0.70 * np.sin(2.0 * math.pi * f_lock * t + idx * 0.5)
            + 0.25 * np.sin(2.0 * math.pi * (2.0 * f_lock) * t + idx * 0.9)
        )
    # Emphasize silvery sympathetic body 450..2600 Hz
    spec = np.fft.rfft(shimmer)
    freqs = np.fft.rfftfreq(n, 1.0 / SR)
    filt = np.array([bhopa_body_transfer(float(f)) for f in freqs], dtype=np.float64)
    shimmer = np.fft.irfft(spec * filt, n=n)
    air = circular_bandpass_noise(n, 1100.0, 2600.0, seed) * 0.015
    return shimmer + air


def main():
    os.makedirs(OUT_DIR, exist_ok=True)
    for idx, (fname, hz) in enumerate(MELODY_NOTES):
        samples, locked_hz = synthesize_bhopa_note(hz, 2000 + idx * 41)
        out_p = os.path.join(OUT_DIR, fname)
        pk, rms = write_wav_mono(out_p, samples, target_peak=0.80)
        size_kb = os.path.getsize(out_p) // 1024
        print(f"Wrote {fname:26s} | target={hz:6.2f} Hz | locked={locked_hz:6.2f} Hz | peak={pk:.2f} | rms={rms:.3f} | {size_kb} KB")

    drone_s = synthesize_joda_drone(147.12, 404)
    drone_p = os.path.join(OUT_DIR, "Bhopa_Drone_SaPa_147Hz.wav")
    pk, rms = write_wav_mono(drone_p, drone_s, target_peak=0.78)
    print(f"Wrote Bhopa_Drone_SaPa_147Hz.wav | peak={pk:.2f} | rms={rms:.3f} | {os.path.getsize(drone_p)//1024} KB")

    tarab_s = synthesize_tarab_shimmer(294.24, 707)
    tarab_p = os.path.join(OUT_DIR, "Bhopa_Tarab_Shimmer_294Hz.wav")
    pk, rms = write_wav_mono(tarab_p, tarab_s, target_peak=0.76)
    print(f"Wrote Bhopa_Tarab_Shimmer_294Hz.wav | peak={pk:.2f} | rms={rms:.3f} | {os.path.getsize(tarab_p)//1024} KB")


if __name__ == "__main__":
    main()
