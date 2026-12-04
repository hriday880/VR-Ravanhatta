---
type: flow
layer: flows
color: "#A8DADC"
tags:
  - layer/flows
  - architecture/runtime
up: "[[VR Ravanhatta Architecture]]"
---

# VR Runtime Frame Loop

> [!abstract] Cross-Cutting Flow
> Traces a single 72Hz Meta Quest (or desktop) runtime frame from optical hand/XR input through bow physics, acoustic synthesis, collision clamping, learning feedback, two-bone avatar IK, and zero-GC video recording.

## Sequence Diagram

```mermaid
sequenceDiagram
    autonumber
    participant XR as QuestHandTrackingBridge
    participant BOW as GajBowController
    participant INST as RavanhattaInstrument
    participant PHYS as RavanhattaPhysicsSolver
    participant LEARN as RavanhattaLearnController
    participant AV as RajasthaniAvatarController
    participant REC as AvatarCameraRecorder

    XR->>BOW: Filtered 24-bone bare hands / controllers
    BOW->>INST: Bow-hair segment, velocity, finger stopping & ghungroo jerk
    INST->>PHYS: Clamp instrument, bow, hands & elbows vs Takht stage
    BOW->>LEARN: Current Hz, bowDir, pad pokes & wrist posture
    LEARN->>RavanhattaRhythmHighway: Update 4.5-beat scroll & strike feedback
    BOW->>AV: Left/right hand & forearm world anchors
    AV->>AV: LateUpdate two-bone arm IK & head-split culling
    AV->>REC: Render 3rd-person avatar view (Order 500) -> QuestVideoRecorder
```

## Frame Stage Breakdown

1. **Bootstrap**: [[RavanhattaVRSceneBuilder]] ensures all controllers, Haveli geometry, lighting, and HUD exist on scene start.
2. **Input Ingestion**: [[QuestHandTrackingBridge]] polls `OVRPlugin` and smooths 24-bone skeletons with `OneEuroFilter3`; [[ProceduralHandMesh]] lofts visible skin tubes; [[InputSystem Actions & XR Config]] supplies fallback desktop/XR bindings.
3. **Bow & Acoustics**: [[GajBowController]] resolves bow-hair contact against [[RavanhattaInstrument]] strings, firing *baaj* pitch updates, *tarab* ribbons, and wrist *ghungroo* bells.
4. **Anti-Interpenetration**: [[RavanhattaPhysicsSolver]] clamps bow, hands, *katori*, *dandi*, and avatar elbows against the torso and `ElevatedTakhtStage`.
5. **Pedagogy & HUD**: [[RavanhattaLearnController]] evaluates stage/song progress from [[RavanhattaSongLibrary]], drives [[RavanhattaRhythmHighway]], and processes 3D `HolographicPad` pokes.
6. **Avatar & Capture**: [[RajasthaniAvatarController]] applies two-bone IK in `LateUpdate()`, then [[AvatarCameraRecorder]] (execution order `500`) renders the 3rd-person camera cleanly without Layer-30 UI overlays.

## Graph Connections

- **Hub**: [[VR Ravanhatta Architecture]]
- **Domains Involved**: [[MOC - VR Input & Hands]], [[MOC - Core Instrument & Physics]], [[MOC - Learning & Music]], [[MOC - Avatar & Stage]], [[MOC - Recording & Media]]
- **Key Nodes**: [[QuestHandTrackingBridge]], [[ProceduralHandMesh]], [[GajBowController]], [[RavanhattaInstrument]], [[RavanhattaPhysicsSolver]], [[RavanhattaLearnController]], [[RavanhattaRhythmHighway]], [[RajasthaniAvatarController]], [[AvatarCameraRecorder]], [[RavanhattaVRSceneBuilder]]
