---
type: flow
layer: flows
color: "#A8DADC"
tags:
  - layer/flows
  - architecture/audio
up: "[[VR Ravanhatta Architecture]]"
---

# Audio Synthesis & Swara Architecture

> [!abstract] Cross-Cutting Flow
> Explains the musical tuning math (`Sa = 147.12 Hz / 294.24 Hz`), 13-swara shruti/navarasa mapping, dual sample banks (`ViolinAudio` vs `RavanhattaAudio`), sympathetic resonance, and offline Python *jawari* synthesis.

## Tuning & Swara Pipeline

```mermaid
flowchart TB
    DLS["macOS CoreAudio gs_instruments.dls"] --> BVS["[[Violin & Ravanhatta Audio Banks]]"]
    BVS --> RI["[[RavanhattaInstrument]] (13 Swara / Shruti Table)"]
    LIB["[[RavanhattaSongLibrary]] (D3-F4 Scale)"] --> GBC["[[GajBowController]]"]
    GBC -- "Bow Energy + Finger01 + Ghungroo Jerk" --> RI
    RI --> VOICE["Baaj Lead + Joda Drone + Tarab Sympathetic Audio"]
    BVS --> PY["[[Offline Audio & Timeline Renderers]] (Jawari + Biquad)"]
    PY --> WAV["48kHz Solo WAV + Frame-Synced TSV"]
```

## Musical & Acoustic Design

- **Tonic Anchor**: Mandra `Sa = 147.12 Hz` (`D3`) and Madhya `Sa' = 294.24 Hz` (`D4`), matching `ota_bundle/manifest.json` defaults (`madhyaSaHz: 294.24`, `mandraSaHz: 147.12`).
- **13-Swara Shruti / Navarasa Map** in [[RavanhattaInstrument]]:
  - `Sa` (`147.12 Hz`, *Kshobhini* / *Shanta*) -> `re2` (`156.93 Hz`, *Kumudvati* / *Karuna*) -> `Re2` (`165.51 Hz`, *Chandovati* / *Vira*) -> `ga2` (`176.54 Hz`) -> `Ga1` (`183.90 Hz`, *Raktika* / *Shringara*) -> `ma1` (`196.16 Hz`) -> `Ma1` (`207.00 Hz`) -> `Pa` (`220.68 Hz`) -> `dha1` (`235.29 Hz`) -> `Dha2` (`248.27 Hz`) -> `ni2` (`264.82 Hz`) -> `Ni1` (`275.85 Hz`) -> `Sa'` (`294.24 Hz`).
- **Dual Real-Time Sound Modes**: [[RavanhattaInstrument]] defaults to the 15-clip Option 1 `BhopaRavanhattaAudio` bank (`"Bhopa Ravanhatta"`, built by `build_bhopa_ravanhatta_samples.py`) alongside the 9-note `RavanhattaAudio` bank (`"Ravanahatha Raw"`), layered with `droneLevel` (`0.24f`), `tarabLevel` (`0.28f`), and [[GajBowController]]'s jerk-triggered *ghungroo* bells. Legacy `ViolinAudio` (`build_violin_samples.py`) and 5 A/B comparison mixes (`sound_palette_tests/`) remain available for offline reference.
- **Offline Sargam Rendering**: [[Offline Audio & Timeline Renderers]] parse harmonium Sargam notation into `48kHz` solo performance WAVs using `synthesize_performance_wav(bank="bhopa")` (with `Bhopa_Drone_SaPa_147Hz`, `Bhopa_Tarab_Shimmer_294Hz`, `jawari_harmonic_voice()`, and `apply_biquad_peaking()`), guaranteeing zero drift against Unity animation timelines.

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Domains Involved**: [[MOC - Core Instrument & Physics]], [[MOC - Learning & Music]], [[MOC - Asset & Audio Pipelines]], [[MOC - Offline Cinema & Automation]]
- **Key Nodes**: [[RavanhattaInstrument]], [[GajBowController]], [[RavanhattaSongLibrary]], [[RavanhattaLearnController]], [[Violin & Ravanhatta Audio Banks]], [[Offline Audio & Timeline Renderers]]
