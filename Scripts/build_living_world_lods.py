import os
import bpy

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
RAW_TREES = os.path.join(ROOT, "Temp", "RawLivingWorldTrees")
PH_MODELS = os.path.join(ROOT, "Assets", "ThirdParty", "PolyHaven", "Models")
EXT_NATURE = os.path.join(ROOT, "Assets", "Echoverse", "Art", "External", "Nature")
OUT_ROOT = os.path.join(ROOT, "Assets", "Echoverse", "Art", "LivingWorld", "LODs")
os.makedirs(OUT_ROOT, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def clamp_images(max_size=1024):
    for img in bpy.data.images:
        try:
            w, h = img.size[0], img.size[1]
            if w > max_size or h > max_size:
                scale = max_size / float(max(w, h))
                img.scale(max(1, int(w * scale)), max(1, int(h * scale)))
        except Exception:
            pass


def build_lods(src_path, spec_list, clamp_tex=1024):
    if not os.path.exists(src_path):
        print(f"[LivingWorldLOD] MISSING source: {src_path}", flush=True)
        return

    for spec in spec_list:
        out_path = os.path.join(OUT_ROOT, f"{spec['out_name']}.glb")
        if os.path.exists(out_path) and os.path.getsize(out_path) > 4096 and not spec.get("force", False):
            print(f"[LivingWorldLOD] Cached: {spec['out_name']}.glb", flush=True)
            continue

        clear_scene()
        if src_path.lower().endswith(".fbx"):
            bpy.ops.import_scene.fbx(filepath=src_path)
        else:
            bpy.ops.import_scene.gltf(filepath=src_path)

        clamp_images(clamp_tex)
        mesh_objs = sorted([o for o in bpy.data.objects if o.type == "MESH"], key=lambda o: o.name)
        if not mesh_objs:
            raise RuntimeError(f"No meshes in {src_path}")

        target_obj = None
        if spec.get("mesh_name"):
            for mo in mesh_objs:
                if mo.name == spec["mesh_name"]:
                    target_obj = mo
                    break
            if target_obj is None:
                raise RuntimeError(f"Mesh '{spec['mesh_name']}' not found in {src_path}: {[m.name for m in mesh_objs]}")
        elif spec.get("mesh_index") is not None:
            target_obj = mesh_objs[spec["mesh_index"]]
        else:
            if len(mesh_objs) > 1:
                bpy.ops.object.select_all(action="DESELECT")
                for mo in mesh_objs:
                    mo.select_set(True)
                bpy.context.view_layer.objects.active = mesh_objs[0]
                bpy.ops.object.join()
                target_obj = bpy.context.view_layer.objects.active
            else:
                target_obj = mesh_objs[0]

        bpy.ops.object.select_all(action="DESELECT")
        for obj in list(bpy.data.objects):
            if obj != target_obj:
                obj.select_set(True)
        bpy.ops.object.delete(use_global=False)

        bpy.context.view_layer.objects.active = target_obj
        target_obj.select_set(True)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

        verts = target_obj.data.vertices
        zs = [v.co.z for v in verts]
        min_z, max_z = min(zs), max(zs)
        height = max(0.01, max_z - min_z)
        target_h = spec.get("target_height", height)
        scale_factor = target_h / height

        cutoff_z = min_z + height * 0.12
        base_verts = [v.co for v in verts if v.co.z <= cutoff_z] or [v.co for v in verts]
        cx = sum(p.x for p in base_verts) / len(base_verts)
        cy = sum(p.y for p in base_verts) / len(base_verts)

        for v in verts:
            v.co.x = (v.co.x - cx) * scale_factor
            v.co.y = (v.co.y - cy) * scale_factor
            v.co.z = (v.co.z - min_z) * scale_factor
        target_obj.data.update()

        target_obj.data.calc_loop_triangles()
        orig_tris = len(target_obj.data.loop_triangles)

        root_empty = bpy.data.objects.new(spec["out_name"], None)
        bpy.context.collection.objects.link(root_empty)

        lod_summary = []
        # Chain LOD0 -> LOD1 -> LOD2 so massive multi-million tri source meshes are only decimated once!
        prev_obj = target_obj
        prev_tris = orig_tris
        for lod_idx, tgt_tris in enumerate(spec["lod_tris"]):
            dup = prev_obj.copy()
            dup.data = prev_obj.data.copy()
            dup.name = f"{spec['out_name']}_LOD{lod_idx}"
            dup.data.name = f"{spec['out_name']}_LOD{lod_idx}_Mesh"
            bpy.context.collection.objects.link(dup)

            ratio = min(1.0, max(0.001, tgt_tris / float(max(1, prev_tris))))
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
            cur_tris = len(dup.data.loop_triangles)
            lod_summary.append((dup.name, cur_tris))
            prev_obj = dup
            prev_tris = cur_tris

        bpy.data.objects.remove(target_obj, do_unlink=True)
        bpy.ops.outliner.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)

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
        print(f"[LivingWorldLOD] {spec['out_name']}.glb ({size_mb:.2f} MB) orig={orig_tris} -> {lod_summary}", flush=True)


def main():
    # 1. Fast Decimation First: Shrubs & Deadwood (Fixes 81.9M tri bottleneck!)
    build_lods(
        os.path.join(EXT_NATURE, "searsia_lucida", "searsia_lucida.gltf"),
        [{"mesh_name": "searsia_lucida_a_LOD0", "out_name": "Shrub_SearsiaLOD", "target_height": 1.35, "lod_tris": [2400, 850, 320]}],
    )
    build_lods(
        os.path.join(PH_MODELS, "shrub_01", "shrub_01.fbx"),
        [{"mesh_name": "shrub_01_a_LOD0", "out_name": "Shrub_ForestLOD", "target_height": 1.25, "lod_tris": [2200, 750, 260]}],
    )
    build_lods(
        os.path.join(PH_MODELS, "shrub_04", "shrub_04.gltf"),
        [{"mesh_name": "shrub_04", "out_name": "Shrub_LowLOD", "target_height": 1.65, "lod_tris": [2000, 700, 240]}],
    )
    build_lods(
        os.path.join(PH_MODELS, "dead_tree_trunk", "dead_tree_trunk.fbx"),
        [{"mesh_name": "dead_tree_trunk", "out_name": "DeadTrunk_A_LOD", "target_height": 1.25, "lod_tris": [2400, 850, 300]}],
    )
    build_lods(
        os.path.join(EXT_NATURE, "dead_tree_trunk_02", "dead_tree_trunk_02.gltf"),
        [{"mesh_name": "dead_tree_trunk_02", "out_name": "DeadTrunk_B_LOD", "target_height": 1.35, "lod_tris": [2400, 850, 300]}],
    )
    build_lods(
        os.path.join(EXT_NATURE, "tree_stump_01", "tree_stump_01.gltf"),
        [{"mesh_name": "tree_stump_01", "out_name": "TreeStump_A_LOD", "target_height": 1.35, "lod_tris": [1800, 620, 220]}],
    )
    build_lods(
        os.path.join(PH_MODELS, "tree_stump_02", "tree_stump_02.gltf"),
        [{"mesh_name": "tree_stump_02", "out_name": "TreeStump_B_LOD", "target_height": 1.35, "lod_tris": [1800, 620, 220]}],
    )

    # 2. Rugged Photogrammetry Cliffs
    build_lods(
        os.path.join(PH_MODELS, "coastal_cliff_01", "coastal_cliff_01.gltf"),
        [{"mesh_name": "coastal_cliff_01", "out_name": "Rock_GorgeWall_A", "target_height": 11.0, "lod_tris": [14000, 4800, 1600]}],
    )
    build_lods(
        os.path.join(PH_MODELS, "coastal_cliff_04", "coastal_cliff_04.gltf"),
        [{"mesh_name": "coastal_cliff_04", "out_name": "Rock_WaterfallCliff_A", "target_height": 12.0, "lod_tris": [16000, 5500, 1800]}],
    )

    # 3. Mature Trees (replacing juvenile saplings!)
    build_lods(
        os.path.join(RAW_TREES, "tree_small_02", "tree_small_02.gltf"),
        [{"mesh_name": "tree_small_02_LOD0", "out_name": "Tree_MatureValley_A", "target_height": 7.8, "lod_tris": [16000, 5500, 1900]}],
    )
    build_lods(
        os.path.join(RAW_TREES, "fir_tree_01", "fir_tree_01.gltf"),
        [
            {"mesh_name": "fir_tree_01_c_LOD0", "out_name": "Tree_MatureFir_C", "target_height": 15.0, "lod_tris": [16000, 5500, 1900]},
            {"mesh_name": "fir_tree_01_b_LOD0", "out_name": "Tree_MatureFir_B", "target_height": 16.5, "lod_tris": [18000, 6200, 2100]},
        ],
    )
    build_lods(
        os.path.join(RAW_TREES, "jacaranda_tree", "jacaranda_tree.gltf"),
        [{"mesh_name": "jacaranda_tree_LOD0", "out_name": "Tree_MatureBroadleaf_A", "target_height": 12.0, "lod_tris": [18000, 6200, 2100]}],
    )


if __name__ == "__main__":
    main()
