---
type: component
layer: vr-input
color: "#00D2FF"
source_files:
  - VRRavanhatta/Assets/Scripts/ProceduralHandMesh.cs
language: C#
tags:
  - layer/vr-input
  - component/unity-runtime
up: "[[MOC - VR Input & Hands]]"
---

# ProceduralHandMesh

> [!abstract] Component Summary
> `VRRavanhatta/Assets/Scripts/ProceduralHandMesh.cs` (284 lines) procedurally generates and updates a smooth, skin-shaded 3D hand mesh (palm, tapered fingers with rounded tips, thumb, and wrist cuff) every frame from the 24 Meta Quest OVR hand-skeleton bone positions.

## Geometry & Mesh Construction

- **Point Layout**: 26 control points (`PointCount = 26`): 24 OVR hand skeleton bones (`0..23`) plus `ForearmPointIdx = 24` and `PalmMidPointIdx = 25`.
- **Tubular Lofting**: Builds 5 finger/thumb tubes (`RingSides = 12` vertices per cross-section ring) with per-joint radii and flatness factors (`flat`) so knuckles, fingernails, and palm metacarpals taper naturally.
- **Zero-Allocation Frame Update**: `UpdateMesh(Vector3[] bones, bool visible, Vector3? elbowWorldPos, Vector3? wristSocketWorldPos)` reuses preallocated `_verts`, `_normals`, and `_points` arrays (`FillTube()`, `WriteRing()`).

## Graph Connections

- **Domain MOC**: [[MOC - VR Input & Hands]]
- **Depends On**: [[QuestHandTrackingBridge]]
- **Used By**: [[GajBowController]]
- **Related Flows**: [[VR Runtime Frame Loop]]
