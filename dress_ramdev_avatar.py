import os
import math
import shutil
import subprocess
import numpy as np
import bpy
import bmesh
from mathutils import Vector, Euler, Matrix

SRC_FBX = "/Users/admin/Downloads/Ramdev/ramdev.fbx"
TEX_DIR = "/Users/admin/Downloads/Ramdev/Textures"
OUT_FBX = "/Users/admin/Downloads/vr ravanhatta/VRRavanhatta/Assets/Resources/Models/RajasthaniAvatar.fbx"
OUT_TEX_DIR = "/Users/admin/Downloads/vr ravanhatta/VRRavanhatta/Assets/Resources/Models/Textures"
PREVIEW_PNG = "/Users/admin/.gemini/antigravity/brain/d1853882-ba30-4b4c-906f-32d86519ba8c/scratch/rajasthani_avatar_preview.png"
CLOSEUP_PNG = "/Users/admin/.gemini/antigravity/brain/d1853882-ba30-4b4c-906f-32d86519ba8c/scratch/rajasthani_avatar_chest_closeup.png"


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def set_smooth(obj):
    if obj.type != "MESH":
        return
    for poly in obj.data.polygons:
        poly.use_smooth = True


def apply_all_transforms(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        if o and o.name in bpy.data.objects:
            o.select_set(True)
    if bpy.context.selected_objects:
        bpy.context.view_layer.objects.active = bpy.context.selected_objects[0]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def get_world_bbox(obj):
    mat = obj.matrix_world
    pts = [mat @ v.co for v in obj.data.vertices]
    if not pts:
        return Vector((0, 0, 0)), Vector((0, 0, 0))
    xs = [p.x for p in pts]
    ys = [p.y for p in pts]
    zs = [p.z for p in pts]
    return Vector((min(xs), min(ys), min(zs))), Vector((max(xs), max(ys), max(zs)))


def save_np_image(name, rgb_float, dst_path, is_color=True):
    """Write HxWx3 float32 [0..1] numpy array to PNG, reload from disk as FILE source, pack & return."""
    h, w, _ = rgb_float.shape
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[:, :, :3] = np.clip(rgb_float, 0.0, 1.0)
    tmp_img = bpy.data.images.new(name=name + "_tmp", width=w, height=h, alpha=False, float_buffer=False)
    tmp_img.pixels.foreach_set(rgba.ravel())
    tmp_img.update()
    os.makedirs(os.path.dirname(dst_path), exist_ok=True)
    tmp_img.filepath_raw = dst_path
    tmp_img.file_format = "PNG"
    tmp_img.save()
    bpy.data.images.remove(tmp_img)

    img = bpy.data.images.load(dst_path, check_existing=False)
    img.name = name
    if not is_color:
        img.colorspace_settings.name = "Non-Color"
    img.pack()
    return img


def height_to_normal_rgb(height, strength=2.2):
    """Sobel heightmap -> tangent-space normal RGB in [0..1]."""
    dy, dx = np.gradient(height)
    nx = -dx * strength
    ny = -dy * strength
    nz = np.ones_like(height)
    norm = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    rgb = np.stack([
        (nx / norm) * 0.5 + 0.5,
        (ny / norm) * 0.5 + 0.5,
        (nz / norm) * 0.5 + 0.5,
    ], axis=-1)
    return rgb.astype(np.float32)


def synthesize_cloth_and_jewelry_textures():
    os.makedirs(OUT_TEX_DIR, exist_ok=True)
    rng = np.random.default_rng(42)

    # 1. ANGARKHA COTTON + EMBROIDERED CURVED CHEST PLACKET & CUFF TRIM (1024x1024)
    sz = 1024
    y_idx, x_idx = np.mgrid[0:sz, 0:sz].astype(np.float32)
    u = x_idx / (sz - 1.0)
    v = y_idx / (sz - 1.0)

    # Fine handloom cotton weave + vertical drape shading
    wx = np.sin(x_idx * 1.15)
    wy = np.sin(y_idx * 1.15)
    weave = 0.5 * (wx * wy)
    micro = rng.normal(0.0, 0.012, (sz, sz)).astype(np.float32)
    drape = 0.025 * np.sin(u * math.pi * 18.0 + 0.4 * np.sin(v * math.pi * 3.0))

    h_ang = 0.5 + 0.06 * weave + 0.08 * drape + micro
    col_ang = np.zeros((sz, sz, 3), dtype=np.float32)
    col_ang[:, :, 0] = 0.945 + 0.018 * weave + 0.025 * drape + micro
    col_ang[:, :, 1] = 0.925 + 0.018 * weave + 0.025 * drape + micro
    col_ang[:, :, 2] = 0.885 + 0.016 * weave + 0.024 * drape + micro

    # Curved Rajasthani Angarkha placket border mapped cleanly along front center (u=0.5, v=0.48..0.98)
    # Curve sweeps gently from collar right-of-center down around the chest overlap
    t_pl = np.clip((0.98 - v) / 0.48, 0.0, 1.0)
    in_v_band = (v >= 0.48) & (v <= 0.985)
    u_curve = 0.50 + 0.085 * np.sin(t_pl * math.pi * 0.95) - 0.03 * t_pl
    dist_pl = np.abs(u - u_curve)

    # Outer gold piping + inner rich maroon geometric zig-zag border + stitched relief
    maroon = np.array([0.46, 0.06, 0.04], dtype=np.float32)
    gold = np.array([0.84, 0.62, 0.18], dtype=np.float32)
    cream = np.array([0.96, 0.92, 0.80], dtype=np.float32)

    border_mask = in_v_band & (dist_pl < 0.013)
    inner_band = in_v_band & (dist_pl < 0.009)
    gold_edge = in_v_band & (dist_pl >= 0.009) & (dist_pl < 0.013)
    zigzag = in_v_band & (dist_pl < 0.0055) & (np.sin(v * 240.0 + (u - u_curve) * 600.0) > 0.25)
    gold_dots = in_v_band & (dist_pl < 0.0022) & (np.sin(v * 340.0) > 0.45)

    # Also crisp neckline collar trim (v >= 0.965)
    collar_band = v >= 0.962
    collar_gold = (v >= 0.958) & (v < 0.964)
    collar_pat = collar_band & (np.sin(u * 320.0) * np.sin(v * 320.0) > 0.20)

    # Bottom cuff/hem subtle zari border (v <= 0.045)
    hem_band = (v >= 0.015) & (v <= 0.042)
    hem_gold = ((v >= 0.012) & (v < 0.017)) | ((v > 0.040) & (v <= 0.046))

    for ch_i in range(3):
        col_ang[:, :, ch_i] = np.where(border_mask, maroon[ch_i], col_ang[:, :, ch_i])
        col_ang[:, :, ch_i] = np.where(gold_edge, gold[ch_i], col_ang[:, :, ch_i])
        col_ang[:, :, ch_i] = np.where(zigzag, cream[ch_i] * 0.9 + gold[ch_i] * 0.1, col_ang[:, :, ch_i])
        col_ang[:, :, ch_i] = np.where(gold_dots, gold[ch_i], col_ang[:, :, ch_i])
        col_ang[:, :, ch_i] = np.where(collar_band, maroon[ch_i], col_ang[:, :, ch_i])
        col_ang[:, :, ch_i] = np.where(collar_pat | collar_gold, gold[ch_i], col_ang[:, :, ch_i])
        col_ang[:, :, ch_i] = np.where(hem_band, maroon[ch_i] * 0.85, col_ang[:, :, ch_i])
        col_ang[:, :, ch_i] = np.where(hem_gold, gold[ch_i], col_ang[:, :, ch_i])

    h_ang = np.where(border_mask | collar_band | hem_band, h_ang + 0.22, h_ang)
    h_ang = np.where(gold_edge | zigzag | collar_pat | gold_dots, h_ang + 0.14, h_ang)

    ang_base_img = save_np_image("angarkha_base", col_ang, os.path.join(OUT_TEX_DIR, "angarkha_base.png"), True)
    ang_norm_img = save_np_image("angarkha_normal", height_to_normal_rgb(h_ang, 2.8), os.path.join(OUT_TEX_DIR, "angarkha_normal.png"), False)

    # 2. CRIMSON PAGDI HANDLOOM MUSLIN (512x512)
    p_sz = 512
    py_i, px_i = np.mgrid[0:p_sz, 0:p_sz].astype(np.float32)
    pu, pv = px_i / (p_sz - 1.0), py_i / (p_sz - 1.0)
    p_weave = 0.5 * np.sin((px_i + py_i) * 1.1) * np.sin((px_i - py_i) * 1.1)
    p_fold = 0.12 * np.sin(pv * math.pi * 12.0 + 0.8 * np.sin(pu * math.pi * 4.0))
    p_noise = rng.normal(0.0, 0.018, (p_sz, p_sz)).astype(np.float32)
    col_pagdi = np.zeros((p_sz, p_sz, 3), dtype=np.float32)
    col_pagdi[:, :, 0] = 0.64 + 0.12 * p_fold + 0.025 * p_weave + p_noise
    col_pagdi[:, :, 1] = 0.026 + 0.012 * p_fold + 0.008 * p_weave + p_noise * 0.3
    col_pagdi[:, :, 2] = 0.032 + 0.012 * p_fold + 0.008 * p_weave + p_noise * 0.3
    h_pagdi = 0.5 + 0.30 * p_fold + 0.08 * p_weave + p_noise
    pagdi_base_img = save_np_image("pagdi_base", col_pagdi, os.path.join(OUT_TEX_DIR, "pagdi_base.png"), True)
    pagdi_norm_img = save_np_image("pagdi_normal", height_to_normal_rgb(h_pagdi, 3.0), os.path.join(OUT_TEX_DIR, "pagdi_normal.png"), False)

    # 3. OXIDIZED SILVER REPOUSSE TAVEEZ ENGRAVING (512x512)
    t_sz = 512
    ty_i, tx_i = np.mgrid[0:t_sz, 0:t_sz].astype(np.float32)
    tu = (tx_i / (t_sz - 1.0)) * 2.0 - 1.0
    tv = (ty_i / (t_sz - 1.0)) * 2.0 - 1.0
    rad = np.sqrt(tu * tu + tv * tv)
    ang = np.arctan2(tv, tu)
    box_d = np.maximum(np.abs(tu), np.abs(tv))

    # Multi-frame embossed silver geometry + 8-petal Rajasthani floral lotus + beaded border
    outer_frame = (box_d > 0.86) & (box_d < 0.96)
    bead_rim = (box_d > 0.72) & (box_d < 0.82) & ((np.sin(tu * 36.0) * np.sin(tv * 36.0)) > 0.15)
    inner_frame = (box_d > 0.58) & (box_d < 0.66)
    lotus_petals = (rad > 0.16) & (rad < 0.48) & (np.abs(np.cos(ang * 4.0)) > 0.35 + 0.4 * rad)
    center_dome = rad < 0.17
    corner_studs = (np.abs(np.abs(tu) - 0.74) < 0.07) & (np.abs(np.abs(tv) - 0.74) < 0.07)

    relief = np.zeros((t_sz, t_sz), dtype=np.float32)
    relief = np.where(outer_frame | inner_frame, 0.78, relief)
    relief = np.where(bead_rim | corner_studs, 0.92, relief)
    relief = np.where(lotus_petals, 0.84, relief)
    relief = np.where(center_dome, 0.98 - 0.35 * (rad / 0.17) ** 2, relief)
    relief += rng.normal(0.0, 0.02, (t_sz, t_sz)).astype(np.float32)
    relief = np.clip(relief, 0.0, 1.0)

    # Bright satin hammered sterling silver (0.94) + charcoal patina recesses (0.36) so repousse pops in all lighting
    patina = np.array([0.36, 0.35, 0.34], dtype=np.float32)
    silver_hi = np.array([0.94, 0.94, 0.95], dtype=np.float32)
    col_tav = np.zeros((t_sz, t_sz, 3), dtype=np.float32)
    for c in range(3):
        col_tav[:, :, c] = patina[c] * (1.0 - relief) + silver_hi[c] * relief

    tav_base_img = save_np_image("taveez_base", col_tav, os.path.join(OUT_TEX_DIR, "taveez_base.png"), True)
    tav_norm_img = save_np_image("taveez_normal", height_to_normal_rgb(relief, 4.2), os.path.join(OUT_TEX_DIR, "taveez_normal.png"), False)

    # 4. EMBROIDERED GOLDEN-BROWN MOJARI LEATHER (512x512)
    m_sz = 512
    my_i, mx_i = np.mgrid[0:m_sz, 0:m_sz].astype(np.float32)
    mu, mv = mx_i / (m_sz - 1.0), my_i / (m_sz - 1.0)
    leather_n = rng.normal(0.0, 0.02, (m_sz, m_sz)).astype(np.float32)
    # Zari chevron & diamond floral embroidery stitching
    chev = np.abs(np.sin(mu * 38.0 + np.abs(mv - 0.5) * 32.0)) > 0.88
    dots = (np.sin(mu * 76.0) > 0.72) & (np.sin(mv * 76.0) > 0.72)
    emb_m = chev | dots
    leather_col = np.array([0.46, 0.25, 0.09], dtype=np.float32)
    zari_col = np.array([0.88, 0.68, 0.24], dtype=np.float32)
    col_moj = np.zeros((m_sz, m_sz, 3), dtype=np.float32)
    for c in range(3):
        col_moj[:, :, c] = np.where(emb_m, zari_col[c], leather_col[c] + leather_n)
    h_moj = 0.5 + leather_n * 1.5 + np.where(emb_m, 0.35, 0.0)
    moj_base_img = save_np_image("mojari_base", col_moj, os.path.join(OUT_TEX_DIR, "mojari_base.png"), True)
    moj_norm_img = save_np_image("mojari_normal", height_to_normal_rgb(h_moj, 3.0), os.path.join(OUT_TEX_DIR, "mojari_normal.png"), False)

    return {
        "ang_base": ang_base_img, "ang_norm": ang_norm_img,
        "pagdi_base": pagdi_base_img, "pagdi_norm": pagdi_norm_img,
        "tav_base": tav_base_img, "tav_norm": tav_norm_img,
        "moj_base": moj_base_img, "moj_norm": moj_norm_img,
    }


def make_pbr_mat(name, base_img=None, norm_img=None, base_color=(0.8, 0.8, 0.8), metallic=0.0, roughness=0.75, norm_strength=0.85):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.32 if metallic < 0.2 else 0.70
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if base_img is not None:
        tb = nt.nodes.new("ShaderNodeTexImage")
        tb.image = base_img
        nt.links.new(tb.outputs["Color"], bsdf.inputs["Base Color"])
    if norm_img is not None:
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = norm_img
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = norm_strength
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def load_and_resize_texture(src_path, dst_path, size_px, fmt="JPEG", is_color=True):
    if not os.path.exists(src_path):
        print(f"WARN missing texture: {src_path}")
        return None
    os.makedirs(os.path.dirname(dst_path), exist_ok=True)
    if size_px is not None:
        sips_fmt = "jpeg" if fmt == "JPEG" else "png"
        subprocess.run(
            ["sips", "-s", "format", sips_fmt, "-z", str(size_px), str(size_px), src_path, "--out", dst_path],
            check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
        )
    else:
        shutil.copy2(src_path, dst_path)
    img = bpy.data.images.load(dst_path, check_existing=False)
    if not is_color:
        img.colorspace_settings.name = "Non-Color"
    img.pack()
    return img


def setup_ramdev_materials():
    os.makedirs(OUT_TEX_DIR, exist_ok=True)
    base_img = load_and_resize_texture(
        os.path.join(TEX_DIR, "ramdevBody", "RamdeV_Tex_Base_Color.png"),
        os.path.join(OUT_TEX_DIR, "ramdev_base.jpg"), 1024, "JPEG", True)
    norm_img = load_and_resize_texture(
        os.path.join(TEX_DIR, "ramdevBody", "RamdeV_Tex_Normal_OpenGL.png"),
        os.path.join(OUT_TEX_DIR, "ramdev_normal.png"), 1024, "PNG", False)
    rough_img = load_and_resize_texture(
        os.path.join(TEX_DIR, "ramdevBody", "RamdeV_Tex_Roughness.png"),
        os.path.join(OUT_TEX_DIR, "ramdev_rough.jpg"), 1024, "JPEG", False)
    # Synthesize realistic human eye texture centered at exact UV (0.50, 0.50)
    e_sz = 512
    ey_i, ex_i = np.mgrid[0:e_sz, 0:e_sz].astype(np.float32)
    eu = ex_i / (e_sz - 1.0)
    ev = ey_i / (e_sz - 1.0)
    du = eu - 0.50
    dv = ev - 0.50
    er = np.sqrt(du * du + dv * dv)
    e_ang = np.arctan2(dv, du)

    # Warm off-white sclera with soft outer ocular shading
    col_eye = np.zeros((e_sz, e_sz, 3), dtype=np.float32)
    sclera_tint = np.clip((er - 0.24) / 0.24, 0.0, 1.0)
    col_eye[:, :, 0] = 0.94 - 0.10 * sclera_tint
    col_eye[:, :, 1] = 0.91 - 0.18 * sclera_tint
    col_eye[:, :, 2] = 0.88 - 0.20 * sclera_tint

    # Dark limbal ring (0.145..0.165), warm chestnut iris (0.065..0.145), black pupil (<=0.065)
    iris_fibers = 0.86 + 0.14 * np.sin(e_ang * 48.0 + 2.0 * np.sin(er * 64.0))
    iris_mask = (er > 0.065) & (er <= 0.145)
    limbal_mask = (er > 0.145) & (er <= 0.165)
    pupil_mask = er <= 0.065
    catch_r = np.sqrt((eu - 0.472) ** 2 + (ev - 0.530) ** 2)
    catch_mask = catch_r < 0.018

    iris_col = np.stack([
        0.38 * iris_fibers,
        0.20 * iris_fibers,
        0.09 * iris_fibers,
    ], axis=-1)
    for c_i in range(3):
        col_eye[:, :, c_i] = np.where(limbal_mask, 0.10, col_eye[:, :, c_i])
        col_eye[:, :, c_i] = np.where(iris_mask, iris_col[:, :, c_i], col_eye[:, :, c_i])
        col_eye[:, :, c_i] = np.where(pupil_mask, 0.02, col_eye[:, :, c_i])
        col_eye[:, :, c_i] = np.where(catch_mask, 0.98, col_eye[:, :, c_i])

    eye_img = save_np_image("ramdev_eye", col_eye, os.path.join(OUT_TEX_DIR, "ramdev_eye.png"), True)

    body_mat = bpy.data.materials.get("bodyMat") or bpy.data.materials.new("bodyMat")
    body_mat.use_nodes = True
    nt = body_mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.62
    if "Subsurface Weight" in bsdf.inputs:
        bsdf.inputs["Subsurface Weight"].default_value = 0.08
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    if base_img:
        tb = nt.nodes.new("ShaderNodeTexImage")
        tb.image = base_img
        nt.links.new(tb.outputs["Color"], bsdf.inputs["Base Color"])
    if rough_img:
        tr = nt.nodes.new("ShaderNodeTexImage")
        tr.image = rough_img
        nt.links.new(tr.outputs["Color"], bsdf.inputs["Roughness"])
    if norm_img:
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = norm_img
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = 0.75
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

    eye_mat = bpy.data.materials.get("eyeMat") or bpy.data.materials.new("eyeMat")
    eye_mat.use_nodes = True
    nt_e = eye_mat.node_tree
    nt_e.nodes.clear()
    out_e = nt_e.nodes.new("ShaderNodeOutputMaterial")
    bsdf_e = nt_e.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf_e.inputs["Roughness"].default_value = 0.05
    nt_e.links.new(bsdf_e.outputs["BSDF"], out_e.inputs["Surface"])
    if eye_img:
        te = nt_e.nodes.new("ShaderNodeTexImage")
        te.image = eye_img
        nt_e.links.new(te.outputs["Color"], bsdf_e.inputs["Base Color"])
    hair_mat = bpy.data.materials.get("aiStandardHair1") or bpy.data.materials.new("aiStandardHair1")
    hair_mat.use_nodes = True
    nt = hair_mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.042, 0.038, 0.036, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.85
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return body_mat, eye_mat, hair_mat


def join_objects(objs, name):
    objs = [o for o in objs if o is not None and o.type == "MESH"]
    if not objs:
        return None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    res = bpy.context.active_object
    res.name = name
    set_smooth(res)
    return res


def add_cloth_displace(obj, strength=0.004, noise_scale=0.12):
    tex = bpy.data.textures.new(f"{obj.name}_ClothTex", type="CLOUDS")
    tex.noise_scale = noise_scale
    tex.noise_depth = 3
    mod = obj.modifiers.new(name="ClothFold", type="DISPLACE")
    mod.texture = tex
    mod.strength = strength
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def add_cylindrical_uvs(obj, axis_front_neg_y=True):
    """Assign clean cylindrical UVs so center-front (-Y) lands squarely at u = 0.5, z_min..z_max -> v = 0..1."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    uv_layer = bm.loops.layers.uv.verify()
    zs = [v.co.z for v in bm.verts]
    z0, z1 = min(zs), max(zs)
    dz = max(1e-4, z1 - z0)
    cx = sum(v.co.x for v in bm.verts) / max(1, len(bm.verts))
    cy = sum(v.co.y for v in bm.verts) / max(1, len(bm.verts))
    for f in bm.faces:
        # Handle seam wrap cleanly per face
        us = []
        for loop in f.loops:
            p = loop.vert.co
            a = math.atan2(p.x - cx, -(p.y - cy)) if axis_front_neg_y else math.atan2(p.x - cx, p.y - cy)
            u_val = (a / (2.0 * math.pi)) + 0.5
            us.append(u_val)
        u_span = max(us) - min(us)
        for idx_l, loop in enumerate(f.loops):
            u_val = us[idx_l]
            if u_span > 0.5 and u_val < 0.5:
                u_val += 1.0
            v_val = (loop.vert.co.z - z0) / dz
            loop[uv_layer].uv = (u_val, v_val)
    bm.to_mesh(obj.data)
    bm.free()


def build_loft_tube(name, ring_specs, segs, mat, close_top=False, close_bottom=False, wrinkle_amp=0.0, wrinkle_freq=6, hem_droop=0.0):
    """
    ring_specs: list of (Vector center, rx, ry, pitch_rad)
    Creates quad rings with crisp seam-free cylindrical UVs (front -Y = u 0.5).
    """
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()
    rings = []
    n_rings = len(ring_specs)
    for idx, (center, rx, ry, pitch) in enumerate(ring_specs):
        ring_verts = []
        rot_m = Matrix.Rotation(pitch, 3, "X")
        phase = idx * 0.65
        for k in range(segs):
            a = 2.0 * math.pi * k / segs
            w = 1.0 + (wrinkle_amp * math.sin(a * wrinkle_freq + phase) if wrinkle_amp > 0 else 0.0)
            p_local = Vector((math.sin(a) * rx * w, -math.cos(a) * ry * w, 0.0))
            if hem_droop != 0.0 and idx == n_rings - 1:
                # Curved lower Angarkha tunic tail front/back droop instead of flat square cutoff
                p_local.z -= hem_droop * (0.5 + 0.5 * math.cos(2.0 * a))
            p = center + (rot_m @ p_local)
            ring_verts.append(bm.verts.new(p))
        rings.append(ring_verts)

    for r in range(n_rings - 1):
        v0 = 1.0 - (r / max(1, n_rings - 1))
        v1 = 1.0 - ((r + 1) / max(1, n_rings - 1))
        a = rings[r]
        b = rings[r + 1]
        for k in range(segs):
            k1 = (k + 1) % segs
            # Angle a=0 is -Y front -> shift by 0.5 so front center is u=0.5!
            u0 = 0.5 + ((k / segs) - 0.5) if k <= segs else (k / segs)
            u_a = ((k / segs) + 0.5) % 1.0
            u_b = (((k + 1) / segs) + 0.5) % 1.0
            if k == segs // 2 - 1:
                u_b = 1.0
            if u_b < u_a:
                u_b += 1.0
            f = bm.faces.new((a[k], b[k], b[k1], a[k1]))
            f.loops[0][uv_layer].uv = (u_a, v0)
            f.loops[1][uv_layer].uv = (u_a, v1)
            f.loops[2][uv_layer].uv = (u_b, v1)
            f.loops[3][uv_layer].uv = (u_b, v0)

    if close_bottom and len(rings) > 0:
        c_bot = bm.verts.new(ring_specs[-1][0])
        a = rings[-1]
        for k in range(segs):
            k1 = (k + 1) % segs
            bm.faces.new((c_bot, a[k], a[k1]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    set_smooth(obj)
    return obj


def build_curve_tube(name, points, radii, mat, sides=10):
    bm = bmesh.new()
    rings = []
    n = len(points)
    for i in range(n):
        p = points[i]
        if i == 0:
            t = (points[1] - points[0]).normalized()
        elif i == n - 1:
            t = (points[-1] - points[-2]).normalized()
        else:
            t = (points[i + 1] - points[i - 1]).normalized()
        ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
        b1 = t.cross(ref).normalized()
        b2 = t.cross(b1).normalized()
        r = radii[i]
        ring = []
        for k in range(sides):
            a = 2.0 * math.pi * k / sides
            v = p + (b1 * math.cos(a) + b2 * math.sin(a)) * r
            ring.append(bm.verts.new(v))
        rings.append(ring)

    for i in range(len(rings) - 1):
        a = rings[i]
        b = rings[i + 1]
        for k in range(sides):
            k1 = (k + 1) % sides
            bm.faces.new((a[k], a[k1], b[k1], b[k]))

    c0 = bm.verts.new(points[0])
    c1 = bm.verts.new(points[-1])
    for k in range(sides):
        k1 = (k + 1) % sides
        bm.faces.new((c0, rings[0][k1], rings[0][k]))
        bm.faces.new((rings[-1][k], rings[-1][k1], c1))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    set_smooth(obj)
    return obj


def add_torus(name, center, rot_euler, major_r, minor_r, mat, maj_seg=28, min_seg=10, flatten_z=1.0):
    bpy.ops.mesh.primitive_torus_add(
        major_radius=major_r, minor_radius=minor_r,
        major_segments=maj_seg, minor_segments=min_seg,
        location=center, rotation=rot_euler,
    )
    obj = bpy.context.active_object
    obj.name = name
    obj.scale.z = flatten_z
    apply_all_transforms([obj])
    obj.data.materials.append(mat)
    set_smooth(obj)
    return obj


def add_uv_plaque(name, center, width_x, thick_y, height_z, pitch_rad, yaw_rad, mat):
    """Thin beveled front-UV-mapped oxidized-silver plaque facing -Y, rotated in local space before translating to center."""
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= width_x
        v.co.y *= thick_y
        v.co.z *= height_z
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(thick_y * 0.35, 0.0018), segments=2, affect="EDGES")
    rot_m = Matrix.Rotation(yaw_rad, 3, "Z") @ Matrix.Rotation(pitch_rad, 3, "X")
    for f in bm.faces:
        for loop in f.loops:
            c = loop.vert.co
            u = (c.x / max(1e-4, width_x)) + 0.5
            v = (c.z / max(1e-4, height_z)) + 0.5
            loop[uv_layer].uv = (max(0.0, min(1.0, u)), max(0.0, min(1.0, v)))
    for v in bm.verts:
        v.co = center + (rot_m @ v.co)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name + "_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.data.materials.append(mat)
    set_smooth(obj)
    return obj


def add_sphere(name, center, scale_xyz, mat, segs=12, rings=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=1.0, location=center)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = Vector(scale_xyz)
    apply_all_transforms([obj])
    obj.data.materials.append(mat)
    set_smooth(obj)
    return obj


def decimate_obj(obj, ratio):
    if obj is None or obj.type != "MESH" or ratio >= 0.99:
        return
    mod = obj.modifiers.new("Decimate", "DECIMATE")
    mod.ratio = ratio
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)


def slice_band(verts, z_lo, z_hi, x_abs_max=None):
    return [v for v in verts if z_lo <= v.z <= z_hi and (x_abs_max is None or abs(v.x) <= x_abs_max)]


def measure_landmarks(body_obj):
    verts = [body_obj.matrix_world @ v.co for v in body_obj.data.vertices]
    zs = [v.z for v in verts]
    min_z, max_z = min(zs), max(zs)
    h = max_z - min_z

    def band_bounds(zf_lo, zf_hi, x_lim=None):
        pts = slice_band(verts, min_z + zf_lo * h, min_z + zf_hi * h, x_lim)
        if not pts:
            return Vector((0, 0, min_z + 0.5 * (zf_lo + zf_hi) * h)), 0.1, 0.1, 0.1
        bx0, bx1 = min(p.x for p in pts), max(p.x for p in pts)
        by0, by1 = min(p.y for p in pts), max(p.y for p in pts)
        bz0, bz1 = min(p.z for p in pts), max(p.z for p in pts)
        ctr = Vector(((bx0 + bx1) * 0.5, (by0 + by1) * 0.5, (bz0 + bz1) * 0.5))
        return ctr, (bx1 - bx0) * 0.5, (by1 - by0) * 0.5, bz1 - bz0

    head_ctr, head_rx, head_ry, _ = band_bounds(0.87, 0.97, 0.14)
    neck_ctr, neck_rx, neck_ry, _ = band_bounds(0.815, 0.845, 0.085)
    neck_rx = min(0.068, max(0.055, neck_rx))
    neck_ry = min(0.068, max(0.055, neck_ry))
    shoulder_z = min_z + 0.79 * h
    chest_ctr, chest_rx, chest_ry, _ = band_bounds(0.69, 0.76, 0.21)
    waist_ctr, waist_rx, waist_ry, _ = band_bounds(0.57, 0.63, 0.19)
    hip_ctr, hip_rx, hip_ry, _ = band_bounds(0.47, 0.53, 0.22)

    arm_pts = [v for v in verts if (min_z + 0.68 * h) <= v.z <= (min_z + 0.84 * h) and abs(v.x) > 0.17]
    arm_max_x = max(abs(p.x) for p in arm_pts) if arm_pts else 0.78
    arm_mid_y = sum(p.y for p in arm_pts) / len(arm_pts) if arm_pts else chest_ctr.y
    arm_mid_z = sum(p.z for p in arm_pts) / len(arm_pts) if arm_pts else (min_z + 0.77 * h)
    wrist_pts = [p for p in arm_pts if arm_max_x * 0.72 < abs(p.x) < arm_max_x * 0.84]
    wrist_y = sum(p.y for p in wrist_pts) / len(wrist_pts) if wrist_pts else arm_mid_y
    wrist_z = sum(p.z for p in wrist_pts) / len(wrist_pts) if wrist_pts else arm_mid_z

    leg_l_pts = [v for v in verts if v.z < min_z + 0.44 * h and v.x > 0.02]
    leg_r_pts = [v for v in verts if v.z < min_z + 0.44 * h and v.x < -0.02]
    thigh_lx = sum(p.x for p in leg_l_pts) / len(leg_l_pts) if leg_l_pts else 0.125
    thigh_rx = sum(p.x for p in leg_r_pts) / len(leg_r_pts) if leg_r_pts else -0.125

    ankle_l_pts = [v for v in leg_l_pts if (min_z + 0.045 * h) <= v.z <= (min_z + 0.08 * h)]
    ankle_lx = sum(p.x for p in ankle_l_pts) / len(ankle_l_pts) if ankle_l_pts else thigh_lx
    ankle_ly = sum(p.y for p in ankle_l_pts) / len(ankle_l_pts) if ankle_l_pts else 0.10
    ankle_r_pts = [v for v in leg_r_pts if (min_z + 0.045 * h) <= v.z <= (min_z + 0.08 * h)]
    ankle_rx = sum(p.x for p in ankle_r_pts) / len(ankle_r_pts) if ankle_r_pts else thigh_rx
    ankle_ry = sum(p.y for p in ankle_r_pts) / len(ankle_r_pts) if ankle_r_pts else 0.10

    foot_l_pts = [v for v in leg_l_pts if v.z <= min_z + 0.055 * h]
    foot_r_pts = [v for v in leg_r_pts if v.z <= min_z + 0.055 * h]

    return {
        "min_z": min_z, "max_z": max_z, "h": h,
        "head_ctr": head_ctr, "head_rx": head_rx, "head_ry": head_ry,
        "neck_ctr": neck_ctr, "neck_rx": neck_rx, "neck_ry": neck_ry,
        "shoulder_z": shoulder_z,
        "chest_ctr": chest_ctr, "chest_rx": chest_rx, "chest_ry": chest_ry,
        "waist_ctr": waist_ctr, "waist_rx": waist_rx, "waist_ry": waist_ry,
        "hip_ctr": hip_ctr, "hip_rx": hip_rx, "hip_ry": hip_ry,
        "arm_max_x": arm_max_x, "arm_y": arm_mid_y, "arm_z": arm_mid_z,
        "wrist_x": arm_max_x * 0.78, "wrist_y": wrist_y, "wrist_z": wrist_z,
        "elbow_x": arm_max_x * 0.48,
        "thigh_lx": thigh_lx, "thigh_rx": thigh_rx,
        "knee_z": min_z + 0.27 * h,
        "ankle_z": min_z + 0.065 * h,
        "ankle_lx": ankle_lx, "ankle_ly": ankle_ly,
        "ankle_rx": ankle_rx, "ankle_ry": ankle_ry,
        "foot_l_y0": min((p.y for p in foot_l_pts), default=-0.09),
        "foot_l_y1": max((p.y for p in foot_l_pts), default=0.18),
        "foot_r_y0": min((p.y for p in foot_r_pts), default=-0.09),
        "foot_r_y1": max((p.y for p in foot_r_pts), default=0.18),
    }


def assign_rigid_weights(obj, arm_obj, bone_name):
    if obj is None:
        return
    obj.vertex_groups.clear()
    vg = obj.vertex_groups.new(name=bone_name)
    vg.add([v.index for v in obj.data.vertices], 1.0, "REPLACE")
    obj.parent = arm_obj
    mod = obj.modifiers.get("Armature") or obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm_obj


def fill_unweighted_vertices(obj, arm_obj):
    bones_world = [(b.name, (arm_obj.matrix_world @ ((b.head_local + b.tail_local) * 0.5))) for b in arm_obj.data.bones]
    vgroups = {b.name: (obj.vertex_groups.get(b.name) or obj.vertex_groups.new(name=b.name)) for b in arm_obj.data.bones}
    for v in obj.data.vertices:
        if sum(g.weight for g in v.groups) < 0.01:
            p = obj.matrix_world @ v.co
            best_name = min(bones_world, key=lambda bw: (p - bw[1]).length_squared)[0]
            vgroups[best_name].add([v.index], 1.0, "REPLACE")


def snap_to_surface_front(surf_obj, x, z, offset_out=0.0035):
    """Find exact world point on front (-Y) of angarkha torso mesh + offset outward along surface normal."""
    probe = Vector((x, -0.55, z))
    ok, loc, norm, _ = surf_obj.closest_point_on_mesh(probe)
    if ok:
        if norm.y > 0.0:
            norm = -norm
        return loc + norm.normalized() * offset_out, norm.normalized()
    return Vector((x, -0.15 - offset_out, z)), Vector((0.0, -1.0, 0.0))


def main():
    clear_scene()
    bpy.ops.import_scene.fbx(filepath=SRC_FBX)

    delete_prefixes = (
        "BodyGeoBase", "L_Blink", "R_Blink", "Smile",
        "chaddi_lowPoly", "wrapCloth_lowpoly",
        "L_nipple", "R_nipple", "NippleGrp",
        "upperTeethGeo", "lowerTeethGeo", "tongueGeo",
        "L_Nail_", "R_Nail_",
    )
    for o in list(bpy.data.objects):
        if any(o.name.startswith(p) for p in delete_prefixes):
            bpy.data.objects.remove(o, do_unlink=True)

    kept = [o for o in bpy.data.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in kept:
        o.select_set(True)
    if kept:
        bpy.context.view_layer.objects.active = kept[0]
        bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    for o in list(bpy.data.objects):
        if o.type != "MESH":
            bpy.data.objects.remove(o, do_unlink=True)

    apply_all_transforms(kept)
    body = bpy.data.objects.get("BodyGeo")
    bmin, bmax = get_world_bbox(body)
    scale_fac = 1.72 / (bmax.z - bmin.z)
    cx = (bmin.x + bmax.x) * 0.5
    cy = (bmin.y + bmax.y) * 0.5
    for o in kept:
        o.location -= Vector((cx, cy, bmin.z))
    apply_all_transforms(kept)
    for o in kept:
        o.scale *= scale_fac
    apply_all_transforms(kept)

    l_eye = bpy.data.objects.get("LEyeGeo")
    r_eye = bpy.data.objects.get("REyeGeo")
    l_eye_x = get_world_bbox(l_eye)[0].x if l_eye else 0.04
    r_eye_x = get_world_bbox(r_eye)[0].x if r_eye else -0.04
    left_sign = 1.0 if l_eye_x > r_eye_x else -1.0

    lm = measure_landmarks(body)
    _, _, hair_mat = setup_ramdev_materials()
    texs = synthesize_cloth_and_jewelry_textures()

    head_hair = bpy.data.objects.get("polySurface1")
    beard = bpy.data.objects.get("polySurface2")
    mooch = bpy.data.objects.get("polySurface3")

    if head_hair:
        bm = bmesh.new()
        bm.from_mesh(head_hair.data)
        crown_cut_z = lm["head_ctr"].z + 0.012
        to_del = [v for v in bm.verts if v.co.z > crown_cut_z and v.co.y > -0.10]
        if to_del:
            bmesh.ops.delete(bm, geom=to_del, context="VERTS")
        bm.to_mesh(head_hair.data)
        bm.free()
        decimate_obj(head_hair, 0.12)
        head_hair.data.materials[0] = hair_mat

    if beard:
        decimate_obj(beard, 0.42)
        beard.data.materials[0] = hair_mat
    if mooch:
        mooch.data.materials[0] = hair_mat
    for eb_name in ("L_eyebrow", "R_eyebrow"):
        eb = bpy.data.objects.get(eb_name)
        if eb:
            eb.data.materials[0] = hair_mat
            for v in eb.data.vertices:
                v.co.y -= 0.005

    # Re-project clean front-facing (-Y) cornea UVs on both eyeballs so irises look straight ahead with zero cross-eye
    for eye_obj in (l_eye, r_eye):
        if not eye_obj:
            continue
        e_b0, e_b1 = get_world_bbox(eye_obj)
        e_ctr = (e_b0 + e_b1) * 0.5
        bm = bmesh.new()
        bm.from_mesh(eye_obj.data)
        uv_layer = bm.loops.layers.uv.verify()
        for f in bm.faces:
            for loop in f.loops:
                d = (loop.vert.co - e_ctr).normalized()
                if d.y < -0.05:
                    loop[uv_layer].uv = (0.50 + d.x * 0.46, 0.50 + d.z * 0.46)
                else:
                    loop[uv_layer].uv = (0.06, 0.06)
        bm.to_mesh(eye_obj.data)
        bm.free()

    # Textured PBR garment & jewelry materials (metallic 0.55 & roughness 0.45 on satin oxidized silver so embossing reads clearly)
    mat_pagdi = make_pbr_mat("PagdiMat", texs["pagdi_base"], texs["pagdi_norm"], (0.64, 0.026, 0.03), 0.0, 0.85, 0.90)
    mat_angarkha = make_pbr_mat("AngarkhaMat", texs["ang_base"], texs["ang_norm"], (0.94, 0.92, 0.88), 0.0, 0.88, 0.85)
    mat_dhoti = make_pbr_mat("DhotiMat", None, texs["ang_norm"], (0.93, 0.91, 0.87), 0.0, 0.89, 0.45)
    mat_taveez_plaque = make_pbr_mat("TaveezPlaqueMat", texs["tav_base"], texs["tav_norm"], (0.86, 0.86, 0.88), 0.55, 0.45, 1.40)
    mat_silver = make_pbr_mat("SilverTaveezMat", None, None, (0.72, 0.73, 0.75), 0.90, 0.34)
    mat_brass = make_pbr_mat("BrassKadaMat", None, None, (0.80, 0.62, 0.22), 0.88, 0.36)
    mat_gold = make_pbr_mat("BeadGoldMat", None, None, (0.86, 0.66, 0.24), 0.86, 0.34)
    mat_cord = make_pbr_mat("BlackCordMat", None, None, (0.032, 0.028, 0.028), 0.0, 0.85)
    mat_rudraksha = make_pbr_mat("RudrakshaMat", None, None, (0.30, 0.14, 0.06), 0.0, 0.76)
    mat_pearl = make_pbr_mat("BeadPearlMat", None, None, (0.95, 0.93, 0.89), 0.0, 0.28)
    mat_mojari = make_pbr_mat("MojariMat", texs["moj_base"], texs["moj_norm"], (0.56, 0.34, 0.12), 0.10, 0.48, 0.95)
    mat_embroidery = make_pbr_mat("EmbroideryTrimMat", None, None, (0.48, 0.07, 0.045), 0.12, 0.62)

    # === 1. DEEP CRIMSON PLEATED PAGDI + BEADED PALLA ===
    hc = lm["head_ctr"]
    hrx = max(0.085, lm["head_rx"] * 0.95)
    hry = max(0.100, lm["head_ry"] * 0.95)
    pagdi_parts = []
    crown = add_sphere("PagdiCrown", Vector((hc.x, hc.y + 0.012, hc.z + 0.066)),
                       (hrx * 1.36, hry * 1.22, 0.080), mat_pagdi, segs=24, rings=14)
    add_cloth_displace(crown, 0.004, 0.10)
    pagdi_parts.append(crown)

    wrap_specs = [
        ((0.00, 0.004, 0.048), (-0.16, 0.24, 0.08), 0.118, 0.030, 1.35),
        ((0.00, 0.006, 0.056), (-0.20, -0.22, -0.06), 0.122, 0.031, 1.30),
        ((0.00, 0.010, 0.068), (-0.12, 0.28, 0.14), 0.120, 0.030, 1.28),
        ((0.00, 0.012, 0.080), (-0.10, -0.26, -0.10), 0.116, 0.028, 1.25),
        ((0.00, 0.016, 0.096), (0.04, 0.18, 0.05), 0.104, 0.026, 1.20),
        ((0.00, 0.016, 0.112), (-0.06, -0.14, 0.0), 0.086, 0.024, 1.15),
        ((0.00, -0.006, 0.041), (-0.22, 0.16, 0.04), 0.116, 0.024, 1.15),
    ]
    for i, (off, rot_e, maj, min_r, fz) in enumerate(wrap_specs):
        t = add_torus(f"PagdiBand_{i}", Vector((hc.x + off[0], hc.y + off[1], hc.z + off[2])),
                      Euler(rot_e), maj, min_r, mat_pagdi, maj_seg=32, min_seg=12, flatten_z=fz)
        t.scale.y = 1.12
        apply_all_transforms([t])
        add_cloth_displace(t, 0.003, 0.09)
        pagdi_parts.append(t)

    px = hc.x + left_sign * 0.128
    py = hc.y + 0.032
    pz = hc.z + 0.016
    bpy.ops.mesh.primitive_uv_sphere_add(segments=16, ring_count=10, radius=1.0, location=(0, 0, 0))
    palla = bpy.context.active_object
    palla.name = "PagdiPalla"
    palla.scale = Vector((0.056, 0.036, 0.078))
    palla.rotation_euler = Euler((0.25, left_sign * -0.42, 0.15))
    palla.location = Vector((px, py, pz))
    apply_all_transforms([palla])
    palla.data.materials.append(mat_pagdi)
    set_smooth(palla)
    add_cloth_displace(palla, 0.004, 0.08)
    pagdi_parts.append(palla)

    for bi in range(11):
        ang = -0.8 + bi * 0.22
        bx = px + left_sign * (0.044 * math.cos(ang * 0.4) + (bi % 2) * 0.005)
        by = py + 0.016 * math.sin(ang)
        bz = pz - 0.028 + (bi - 5) * 0.010
        bmat = mat_pearl if bi % 2 == 0 else mat_gold
        pagdi_parts.append(add_sphere(f"PallaBead_{bi}", Vector((bx, by, bz)), (0.005, 0.005, 0.005), bmat, segs=8, rings=6))

    avatar_pagdi = join_objects(pagdi_parts, "Avatar_Pagdi")
    add_cylindrical_uvs(avatar_pagdi)

    # === 2. UPWARD-CURLED HANDLEBAR MOOCH ===
    mooch_parts = []
    if mooch:
        mb0, mb1 = get_world_bbox(mooch)
        m_y = mb0.y + 0.012
        m_z = mb0.z + (mb1.z - mb0.z) * 0.35
        half_w = max(0.038, (mb1.x - mb0.x) * 0.44)
    else:
        m_y, m_z, half_w = hc.y - hry * 0.88, hc.z - 0.035, 0.040
    for sgn in (-1.0, 1.0):
        pts = [
            Vector((sgn * half_w * 0.72, m_y - 0.004, m_z + 0.002)),
            Vector((sgn * (half_w + 0.016), m_y + 0.004, m_z - 0.002)),
            Vector((sgn * (half_w + 0.038), m_y + 0.010, m_z + 0.006)),
            Vector((sgn * (half_w + 0.052), m_y + 0.012, m_z + 0.024)),
            Vector((sgn * (half_w + 0.046), m_y + 0.010, m_z + 0.042)),
            Vector((sgn * (half_w + 0.032), m_y + 0.008, m_z + 0.046)),
        ]
        mooch_parts.append(build_curve_tube(f"MoochCurl_{int(sgn)}", pts, [0.0085, 0.0072, 0.0056, 0.0042, 0.0028, 0.0014], hair_mat, sides=8))
    avatar_mooch_curls = join_objects(mooch_parts, "Avatar_MoochCurls")

    # === 3. TAILORED WHITE ANGARKHA TORSO & SMOOTH SLEEVES (NO CLAY PIPES, NO SHOULDER EARS) ===
    ch = lm["chest_ctr"]
    ws = lm["waist_ctr"]
    hp = lm["hip_ctr"]
    nk = lm["neck_ctr"]
    crx, cry = max(0.165, lm["chest_rx"]), max(0.115, lm["chest_ry"])
    wrx, wry = max(0.145, lm["waist_rx"]), max(0.105, lm["waist_ry"])
    hrx_b, hry_b = max(0.175, lm["hip_rx"]), max(0.125, lm["hip_ry"])

    # Smooth dense torso mesh (12 rings) so chest jewelry & embroidered placket sit flush without facets
    torso_rings = [
        (Vector((0, nk.y, lm["shoulder_z"] + 0.068)), lm["neck_rx"] + 0.014, lm["neck_ry"] + 0.014, 0.0),
        (Vector((0, nk.y * 0.65 + ch.y * 0.35, lm["shoulder_z"] + 0.048)), crx * 0.72, cry * 0.85, 0.0),
        (Vector((0, nk.y * 0.35 + ch.y * 0.65, lm["shoulder_z"] + 0.024)), crx * 0.98, cry * 1.06, 0.0),
        (Vector((0, ch.y, lm["shoulder_z"] - 0.008)), crx * 1.15, cry * 1.18, 0.0),
        (Vector((0, ch.y, (lm["shoulder_z"] + ch.z) * 0.5)), crx * 1.16, cry * 1.21, 0.0),
        (Vector((0, ch.y, ch.z)), crx * 1.17, cry * 1.24, 0.0),
        (Vector((0, (ch.y + ws.y) * 0.5, (ch.z + ws.z) * 0.5)), (crx + wrx) * 0.60, (cry + wry) * 0.63, 0.0),
        (Vector((0, ws.y, ws.z)), wrx * 1.24, wry * 1.28, 0.0),
        (Vector((0, (ws.y + hp.y) * 0.5, (ws.z + hp.z) * 0.5)), (wrx + hrx_b) * 0.62, (wry + hry_b) * 0.64, 0.0),
        (Vector((0, hp.y, hp.z)), hrx_b * 1.25, hry_b * 1.29, 0.0),
        (Vector((0, hp.y, hp.z - 0.10)), hrx_b * 1.29, hry_b * 1.32, 0.0),
        (Vector((0, hp.y, hp.z - 0.19)), hrx_b * 1.32, hry_b * 1.34, 0.0),
    ]
    ang_torso = build_loft_tube("AngarkhaTorso", torso_rings, 40, mat_angarkha, wrinkle_amp=0.035, wrinkle_freq=10, hem_droop=0.055)
    add_cloth_displace(ang_torso, 0.0038, 0.11)

    # IMPORTANT: Snap jewelry BEFORE joining sleeves so surface proximity reads pure clean torso chest!
    bpy.context.view_layer.update()

    ang_parts = [ang_torso]
    trim_parts = []

    # Tapered 9-ring loose cotton sleeves tucked inside rounded shoulder curve (zero shoulder corner ears!)
    for sgn in (-1.0, 1.0):
        sh_x = sgn * (crx * 0.72)
        el_x = sgn * lm["elbow_x"]
        wr_x = sgn * lm["wrist_x"]
        ay, az = lm["arm_y"], lm["arm_z"]
        wy, wz = lm["wrist_y"], lm["wrist_z"]
        p_sh = Vector((sh_x, ay - 0.008, az - 0.022))  # Tucked nicely below shoulder crest so torso slope wraps smoothly!
        p_el = Vector((el_x, (ay + wy) * 0.52, (az + wz) * 0.52 - 0.008))
        p_wr = Vector((wr_x * 0.985, wy, wz))
        sleeve_pts = [p_sh.lerp(p_el, i * 0.25) for i in range(4)] + [p_el.lerp(p_wr, i * 0.25) for i in range(5)]

        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.verify()
        rings = []
        rads = [0.082, 0.084, 0.082, 0.078, 0.074, 0.066, 0.058, 0.050, 0.043]
        for idx_s, p in enumerate(sleeve_pts):
            ring = []
            r = rads[idx_s]
            for k in range(20):
                a = 2.0 * math.pi * k / 20
                w = 1.0 + 0.05 * math.sin(a * 5 + idx_s * 1.2)
                ring.append(bm.verts.new(Vector((p.x, p.y + math.cos(a) * r * w, p.z + math.sin(a) * r * w))))
            rings.append(ring)
        for i_r in range(len(rings) - 1):
            # Map sleeve UVs strictly into clean white-cotton region (u=0.05..0.32, v=0.08..0.42) so chest placket border never crosses onto sleeves
            v0 = 0.42 - (i_r / 8.0) * 0.34
            v1 = 0.42 - ((i_r + 1) / 8.0) * 0.34
            for k in range(20):
                k1 = (k + 1) % 20
                f = bm.faces.new((rings[i_r][k], rings[i_r][k1], rings[i_r + 1][k1], rings[i_r + 1][k]))
                f.loops[0][uv_layer].uv = (0.05 + 0.25 * (k / 20.0), v0)
                f.loops[1][uv_layer].uv = (0.05 + 0.25 * ((k + 1) / 20.0), v0)
                f.loops[2][uv_layer].uv = (0.05 + 0.25 * ((k + 1) / 20.0), v1)
                f.loops[3][uv_layer].uv = (0.05 + 0.25 * (k / 20.0), v1)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        smesh = bpy.data.meshes.new(f"Sleeve_{int(sgn)}_Mesh")
        bm.to_mesh(smesh)
        bm.free()
        sobj = bpy.data.objects.new(f"Sleeve_{int(sgn)}", smesh)
        bpy.context.collection.objects.link(sobj)
        sobj.data.materials.append(mat_angarkha)
        set_smooth(sobj)
        add_cloth_displace(sobj, 0.0032, 0.10)
        ang_parts.append(sobj)

        # Crisp embroidered cuff piping right at wrist
        trim_parts.append(add_torus(f"CuffTrim_{int(sgn)}", Vector((wr_x * 0.98, wy, wz)),
                                    Euler((0.0, math.pi * 0.5, 0.0)), 0.043, 0.0055, mat_embroidery, maj_seg=22, min_seg=8))

    # Thin gold cuff trim ring
    avatar_angarkha_trim = join_objects(trim_parts, "Avatar_AngarkhaTrim")

    # === 4. VOLUMINOUS DRAPED WHITE DHOTI ===
    dhoti_parts = []
    dhoti_waist = build_loft_tube("DhotiWaist", [
        (Vector((0, hp.y, hp.z - 0.02)), hrx_b * 1.18, hry_b * 1.20, 0.0),
        (Vector((0, hp.y, hp.z - 0.14)), hrx_b * 1.24, hry_b * 1.25, 0.0),
        (Vector((0, hp.y, hp.z - 0.26)), hrx_b * 1.18, hry_b * 1.18, 0.0),
    ], 32, mat_dhoti, wrinkle_amp=0.045, wrinkle_freq=14)
    add_cloth_displace(dhoti_waist, 0.005, 0.11)
    dhoti_parts.append(dhoti_waist)

    leg_end_z = lm["ankle_z"] + 0.055
    for side_x, ank_y, tag in ((lm["thigh_lx"], lm["ankle_ly"], "L"), (lm["thigh_rx"], lm["ankle_ry"], "R")):
        hip_leg_x = side_x * 0.88
        knee_z = lm["knee_z"]
        mid_thigh_z = (hp.z - 0.08 + knee_z) * 0.5
        mid_y = (hp.y + ank_y) * 0.5
        leg_tube = build_loft_tube(f"DhotiLeg_{tag}", [
            (Vector((hip_leg_x, hp.y, hp.z - 0.08)), 0.116, 0.122, 0.0),
            (Vector((side_x, (hp.y + mid_y) * 0.5, mid_thigh_z)), 0.136, 0.142, 0.0),
            (Vector((side_x, mid_y, knee_z)), 0.126, 0.132, 0.0),
            (Vector((side_x, (mid_y + ank_y) * 0.5, (knee_z + leg_end_z) * 0.5)), 0.102, 0.108, 0.0),
            (Vector((side_x, ank_y, leg_end_z)), 0.072, 0.076, 0.0),
        ], 24, mat_dhoti, wrinkle_amp=0.065, wrinkle_freq=10)
        add_cloth_displace(leg_tube, 0.0055, 0.10)
        dhoti_parts.append(leg_tube)
    avatar_dhoti = join_objects(dhoti_parts, "Avatar_Dhoti")

    # === 5. AUTHENTIC MULTI-LAYER RAJASTHANI OXIDIZED-SILVER TAVEEZ NECKLACE (FLUSH ON CHEST) ===
    taveez_parts = []
    # A. Thin braided neck choker + horizontal fluted cylindrical upper Taveez bar threaded ON cord
    choker_pts = []
    upper_z = lm["shoulder_z"] + 0.028
    for i in range(19):
        t = (i / 18.0) * 2.0 - 1.0  # -1..+1
        x_pt = t * 0.072
        z_pt = upper_z - 0.024 * (1.0 - t * t)
        p_surf, _ = snap_to_surface_front(ang_torso, x_pt, z_pt, offset_out=0.0060)
        choker_pts.append(p_surf)
    taveez_parts.append(build_curve_tube("ChokerCord", choker_pts, [0.0020] * len(choker_pts), mat_cord, sides=6))

    # Threaded upper horizontal cylindrical silver amulet right on the center bottom of choker
    up_center, up_norm = snap_to_surface_front(ang_torso, 0.0, upper_z - 0.024, offset_out=0.0075)
    taveez_parts.append(build_curve_tube(
        "UpperAmuletTube",
        [up_center - Vector((0.022, 0, 0)), up_center + Vector((0.022, 0, 0))],
        [0.0055, 0.0055], mat_silver, sides=10
    ))
    for ring_x in (-0.020, -0.009, 0.0, 0.009, 0.020):
        rp, _ = snap_to_surface_front(ang_torso, ring_x, upper_z - 0.024, offset_out=0.0075)
        taveez_parts.append(add_torus(f"UpperRing_{ring_x:.3f}", rp, Euler((0, math.pi * 0.5, 0)), 0.0062, 0.0014, mat_silver, 12, 6))
        taveez_parts.append(add_sphere(f"UpperDrop_{ring_x:.3f}", rp - Vector((0, 0.001, 0.009)), (0.0024, 0.0024, 0.0032), mat_silver, 8, 6))

    # B. Main square oxidized-silver Chauki / Taveez plaque resting cleanly on sternum (kept as UV-clean separate mesh!)
    tav_z = ch.z - 0.015
    tav_pos, tav_norm = snap_to_surface_front(ang_torso, 0.0, tav_z, offset_out=0.0075)
    tav_pitch = math.atan2(tav_norm.z, max(0.05, -tav_norm.y))
    tav_plaque = add_uv_plaque("TaveezChaukiPlaque", tav_pos, 0.062, 0.0055, 0.062, tav_pitch, 0.0, mat_taveez_plaque)
    taveez_parts.append(tav_plaque)

    # 5 tiny dangling silver ghungroo drops along the bottom edge of the main Taveez plaque
    for di, dx in enumerate((-0.022, -0.011, 0.0, 0.011, 0.022)):
        taveez_parts.append(add_sphere(f"ChaukiBell_{di}", tav_pos + Vector((dx, -0.001, -0.035)),
                                       (0.0030, 0.0030, 0.0038), mat_silver, 8, 6))

    # C. Symmetric left/right diagonal black cords from collar sides straight into top corners of square Chauki plaque
    for sgn in (-1.0, 1.0):
        strap_pts = []
        top_x, top_z = sgn * 0.082, lm["shoulder_z"] + 0.042
        bot_x, bot_z = sgn * 0.025, tav_z + 0.030
        for i in range(9):
            u_s = i / 8.0
            xs = top_x + (bot_x - top_x) * u_s
            zs = top_z + (bot_z - top_z) * u_s - 0.010 * math.sin(u_s * math.pi)
            ps, _ = snap_to_surface_front(ang_torso, xs, zs, offset_out=0.0068)
            strap_pts.append(ps)
        taveez_parts.append(build_curve_tube(f"ChaukiStrap_{int(sgn)}", strap_pts, [0.0020] * len(strap_pts), mat_cord, sides=6))

        # Thread 3 finely embossed silver Madaliya amulets evenly along each diagonal V-strap
        for mi, u_s in enumerate((0.26, 0.52, 0.78)):
            xm = top_x + (bot_x - top_x) * u_s
            zm = top_z + (bot_z - top_z) * u_s - 0.010 * math.sin(u_s * math.pi)
            p_m, n_m = snap_to_surface_front(ang_torso, xm, zm, offset_out=0.0076)
            pitch_m = math.atan2(n_m.z, max(0.05, -n_m.y))
            yaw_m = math.atan2(n_m.x, max(0.05, -n_m.y))
            plaque_m = add_uv_plaque(f"Madaliya_{int(sgn)}_{mi}", p_m, 0.011, 0.0038, 0.018, pitch_m, yaw_m, mat_taveez_plaque)
            taveez_parts.append(plaque_m)
            taveez_parts.append(add_sphere(f"MadBeadTop_{int(sgn)}_{mi}", p_m + Vector((0, 0, 0.010)), (0.0022, 0.0022, 0.0022), mat_silver, 8, 6))

    # Ensure every part in taveez_parts has matching "UVMap" before joining so UV0 is NEVER wiped out
    for tp in taveez_parts:
        if tp and tp.type == "MESH" and not tp.data.uv_layers:
            tp.data.uv_layers.new(name="UVMap")

    # D. Lower subtle black-cord & silver bead necklace dipping gently below the Taveez (classic Folk Musician touch)
    low_pts = []
    for i in range(17):
        t = (i / 16.0) * 2.0 - 1.0
        x_pt = t * 0.082
        z_pt = (tav_z - 0.055) + 0.21 * (t * t)
        p_surf, _ = snap_to_surface_front(ang_torso, x_pt, z_pt, offset_out=0.0064)
        low_pts.append(p_surf)
        if abs(t) < 0.65 and i % 2 == 0:
            taveez_parts.append(add_sphere(f"LowCordBead_{i}", p_surf, (0.0034, 0.0034, 0.0034), mat_silver, 8, 6))
    taveez_parts.append(build_curve_tube("LowerCordLoop", low_pts, [0.0018] * len(low_pts), mat_cord, sides=6))

    # Now join Angarkha torso + textured sleeves AFTER all surface snaps are done
    avatar_angarkha = join_objects(ang_parts, "Avatar_Angarkha")
    avatar_taveez = join_objects(taveez_parts, "Avatar_Taveez")

    # === 6. WRIST JEWELRY (RUDRAKSHA + SILVER/BRASS KADA ON FOREARM, RINGS ON HAND) ===
    bangles_objs = {}
    rings_objs = {}
    for sgn, tag in ((left_sign, "L"), (-left_sign, "R")):
        bparts, rparts = [], []
        wx = sgn * lm["wrist_x"] * 0.995
        wy, wz = lm["wrist_y"], lm["wrist_z"]
        for band_i, off_x in enumerate((0.008, 0.020)):
            cx_w = wx + sgn * off_x
            for bi in range(14):
                a = 2.0 * math.pi * bi / 14
                bp = Vector((cx_w, wy + math.cos(a) * 0.036, wz + math.sin(a) * 0.036))
                bparts.append(add_sphere(f"Rudra_{tag}_{band_i}_{bi}", bp, (0.0066, 0.0066, 0.0066), mat_rudraksha, segs=8, rings=6))
        for k_i, (off_x, kmat) in enumerate(((0.032, mat_silver), (0.044, mat_brass))):
            bparts.append(add_torus(f"WristKada_{tag}_{k_i}", Vector((wx + sgn * off_x, wy, wz)),
                                    Euler((0, math.pi * 0.5, 0)), 0.036, 0.0052, kmat, maj_seg=20, min_seg=8))
        rx_ring = sgn * (lm["arm_max_x"] * 0.89)
        for f_i, fy_off in enumerate((-0.022, 0.0, 0.022)):
            rparts.append(add_torus(f"FingerRing_{tag}_{f_i}", Vector((rx_ring, wy + fy_off, wz - 0.004)),
                                    Euler((0, math.pi * 0.5, 0)), 0.011, 0.0026, mat_silver, maj_seg=12, min_seg=6))
            rparts.append(add_sphere(f"RingDisc_{tag}_{f_i}", Vector((rx_ring, wy + fy_off, wz + 0.009)),
                                     (0.0068, 0.0068, 0.0028), mat_silver, segs=10, rings=6))
        bangles_objs[tag] = join_objects(bparts, f"Avatar_WristBangles_{tag}")
        rings_objs[tag] = join_objects(rparts, f"Avatar_FingerRings_{tag}")

    # === 7. HEAVY BRASS KADA ANKLETS ===
    anklet_objs = {}
    for ax, ay, tag in ((lm["ankle_lx"], lm["ankle_ly"], "L"), (lm["ankle_rx"], lm["ankle_ry"], "R")):
        aparts = []
        az = lm["ankle_z"] + 0.022
        aparts.append(add_torus(f"AnkletRing_{tag}", Vector((ax, ay, az)), Euler((0.08, 0, 0)),
                                0.056, 0.0115, mat_brass, maj_seg=24, min_seg=10))
        for bi in range(16):
            a = 2.0 * math.pi * bi / 16
            bp = Vector((ax + math.cos(a) * 0.064, ay + math.sin(a) * 0.064, az))
            aparts.append(add_sphere(f"AnkletStud_{tag}_{bi}", bp, (0.0072, 0.0072, 0.0072), mat_brass, segs=8, rings=6))
        anklet_objs[tag] = join_objects(aparts, f"Avatar_Anklet_{tag}")

    # === 8. EMBROIDERED GOLDEN-BROWN MOJARI SHOES ===
    mojari_objs = {}
    foot_specs = (
        (lm["ankle_lx"], lm["foot_l_y0"], lm["foot_l_y1"], 1.0, "L"),
        (lm["ankle_rx"], lm["foot_r_y0"], lm["foot_r_y1"], -1.0, "R"),
    )
    for fx, fy0, fy1, fsgn, tag in foot_specs:
        mparts = []
        pts = [
            Vector((fx, fy1 + 0.012, 0.032)),
            Vector((fx + fsgn * 0.010, (fy0 + fy1) * 0.5 + 0.015, 0.034)),
            Vector((fx + fsgn * 0.020, fy0 + 0.038, 0.032)),
            Vector((fx + fsgn * 0.022, fy0 - 0.022, 0.028)),
            Vector((fx + fsgn * 0.018, fy0 - 0.050, 0.052)),
            Vector((fx + fsgn * 0.014, fy0 - 0.044, 0.082)),
        ]
        bm = bmesh.new()
        uv_layer = bm.loops.layers.uv.verify()
        rings = []
        widths_x = [0.052, 0.068, 0.074, 0.062, 0.026, 0.009]
        heights_z = [0.048, 0.046, 0.042, 0.032, 0.015, 0.006]
        for idx_p, p in enumerate(pts):
            ring = []
            rx_s, rz_s = widths_x[idx_p], heights_z[idx_p]
            for k in range(16):
                a = 2.0 * math.pi * k / 16
                vy = math.sin(a) * rz_s
                vz = max(0.0, p.z + vy * 0.65) if (idx_p <= 3 and math.sin(a) < 0) else (p.z + vy)
                ring.append(bm.verts.new(Vector((p.x + math.cos(a) * rx_s, p.y, vz))))
            rings.append(ring)
        for i_r in range(len(rings) - 1):
            for k in range(16):
                k1 = (k + 1) % 16
                f = bm.faces.new((rings[i_r][k], rings[i_r][k1], rings[i_r + 1][k1], rings[i_r + 1][k]))
                f.loops[0][uv_layer].uv = (k / 16.0, i_r / 5.0)
                f.loops[1][uv_layer].uv = ((k + 1) / 16.0, i_r / 5.0)
                f.loops[2][uv_layer].uv = ((k + 1) / 16.0, (i_r + 1) / 5.0)
                f.loops[3][uv_layer].uv = (k / 16.0, (i_r + 1) / 5.0)
        c_heel, c_toe = bm.verts.new(pts[0]), bm.verts.new(pts[-1])
        for k in range(16):
            k1 = (k + 1) % 16
            bm.faces.new((c_heel, rings[0][k1], rings[0][k]))
            bm.faces.new((rings[-1][k], rings[-1][k1], c_toe))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        smesh = bpy.data.meshes.new(f"MojariShell_{tag}_Mesh")
        bm.to_mesh(smesh)
        bm.free()
        sobj = bpy.data.objects.new(f"MojariShell_{tag}", smesh)
        bpy.context.collection.objects.link(sobj)
        sobj.data.materials.append(mat_mojari)
        set_smooth(sobj)
        mparts.append(sobj)

        mparts.append(add_torus(f"MojariGoldTrim_{tag}", Vector((fx + fsgn * 0.014, (fy0 + fy1) * 0.55, 0.058)),
                                Euler((0.45, 0, 0)), 0.058, 0.0055, mat_gold, maj_seg=18, min_seg=6))
        mparts.append(add_sphere(f"MojariPomPom_{tag}", Vector((fx + fsgn * 0.018, fy0 + 0.048, 0.072)),
                                 (0.011, 0.011, 0.010), mat_pagdi, segs=10, rings=8))
        mojari_objs[tag] = join_objects(mparts, f"Avatar_Mojari_{tag}")

    # === 9. BUILD 19-BONE SYMMETRIC ARMATURE ===
    bpy.ops.object.armature_add(enter_editmode=True, location=(0, 0, 0))
    arm_obj = bpy.context.active_object
    arm_obj.name = "RajasthaniArmature"
    arm_obj.data.name = "RajasthaniArmatureData"
    eb = arm_obj.data.edit_bones
    for b in list(eb):
        eb.remove(b)

    def add_bone(name, head, tail, parent=None, connected=False):
        b = eb.new(name)
        b.head, b.tail = Vector(head), Vector(tail)
        b.parent, b.use_connect = parent, connected
        return b

    hip_z, hip_y, waist_z, chest_z, neck_z = lm["hip_ctr"].z, lm["hip_ctr"].y, lm["waist_ctr"].z, lm["chest_ctr"].z, lm["neck_ctr"].z
    hips = add_bone("Hips", (0, hip_y, hip_z), (0, hip_y, waist_z))
    spine = add_bone("Spine", (0, hip_y, waist_z), (0, ch.y, chest_z), hips, True)
    chest = add_bone("Chest", (0, ch.y, chest_z), (0, nk.y, neck_z), spine, True)
    neck = add_bone("Neck", (0, nk.y, neck_z), (0, hc.y, hc.z - 0.02), chest, True)
    add_bone("Head", (0, hc.y, hc.z - 0.02), (0, hc.y, lm["max_z"] + 0.04), neck, True)

    sh_z, ay, az, wy, wz = lm["shoulder_z"], lm["arm_y"], lm["arm_z"], lm["wrist_y"], lm["wrist_z"]
    for sgn, tag in ((left_sign, "L"), (-left_sign, "R")):
        sh = add_bone(f"Shoulder_{tag}", (sgn * 0.04, nk.y, sh_z), (sgn * crx * 0.88, ay, az), chest, False)
        ua = add_bone(f"UpperArm_{tag}", (sgn * crx * 0.88, ay, az), (sgn * lm["elbow_x"], (ay + wy) * 0.5, (az + wz) * 0.5), sh, True)
        fa = add_bone(f"Forearm_{tag}", (sgn * lm["elbow_x"], (ay + wy) * 0.5, (az + wz) * 0.5), (sgn * lm["wrist_x"], wy, wz), ua, True)
        add_bone(f"Hand_{tag}", (sgn * lm["wrist_x"], wy, wz), (sgn * lm["arm_max_x"], wy, wz), fa, True)

    for tx, ax, ay_f, fy0, tag in (
        (lm["thigh_lx"], lm["ankle_lx"], lm["ankle_ly"], lm["foot_l_y0"], "L"),
        (lm["thigh_rx"], lm["ankle_rx"], lm["ankle_ry"], lm["foot_r_y0"], "R"),
    ):
        ul = add_bone(f"UpperLeg_{tag}", (tx, hip_y, hip_z - 0.02), (tx, hip_y * 0.4, lm["knee_z"]), hips, False)
        ll = add_bone(f"LowerLeg_{tag}", (tx, hip_y * 0.4, lm["knee_z"]), (ax, ay_f, lm["ankle_z"]), ul, True)
        add_bone(f"Foot_{tag}", (ax, ay_f, lm["ankle_z"]), (ax, fy0 - 0.02, 0.015), ll, True)

    bpy.ops.armature.select_all(action="SELECT")
    bpy.ops.armature.calculate_roll(type="GLOBAL_POS_Y")
    bpy.ops.object.mode_set(mode="OBJECT")

    # === 10. SKINNING / WEIGHT BINDING ===
    for obj in (body, avatar_angarkha, avatar_angarkha_trim, avatar_dhoti):
        if obj is None:
            continue
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        fill_unweighted_vertices(obj, arm_obj)

    for ho in (avatar_pagdi, avatar_mooch_curls, head_hair, beard, mooch, l_eye, r_eye,
               bpy.data.objects.get("L_eyebrow"), bpy.data.objects.get("R_eyebrow")):
        assign_rigid_weights(ho, arm_obj, "Head")
    assign_rigid_weights(avatar_taveez, arm_obj, "Chest")
    for tag in ("L", "R"):
        assign_rigid_weights(bangles_objs.get(tag), arm_obj, f"Forearm_{tag}")
        assign_rigid_weights(rings_objs.get(tag), arm_obj, f"Hand_{tag}")
        assign_rigid_weights(anklet_objs.get(tag), arm_obj, f"LowerLeg_{tag}")
        assign_rigid_weights(mojari_objs.get(tag), arm_obj, f"Foot_{tag}")

    # === 11. EXPORT FBX FOR UNITY ===
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        add_leaf_bones=False,
        path_mode="COPY",
        embed_textures=True,
        bake_anim=False,
    )
    total_polys = sum(len(o.data.polygons) for o in bpy.data.objects if o.type == "MESH")
    print(f"Exported RajasthaniAvatar FBX -> {OUT_FBX} ({os.path.getsize(OUT_FBX)} bytes, {total_polys} polys)")

    # === 12. RENDER FULL-BODY + TIGHT CHEST CLOSE-UP PREVIEW PNGS ===
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 24
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.cycles.diffuse_bounces = 1
    scene.cycles.glossy_bounces = 1

    world = bpy.data.worlds.new("PreviewWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.14, 0.10, 0.08, 1.0)
        bg.inputs["Strength"].default_value = 0.8

    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    for tag, sgn in (("L", left_sign), ("R", -left_sign)):
        pb_ua = arm_obj.pose.bones.get(f"UpperArm_{tag}")
        pb_fa = arm_obj.pose.bones.get(f"Forearm_{tag}")
        if pb_ua:
            cur_dir = (pb_ua.tail - pb_ua.head).normalized()
            des_dir = Vector((sgn * 0.45, -0.10, -0.88)).normalized()
            q = cur_dir.rotation_difference(des_dir)
            pb_ua.rotation_mode = "QUATERNION"
            pm = pb_ua.parent.matrix.to_3x3() if pb_ua.parent else Matrix.Identity(3)
            pb_ua.rotation_quaternion = (pm.inverted() @ q.to_matrix() @ pm).to_quaternion()
            bpy.context.view_layer.update()
        if pb_fa:
            cur_dir = (pb_fa.tail - pb_fa.head).normalized()
            des_dir = Vector((sgn * 0.10, -0.35, -0.93)).normalized()
            q2 = cur_dir.rotation_difference(des_dir)
            pb_fa.rotation_mode = "QUATERNION"
            pm2 = pb_fa.parent.matrix.to_3x3() if pb_fa.parent else Matrix.Identity(3)
            pb_fa.rotation_quaternion = (pm2.inverted() @ q2.to_matrix() @ pm2).to_quaternion()
    bpy.ops.object.mode_set(mode="OBJECT")

    def add_light(name, ltype, loc, rot, energy, color=(1, 1, 1)):
        ldata = bpy.data.lights.new(name, type=ltype)
        ldata.energy = energy
        ldata.color = color
        lobj = bpy.data.objects.new(name, ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = loc
        lobj.rotation_euler = Euler(rot)

    add_light("KeyLight", "SUN", (2.0, -2.5, 3.0), (0.85, 0.2, 0.55), 3.4, (1.0, 0.92, 0.82))
    add_light("WarmFill", "POINT", (-1.5, -1.8, 1.4), (0, 0, 0), 110.0, (1.0, 0.72, 0.42))
    add_light("EyeFill", "POINT", (0.0, -1.15, 1.48), (0, 0, 0), 26.0, (1.0, 0.94, 0.88))
    add_light("RimLight", "POINT", (1.4, 1.5, 1.9), (0, 0, 0), 140.0, (1.0, 0.84, 0.65))

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 40.0
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # Shot 1: Full-body overview
    scene.render.resolution_x = 900
    scene.render.resolution_y = 700
    cam_obj.location = Vector((0.58, -3.10, 1.04))
    cam_obj.rotation_euler = (Vector((0.0, 0.0, 0.92)) - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = PREVIEW_PNG
    bpy.ops.render.render(write_still=True)

    # Shot 2: Tight Face/Chest/Taveez Close-up matching user inspection
    cam_data.lens = 55.0
    scene.render.resolution_x = 800
    scene.render.resolution_y = 800
    cam_obj.location = Vector((0.20, -1.10, 1.38))
    cam_obj.rotation_euler = (Vector((0.0, -0.05, 1.33)) - cam_obj.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = CLOSEUP_PNG
    bpy.ops.render.render(write_still=True)
    print(f"Saved previews -> {PREVIEW_PNG} & {CLOSEUP_PNG}")


if __name__ == "__main__":
    main()
