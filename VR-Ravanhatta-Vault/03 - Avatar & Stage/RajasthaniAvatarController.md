---
type: component
layer: stage-avatar
color: "#FF9F1C"
source_files:
  - VRRavanhatta/Assets/Scripts/RajasthaniAvatarController.cs
language: C#
tags:
  - layer/stage-avatar
  - component/unity-runtime
up: "[[MOC - Avatar & Stage]]"
---

# RajasthaniAvatarController

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/RajasthaniAvatarController.cs` (~1,050 lines) animates the 3D Rajasthani musician (`Models/RajasthaniAvatar`) for both the 1st-person player body and the companion Guru instructor avatar, combining head-mesh splitting for VR visibility, URP cotton-weave PBR materials, and analytical two-bone arm IK.

## Key Responsibilities

1. **First-Person VR Body & Multi-Mesh Head Split**:
   - `ConfigureFirstPerson(bool)` and `SplitHeadSkinnedMesh(SkinnedMeshRenderer)` split every head-weighted mesh into `<name>_HiddenHeadSplit` and `<name>_BodySplit` (`hw >= 0.05f`, guarded by `anyHeadTri`) so the VR main camera culls the player's own head/pagdi in 1st-person (`ConfigureFirstPersonMainCameraMask()`, checking `ThirdPersonOnlyLayer`) while [[AvatarCameraRecorder]] renders the full avatar (`SetThirdPersonCapturePose()`).
2. **Two-Bone Arm & Posture IK**:
   - `EvaluatePoseAtTime(float simTimeSec)` drives `UpdateFirstPersonAvatar()` and `UpdateCompanionGuruAvatar()`.
   - `SolveTwoBoneIK()` places left and right shoulders, elbows, and wrists at the exact hand/forearm anchors computed by [[GajBowController]] (with a `0.04m` forearm stretch cap) and guarded by [[RavanhattaPhysicsSolver]].
   - `ApplyPostureLegs()` / `ApplySeatedLegs()` smoothly blends seated *Takht* vs standing poses (`1.22f..1.38f` standing, `0.84f..1.05f` chair/floor) and updates `PostureLabel` (`"Standing"`, `"Chair Sit"`, `"Floor Sit"`).
3. **URP PBR Clothing & Skin Shading**:
   - `ApplyPBRTextures()` loads textures from `Resources/Models/Textures/` (`ramdev_base`, `ramdev_normal`, `ramdev_eye`, `angarkha_base`, `angarkha_normal`, `pagdi_base`, `pagdi_normal`, `taveez_base`, `taveez_normal`, `mojari_base`) and overlays procedural cotton weave (`GetOrCreateCottonWeaveTex()`).

## Graph Connections

- **Domain MOC**: [[MOC - Avatar & Stage]]
- **Depends On**: [[GajBowController]], [[RavanhattaInstrument]], [[RavanhattaPhysicsSolver]], [[Blender Ramdev Avatar Dresser]]
- **Used By**: [[RavanhattaVRSceneBuilder]], [[AvatarCameraRecorder]], [[RenderCinematicVideos (Editor)]], [[RenderShivTandavSimulation (Editor)]]
- **Related Flows**: [[VR Runtime Frame Loop]]
