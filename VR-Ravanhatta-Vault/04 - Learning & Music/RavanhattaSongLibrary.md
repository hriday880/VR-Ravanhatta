---
type: component
layer: learning
color: "#2EC4B6"
source_files:
  - VRRavanhatta/Assets/Scripts/RavanhattaSongLibrary.cs
language: C#
tags:
  - layer/learning
  - component/unity-runtime
up: "[[MOC - Learning & Music]]"
---

# RavanhattaSongLibrary

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/RavanhattaSongLibrary.cs` (351 lines) is the static repertoire database defining playable Ravanhatta melodies, D3–F4 scale frequency constants, beat-grid durations, lyrics, bow directions, and left-hand fingerings.

## Repertoire & Scale Mapping

- `MelodyCategory`: `Beethoven`, `WesternClassical`, `WesternFolk`, `IndianClassical`.
- `MelodyDefinition`: Stores `id`, `title`, `composerOrOrigin`, `category`, `defaultBpm`, `beatsPerBar`, `pickupBeats`, and `GajBowController.SongNote[] notes`.
- **Focused 2-Song Repertoire**:
  1. `happy_birthday` — *"Happy Birthday"* (`defaultBpm = 100f`)
  2. `shiv_tandav_rudraveena` — *"Shiv Tandav Stotram"* (`defaultBpm = 94f`) mapped to harmonium Sargam notation and rhythmic *ghungroo* phrase cues.
- **Playable Scale Constants**: `D3` (`147.12 Hz` Sa) up through `C4` (`264.82 Hz` Komal Ni), `D4` (`294.24 Hz` Taar Sa), and `F4` (`349.23 Hz` Taar Komal Ga), plus `FingerForHz()` automatic fingering helper.

## Graph Connections

- **Domain MOC**: [[MOC - Learning & Music]]
- **Depends On**: [[GajBowController]]
- **Used By**: [[RavanhattaLearnController]], [[RavanhattaVRSceneBuilder]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]], [[AgentScripts Automation Suite]]
- **Related Flows**: [[Audio Synthesis & Swara Architecture]]
