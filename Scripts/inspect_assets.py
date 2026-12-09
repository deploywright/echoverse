import bpy
import os

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath(r"Assets\ThirdParty\Grab3D\Hiker\HikerRigged.glb"))
walk = bpy.data.actions.get("walk")
print("=== HIKER WALK FCURVES ===")
if walk:
    for fc in walk.fcurves:
        if any(k in fc.data_path for k in ["Hips", "UpLeg", "LeftLeg", "RightLeg", "Spine", "LeftArm", "LeftForeArm"]):
            vals = [round(fc.evaluate(f), 3) for f in (0, 6, 12, 18, 24)]
            print(" ", fc.data_path, fc.array_index, vals)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.abspath(r"Assets\Echoverse\Art\Immersive\Horse\EchoverseHorse.glb"))
hm = bpy.data.objects["Horse"]
uvs = hm.data.uv_layers[0].data
cols = hm.data.color_attributes["Color.002"].data
print("=== HORSE UV BOUNDS ===", min(u.uv.x for u in uvs), max(u.uv.x for u in uvs), min(u.uv.y for u in uvs), max(u.uv.y for u in uvs))
for vg_name in ["tail_2", "front_leg_foot_l", "back_leg_toe_l", "nose", "hips", "spine_5", "head"]:
    if vg_name not in hm.vertex_groups:
        continue
    vg = hm.vertex_groups[vg_name]
    pts = set(v.index for v in hm.data.vertices if any(g.group == vg.index and g.weight > 0.45 for g in v.groups))
    loop_cols = []
    loop_uvs = []
    for p in hm.data.polygons:
        for li in p.loop_indices:
            if hm.data.loops[li].vertex_index in pts:
                loop_cols.append(tuple(round(c, 2) for c in cols[li].color[:3]))
                loop_uvs.append(tuple(round(x, 2) for x in uvs[li].uv))
    print("  HORSE", vg_name, "cols=", sorted(list(set(loop_cols)))[:6], "uv=", sorted(list(set(loop_uvs)))[:4])
