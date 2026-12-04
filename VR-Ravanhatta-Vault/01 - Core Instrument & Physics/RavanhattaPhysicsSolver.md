---
type: component
layer: instrument
color: "#FF595E"
source_files:
  - VRRavanhatta/Assets/Scripts/RavanhattaPhysicsSolver.cs
language: C#
tags:
  - layer/instrument
  - component/unity-runtime
up: "[[MOC - Core Instrument & Physics]]"
---

# RavanhattaPhysicsSolver

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/RavanhattaPhysicsSolver.cs` (526 lines) is an analytic + Unity collider physics guard that prevents interpenetration between the Ravanhatta resonator (*katori*), bamboo neck (*dandi*), Gaj bow stick/hair, player hands, avatar torso/elbows, and the `ElevatedTakhtStage` platform.

## Key Methods

- `ConfigureStageAndInstrumentPhysics(RavanhattaInstrument inst, GajBowController bow)` — Discovers `ElevatedTakhtStage`, instruments, and child meshes (`FindChildContains`), setting up non-interfering collision bounds.
- `ResolveBowPose(...)` — Constrains the Gaj bow relative to the instrument and stage so bow hair glides across the bridge/strings without clipping into the *katori* or *dandi*.
- `ResolveInstrumentPosition(...)` — Keeps the Ravanhatta above the Takht stage and clear of the player's torso.
- `ResolveFingerAgainstDandi(...)` / `ResolvePalmAgainstKatori(...)` — Projects left-hand finger and palm targets outside the cylindrical neck and spherical coconut shell.
- `ResolveElbowOutsideTorso(...)` / `ResolveHandSkeletonAgainstInstrument(...)` / `ResolveArmPointAgainstInstrument(...)` — Enforces realistic anatomical clearance for both IK avatar arms and tracked 24-bone bare hands.
- `GetInstrumentPrimitives(...)` & `ComputeRequiredPushOut(...)` — Computes exact analytic closest-point-on-segment (`ClosestPointOnSegment`) push-out vectors without rigid-body jitter.

## Graph Connections

- **Domain MOC**: [[MOC - Core Instrument & Physics]]
- **Depends On**: [[RavanhattaInstrument]], [[GajBowController]]
- **Used By**: [[RavanhattaVRSceneBuilder]], [[RajasthaniAvatarController]]
- **Related Flows**: [[VR Runtime Frame Loop]]
