#!/usr/bin/env python3
"""Headless Blender 4.0 skeletal rig + full animation generator for Isekai Survivors (Unity 6 URP).

Generates 4.5-head semi-chibi anime characters with:
  - Clean Unity-Humanoid-compatible Armature skeleton (Hips, Spine, Chest, Neck, Head,
    UpperArm/LowerArm/Hand, UpperLeg/LowerLeg/Foot)
  - 5 standardized URP Toon material slots (M_Skin, M_Outfit, M_Hair, M_Weapon, M_Emissive)
  - 6 full skeletal keyframe animations baked into FBX Action/NLA tracks:
      Idle, Run, Dash, Attack, HitReact, Death
  - Unity-ready FBX export (FBX_SCALE_UNITS, -Z Forward, +Y Up, embedded animations).

Usage:
  blender --background --python-exit-code 1 --python Scripts_Blender/generate_rigged_anime_characters.py -- \
      --out-dir GameProject/Assets/_Game/Art/Characters
"""

import argparse
import json
import math
import os
import sys

import bpy
from mathutils import Euler, Vector

CHARACTER_CONFIGS = [
    {
        "name": "Hero_ArcaneSpellblade_Animated",
        "height": 1.70,
        "head_scale": 1.0,
        "torso_width": 1.0,
        "skin": (0.98, 0.85, 0.78, 1.0),
        "outfit": (0.16, 0.28, 0.56, 1.0),
        "hair": (0.14, 0.18, 0.30, 1.0),
        "weapon": (0.76, 0.84, 0.94, 1.0),
        "emissive": (0.15, 0.88, 1.00, 1.0),
        "has_horns": False,
        "has_weapon": True,
        "weapon_len": 1.15,
    },
    {
        "name": "Monster_GoblinSwarm_Animated",
        "height": 1.15,
        "head_scale": 1.12,
        "torso_width": 0.90,
        "skin": (0.36, 0.68, 0.28, 1.0),
        "outfit": (0.32, 0.22, 0.14, 1.0),
        "hair": (0.18, 0.24, 0.14, 1.0),
        "weapon": (0.48, 0.46, 0.44, 1.0),
        "emissive": (0.42, 0.96, 0.22, 1.0),
        "has_horns": False,
        "has_weapon": True,
        "weapon_len": 0.65,
    },
    {
        "name": "Monster_SkeletonArcher_Animated",
        "height": 1.50,
        "head_scale": 1.02,
        "torso_width": 0.82,
        "skin": (0.88, 0.85, 0.78, 1.0),
        "outfit": (0.30, 0.20, 0.44, 1.0),
        "hair": (0.24, 0.16, 0.36, 1.0),
        "weapon": (0.58, 0.44, 0.24, 1.0),
        "emissive": (0.95, 0.16, 0.45, 1.0),
        "has_horns": False,
        "has_weapon": True,
        "weapon_len": 0.95,
    },
    {
        "name": "Monster_DireWolfCharger_Animated",
        "height": 1.35,
        "head_scale": 1.15,
        "torso_width": 1.18,
        "skin": (0.20, 0.22, 0.34, 1.0),
        "outfit": (0.84, 0.80, 0.72, 1.0),
        "hair": (0.14, 0.16, 0.26, 1.0),
        "weapon": (0.90, 0.86, 0.78, 1.0),
        "emissive": (1.00, 0.35, 0.10, 1.0),
        "has_horns": True,
        "has_weapon": False,
        "weapon_len": 0.0,
    },
    {
        "name": "Monster_ArmoredOgreTank_Animated",
        "height": 2.20,
        "head_scale": 0.95,
        "torso_width": 1.45,
        "skin": (0.68, 0.30, 0.24, 1.0),
        "outfit": (0.26, 0.27, 0.32, 1.0),
        "hair": (0.16, 0.12, 0.12, 1.0),
        "weapon": (0.38, 0.40, 0.45, 1.0),
        "emissive": (1.00, 0.18, 0.15, 1.0),
        "has_horns": True,
        "has_weapon": True,
        "weapon_len": 1.40,
    },
    {
        "name": "Boss_DemonLordGeneral_Animated",
        "height": 2.60,
        "head_scale": 1.0,
        "torso_width": 1.30,
        "skin": (0.94, 0.84, 0.82, 1.0),
        "outfit": (0.14, 0.10, 0.16, 1.0),
        "hair": (0.90, 0.92, 0.96, 1.0),
        "weapon": (0.22, 0.12, 0.18, 1.0),
        "emissive": (1.00, 0.16, 0.29, 1.0),
        "has_horns": True,
        "has_weapon": True,
        "weapon_len": 1.85,
    },
]


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out-dir", type=str, required=True)
    return parser.parse_args(argv)


def create_materials(cfg):
    specs = [
        ("M_Skin", cfg["skin"], 0.0),
        ("M_Outfit", cfg["outfit"], 0.0),
        ("M_Hair", cfg["hair"], 0.0),
        ("M_Weapon", cfg["weapon"], 0.0),
        ("M_Emissive", cfg["emissive"], 2.2),
    ]
    mats = {}
    for name, color, emit in specs:
        mat = bpy.data.materials.new(name=name)
        mat.use_nodes = True
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            bsdf.inputs["Base Color"].default_value = color
            bsdf.inputs["Roughness"].default_value = 0.85
            if emit > 0.0:
                if "Emission Color" in bsdf.inputs:
                    bsdf.inputs["Emission Color"].default_value = color
                if "Emission Strength" in bsdf.inputs:
                    bsdf.inputs["Emission Strength"].default_value = emit
        mats[name] = mat
    return mats


def build_humanoid_armature(scale_h):
    """Creates a clean Unity-Humanoid-compatible skeleton facing -Y (Unity +Z)."""
    arm_data = bpy.data.armatures.new("Armature")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent=None, connect=False):
        b = eb.new(name)
        b.head = Vector(head) * scale_h
        b.tail = Vector(tail) * scale_h
        if parent is not None:
            b.parent = parent
            b.use_connect = connect
        return b

    hips = add_bone("Hips", (0, 0, 0.44), (0, 0, 0.54))
    spine = add_bone("Spine", (0, 0, 0.54), (0, 0, 0.64), hips, True)
    chest = add_bone("Chest", (0, 0, 0.64), (0, 0, 0.74), spine, True)
    neck = add_bone("Neck", (0, 0, 0.74), (0, 0, 0.79), chest, True)
    add_bone("Head", (0, 0, 0.79), (0, 0, 1.00), neck, True)

    for side, s in (("Left", -1.0), ("Right", 1.0)):
        sh = add_bone(f"{side}Shoulder", (s * 0.06, 0, 0.71), (s * 0.14, 0, 0.71), chest, False)
        ua = add_bone(f"{side}UpperArm", (s * 0.14, 0, 0.71), (s * 0.28, 0, 0.60), sh, True)
        la = add_bone(f"{side}LowerArm", (s * 0.28, 0, 0.60), (s * 0.39, 0, 0.49), ua, True)
        add_bone(f"{side}Hand", (s * 0.39, 0, 0.49), (s * 0.44, 0, 0.45), la, True)

        ul = add_bone(f"{side}UpperLeg", (s * 0.09, 0, 0.44), (s * 0.09, 0, 0.23), hips, False)
        ll = add_bone(f"{side}LowerLeg", (s * 0.09, 0, 0.23), (s * 0.09, 0, 0.05), ul, True)
        add_bone(f"{side}Foot", (s * 0.09, 0, 0.05), (s * 0.09, -0.09, 0.0), ll, True)

    bpy.ops.object.mode_set(mode="OBJECT")
    return arm_obj


def add_part(prim_fn, name, loc, scale, mat, bone_name, arm_obj, rot=(0, 0, 0)):
    prim_fn(location=loc, rotation=rot)
    obj = bpy.context.active_object
    obj.name = name
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    obj.data.materials.append(mat)

    # Bind strictly to the target bone with 1.0 weight for crisp anime cel-shaded silhouette deformation
    vg = obj.vertex_groups.new(name=bone_name)
    vg.add([v.index for v in obj.data.vertices], 1.0, "REPLACE")
    return obj


def build_character_mesh(cfg, arm_obj, mats):
    h = cfg["height"]
    tw = cfg["torso_width"]
    hs = cfg["head_scale"]
    parts = []

    # Oversized 4.5-head semi-chibi head + hair cap
    parts.append(add_part(bpy.ops.mesh.primitive_uv_sphere_add, "HeadMesh", (0, 0, 0.87 * h), (0.145 * h * hs, 0.14 * h * hs, 0.145 * h * hs), mats["M_Skin"], "Head", arm_obj))
    parts.append(add_part(bpy.ops.mesh.primitive_uv_sphere_add, "HairMesh", (0, 0.015 * h, 0.905 * h), (0.16 * h * hs, 0.16 * h * hs, 0.14 * h * hs), mats["M_Hair"], "Head", arm_obj))

    if cfg["has_horns"]:
        for s in (-1, 1):
            parts.append(add_part(bpy.ops.mesh.primitive_cone_add, f"Horn_{s}", (s * 0.11 * h, 0.0, 1.02 * h), (0.03 * h, 0.03 * h, 0.10 * h), mats["M_Weapon"], "Head", arm_obj, rot=(0.2, s * 0.45, 0)))

    # Torso, chestplate, glowing mana core, oversized pauldrons
    parts.append(add_part(bpy.ops.mesh.primitive_cylinder_add, "TorsoMesh", (0, 0, 0.60 * h), (0.12 * h * tw, 0.095 * h, 0.15 * h), mats["M_Outfit"], "Chest", arm_obj))
    parts.append(add_part(bpy.ops.mesh.primitive_uv_sphere_add, "ManaCore", (0, -0.09 * h, 0.65 * h), (0.042 * h, 0.025 * h, 0.052 * h), mats["M_Emissive"], "Chest", arm_obj))

    for side, s in (("Left", -1.0), ("Right", 1.0)):
        parts.append(add_part(bpy.ops.mesh.primitive_uv_sphere_add, f"{side}Pauldron", (s * 0.155 * h * tw, 0, 0.71 * h), (0.075 * h * tw, 0.075 * h, 0.065 * h), mats["M_Outfit"], f"{side}Shoulder", arm_obj))
        parts.append(add_part(bpy.ops.mesh.primitive_cylinder_add, f"{side}UpperArmMesh", (s * 0.21 * h, 0, 0.655 * h), (0.042 * h, 0.042 * h, 0.095 * h), mats["M_Outfit"], f"{side}UpperArm", arm_obj, rot=(0, s * math.radians(48), 0)))
        parts.append(add_part(bpy.ops.mesh.primitive_cylinder_add, f"{side}LowerArmMesh", (s * 0.335 * h, 0, 0.545 * h), (0.036 * h, 0.036 * h, 0.09 * h), mats["M_Skin"], f"{side}LowerArm", arm_obj, rot=(0, s * math.radians(48), 0)))
        parts.append(add_part(bpy.ops.mesh.primitive_uv_sphere_add, f"{side}HandMesh", (s * 0.415 * h, 0, 0.47 * h), (0.038 * h, 0.038 * h, 0.038 * h), mats["M_Skin"], f"{side}Hand", arm_obj))

        parts.append(add_part(bpy.ops.mesh.primitive_cylinder_add, f"{side}UpperLegMesh", (s * 0.09 * h, 0, 0.335 * h), (0.052 * h, 0.052 * h, 0.11 * h), mats["M_Outfit"], f"{side}UpperLeg", arm_obj))
        parts.append(add_part(bpy.ops.mesh.primitive_cylinder_add, f"{side}LowerLegMesh", (s * 0.09 * h, 0, 0.14 * h), (0.046 * h, 0.046 * h, 0.095 * h), mats["M_Outfit"], f"{side}LowerLeg", arm_obj))
        parts.append(add_part(bpy.ops.mesh.primitive_cube_add, f"{side}FootMesh", (s * 0.09 * h, -0.03 * h, 0.025 * h), (0.048 * h, 0.075 * h, 0.025 * h), mats["M_Outfit"], f"{side}Foot", arm_obj))

    # Oversized Anime Rune Blade held in RightHand
    if cfg["has_weapon"]:
        wlen = cfg["weapon_len"]
        parts.append(add_part(bpy.ops.mesh.primitive_cube_add, "WeaponBlade", (0.43 * h, -0.18 * h, 0.47 * h + wlen * 0.38), (0.022 * h, 0.065 * h, wlen * 0.5), mats["M_Weapon"], "RightHand", arm_obj, rot=(math.radians(-18), 0, 0)))
        parts.append(add_part(bpy.ops.mesh.primitive_cube_add, "WeaponRuneCore", (0.43 * h, -0.18 * h, 0.47 * h + wlen * 0.18), (0.028 * h, 0.035 * h, wlen * 0.15), mats["M_Emissive"], "RightHand", arm_obj, rot=(math.radians(-18), 0, 0)))

    # Join all parts into one clean skinned mesh with all 5 standard toon material slots
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    mesh_obj = bpy.context.active_object
    mesh_obj.name = cfg["name"]

    # Ensure all 5 standard material slots exist in exact order
    existing_names = [m.name for m in mesh_obj.data.materials]
    for slot_name in ("M_Skin", "M_Outfit", "M_Hair", "M_Weapon", "M_Emissive"):
        if slot_name not in existing_names:
            mesh_obj.data.materials.append(mats[slot_name])

    for poly in mesh_obj.data.polygons:
        poly.use_smooth = True

    mesh_obj.parent = arm_obj
    mod = mesh_obj.modifiers.new(name="Armature", type="ARMATURE")
    mod.object = arm_obj
    return mesh_obj


def key_bone_rot(arm_obj, bone_name, frame, euler_deg):
    pb = arm_obj.pose.bones.get(bone_name)
    if pb is None:
        return
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = Euler((math.radians(euler_deg[0]), math.radians(euler_deg[1]), math.radians(euler_deg[2])), "XYZ")
    pb.keyframe_insert(data_path="rotation_euler", frame=frame)


def key_bone_loc(arm_obj, bone_name, frame, loc):
    pb = arm_obj.pose.bones.get(bone_name)
    if pb is None:
        return
    pb.location = Vector(loc)
    pb.keyframe_insert(data_path="location", frame=frame)


def clear_pose(arm_obj):
    for pb in arm_obj.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0, 0, 0)
        pb.scale = (1, 1, 1)


def create_all_actions(arm_obj, height):
    """Generates 6 full skeletal animation clips and pushes them onto NLA tracks for Unity FBX import."""
    bpy.context.view_layer.objects.active = arm_obj
    bpy.ops.object.mode_set(mode="POSE")
    arm_obj.animation_data_create()

    def build_action(name, frame_end, populate_fn):
        clear_pose(arm_obj)
        act = bpy.data.actions.new(name=name)
        arm_obj.animation_data.action = act
        populate_fn()
        track = arm_obj.animation_data.nla_tracks.new()
        track.name = name
        track.strips.new(name=name, start=1, action=act)
        arm_obj.animation_data.action = None
        return act

    # 1. Idle (60 frames @ 30fps = 2.0s smooth battle breathing loop)
    def anim_idle():
        for f, bob, chest_x, arm_z in ((1, 0.0, 0, 0), (30, -0.025 * height, 5, 6), (60, 0.0, 0, 0)):
            key_bone_loc(arm_obj, "Hips", f, (0, 0, bob))
            key_bone_rot(arm_obj, "Chest", f, (chest_x, 0, 0))
            key_bone_rot(arm_obj, "Head", f, (-chest_x * 0.6, 0, 0))
            key_bone_rot(arm_obj, "LeftUpperArm", f, (10, 0, -18 - arm_z))
            key_bone_rot(arm_obj, "RightUpperArm", f, (15, 0, 18 + arm_z))
            key_bone_rot(arm_obj, "RightLowerArm", f, (-25, 0, 0))

    # 2. Run (24 frames @ 30fps = 0.8s energetic anime sprint loop)
    def anim_run():
        frames = [
            (1, 0.03, 18, 42, -38, -28, 35, -35),
            (7, -0.03, 22, 0, 0, -10, 0, 0),
            (13, 0.03, 18, -38, 42, -10, -35, 35),
            (19, -0.03, 22, 0, 0, -28, 0, 0),
            (24, 0.03, 18, 42, -38, -28, 35, -35),
        ]
        for f, bob_r, lean, l_leg, r_leg, knee, l_arm, r_arm in frames:
            key_bone_loc(arm_obj, "Hips", f, (0, 0, bob_r * height))
            key_bone_rot(arm_obj, "Spine", f, (lean, 0, 0))
            key_bone_rot(arm_obj, "Head", f, (-lean * 0.5, 0, 0))
            key_bone_rot(arm_obj, "LeftUpperLeg", f, (l_leg, 0, 0))
            key_bone_rot(arm_obj, "RightUpperLeg", f, (r_leg, 0, 0))
            key_bone_rot(arm_obj, "LeftLowerLeg", f, (knee, 0, 0))
            key_bone_rot(arm_obj, "RightLowerLeg", f, (knee, 0, 0))
            key_bone_rot(arm_obj, "LeftUpperArm", f, (l_arm, 0, -15))
            key_bone_rot(arm_obj, "RightUpperArm", f, (r_arm, 0, 15))

    # 3. Dash (12 frames = 0.4s explosive anime lunge)
    def anim_dash():
        for f, lean, l_arm, r_arm, leg_x in ((1, 0, 0, 0, 0), (5, 42, -55, -60, -32), (12, 12, -10, -10, 0)):
            key_bone_rot(arm_obj, "Spine", f, (lean, 0, 0))
            key_bone_rot(arm_obj, "Head", f, (-lean * 0.6, 0, 0))
            key_bone_rot(arm_obj, "LeftUpperArm", f, (l_arm, 0, -22))
            key_bone_rot(arm_obj, "RightUpperArm", f, (r_arm, 0, 22))
            key_bone_rot(arm_obj, "LeftUpperLeg", f, (leg_x, 0, 0))
            key_bone_rot(arm_obj, "RightUpperLeg", f, (-leg_x * 0.6, 0, 0))

    # 4. Attack (18 frames = 0.6s wide anime crescent slash)
    def anim_attack():
        poses = [
            (1, 0, 0, 15, 0),
            (6, -32, -45, 55, -20),
            (11, 48, 85, -35, -55),
            (18, 0, 0, 15, 0),
        ]
        for f, chest_y, r_arm_x, r_arm_z, r_fore_x in poses:
            key_bone_rot(arm_obj, "Chest", f, (12, chest_y, 0))
            key_bone_rot(arm_obj, "RightUpperArm", f, (r_arm_x, 0, r_arm_z))
            key_bone_rot(arm_obj, "RightLowerArm", f, (r_fore_x, 0, 0))
            key_bone_rot(arm_obj, "LeftUpperArm", f, (-15, 0, -25))

    # 5. HitReact (12 frames = 0.4s knockback stagger)
    def anim_hit():
        for f, back, arms in ((1, 0, 0), (4, -28, 40), (12, 0, 0)):
            key_bone_rot(arm_obj, "Spine", f, (back, 0, 0))
            key_bone_rot(arm_obj, "Head", f, (back * 0.8, 0, 0))
            key_bone_rot(arm_obj, "LeftUpperArm", f, (-arms, 0, -30))
            key_bone_rot(arm_obj, "RightUpperArm", f, (-arms, 0, 30))

    # 6. Death (24 frames = 0.8s collapse)
    def anim_death():
        for f, drop, fall_x, arms in ((1, 0.0, 0, 0), (10, -0.18 * height, -35, 35), (24, -0.40 * height, -88, 65)):
            key_bone_loc(arm_obj, "Hips", f, (0, 0, drop))
            key_bone_rot(arm_obj, "Hips", f, (fall_x, 0, 0))
            key_bone_rot(arm_obj, "LeftUpperArm", f, (-arms, 0, -35))
            key_bone_rot(arm_obj, "RightUpperArm", f, (-arms, 0, 35))

    build_action("Idle", 60, anim_idle)
    build_action("Run", 24, anim_run)
    build_action("Dash", 12, anim_dash)
    build_action("Attack", 18, anim_attack)
    build_action("HitReact", 12, anim_hit)
    build_action("Death", 24, anim_death)

    bpy.ops.object.mode_set(mode="OBJECT")


def export_rigged_fbx(arm_obj, mesh_obj, out_path):
    os.makedirs(os.path.dirname(os.path.abspath(out_path)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    mesh_obj.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=out_path,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=False,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=True,
        bake_anim_use_all_actions=False,
        bake_anim_simplify_factor=0.0,
    )


def main():
    args = parse_args()
    results = []

    for cfg in CHARACTER_CONFIGS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.context.scene.render.fps = 30
        mats = create_materials(cfg)
        arm_obj = build_humanoid_armature(cfg["height"])
        mesh_obj = build_character_mesh(cfg, arm_obj, mats)
        create_all_actions(arm_obj, cfg["height"])

        out_fbx = os.path.join(args.out_dir, f"{cfg['name']}.fbx")
        export_rigged_fbx(arm_obj, mesh_obj, out_fbx)

        results.append({
            "name": cfg["name"],
            "height_m": cfg["height"],
            "bones": len(arm_obj.data.bones),
            "animations": [t.name for t in arm_obj.animation_data.nla_tracks],
            "fbx_bytes": os.path.getsize(out_fbx),
        })

    print("RIGGED_ANIME_CHARACTERS_REPORT:" + json.dumps(results, indent=2))


if __name__ == "__main__":
    main()
