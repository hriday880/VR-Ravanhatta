import json
import socket

HOST = "127.0.0.1"
PORT = 9876


def send_cmd(cmd_type, params=None, timeout=120):
    payload = json.dumps({"type": cmd_type, "params": params or {}}).encode("utf-8")
    with socket.create_connection((HOST, PORT), timeout=timeout) as sock:
        sock.settimeout(timeout)
        sock.sendall(payload)
        chunks = []
        while True:
            data = sock.recv(65536)
            if not data:
                break
            chunks.append(data)
            try:
                return json.loads(b"".join(chunks).decode("utf-8"))
            except json.JSONDecodeError:
                continue
    raise RuntimeError(f"Empty/incomplete response for {cmd_type}")


BLENDER_BUILD_CODE = r'''
import bpy
import bmesh
import math
from mathutils import Vector, Euler

# Reset scene cleanly
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
for block in list(bpy.data.meshes) + list(bpy.data.materials) + list(bpy.data.curves):
    if block.users == 0:
        if isinstance(block, bpy.types.Mesh):
            bpy.data.meshes.remove(block)
        elif isinstance(block, bpy.types.Material):
            bpy.data.materials.remove(block)
        elif isinstance(block, bpy.types.Curve):
            bpy.data.curves.remove(block)


def make_pbr_mat(name, base_color, roughness=0.5, metallic=0.0, coat=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if "Coat Weight" in bsdf.inputs:
            bsdf.inputs["Coat Weight"].default_value = coat
    return mat


mat_coconut = make_pbr_mat("DarkCoconut", (0.14, 0.065, 0.03), roughness=0.35, coat=0.15)
mat_parchment = make_pbr_mat("ParchmentSkin", (0.86, 0.77, 0.58), roughness=0.68)
mat_leather = make_pbr_mat("LeatherLacing", (0.28, 0.12, 0.05), roughness=0.55)
mat_bamboo = make_pbr_mat("GoldenBamboo", (0.64, 0.44, 0.19), roughness=0.40, coat=0.1)
mat_bamboo_node = make_pbr_mat("BambooNode", (0.45, 0.28, 0.11), roughness=0.48)
mat_rosewood = make_pbr_mat("RosewoodPeg", (0.20, 0.08, 0.04), roughness=0.30, coat=0.2)
mat_steel = make_pbr_mat("SteelString", (0.82, 0.84, 0.88), roughness=0.18, metallic=0.92)
mat_horsehair = make_pbr_mat("Horsehair", (0.93, 0.90, 0.82), roughness=0.52)
mat_brass = make_pbr_mat("BrassGhungroo", (0.88, 0.66, 0.18), roughness=0.22, metallic=0.94)
mat_cloth = make_pbr_mat("RajasthaniRedCloth", (0.68, 0.09, 0.08), roughness=0.72)


def assign_mat(obj, mat):
    if obj.data.materials:
        obj.data.materials[0] = mat
    else:
        obj.data.materials.append(mat)


def add_cylinder(name, p1, p2, radius, mat, segments=16, parent=None):
    v1 = Vector(p1)
    v2 = Vector(p2)
    diff = v2 - v1
    length = diff.length
    mid = (v1 + v2) * 0.5
    bpy.ops.mesh.primitive_cylinder_add(vertices=segments, radius=radius, depth=length, location=mid)
    obj = bpy.context.active_object
    obj.name = name
    rot = Vector((0, 0, 1)).rotation_difference(diff.normalized())
    obj.rotation_euler = rot.to_euler()
    assign_mat(obj, mat)
    if parent:
        obj.parent = parent
    return obj


# ==============================================================================
# 1. RAVANHATTA ROOT (Upright along +Z, front/soundboard facing -Y)
# Total height ~0.78m (z = 0.00 to z = 0.78)
# ==============================================================================
rav_root = bpy.data.objects.new("Ravanhatta", None)
rav_root.empty_display_type = 'PLAIN_AXES'
rav_root.empty_display_size = 0.05
bpy.context.collection.objects.link(rav_root)

# 1A. Katori_Resonator (Half-coconut hemisphere at z=0.145, open face towards -Y)
bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=20, radius=0.082, location=(0.0, 0.015, 0.145))
katori = bpy.context.active_object
katori.name = "Katori_Resonator"
katori.scale = (1.05, 0.92, 1.0)
bpy.ops.object.transform_apply(scale=True)
# Trim front half (y < -0.025) to create realistic coconut bowl cavity
bm = bmesh.new()
bm.from_mesh(katori.data)
verts_to_del = [v for v in bm.verts if v.co.y < -0.025]
bmesh.ops.delete(bm, geom=verts_to_del, context='VERTS')
bm.to_mesh(katori.data)
bm.free()
solid = katori.modifiers.new("ShellThickness", 'SOLIDIFY')
solid.thickness = 0.007
solid.offset = -1.0
bpy.context.view_layer.objects.active = katori
bpy.ops.object.modifier_apply(modifier=solid.name)
bpy.ops.object.shade_smooth()
assign_mat(katori, mat_coconut)
katori.parent = rav_root

# 1B. Tabla_Soundboard (Stretched goat-skin membrane at y = -0.024, z = 0.145)
bpy.ops.mesh.primitive_cylinder_add(vertices=36, radius=0.082, depth=0.004, location=(0.0, -0.024, 0.145))
tabla = bpy.context.active_object
tabla.name = "Tabla_Soundboard"
tabla.rotation_euler = (math.radians(90), 0.0, 0.0)
tabla.scale = (1.02, 0.97, 1.0)
bpy.ops.object.transform_apply(scale=True)
bpy.ops.object.shade_smooth()
assign_mat(tabla, mat_parchment)
tabla.parent = rav_root

# Leather Rim & Decorative Lacing Ring around coconut mouth
bpy.ops.mesh.primitive_torus_add(
    major_radius=0.082, minor_radius=0.0055,
    major_segments=36, minor_segments=10,
    location=(0.0, -0.022, 0.145),
    rotation=(math.radians(90), 0.0, 0.0)
)
rim = bpy.context.active_object
rim.name = "Tabla_Rim_Lacing"
rim.scale = (1.02, 0.97, 1.0)
bpy.ops.object.transform_apply(scale=True)
bpy.ops.object.shade_smooth()
assign_mat(rim, mat_leather)
rim.parent = rav_root

# Decorative red cloth tassel collar at base of neck/resonator joint
bpy.ops.mesh.primitive_torus_add(
    major_radius=0.021, minor_radius=0.008,
    major_segments=24, minor_segments=10,
    location=(0.0, 0.0, 0.058)
)
collar = bpy.context.active_object
collar.name = "Dandi_Cloth_Collar"
bpy.ops.object.shade_smooth()
assign_mat(collar, mat_cloth)
collar.parent = rav_root

# 1C. Dandi_Neck (Bamboo neck from z=0.0 to z=0.78, passing behind soundboard at y=0.0)
dandi = add_cylinder("Dandi_Neck", (0.0, 0.0, 0.0), (0.0, 0.0, 0.78), 0.0155, mat_bamboo, segments=24, parent=rav_root)
bpy.ops.object.shade_smooth()

# Bamboo node rings along Dandi
for idx, nz in enumerate([0.24, 0.36, 0.48, 0.60, 0.72]):
    bpy.ops.mesh.primitive_torus_add(
        major_radius=0.0162, minor_radius=0.0022,
        major_segments=24, minor_segments=8,
        location=(0.0, 0.0, nz)
    )
    node = bpy.context.active_object
    node.name = f"Dandi_Node_{idx+1}"
    bpy.ops.object.shade_smooth()
    assign_mat(node, mat_bamboo_node)
    node.parent = rav_root

# Decorative crown finial at top of Dandi
bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=0.020, location=(0.0, 0.0, 0.785))
finial = bpy.context.active_object
finial.name = "Dandi_Finial"
finial.scale = (1.0, 1.0, 1.25)
bpy.ops.object.transform_apply(scale=True)
bpy.ops.object.shade_smooth()
assign_mat(finial, mat_rosewood)
finial.parent = rav_root

# 1D. Ghudach_Bridge (Carved wooden bridge resting on soundboard at y=-0.033, z=0.145)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, -0.032, 0.145))
bridge = bpy.context.active_object
bridge.name = "Ghudach_Bridge"
bridge.scale = (0.044, 0.016, 0.010)
bpy.ops.object.transform_apply(scale=True)
bev = bridge.modifiers.new("Bevel", 'BEVEL')
bev.width = 0.0015
bev.segments = 2
bpy.context.view_layer.objects.active = bridge
bpy.ops.object.modifier_apply(modifier=bev.name)
assign_mat(bridge, mat_rosewood)
bridge.parent = rav_root

# Nut / upper string saddle (Ati-Taan / Meru) near top of fingerboard
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, -0.018, 0.62))
nut = bpy.context.active_object
nut.name = "Meru_Nut"
nut.scale = (0.032, 0.008, 0.008)
bpy.ops.object.transform_apply(scale=True)
assign_mat(nut, mat_rosewood)
nut.parent = rav_root

# 1E. Khunti_Pegs (2 main tuning pegs + 9 sympathetic tarab pegs)
# Main peg 1 (Baaj melody string - upper left)
p_baaj_peg = add_cylinder("Khunti_Baaj", (-0.048, -0.004, 0.70), (0.018, -0.004, 0.70), 0.0055, mat_rosewood, 12, rav_root)
bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.011, location=(-0.052, -0.004, 0.70))
peg_knob1 = bpy.context.active_object
peg_knob1.name = "Khunti_Baaj_Knob"
peg_knob1.scale = (0.6, 1.0, 1.0)
bpy.ops.object.transform_apply(scale=True)
assign_mat(peg_knob1, mat_rosewood)
peg_knob1.parent = rav_root

# Main peg 2 (Joda drone string - upper right)
p_joda_peg = add_cylinder("Khunti_Joda", (-0.018, -0.004, 0.66), (0.048, -0.004, 0.66), 0.0055, mat_rosewood, 12, rav_root)
bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.011, location=(0.052, -0.004, 0.66))
peg_knob2 = bpy.context.active_object
peg_knob2.name = "Khunti_Joda_Knob"
peg_knob2.scale = (0.6, 1.0, 1.0)
bpy.ops.object.transform_apply(scale=True)
assign_mat(peg_knob2, mat_rosewood)
peg_knob2.parent = rav_root

# 9 Sympathetic Tarab pegs along the right side of the neck (z = 0.28 to 0.56)
tarab_peg_tops = []
for i in range(9):
    pz = 0.28 + i * 0.034
    peg = add_cylinder(
        f"Khunti_Tarab_{i+1}",
        (0.006, -0.004, pz),
        (0.038, -0.014, pz),
        0.0032, mat_rosewood, 10, rav_root
    )
    tarab_peg_tops.append((0.024, -0.012, pz))

# 1F. Strings (Spanning from bottom tailpiece over Ghudach_Bridge to pegs)
# Tailpiece anchor at bottom of coconut (z=0.05)
# Main melody string (Baaj - steel/horsehair)
add_cylinder("String_Baaj_Tail", (-0.008, -0.020, 0.055), (-0.008, -0.041, 0.145), 0.0012, mat_steel, 8, rav_root)
add_cylinder("String_Baaj", (-0.008, -0.041, 0.145), (-0.008, -0.022, 0.62), 0.0012, mat_steel, 8, rav_root)
add_cylinder("String_Baaj_Head", (-0.008, -0.022, 0.62), (-0.022, -0.004, 0.70), 0.0012, mat_steel, 8, rav_root)

# Main drone string (Joda)
add_cylinder("String_Joda_Tail", (0.008, -0.020, 0.055), (0.008, -0.041, 0.145), 0.0014, mat_steel, 8, rav_root)
add_cylinder("String_Joda", (0.008, -0.041, 0.145), (0.008, -0.022, 0.62), 0.0014, mat_steel, 8, rav_root)
add_cylinder("String_Joda_Head", (0.008, -0.022, 0.62), (0.022, -0.004, 0.66), 0.0014, mat_steel, 8, rav_root)

# 9 Sympathetic Tarab strings
for i, peg_pt in enumerate(tarab_peg_tops):
    bx = -0.004 + (i / 8.0) * 0.020
    add_cylinder(
        f"String_Tarab_{i+1}",
        (bx, -0.036, 0.145),
        peg_pt,
        0.00075, mat_steel, 6, rav_root
    )


# ==============================================================================
# 2. GAJ BOW (Placed at x=0.24 so both instruments frame clearly; length ~0.62m)
# Grip/Frog at bottom (z=0.05), Tip at top (z=0.67)
# ==============================================================================
bow_root = bpy.data.objects.new("Gaj_Bow", None)
bow_root.empty_display_type = 'PLAIN_AXES'
bow_root.empty_display_size = 0.05
bow_root.location = (0.24, 0.0, 0.08)
bpy.context.collection.objects.link(bow_root)

# 2A. Curved Wooden Bow Stick (arc arching +X/+Y slightly)
curve_data = bpy.data.curves.new("Gaj_Stick_Curve", type='CURVE')
curve_data.dimensions = '3D'
curve_data.bevel_depth = 0.0065
curve_data.bevel_resolution = 4
spline = curve_data.splines.new('BEZIER')
pts = [
    (0.0, 0.0, 0.0),
    (0.048, 0.0, 0.16),
    (0.058, 0.0, 0.34),
    (0.040, 0.0, 0.50),
    (0.002, 0.0, 0.60),
]
spline.bezier_points.add(len(pts) - 1)
for idx, pt in enumerate(pts):
    bp = spline.bezier_points[idx]
    bp.co = Vector(pt)
    bp.handle_left_type = 'AUTO'
    bp.handle_right_type = 'AUTO'

stick_obj = bpy.data.objects.new("Gaj_Stick", curve_data)
bpy.context.collection.objects.link(stick_obj)
bpy.context.view_layer.objects.active = stick_obj
stick_obj.select_set(True)
bpy.ops.object.convert(target='MESH')
stick_obj = bpy.context.active_object
stick_obj.name = "Gaj_Stick"
bpy.ops.object.shade_smooth()
assign_mat(stick_obj, mat_bamboo)
stick_obj.parent = bow_root

# Grip handle wrapping at frog
add_cylinder("Gaj_Handle_Wrap", (0.0, 0.0, -0.02), (0.015, 0.0, 0.07), 0.010, mat_cloth, 16, bow_root)

# Frog spacer block
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(-0.006, 0.0, 0.045))
frog = bpy.context.active_object
frog.name = "Gaj_Frog"
frog.scale = (0.024, 0.014, 0.018)
bpy.ops.object.transform_apply(scale=True)
assign_mat(frog, mat_rosewood)
frog.parent = bow_root

# 2B. Taut Horsehair Ribbon (from frog to tip along X = -0.012, Z = 0.045..0.595)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(-0.010, 0.0, 0.32))
hair = bpy.context.active_object
hair.name = "Gaj_Hair"
hair.scale = (0.003, 0.011, 0.55)
bpy.ops.object.transform_apply(scale=True)
assign_mat(hair, mat_horsehair)
hair.parent = bow_root

# 2C. 6 Brass Ghungroo Bells near the bow grip
bell_offsets = [
    (0.022,  0.012, 0.03),
    (0.026, -0.010, 0.045),
    (0.018,  0.014, 0.065),
    (0.024, -0.013, 0.080),
    (0.030,  0.004, 0.055),
    (0.015, -0.006, 0.020),
]
for idx, bo in enumerate(bell_offsets):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=0.010, location=bo)
    bell = bpy.context.active_object
    bell.name = f"Ghungroo_Bell_{idx+1}"
    bpy.ops.object.shade_smooth()
    assign_mat(bell, mat_brass)
    bell.parent = bow_root


# ==============================================================================
# 3. Studio Light & Camera for Preview Render
# ==============================================================================
bpy.ops.object.light_add(type='AREA', location=(-0.55, -0.85, 0.75))
key_light = bpy.context.active_object
key_light.name = "Studio_KeyLight"
key_light.data.energy = 65.0
key_light.data.size = 0.8
direction = Vector((0.1, 0.0, 0.38)) - key_light.location
key_light.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

bpy.ops.object.light_add(type='AREA', location=(0.75, -0.55, 0.45))
fill_light = bpy.context.active_object
fill_light.name = "Studio_FillLight"
fill_light.data.energy = 30.0
fill_light.data.size = 1.0
direction2 = Vector((0.1, 0.0, 0.38)) - fill_light.location
fill_light.rotation_euler = direction2.to_track_quat('-Z', 'Y').to_euler()

world = bpy.context.scene.world
if world and world.use_nodes:
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.08, 0.065, 0.055, 1.0)
        bg.inputs["Strength"].default_value = 0.8

bpy.ops.object.camera_add(location=(0.12, -1.15, 0.44))
cam = bpy.context.active_object
cam.name = "Preview_Camera"
cam_dir = Vector((0.11, 0.0, 0.39)) - cam.location
cam.rotation_euler = cam_dir.to_track_quat('-Z', 'Y').to_euler()
cam.data.lens = 45.0
bpy.context.scene.camera = cam

# Save .blend and backup FBX files
blend_path = "/Users/admin/Downloads/vr ravanhatta/ravanhatta.blend"
bpy.ops.wm.save_as_mainfile(filepath=blend_path)
print("BUILD_COMPLETE", len(bpy.data.objects), "objects saved to", blend_path)
'''


def main():
    print("1. Sending execute_code to BlenderMCP...")
    res = send_cmd("execute_code", {"code": BLENDER_BUILD_CODE}, timeout=120)
    print("execute_code:", json.dumps(res, indent=2))
    if res.get("status") != "success":
        raise RuntimeError(f"execute_code failed: {res}")

    print("2. Exporting backup FBX files via export_scene...")
    fbx1 = send_cmd("export_scene", {
        "filepath": "/Users/admin/Downloads/vr ravanhatta/Ravanhatta.fbx",
        "format": "fbx",
        "object_names": ["Ravanhatta"],
        "apply_modifiers": True,
    }, timeout=120)
    print("Ravanhatta.fbx:", fbx1)

    fbx2 = send_cmd("export_scene", {
        "filepath": "/Users/admin/Downloads/vr ravanhatta/Gaj_Bow.fbx",
        "format": "fbx",
        "object_names": ["Gaj_Bow"],
        "apply_modifiers": True,
    }, timeout=120)
    print("Gaj_Bow.fbx:", fbx2)

    print("3. Rendering preview screenshot via get_viewport_screenshot...")
    shot = send_cmd("get_viewport_screenshot", {
        "max_size": 768,
        "filepath": "/Users/admin/Downloads/vr ravanhatta/blender_ravanhatta_preview.png",
        "format": "png",
    }, timeout=180)
    print("Screenshot:", shot)


if __name__ == "__main__":
    main()
