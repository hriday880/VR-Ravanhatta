---
type: script
layer: assets-blender
color: "#9B5DE5"
source_files:
  - dress_ramdev_avatar.py
  - VRRavanhatta/Assets/Resources/Models/RajasthaniAvatar.fbx
  - VRRavanhatta/Assets/Resources/Models/Textures/angarkha_base.png
  - VRRavanhatta/Assets/Resources/Models/Textures/pagdi_base.png
  - VRRavanhatta/Assets/Resources/Models/Textures/mojari_base.png
  - VRRavanhatta/Assets/Resources/Models/Textures/taveez_base.png
  - VRRavanhatta/Assets/Resources/Models/Textures/ramdev_base.jpg
language: Python
tags:
  - layer/assets-blender
  - component/blender-pipeline
up: "[[MOC - Asset & Audio Pipelines]]"
---

# Blender Ramdev Avatar Dresser

> [!abstract] Component Summary
> `dress_ramdev_avatar.py` (1,356 lines) runs inside Blender (`bpy`, `bmesh`, `numpy`) to clothe the rigged Ramdev human mesh in traditional Rajasthani attire, synthesize matching albedo and normal maps, and export `RajasthaniAvatar.fbx` directly into Unity `Resources/Models/`.

## Asset Generation Pipeline

1. **Garment Sculpting & Weight Transfer**: Builds lofted/curved meshes (`build_loft_tube()`, `build_curve_tube()`, `add_cloth_displace()`, `add_cylindrical_uvs()`) for the *pagdi* (turban), *angarkha* (tunic), *mojari* (shoes), and *taveez* (amulet), keeping skeletal skinning intact.
2. **Procedural Texture Synthesis**: `synthesize_cloth_and_jewelry_textures()` and `height_to_normal_rgb()` generate `angarkha_*`, `pagdi_*`, `mojari_*`, and `taveez_*` base/normal PNGs alongside `ramdev_*` skin/eye/nail/roughness textures inside `VRRavanhatta/Assets/Resources/Models/Textures/`.
3. **FBX Export**: Outputs `VRRavanhatta/Assets/Resources/Models/RajasthaniAvatar.fbx` for runtime loading by [[RajasthaniAvatarController]].

## Graph Connections

- **Domain MOC**: [[MOC - Asset & Audio Pipelines]]
- **Used By**: [[RajasthaniAvatarController]], [[3D Models, Prefabs & Stage Art]]
- **Related Flows**: [[End-to-End Content & Release Pipeline]]
