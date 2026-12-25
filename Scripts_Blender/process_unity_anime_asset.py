#!/usr/bin/env python3
"""Headless Blender pipeline script for Japanese Isekai Anime Unity URP assets.

Normalizes AI-generated (.glb/.obj/.fbx) meshes into Unity-ready assets:
  - Normalizes height (1 Blender unit = 1 Unity meter; Hero default 1.7m)
  - Sets origin to feet (0, 0, 0) and aligns forward axis for Unity (+Z)
  - Applies Location, Rotation, and Scale transforms
  - Triangulates and decimates to game-ready triangle budgets
  - Packs textures (clamping to 2048px Hero / 1024px Monster/Prop)
  - Standardizes the 5 toon material slots:
      M_Skin, M_Outfit, M_Hair, M_Weapon, M_Emissive
  - Exports Unity-ready .fbx (FBX_SCALE_UNITS, -Z Forward, +Y Up, baked transform)
    and optional .glb backup.

Usage:
  blender --background --python Scripts_Blender/process_unity_anime_asset.py -- \
      --input Art_Raw/hero_raw.glb \
      --output GameProject/Assets/_Game/Art/Characters/Hero_ArcaneSpellblade.fbx \
      --asset-type hero
"""

import argparse
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

STANDARD_MATERIALS = [
    ("M_Skin", (0.98, 0.85, 0.78, 1.0), 0.0),
    ("M_Outfit", (0.16, 0.22, 0.42, 1.0), 0.0),
    ("M_Hair", (0.14, 0.16, 0.24, 1.0), 0.0),
    ("M_Weapon", (0.76, 0.80, 0.88, 1.0), 0.0),
    ("M_Emissive", (0.15, 0.85, 1.00, 1.0), 2.5),
]

ASSET_PRESETS = {
    "hero": {"height": 1.70, "tris": 12000, "max_tex": 2048},
    "monster": {"height": 1.50, "tris": 5000, "max_tex": 1024},
    "prop": {"height": 1.20, "tris": 1500, "max_tex": 1024},
}


def parse_args():
    argv = sys.argv
    if "--" in argv:
        argv = argv[argv.index("--") + 1 :]
    else:
        argv = []

    parser = argparse.ArgumentParser(
        description="Process anime 3D assets for Unity 6 URP."
    )
    parser.add_argument("--input", type=str, help="Input .glb/.gltf/.obj/.fbx path")
    parser.add_argument(
        "--output", type=str, required=True, help="Output Unity-ready .fbx path"
    )
    parser.add_argument(
        "--output-glb", type=str, default="", help="Optional .glb output path"
    )
    parser.add_argument(
        "--asset-type",
        choices=["hero", "monster", "prop"],
        default="hero",
        help="Asset budget preset (hero, monster, prop)",
    )
    parser.add_argument(
        "--target-height",
        type=float,
        default=None,
        help="Override target height in meters",
    )
    parser.add_argument(
        "--target-tris",
        type=int,
        default=None,
        help="Override target triangle budget",
    )
    parser.add_argument(
        "--rotate-z-deg",
        type=float,
        default=0.0,
        help="Optional Z rotation (degrees) before baking to align character forward to -Y (Unity +Z)",
    )
    parser.add_argument(
        "--generate-test-mesh",
        action="store_true",
        help="Generate a high-poly semi-chibi test mesh if --input is omitted",
    )
    return parser.parse_args(argv)


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def create_test_chibi_mesh():
    """Creates a subdivided procedural 4.5-head semi-chibi humanoid for pipeline testing."""
    parts = []

    # Oversized semi-chibi head (high poly to exercise decimation)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=0.42, location=(0, 0, 2.55))
    parts.append(bpy.context.active_object)

    # Torso
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=0.30, depth=0.90, location=(0, 0, 1.65))
    parts.append(bpy.context.active_object)

    # Left & Right Pauldrons (oversized fantasy silhouette)
    for sign in (-1, 1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.22, location=(sign * 0.44, 0, 1.98))
        parts.append(bpy.context.active_object)

    # Arms (A-pose)
    for sign in (-1, 1):
        bpy.ops.mesh.primitive_cylinder_add(
            vertices=32,
            radius=0.10,
            depth=0.75,
            location=(sign * 0.62, 0, 1.62),
            rotation=(0, sign * math.radians(35), 0),
        )
        parts.append(bpy.context.active_object)

    # Legs
    for sign in (-1, 1):
        bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=0.12, depth=0.95, location=(sign * 0.16, 0, 0.72))
        parts.append(bpy.context.active_object)

    # Oversized Rune Blade at side
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.95, -0.15, 1.35))
    blade = bpy.context.active_object
    blade.scale = (0.06, 0.18, 1.45)
    parts.append(blade)

    # Subdivide so initial tri-count exceeds hero budget (~12k) and exercises decimation
    for obj in parts:
        sub = obj.modifiers.new(name="Subsurf", type="SUBSURF")
        sub.levels = 2
        sub.render_levels = 2
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=sub.name)

    return parts


def import_asset(filepath):
    ext = os.path.splitext(filepath)[1].lower()
    if ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=filepath)
    elif ext == ".obj":
        if hasattr(bpy.ops.wm, "obj_import"):
            bpy.ops.wm.obj_import(filepath=filepath)
        else:
            bpy.ops.import_scene.obj(filepath=filepath)
    elif ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=filepath)
    else:
        raise ValueError(f"Unsupported input format: {ext}")

    meshes = [obj for obj in bpy.context.scene.objects if obj.type == "MESH"]
    if not meshes:
        raise RuntimeError(f"No mesh objects found in {filepath}")
    return meshes


def join_and_clean_meshes(meshes, name="AnimeAsset"):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()
    main_obj = bpy.context.active_object
    main_obj.name = name

    # Remove non-mesh helper objects (cameras, lights, empties)
    for obj in list(bpy.context.scene.objects):
        if obj != main_obj:
            bpy.data.objects.remove(obj, do_unlink=True)

    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return main_obj


def compute_world_bounds(obj):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    eval_obj = obj.evaluated_get(depsgraph)
    mesh = eval_obj.to_mesh()
    try:
        if not mesh.vertices:
            raise RuntimeError("Mesh has zero vertices.")
        coords = [obj.matrix_world @ v.co for v in mesh.vertices]
        min_v = Vector((min(c.x for c in coords), min(c.y for c in coords), min(c.z for c in coords)))
        max_v = Vector((max(c.x for c in coords), max(c.y for c in coords), max(c.z for c in coords)))
        return min_v, max_v
    finally:
        eval_obj.to_mesh_clear()


def normalize_transform(obj, target_height, rotate_z_deg=0.0):
    if abs(rotate_z_deg) > 1e-4:
        obj.rotation_euler[2] += math.radians(rotate_z_deg)
        bpy.context.view_layer.update()
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

    min_v, max_v = compute_world_bounds(obj)
    current_height = max_v.z - min_v.z
    if current_height <= 1e-5:
        raise RuntimeError("Mesh height is zero; cannot normalize.")

    scale_factor = target_height / current_height
    obj.scale = (scale_factor, scale_factor, scale_factor)
    bpy.context.view_layer.update()
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)

    # Recompute bounds after scaling and place feet center at world (0, 0, 0)
    min_v, max_v = compute_world_bounds(obj)
    center_x = 0.5 * (min_v.x + max_v.x)
    center_y = 0.5 * (min_v.y + max_v.y)
    obj.location = Vector((-center_x, -center_y, -min_v.z))
    bpy.context.view_layer.update()
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    # Ensure origin is explicitly at world (0, 0, 0)
    bpy.context.scene.cursor.location = (0.0, 0.0, 0.0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")


def count_triangles(obj):
    mesh = obj.data
    mesh.calc_loop_triangles()
    return len(mesh.loop_triangles)


def triangulate_and_decimate(obj, target_tris):
    bpy.context.view_layer.objects.active = obj

    # Clean doubles and triangulate
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(obj.data)
    bm.free()

    initial_tris = count_triangles(obj)
    if initial_tris > target_tris:
        ratio = max(0.05, min(1.0, float(target_tris) / float(initial_tris)))
        dec = obj.modifiers.new(name="AnimeDecimate", type="DECIMATE")
        dec.decimate_type = "COLLAPSE"
        dec.ratio = ratio
        dec.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=dec.name)

    # Ensure final triangulation after decimation
    tri = obj.modifiers.new(name="FinalTriangulate", type="TRIANGULATE")
    bpy.ops.object.modifier_apply(modifier=tri.name)

    # Smooth shading with sharp-edge readability
    for poly in obj.data.polygons:
        poly.use_smooth = True
    if hasattr(obj.data, "use_auto_smooth"):
        obj.data.use_auto_smooth = True
        obj.data.auto_smooth_angle = math.radians(40.0)

    return initial_tris, count_triangles(obj)


def clamp_and_pack_textures(max_size):
    for img in bpy.data.images:
        if img.size[0] > max_size or img.size[1] > max_size:
            scale = max_size / float(max(img.size[0], img.size[1]))
            new_w = max(1, int(img.size[0] * scale))
            new_h = max(1, int(img.size[1] * scale))
            img.scale(new_w, new_h)
    try:
        bpy.ops.file.pack_all()
    except RuntimeError:
        pass


def assign_standard_toon_materials(obj):
    """Assigns the 5 standard toon material slots expected by Unity AnimeModelPostprocessor."""
    # Preserve first existing image texture if any was imported
    imported_image = None
    for mat in obj.data.materials:
        if mat and mat.use_nodes:
            for node in mat.node_tree.nodes:
                if node.type == "TEX_IMAGE" and node.image is not None:
                    imported_image = node.image
                    break
        if imported_image:
            break

    obj.data.materials.clear()

    for idx, (mat_name, base_color, emission_strength) in enumerate(STANDARD_MATERIALS):
        mat = bpy.data.materials.get(mat_name)
        if mat is None:
            mat = bpy.data.materials.new(name=mat_name)
        mat.use_nodes = True
        nodes = mat.node_tree.nodes
        links = mat.node_tree.links
        nodes.clear()

        out_node = nodes.new(type="ShaderNodeOutputMaterial")
        bsdf = nodes.new(type="ShaderNodeBsdfPrincipled")
        bsdf.inputs["Base Color"].default_value = base_color
        bsdf.inputs["Roughness"].default_value = 0.85

        if emission_strength > 0.0:
            if "Emission Color" in bsdf.inputs:
                bsdf.inputs["Emission Color"].default_value = base_color
            if "Emission Strength" in bsdf.inputs:
                bsdf.inputs["Emission Strength"].default_value = emission_strength

        if idx == 1 and imported_image is not None:
            tex = nodes.new(type="ShaderNodeTexImage")
            tex.image = imported_image
            links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

        links.new(bsdf.outputs["BSDF"], out_node.inputs["Surface"])
        obj.data.materials.append(mat)

    # Assign faces to M_Outfit (slot 1) by default if unassigned
    for poly in obj.data.polygons:
        if poly.material_index < 0 or poly.material_index >= len(STANDARD_MATERIALS):
            poly.material_index = 1


def export_unity_fbx(obj, output_fbx, output_glb=""):
    os.makedirs(os.path.dirname(os.path.abspath(output_fbx)), exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    bpy.ops.export_scene.fbx(
        filepath=output_fbx,
        use_selection=True,
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        object_types={"MESH", "ARMATURE"},
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        path_mode="COPY",
        embed_textures=True,
    )

    if output_glb:
        os.makedirs(os.path.dirname(os.path.abspath(output_glb)), exist_ok=True)
        bpy.ops.export_scene.gltf(
            filepath=output_glb,
            export_format="GLB",
            use_selection=True,
            export_yup=True,
        )


def main():
    args = parse_args()
    preset = ASSET_PRESETS[args.asset_type]
    target_height = args.target_height if args.target_height is not None else preset["height"]
    target_tris = args.target_tris if args.target_tris is not None else preset["tris"]
    max_tex = preset["max_tex"]

    reset_scene()

    if args.input:
        meshes = import_asset(args.input)
        asset_name = os.path.splitext(os.path.basename(args.output))[0]
    elif args.generate_test_mesh:
        meshes = create_test_chibi_mesh()
        asset_name = os.path.splitext(os.path.basename(args.output))[0]
    else:
        raise ValueError("Provide --input <path> or pass --generate-test-mesh.")

    main_obj = join_and_clean_meshes(meshes, name=asset_name)
    normalize_transform(main_obj, target_height=target_height, rotate_z_deg=args.rotate_z_deg)
    initial_tris, final_tris = triangulate_and_decimate(main_obj, target_tris=target_tris)
    clamp_and_pack_textures(max_size=max_tex)
    assign_standard_toon_materials(main_obj)
    export_unity_fbx(main_obj, args.output, args.output_glb)

    min_v, max_v = compute_world_bounds(main_obj)
    report = {
        "asset_name": asset_name,
        "asset_type": args.asset_type,
        "initial_tris": initial_tris,
        "final_tris": final_tris,
        "target_tris": target_tris,
        "dimensions_m": {
            "x": round(max_v.x - min_v.x, 4),
            "y": round(max_v.y - min_v.y, 4),
            "z_height": round(max_v.z - min_v.z, 4),
        },
        "bounds_min_z": round(min_v.z, 5),
        "origin": [round(v, 5) for v in main_obj.location],
        "material_slots": [m.name for m in main_obj.data.materials],
        "output_fbx": os.path.abspath(args.output),
        "output_glb": os.path.abspath(args.output_glb) if args.output_glb else "",
    }
    print("UNITY_ANIME_ASSET_REPORT:" + json.dumps(report, indent=2))

    # Validation assertions
    assert abs(report["dimensions_m"]["z_height"] - target_height) < 0.02, "Height normalization mismatch"
    assert abs(report["bounds_min_z"]) < 0.01, "Feet origin is not at Z=0"
    assert final_tris <= int(target_tris * 1.05), f"Triangle budget exceeded: {final_tris} > {target_tris}"
    assert report["material_slots"] == [m[0] for m in STANDARD_MATERIALS], "Material slots mismatch"


if __name__ == "__main__":
    main()
