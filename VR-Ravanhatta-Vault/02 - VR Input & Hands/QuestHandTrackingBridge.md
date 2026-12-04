---
type: component
layer: vr-input
color: "#00D2FF"
source_files:
  - VRRavanhatta/Assets/Scripts/QuestHandTrackingBridge.cs
language: C#
tags:
  - layer/vr-input
  - component/unity-runtime
up: "[[MOC - VR Input & Hands]]"
---

# QuestHandTrackingBridge

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/QuestHandTrackingBridge.cs` (860 lines) is a zero-SDK-bloat native bridge to Meta Quest optical hand tracking (`OVRPlugin`) with 1-Euro low-pass filtering (`OneEuroFilter3`) and simultaneous hands-and-controllers support.

## Key Types & Native Entrypoints

- `VRInputMode`: `Auto = 0`, `BareHandsOnly = 1`, `TapedControllers = 2`.
- `TrackedBareHand`: Holds `IsTracked`, `IsHighConfidence`, `IsSystemGesture`, `HasFullBonePositions`, `HandScale`, `WristPos`/`WristRot`, `PalmPos`/`PalmRot`, `LinearVelocity`, `AngularVelocity`, `FingerTips[5]`, `BonePositions[24]`, `PinchStrength[5]`, `FingerCurl[5]`, `DorsalNormal`, and `PinchFlags` (`IsFingerPinching(int)`).
- `OneEuroFilter3`: Velocity-adaptive 1-Euro low-pass filter (`minCutoff = 2.0f`, `beta = 0.08f`, `dCutoff = 1.0f`) eliminating optical jitter without introducing bow-tracking latency.
- **Native OVRPlugin P/Invoke Calls**:
  - `ovrp_GetHandTrackingEnabled`
  - `ovrp_GetHandState`
  - `ovrp_GetSkeleton`
  - `ovrp_SetSimultaneousHandsAndControllersEnabled`

## Responsibilities

1. **Optical Hand Polling**: Queries Quest runtime hand state and 24-bone skeleton poses directly from `OVRPlugin` without requiring the full Meta XR All-in-One SDK.
2. **Jitter Suppression**: Smooths wrist, palm, and fingertip positions per frame with `OneEuroFilter3` for stable string stopping and bowing.
3. **Mode Switching**: Lets [[GajBowController]] seamlessly operate in bare-hands mode, taped-controller mode, or `Auto` fallback.

## Graph Connections

- **Domain MOC**: [[MOC - VR Input & Hands]]
- **Depends On**: [[InputSystem Actions & XR Config]]
- **Used By**: [[GajBowController]], [[ProceduralHandMesh]]
- **Related Flows**: [[VR Runtime Frame Loop]]
