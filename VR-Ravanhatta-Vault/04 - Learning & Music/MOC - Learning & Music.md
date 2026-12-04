---
type: moc
layer: learning
color: "#2EC4B6"
tags:
  - layer/learning
  - moc/domain
up: "[[VR Ravanhatta Architecture]]"
---

# MOC - Learning & Music

> [!abstract] Domain Overview
> The **Learning & Music** layer turns the Ravanhatta simulation into an interactive 4-stage teacher with hands-free 3D holographic controls, a translucent 3D rhythm highway next to the neck, and a structured song library.

## Components in This Cluster

- [[RavanhattaLearnController]] — 4-stage progressive coach (`LearnStage`), 3 practice phases (`WaitForMe`, `TempoFlow`, `InstructorDemo`), 19 hands-free 3D `HolographicPad` actions, `AxisJoystick3D` positioning, and pitch/streak scoring.
- [[RavanhattaRhythmHighway]] — Floating translucent glass 3D tab deck parallel to the *dandi* neck with a 4.5-beat lookahead, color-coded finger lanes, beat dots, live finger cursor, and glowing strike bar.
- [[RavanhattaSongLibrary]] — Repertoire definitions (`Happy Birthday` @ 100 BPM, `Shiv Tandav Stotram` @ 94 BPM) mapped to the playable D3–F4 Ravanhatta scale.

## Cluster Interactions

```mermaid
flowchart LR
    LIB["[[RavanhattaSongLibrary]]"] --> LC["[[RavanhattaLearnController]]"]
    LIB --> GBC["[[GajBowController]]"]
    LC --> RH["[[RavanhattaRhythmHighway]]"]
    RI["[[RavanhattaInstrument]]"] --> LC
    LC --> REC["[[AvatarCameraRecorder]]"]
```

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[Audio Synthesis & Swara Architecture]]
