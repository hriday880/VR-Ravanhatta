---
type: component
layer: learning
color: "#2EC4B6"
source_files:
  - VRRavanhatta/Assets/Scripts/RavanhattaRhythmHighway.cs
language: C#
tags:
  - layer/learning
  - component/unity-runtime
up: "[[MOC - Learning & Music]]"
---

# RavanhattaRhythmHighway

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/RavanhattaRhythmHighway.cs` (689 lines) renders a floating, translucent glass 3D tab deck positioned `0.042m` beside the *dandi* neck, scrolling upcoming notes across a `4.5`-beat lookahead window toward a glowing strike bar.

## Visual & Pooled Architecture

- **Pre-Allocated Note Pool**: `TabSlot` (`MaxNotePool`) recycles bar renderers, bow-direction caps (`dirCap`), and floating swara/lyric labels with zero per-frame allocations.
- **Translucent Glass Deck**: Built via `BuildTranslucentGlassDeck()`, displaying song header (`_headerTitleText`), current lyric verse subtitle (`_verseSubtitleText`), and 4 beat indicator dots (`_beatDotImages`).
- **Real-Time Feedback**:
  - `_strikeBarRend` swaps between `_matStrike` (cyan) and `_matStrikeHit` (emerald green) when the player's pitch/bow matches the active note.
  - `_liveFingerCursor` and `_strikeConnector` project the user's live left-hand stopping position onto the highway lane (`MaterialForFinger()`, `SwaraNameForHz()`).

## Graph Connections

- **Domain MOC**: [[MOC - Learning & Music]]
- **Depends On**: [[RavanhattaInstrument]], [[GajBowController]]
- **Used By**: [[RavanhattaLearnController]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]]
- **Related Flows**: [[VR Runtime Frame Loop]]
