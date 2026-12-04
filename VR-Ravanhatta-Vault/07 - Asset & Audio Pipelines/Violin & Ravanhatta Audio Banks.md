---
type: asset
layer: assets-blender
color: "#9B5DE5"
source_files:
  - build_bhopa_ravanhatta_samples.py
  - build_violin_samples.py
  - VRRavanhatta/Assets/Resources/BhopaRavanhattaAudio/
  - VRRavanhatta/Assets/Resources/ViolinAudio/
  - VRRavanhatta/Assets/Resources/RavanhattaAudio/
  - VRRavanhatta/Assets/Resources/RavanhattaAudio/Ravanahatha_Math_Report.json
  - sound_palette_tests/
language: Python / WAV / JSON
tags:
  - layer/assets-blender
  - component/audio-bank
up: "[[MOC - Asset & Audio Pipelines]]"
---

# Violin & Ravanhatta Audio Banks

> [!abstract] Component Summary
> `build_bhopa_ravanhatta_samples.py` (197 lines) synthesizes the primary **15-clip Option 1 (`Bhopa Authentic`)** Ravanhatta multi-sample, Joda drone, and Tarab shimmer bank in `Resources/BhopaRavanhattaAudio/`. It supersedes the legacy `ViolinAudio` bank (`build_violin_samples.py`, 193 lines) and complements `Resources/RavanhattaAudio/` (`Ravanahatha_Math_Report.json`) and A/B timbre evaluations in `sound_palette_tests/`.

## Sample Banks & Synthesis

- **`build_bhopa_ravanhatta_samples.py` (`Resources/BhopaRavanhattaAudio/`)**:
  - Uses the measured `YT_MEASURED_H16` spectral harmonic weight profile aggregated from solo YouTube Bhopa Ravanhatta performances plus `bhopa_body_transfer()` (coconut *katori* cavity + stretched goat-skin membrane Lorentzian formants at `290 Hz`, `440 Hz`, `640 Hz`, `1120 Hz`, `1740 Hz`, and `2320 Hz`).
  - Generates **13 period-locked melody notes** (`Bhopa_G2_98Hz.wav` through `Bhopa_F4_GaK_349Hz.wav`) plus `Bhopa_Drone_SaPa_147Hz.wav` (Joda drone) and `Bhopa_Tarab_Shimmer_294Hz.wav` (sympathetic shimmer), each `3.0s` at `44.1kHz`.
  - Default active bank in [[RavanhattaInstrument]] (`"Bhopa Ravanhatta"`) and [[Offline Audio & Timeline Renderers]] (`bank="bhopa"`).
- **`build_violin_samples.py` (`Resources/ViolinAudio/`)**:
  - `load_dls_waves()` extracts `VIOLN68`, `VIOLN70`, and `VIOLN76` wavetables from macOS `gs_instruments.dls` and applies `dft_harmonics()` + `cremonese_body_formant()` to render 9 loops (`G2 98Hz`–`D4 Sa 294Hz`).
- **`Resources/RavanhattaAudio/` & `sound_palette_tests/`**:
  - 9 authentic recorded/processed Ravanhatta swara loops (`Sa_AtiMandra_73Hz.wav`–`Sa_Madhya_294Hz.wav`) and `Ravanahatha_Math_Report.json` (frequency, dB, spectral centroid, *swara*, *navarasa*).
  - `sound_palette_tests/` stores 5 A/B comparison renders (`00_current_app_violin.wav` through `04_mehrangarh_rustic_folk.wav`).

## Graph Connections

- **Domain MOC**: [[MOC - Asset & Audio Pipelines]]
- **Used By**: [[RavanhattaInstrument]], [[Offline Audio & Timeline Renderers]]
- **Related Flows**: [[Audio Synthesis & Swara Architecture]], [[End-to-End Content & Release Pipeline]]
