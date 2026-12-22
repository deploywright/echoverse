import os
import random
import math
import bpy
import bmesh
from mathutils import Vector, Euler

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC_GLTF = os.path.join(REPO, "Assets/ThirdParty/PolyHaven/Benchmark/fir_canopy_single/fir_canopy_single.gltf")
OUT_DIR = os.path.join(REPO, "Assets/Echoverse/Art/Professional/Trees")
os.makedirs(OUT_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def clean_stretched_bark_tris(obj, max_edge_m=0.65):
    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    to_del = []
    for f in bm.faces:
        for e in f.edges:
            if e.calc_length() > max_edge_m:
                to_del.append(f)
                break
    if to_del:
        bmesh.ops.delete(bm, geom=to_del, context="FACES")
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()


def build_variant(name, scale_xy, scale_z, seed):
    # LOD settings: (suffix, twig_keep_ratio, bark_decimate_ratio, twig_card_scale)
    # Balanced real-time poly budget (~45k / ~20k / ~8k tris) with scaled full-volume foliage cards
    lods = [
        ("LOD0", 0.24, 0.28, 1.85),
        ("LOD1", 0.11, 0.15, 2.25),
        ("LOD2", 0.045, 0.08, 2.75),
    ]
    for lod_name, twig_keep, bark_ratio, twig_scale in lods:
        clear_scene()
        bpy.ops.import_scene.gltf(filepath=SRC_GLTF)
        meshes = [o for o in bpy.data.objects if o.type == "MESH"]
        if not meshes:
            raise RuntimeError("No meshes imported from fir_canopy_single.gltf")

        bpy.ops.object.select_all(action="DESELECT")
        for o in meshes:
            o.select_set(True)
        bpy.context.view_layer.objects.active = meshes[0]
        if len(meshes) > 1:
            bpy.ops.object.join()
        src = bpy.context.view_layer.objects.active

        # Apply natural scale & organic bend per variant
        src.scale = (scale_xy, scale_xy, scale_z)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

        # Separate by material so bark & twigs process independently without corrupting UV islands
        bpy.ops.object.select_all(action="DESELECT")
        src.select_set(True)
        bpy.context.view_layer.objects.active = src
        bpy.ops.mesh.separate(type="MATERIAL")
        parts = [o for o in bpy.context.selected_objects if o.type == "MESH"]

        rng = random.Random(seed)
        kept_parts = []
        for p in parts:
            mat_name = (p.data.materials[0].name if p.data.materials else "").lower()
            bpy.ops.object.select_all(action="DESELECT")
            p.select_set(True)
            bpy.context.view_layer.objects.active = p

            if "twig" in mat_name:
                # Filter connected twig card islands cleanly while keeping rich foliage density
                bm = bmesh.new()
                bm.from_mesh(p.data)
                bm.verts.ensure_lookup_table()
                bm.faces.ensure_lookup_table()

                visited = set()
                islands = []
                for f in bm.faces:
                    if f.index in visited:
                        continue
                    stack = [f]
                    visited.add(f.index)
                    island = []
                    while stack:
                        cur = stack.pop()
                        island.append(cur)
                        for v in cur.verts:
                            for lf in v.link_faces:
                                if lf.index not in visited:
                                    visited.add(lf.index)
                                    stack.append(lf)
                    islands.append(island)

                del_faces = []
                for isl in islands:
                    if rng.random() > twig_keep:
                        del_faces.extend(isl)
                    elif twig_scale != 1.0:
                        verts_set = {v for f in isl for v in f.verts}
                        center = sum((v.co for v in verts_set), Vector((0, 0, 0))) / max(1, len(verts_set))
                        for v in verts_set:
                            v.co = center + (v.co - center) * twig_scale
                if del_faces:
                    bmesh.ops.delete(bm, geom=del_faces, context="FACES")
                bm.to_mesh(p.data)
                bm.free()
                p.data.update()
                clean_stretched_bark_tris(p, 0.65)
                kept_parts.append(p)
            else:
                # Bark / trunk / dead branches: gentle decimate + strip stretched spike triangles!
                if "bark" in mat_name or "dead" in mat_name:
                    dec = p.modifiers.new("BarkDecimate", "DECIMATE")
                    dec.ratio = bark_ratio
                    dec.use_collapse_triangulate = True
                    bpy.ops.object.modifier_apply(modifier=dec.name)
                    clean_stretched_bark_tris(p, 0.45)
                else:
                    dec = p.modifiers.new("TrunkDecimate", "DECIMATE")
                    dec.ratio = min(0.85, bark_ratio + 0.25)
                    dec.use_collapse_triangulate = True
                    bpy.ops.object.modifier_apply(modifier=dec.name)
                    clean_stretched_bark_tris(p, 0.55)
                kept_parts.append(p)

        bpy.ops.object.select_all(action="DESELECT")
        for p in kept_parts:
            p.select_set(True)
        bpy.context.view_layer.objects.active = kept_parts[0]
        if len(kept_parts) > 1:
            bpy.ops.object.join()
        final_obj = bpy.context.view_layer.objects.active
        final_obj.name = f"{name}_{lod_name}_Mesh"

        # Add subtle organic silhouette rotation for variant B
        if name.endswith("_B"):
            final_obj.rotation_euler = Euler((0.0, 0.0, 0.9), "XYZ")
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)

        tris = sum(max(1, len(poly.vertices) - 2) for poly in final_obj.data.polygons)
        out_glb = os.path.join(OUT_DIR, f"{name}_{lod_name}.glb")
        bpy.ops.export_scene.gltf(
            filepath=out_glb,
            export_format="GLB",
            use_selection=True,
            export_normals=True,
            export_texcoords=True,
            export_materials="PLACEHOLDER",
            export_apply=True,
        )
        print(f"[ProFir] Exported {out_glb}: tris={tris}")


def main():
    build_variant("Tree_ProFir_A", 1.00, 1.00, 42)
    build_variant("Tree_ProFir_B", 0.90, 1.12, 99)


if __name__ == "__main__":
    main()
