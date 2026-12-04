---
type: moc
layer: instrument
color: "#FF595E"
tags:
  - layer/instrument
  - moc/domain
up: "[[VR Ravanhatta Architecture]]"
---

# MOC - Core Instrument & Physics

> [!abstract] Domain Overview
> The **Core Instrument & Physics** layer simulates the acoustic voice, physical geometry anchors, bowing mechanics, ghungroo wrist bells, and collision constraints of the Ravanhatta and Gaj bow.

## Components in This Cluster

- [[RavanhattaInstrument]] — Core instrument state, 13-swara/shruti scale (`147.12 Hz`–`294.24 Hz`), `ViolinAudio`/`RavanhattaAudio` sample banks, sympathetic tarab ribbons, shoulder/pedestal poses, and UDP `:5005` gyroscope input.
- [[GajBowController]] — Bow-hair/string contact physics, jerk-triggered ghungroo bell synthesis, multi-modal input (bare hands, taped controllers, desktop mouse/keyboard), and deterministic offline song playback.
- [[RavanhattaPhysicsSolver]] — Analytic segment/sphere constraints and Unity collider setup preventing hand, bow, resonator (`katori`), neck (`dandi`), avatar torso, and `ElevatedTakhtStage` interpenetration.

## Cluster Interactions

```mermaid
flowchart LR
    QHT["[[QuestHandTrackingBridge]]"] --> GBC["[[GajBowController]]"]
    GBC --> RI["[[RavanhattaInstrument]]"]
    RPS["[[RavanhattaPhysicsSolver]]"] <--> RI
    RPS <--> GBC
    RI --> AUDIO["[[Audio Synthesis & Swara Architecture]]"]
```

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Related Flows**: [[VR Runtime Frame Loop]], [[Audio Synthesis & Swara Architecture]]
