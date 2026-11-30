#!/usr/bin/env python3
"""Render 48kHz studio Cremonese violin+ravanhatta stereo audio and mux 1920x1080 2-POV MP4s."""

import argparse
import math
import os
import subprocess
import struct
import wave

SAMPLE_RATE = 48000
VIOLIN_DIR = "/Users/admin/Downloads/vr ravanhatta/VRRavanhatta/Assets/Resources/ViolinAudio"
DESKTOP_FRAMES = "/Users/admin/Downloads/vr ravanhatta/video_frames_desktop/frame_%04d.jpg"
VR_FRAMES = "/Users/admin/Downloads/vr ravanhatta/video_frames_vr/frame_%04d.jpg"
AUDIO_WAV = "/Users/admin/Downloads/vr ravanhatta/red_river_valley_audio.wav"
OUT_DESKTOP_MP4 = "/Users/admin/Downloads/vr ravanhatta/red_river_valley_desktop_pov.mp4"
OUT_VR_MP4 = "/Users/admin/Downloads/vr ravanhatta/red_river_valley_vr_pov.mp4"
OUT_COMBINED_MP4 = "/Users/admin/Downloads/vr ravanhatta/red_river_valley_simulation.mp4"
FFMPEG_BIN = "/Users/admin/.local/bin/ffmpeg"

SONG_INTRO_SEC = 0.35
SONG_TAIL_SEC = 0.42

# Matches GajBowController.RedRiverValleyNotes identically (~80 BPM Chorus)
NOTES = [
    (0.36, 147.12, "Come",  False),
    (0.36, 196.16, "and",   False),
    (0.68, 248.27, "sit",   False),
    (0.68, 248.27, "by",    False),
    (0.68, 248.27, "my",    False),
    (0.68, 248.27, "side",  False),
    (0.68, 220.68, "if",    False),
    (0.36, 248.27, "you",   False),
    (0.36, 220.68, "love",  False),
    (1.86, 196.16, "me",    True),

    (0.36, 147.12, "Do",    False),
    (0.36, 196.16, "not",   False),
    (0.68, 248.27, "has-",  False),
    (0.68, 196.16, "-ten",  False),
    (0.68, 248.27, "to",    False),
    (0.72, 294.24, "bid",   False),
    (0.68, 264.82, "me",    False),
    (0.68, 248.27, "a-",    False),
    (1.86, 220.68, "-dieu", True),

    (0.36, 294.24, "Just",  False),
    (0.36, 264.82, "re-",   False),
    (0.68, 248.27, "-mem-", False),
    (0.68, 248.27, "-ber",  False),
    (0.68, 220.68, "the",   False),
    (0.68, 196.16, "Red",   False),
    (0.68, 220.68, "Ri-",   False),
    (0.68, 248.27, "-ver",  False),
    (0.72, 264.82, "Val-",  False),
    (1.92, 330.29, "-ley",  True),

    (0.36, 294.24, "And",   False),
    (0.36, 264.82, "the",   False),
    (0.68, 248.27, "cow-",  False),
    (0.68, 248.27, "-boy",  False),
    (0.68, 220.68, "who",   False),
    (0.68, 196.16, "loved", False),
    (0.68, 183.90, "you",   False),
    (0.72, 220.68, "so",    False),
    (2.10, 196.16, "true",  True),
]

VIOLIN_BANK_SPECS = [
    ("Violin_G2_98Hz.wav", 97.92),
    ("Violin_A2_110Hz.wav", 110.14),
    ("Violin_C3_131Hz.wav", 131.08),
    ("Violin_D3_Sa_147Hz.wav", 147.12),
    ("Violin_E3_Re_165Hz.wav", 165.34),
    ("Violin_F3_ga_177Hz.wav", 176.54),
    ("Violin_Fsharp3_Ga_184Hz.wav", 183.90),
    ("Violin_A3_Pa_220Hz.wav", 220.68),
    ("Violin_D4_Sa_294Hz.wav", 294.24),
]


def load_wav_mono(path):
    """Read 16-bit PCM WAV, extract middle steady window, return (src_rate, samples)."""
    with wave.open(path, "rb") as wf:
        nch = wf.getnchannels()
        src_rate = wf.getframerate()
        nframes = wf.getnframes()
        raw = wf.readframes(nframes)
    samples = struct.unpack(f"<{nframes * nch}h", raw)
    mono = [samples[i * nch] / 32768.0 for i in range(nframes)]
    start = int(nframes * 0.12)
    end = int(nframes * 0.88)
    return src_rate, mono[start:end]


def load_bank():
    bank = []
    for fname, base_hz in VIOLIN_BANK_SPECS:
        p = os.path.join(VIOLIN_DIR, fname)
        sr, buf = load_wav_mono(p)
        bank.append({"name": fname, "base_hz": base_hz, "src_rate": sr, "loop": buf})
    return bank


def sample_cubic(buf, phase_idx):
    n = len(buf)
    p = phase_idx % n
    i1 = int(p)
    t = p - i1
    i0 = (i1 - 1) % n
    i2 = (i1 + 1) % n
    i3 = (i1 + 2) % n
    y0, y1, y2, y3 = buf[i0], buf[i1], buf[i2], buf[i3]
    a0 = -0.5 * y0 + 1.5 * y1 - 1.5 * y2 + 0.5 * y3
    a1 = y0 - 2.5 * y1 + 2.0 * y2 - 0.5 * y3
    a2 = -0.5 * y0 + 0.5 * y2
    a3 = y1
    return ((a0 * t + a1) * t + a2) * t + a3


def render_audio_wav(out_wav):
    bank = load_bank()
    mel_dur = sum(n[0] for n in NOTES)
    total_dur = SONG_INTRO_SEC + mel_dur + SONG_TAIL_SEC
    total_samples = int(math.ceil(total_dur * SAMPLE_RATE))

    timeline = []
    t_acc = SONG_INTRO_SEC
    for idx, (dur, hz, lyric, ghungroo) in enumerate(NOTES):
        prev_hz = NOTES[idx - 1][1] if idx > 0 else hz
        timeline.append((t_acc, t_acc + dur, dur, prev_hz, hz, ghungroo))
        t_acc += dur

    ghungroo_len = int(0.48 * SAMPLE_RATE)
    ghungroo_freqs = (3420.0, 4185.0, 5290.0, 6410.0, 7850.0)
    ghungroo_buf = [0.0] * ghungroo_len
    for i in range(ghungroo_len):
        t = i / SAMPLE_RATE
        env = math.exp(-t * 13.5) * min(1.0, t * 260.0)
        env2 = math.exp(-(t - 0.06) * 15.0) * 0.65 if t > 0.06 else 0.0
        s = sum(math.sin(2.0 * math.pi * f * t) / (1.0 + k * 0.35) for k, f in enumerate(ghungroo_freqs))
        ghungroo_buf[i] = s * (env + env2) * 0.13

    mono_mel = [0.0] * total_samples
    mono_drone = [0.0] * total_samples
    mono_tarab = [0.0] * total_samples
    mono_bells = [0.0] * total_samples

    for t0, t1, dur, _, _, gflag in timeline:
        if gflag:
            trig_idx = int((t0 + dur * 0.72) * SAMPLE_RATE)
            for k in range(ghungroo_len):
                pos = trig_idx + k
                if pos < total_samples:
                    mono_bells[pos] += ghungroo_buf[k]

    drone_d3 = bank[3]  # D3 147.12 Hz
    drone_g3 = bank[5]  # F3 176.54 -> G3 196.16
    tarab_d4 = bank[8]  # D4 294.24 Hz

    phases = [0.0] * len(bank)
    phase_d3 = 0.0
    phase_g3 = 0.0
    phase_tarab = 0.0

    lp1 = 0.0
    lp2 = 0.0
    note_ptr = 0
    current_bank_idx = 6

    for i in range(total_samples):
        t = i / SAMPLE_RATE
        if t < SONG_INTRO_SEC:
            env = 0.0
            hz = 196.16
        elif t >= SONG_INTRO_SEC + mel_dur:
            tail_u = min(1.0, (t - (total_dur - SONG_TAIL_SEC)) / SONG_TAIL_SEC)
            env = max(0.0, 0.58 * (1.0 - tail_u))
            hz = NOTES[-1][1]
        else:
            while note_ptr + 1 < len(timeline) and t >= timeline[note_ptr][1]:
                note_ptr += 1
            t0, t1, dur, prev_hz, target_hz, _ = timeline[note_ptr]
            elapsed = t - t0
            u = min(1.0, max(0.0, elapsed / dur))
            slide_win = min(0.14, dur * 0.28)
            su = min(1.0, elapsed / max(0.01, slide_win))
            smooth_s = su * su * (3.0 - 2.0 * su)
            hz = prev_hz * ((target_hz / prev_hz) ** smooth_s)

            # Progressive expressive violin vibrato (5.6 Hz, deeper on sustained notes)
            vib_depth_cents = 4.5 + (14.5 if dur >= 0.65 else 3.0) * min(1.0, max(0.0, (u - 0.18) / 0.25))
            hz *= 2.0 ** ((vib_depth_cents * math.sin(2.0 * math.pi * 5.6 * t)) / 1200.0)

            atk = min(1.0, elapsed / 0.025)
            rel = min(1.0, (dur - elapsed) / 0.030)
            bow_swell = 0.72 + 0.28 * (math.sin(math.pi * u) ** 0.48)
            env = atk * rel * bow_swell

        best_idx = min(range(len(bank)), key=lambda b: abs(1200.0 * math.log2(hz / bank[b]["base_hz"])))
        cur_cents = abs(1200.0 * math.log2(hz / bank[current_bank_idx]["base_hz"]))
        best_cents = abs(1200.0 * math.log2(hz / bank[best_idx]["base_hz"]))
        if cur_cents > best_cents + 45.0:
            current_bank_idx = best_idx

        chosen = bank[current_bank_idx]
        step = (chosen["src_rate"] / SAMPLE_RATE) * (hz / chosen["base_hz"])
        phases[current_bank_idx] += step
        raw_mel = sample_cubic(chosen["loop"], phases[current_bank_idx])

        # 2-pole warm wooden body resonance shaping
        alpha = 0.28 + 0.36 * min(1.0, env)
        lp1 += alpha * (raw_mel - lp1)
        lp2 += (alpha * 0.85) * (lp1 - lp2)
        mono_mel[i] = (0.65 * lp1 + 0.35 * lp2) * env * 0.82

        # Warm D3 + G3 open-string sympathetic drone bed
        drone_gain = (0.14 + 0.09 * min(1.0, env)) * (1.0 if t > 0.1 else t / 0.1)
        phase_d3 += drone_d3["src_rate"] / SAMPLE_RATE
        phase_g3 += (drone_g3["src_rate"] / SAMPLE_RATE) * (196.16 / 176.54)
        mono_drone[i] = (0.64 * sample_cubic(drone_d3["loop"], phase_d3) + 0.36 * sample_cubic(drone_g3["loop"], phase_g3)) * drone_gain

        # Sympathetic Tarab shimmer
        phase_tarab += (tarab_d4["src_rate"] / SAMPLE_RATE) * (hz / 294.24)
        mono_tarab[i] = sample_cubic(tarab_d4["loop"], phase_tarab) * (0.18 * env)

    # 8-tap concert hall early reflections & reverb + stereo imaging
    tap_delays_l = (int(0.017 * SAMPLE_RATE), int(0.031 * SAMPLE_RATE), int(0.053 * SAMPLE_RATE), int(0.089 * SAMPLE_RATE))
    tap_delays_r = (int(0.023 * SAMPLE_RATE), int(0.041 * SAMPLE_RATE), int(0.067 * SAMPLE_RATE), int(0.107 * SAMPLE_RATE))
    tap_gains = (0.14, 0.10, 0.07, 0.045)

    stereo_pcm = bytearray()
    for i in range(total_samples):
        m = mono_mel[i]
        d = mono_drone[i]
        tr = mono_tarab[i]
        b = mono_bells[i]

        verb_l = sum(g * mono_mel[i - dl] for dl, g in zip(tap_delays_l, tap_gains) if i >= dl)
        verb_r = sum(g * mono_mel[i - dr] for dr, g in zip(tap_delays_r, tap_gains) if i >= dr)

        l = 0.88 * m + 0.72 * d + 0.65 * tr + 0.45 * b + verb_l
        r = 0.80 * m + 0.88 * d + 0.85 * tr + 0.95 * b + verb_r
        l = math.tanh(l * 1.12) * 0.90
        r = math.tanh(r * 1.12) * 0.90
        stereo_pcm.extend(
            struct.pack(
                "<hh",
                max(-32767, min(32767, int(l * 32767.0))),
                max(-32767, min(32767, int(r * 32767.0))),
            )
        )

    with wave.open(out_wav, "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(SAMPLE_RATE)
        wf.writeframes(stereo_pcm)

    print(f"Rendered 48kHz studio stereo audio: {out_wav} ({total_dur:.2f}s, {total_samples} samples)")
    return total_dur


def mux_single(frames_pattern, audio_wav, out_mp4):
    cmd = [
        FFMPEG_BIN, "-y",
        "-framerate", "24",
        "-i", frames_pattern,
        "-i", audio_wav,
        "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "15", "-preset", "slow",
        "-c:a", "aac", "-ar", "48000", "-b:a", "320k",
        "-shortest", out_mp4,
    ]
    subprocess.run(cmd, check=True)
    print(f"Muxed HD video: {out_mp4} ({os.path.getsize(out_mp4)} bytes)")


def mux_side_by_side(desktop_mp4, vr_mp4, out_combined):
    cmd = [
        FFMPEG_BIN, "-y",
        "-i", desktop_mp4,
        "-i", vr_mp4,
        "-filter_complex", "[0:v]scale=960:540[v0];[1:v]scale=960:540[v1];[v0][v1]hstack=inputs=2,pad=1920:1080:(ow-iw)/2:(oh-ih)/2:color=#140d0a[v]",
        "-map", "[v]", "-map", "0:a",
        "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "15", "-preset", "slow",
        "-c:a", "copy",
        "-shortest", out_combined,
    ]
    subprocess.run(cmd, check=True)
    print(f"Muxed 2-POV side-by-side HD video: {out_combined} ({os.path.getsize(out_combined)} bytes)")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--audio-only", action="store_true")
    parser.add_argument("--mux-only", action="store_true")
    args = parser.parse_args()

    if not args.mux_only:
        render_audio_wav(AUDIO_WAV)
    if not args.audio_only:
        mux_single(DESKTOP_FRAMES, AUDIO_WAV, OUT_DESKTOP_MP4)
        mux_single(VR_FRAMES, AUDIO_WAV, OUT_VR_MP4)
        mux_side_by_side(OUT_DESKTOP_MP4, OUT_VR_MP4, OUT_COMBINED_MP4)


if __name__ == "__main__":
    main()
