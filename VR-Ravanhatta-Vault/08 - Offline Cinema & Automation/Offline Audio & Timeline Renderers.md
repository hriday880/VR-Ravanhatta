---
type: script
layer: cinema-automation
color: "#8AC926"
source_files:
  - render_shiv_tandav_video.py
  - render_happy_birthday_audio.py
  - render_red_river_valley_video.py
  - shiv_tandav_audio.wav
  - shiv_tandav_timeline.tsv
  - happy_birthday_audio.wav
  - happy_birthday_timeline.tsv
  - red_river_valley_audio.wav
language: Python / WAV / TSV
tags:
  - layer/cinema-automation
  - component/audio-synthesis
up: "[[MOC - Offline Cinema & Automation]]"
---

# Offline Audio & Timeline Renderers

> [!abstract] Component Summary
> Three standalone Python synthesis & muxing scripts generating 48kHz solo Ravanhatta audio tracks (`*.wav`) and zero-drift frame-accurate finger/bow animation timelines (`*.tsv`) for offline Unity video rendering.

## Scripts & Outputs

- **`render_shiv_tandav_video.py` (451+ lines)**:
  - Parses Indian harmonium Sargam notations (`normalize_swara_token()`, `swara_to_hz()`, `parse_notation_line()`).
  - Provides shared `synthesize_performance_wav(..., bank="bhopa")` using the 15-clip `BhopaRavanhattaAudio` bank + bow-coupled `Bhopa_Drone_SaPa_147Hz` + `Bhopa_Tarab_Shimmer_294Hz` (`load_exact_loop()`, `tile_loop_resampled()`, `jawari_harmonic_voice()`, `apply_biquad_peaking()`), writing `shiv_tandav_audio.wav`.
  - Exports `shiv_tandav_timeline.tsv` (`export_timeline_tsv()`, `finger_for_hz()`).
- **`render_happy_birthday_audio.py`**:
  - Calls `synthesize_performance_wav(..., bank="bhopa")` to generate `happy_birthday_audio.wav` and `happy_birthday_timeline.tsv` matching the Option 1 Bhopa timbre and bow-coupled drone/tarab space.
- **`render_red_river_valley_video.py` (308 lines)**:
  - Renders 48kHz stereo Cremonese violin + Ravanhatta audio (`red_river_valley_audio.wav`) from `Resources/ViolinAudio/` and muxes 1920x1080 frame sequences (`mux_single()`, `mux_side_by_side()`) into `red_river_valley_desktop_pov.mp4`, `red_river_valley_vr_pov.mp4`, and `red_river_valley_simulation.mp4`.

## Graph Connections

- **Domain MOC**: [[MOC - Offline Cinema & Automation]]
- **Depends On**: [[Violin & Ravanhatta Audio Banks]]
- **Used By**: [[Cross-Platform Render Launchers]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]], [[AgentScripts Automation Suite]]
- **Related Flows**: [[Audio Synthesis & Swara Architecture]], [[End-to-End Content & Release Pipeline]]
