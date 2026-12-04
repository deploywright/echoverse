import os
import math
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
RAW_DIR = os.path.join(ROOT, "Temp", "RawPolyHavenTrees")
OUT_TREES = os.path.join(ROOT, "Assets", "Echoverse", "Art", "Immersive", "TreesLOD")
OUT_ROCKS = os.path.join(ROOT, "Assets", "Echoverse", "Art", "Immersive", "RocksLOD")
os.makedirs(OUT_TREES, exist_ok=True)
os.makedirs(OUT_ROCKS, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_multi_lod_asset(
    gltf_path,
    out_dir,
    asset_specs,
    clamp_tex_size=1024,
):
    """
    asset_specs: list of dicts:
      {
        "mesh_name": exact imported mesh object name (or None for single-mesh file),
        "out_name": output file base name,
        "target_height": desired height in meters (Y-up in Unity / Z-up in Blender),
        "lod_tris": [lod0_target_tris, lod1_target_tris, lod2_target_tris],
      }
    """
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=gltf_path)

    # Optionally resize oversized images in memory to keep runtime .glb lean
    for img in bpy.data.images:
        if img.size[0] > clamp_tex_size or img.size[1] > clamp_tex_size:
            w, h = img.size[0], img.size[1]
            scale = clamp_tex_size / float(max(w, h))
            img.scale(max(1, int(w * scale)), max(1, int(h * scale)))

    all_mesh_objs = [o for o in bpy.data.objects if o.type == "MESH"]
    print(f"[LODBuilder] Loaded {os.path.basename(gltf_path)}: {[o.name for o in all_mesh_objs]}")

    # Copy references so we don't mutate scene while processing siblings
    for spec in asset_specs:
        clear_scene()
        bpy.ops.import_scene.gltf(filepath=gltf_path)
        for img in bpy.data.images:
            if img.size[0] > clamp_tex_size or img.size[1] > clamp_tex_size:
                w, h = img.size[0], img.size[1]
                scale = clamp_tex_size / float(max(w, h))
                img.scale(max(1, int(w * scale)), max(1, int(h * scale)))

        mesh_objs = sorted([o for o in bpy.data.objects if o.type == "MESH"], key=lambda o: o.name)
        target_obj = None
        if "mesh_index" in spec and spec["mesh_index"] is not None:
            idx = spec["mesh_index"]
            if idx < 0 or idx >= len(mesh_objs):
                raise RuntimeError(f"mesh_index {idx} out of range for {gltf_path}: {[o.name for o in mesh_objs]}")
            target_obj = mesh_objs[idx]
        elif spec.get("mesh_name") is None:
            if len(mesh_objs) > 1:
                bpy.ops.object.select_all(action="DESELECT")
                for mo in mesh_objs:
                    mo.select_set(True)
                bpy.context.view_layer.objects.active = mesh_objs[0]
                bpy.ops.object.join()
                target_obj = bpy.context.view_layer.objects.active
            else:
                target_obj = mesh_objs[0]
        else:
            for mo in mesh_objs:
                if mo.name == spec["mesh_name"]:
                    target_obj = mo
                    break
            if target_obj is None:
                raise RuntimeError(f"Mesh '{spec['mesh_name']}' not found in {gltf_path}: {[o.name for o in mesh_objs]}")

        # Delete all other objects
        bpy.ops.object.select_all(action="DESELECT")
        for obj in list(bpy.data.objects):
            if obj != target_obj:
                obj.select_set(True)
        bpy.ops.object.delete(use_global=False)

        # Apply existing transforms so vertices are in world space
        bpy.context.view_layer.objects.active = target_obj
        target_obj.select_set(True)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        # Find trunk/base center using bottom 10% of Z vertices so tilted foliage doesn't shift trunk pivot
        verts = target_obj.data.vertices
        zs = [v.co.z for v in verts]
        min_z = min(zs)
        max_z = max(zs)
        height = max(0.01, max_z - min_z)
        cutoff_z = min_z + height * 0.10
        base_verts = [v.co for v in verts if v.co.z <= cutoff_z]
        if not base_verts:
            base_verts = [v.co for v in verts]
        cx = sum(p.x for p in base_verts) / len(base_verts)
        cy = sum(p.y for p in base_verts) / len(base_verts)

        scale_factor = spec["target_height"] / height
        for v in verts:
            v.co.x = (v.co.x - cx) * scale_factor
            v.co.y = (v.co.y - cy) * scale_factor
            v.co.z = (v.co.z - min_z) * scale_factor
        target_obj.data.update()

        target_obj.data.calc_loop_triangles()
        orig_tris = len(target_obj.data.loop_triangles)

        # Create clean parent empty
        root_empty = bpy.data.objects.new(spec["out_name"], None)
        bpy.context.collection.objects.link(root_empty)

        lod_objs = []
        for lod_idx, target_tris in enumerate(spec["lod_tris"]):
            dup = target_obj.copy()
            dup.data = target_obj.data.copy()
            dup.name = f"{spec['out_name']}_LOD{lod_idx}"
            dup.data.name = f"{spec['out_name']}_LOD{lod_idx}_Mesh"
            bpy.context.collection.objects.link(dup)

            ratio = min(1.0, max(0.004, target_tris / float(max(1, orig_tris))))
            if ratio < 0.98:
                bpy.ops.object.select_all(action="DESELECT")
                bpy.context.view_layer.objects.active = dup
                dup.select_set(True)
                mod = dup.modifiers.new(name="Decimate", type="DECIMATE")
                mod.decimate_type = "COLLAPSE"
                mod.ratio = ratio
                mod.use_collapse_triangulate = True
                bpy.ops.object.modifier_apply(modifier=mod.name)

            dup.parent = root_empty
            dup.data.calc_loop_triangles()
            final_tris = len(dup.data.loop_triangles)
            lod_objs.append((dup.name, final_tris))

        # Delete un-decimated source mesh
        bpy.data.objects.remove(target_obj, do_unlink=True)

        # Remove unused data blocks so exported .glb only embeds needed materials/textures
        bpy.ops.outliner.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)

        out_path = os.path.join(out_dir, f"{spec['out_name']}.glb")
        bpy.ops.export_scene.gltf(
            filepath=out_path,
            export_format="GLB",
            export_yup=True,
            export_apply=True,
            export_materials="EXPORT",
            export_texcoords=True,
            export_normals=True,
            export_image_format="AUTO",
        )
        size_mb = os.path.getsize(out_path) / (1024.0 * 1024.0)
        print(f"[LODBuilder] Exported {spec['out_name']}.glb ({size_mb:.2f} MB) orig={orig_tris} tris -> {lod_objs}")


def main():
    # 1. Fir Sapling Medium (tall alpine conifers: 3 variants)
    export_multi_lod_asset(
        os.path.join(RAW_DIR, "Trees", "fir_sapling_medium", "fir_sapling_medium.gltf"),
        OUT_TREES,
        [
            {"mesh_index": 0, "out_name": "Tree_ConiferTall_A", "target_height": 11.5, "lod_tris": [28000, 9500, 2800]},
            {"mesh_index": 1, "out_name": "Tree_ConiferTall_B", "target_height": 13.0, "lod_tris": [28000, 9500, 2800]},
            {"mesh_index": 2, "out_name": "Tree_ConiferTall_C", "target_height": 10.2, "lod_tris": [24000, 8000, 2400]},
        ],
    )

    # 2. Fir Sapling (mid-height alpine firs: 2 primary variants)
    export_multi_lod_asset(
        os.path.join(RAW_DIR, "Trees", "fir_sapling", "fir_sapling.gltf"),
        OUT_TREES,
        [
            {"mesh_index": 0, "out_name": "Tree_FirMid_A", "target_height": 5.8, "lod_tris": [14000, 4800, 1400]},
            {"mesh_index": 1, "out_name": "Tree_FirMid_B", "target_height": 6.4, "lod_tris": [14000, 4800, 1400]},
        ],
    )

    # 3. Pine Sapling Small (understory young pines: 2 variants)
    export_multi_lod_asset(
        os.path.join(RAW_DIR, "Trees", "pine_sapling_small", "pine_sapling_small.gltf"),
        OUT_TREES,
        [
            {"mesh_index": 0, "out_name": "Tree_PineYoung_A", "target_height": 4.2, "lod_tris": [11000, 3600, 1100]},
            {"mesh_index": 1, "out_name": "Tree_PineYoung_B", "target_height": 4.8, "lod_tris": [11000, 3600, 1100]},
        ],
    )

    # 4. Island Tree 01 & 02 (broadleaf valley trees near river/settlement/orchard)
    export_multi_lod_asset(
        os.path.join(RAW_DIR, "Trees", "island_tree_01", "island_tree_01.gltf"),
        OUT_TREES,
        [
            {"mesh_name": None, "out_name": "Tree_Broadleaf_A", "target_height": 8.8, "lod_tris": [26000, 8800, 2600]},
        ],
    )
    export_multi_lod_asset(
        os.path.join(RAW_DIR, "Trees", "island_tree_02", "island_tree_02.gltf"),
        OUT_TREES,
        [
            {"mesh_name": None, "out_name": "Tree_Broadleaf_B", "target_height": 7.6, "lod_tris": [24000, 8200, 2400]},
        ],
    )

    # 5. Wild Rooibos Bush (riparian & trail-edge shrub variants)
    export_multi_lod_asset(
        os.path.join(RAW_DIR, "Trees", "wild_rooibos_bush", "wild_rooibos_bush.gltf"),
        OUT_TREES,
        [
            {"mesh_index": 0, "out_name": "Shrub_Valley_A", "target_height": 1.35, "lod_tris": [3600, 1200, 420]},
            {"mesh_index": 1, "out_name": "Shrub_Valley_B", "target_height": 1.55, "lod_tris": [3600, 1200, 420]},
        ],
    )

    # 6. Coastal Cliff 02 (game-ready decimated photogrammetry cliff formation)
    export_multi_lod_asset(
        os.path.join(RAW_DIR, "Rocks", "coastal_cliff_02", "coastal_cliff_02.gltf"),
        OUT_ROCKS,
        [
            {"mesh_name": None, "out_name": "Rock_AlpineCliff_A", "target_height": 10.5, "lod_tris": [18000, 6200, 2000]},
        ],
    )


if __name__ == "__main__":
    main()
