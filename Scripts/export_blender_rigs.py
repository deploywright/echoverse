import bpy, os, math

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
EXT = os.path.join(ROOT, "Assets", "Echoverse", "Art", "Immersive")

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def remove_icospheres():
    for o in list(bpy.data.objects):
        if o.name.startswith("Icosphere") or o.name == "Cube":
            bpy.data.objects.remove(o, do_unlink=True)

def export_ranger_fbx():
    clear_scene()
    src = os.path.join(EXT, "Characters", "Male_Ranger.gltf")
    bpy.ops.import_scene.gltf(filepath=src)
    remove_icospheres()
    out = os.path.join(EXT, "Characters", "EchoverseRanger.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=False,
        apply_scale_options='FBX_SCALE_UNITS',
        object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False,
        bake_anim=False,
        path_mode='COPY',
        embed_textures=True
    )
    print("[Blender] Exported EchoverseRanger.fbx")

def export_soldier_anims_fbx():
    clear_scene()
    src = os.path.join(EXT, "Characters", "Soldier.glb")
    bpy.ops.import_scene.gltf(filepath=src)
    remove_icospheres()

    # Keep only Idle, Walk, Run, TPose; remove visor mesh if unwanted or leave base rig cleanly
    arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    if arm:
        bpy.context.view_layer.objects.active = arm
        # Create a clean seated horseback riding Action derived from TPose/Idle pose
        tpose = bpy.data.actions.get("TPose") or bpy.data.actions.get("Idle")
        if tpose:
            for clip_name, lean_deg, sway_deg in [("Mount_Idle", 6.0, 1.5), ("Mount_Ride", 14.0, 5.5)]:
                act = bpy.data.actions.new(name=clip_name)
                arm.animation_data_create().action = act
                bpy.ops.object.mode_set(mode='POSE')
                for pb in arm.pose.bones:
                    pb.rotation_mode = 'XYZ'
                    pb.rotation_euler = (0.0, 0.0, 0.0)
                    pb.location = (0.0, 0.0, 0.0)

                def set_bone(substr, rx, ry, rz):
                    for pb in arm.pose.bones:
                        if substr.lower() in pb.name.lower():
                            pb.rotation_mode = 'XYZ'
                            pb.rotation_euler = (math.radians(rx), math.radians(ry), math.radians(rz))

                # Bend hips/thighs forward + out to straddle horse saddle naturally
                set_bone("LeftUpLeg", -62, 0, -24)
                set_bone("RightUpLeg", -62, 0, 24)
                set_bone("LeftLeg", 68, 0, 0)
                set_bone("RightLeg", 68, 0, 0)
                set_bone("LeftFoot", -12, 0, 0)
                set_bone("RightFoot", -12, 0, 0)
                # Slightly arched torso & arms forward holding reins
                set_bone("Spine1", lean_deg, 0, 0)
                set_bone("LeftArm", 32, 12, -52)
                set_bone("RightArm", 32, -12, 52)
                set_bone("LeftForeArm", 0, -48, 0)
                set_bone("RightForeArm", 0, 48, 0)

                for f in [1, 16, 31]:
                    bpy.context.scene.frame_set(f)
                    if f == 16:
                        set_bone("Spine1", lean_deg + sway_deg, 0, 0)
                    else:
                        set_bone("Spine1", lean_deg, 0, 0)
                    for pb in arm.pose.bones:
                        pb.keyframe_insert(data_path="rotation_euler", frame=f)

                bpy.ops.object.mode_set(mode='OBJECT')
                track = arm.animation_data.nla_tracks.new()
                track.name = clip_name
                track.strips.new(clip_name, 1, act)

    out = os.path.join(EXT, "Characters", "SoldierLocomotion.fbx")
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=False,
        apply_scale_options='FBX_SCALE_UNITS',
        object_types={'ARMATURE', 'MESH'},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        path_mode='COPY',
        embed_textures=True
    )
    print("[Blender] Exported SoldierLocomotion.fbx with Mount clips")

def export_horse_and_saddle_glbs():
    # 1. Clean Horse GLB with warm Bay Chestnut horsehide PBR coat & all 14 skeletal actions
    clear_scene()
    src = os.path.join(EXT, "Horse", "M2M_Horse.glb")
    bpy.ops.import_scene.gltf(filepath=src)
    remove_icospheres()

    coat_mat = bpy.data.materials.new(name="Mat_BayHorseCoat")
    coat_mat.use_nodes = True
    bsdf = coat_mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.18, 0.075, 0.032, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.68
        bsdf.inputs["Metallic"].default_value = 0.0

    for obj in bpy.data.objects:
        if obj.type == 'MESH':
            obj.data.materials.clear()
            obj.data.materials.append(coat_mat)

    out_h = os.path.join(EXT, "Horse", "EchoverseHorse.glb")
    bpy.ops.export_scene.gltf(
        filepath=out_h,
        export_format="GLB",
        use_visible=True,
        export_apply=False,
        export_animations=True,
        export_animation_mode='ACTIONS',
        export_yup=True
    )
    print("[Blender] Exported EchoverseHorse.glb")

    # 2. Clean Saddle GLB with oiled dark leather + brass hardware PBR
    clear_scene()
    src_s = os.path.join(EXT, "Horse", "Saddle_Simple.glb")
    bpy.ops.import_scene.gltf(filepath=src_s)
    remove_icospheres()

    leather = bpy.data.materials.new(name="Mat_SaddleLeather")
    leather.use_nodes = True
    bsdf_l = leather.node_tree.nodes.get("Principled BSDF")
    if bsdf_l:
        bsdf_l.inputs["Base Color"].default_value = (0.09, 0.042, 0.018, 1.0)
        bsdf_l.inputs["Roughness"].default_value = 0.54
        bsdf_l.inputs["Metallic"].default_value = 0.04

    iron = bpy.data.materials.new(name="Mat_StirrupIron")
    iron.use_nodes = True
    bsdf_i = iron.node_tree.nodes.get("Principled BSDF")
    if bsdf_i:
        bsdf_i.inputs["Base Color"].default_value = (0.28, 0.28, 0.30, 1.0)
        bsdf_i.inputs["Roughness"].default_value = 0.32
        bsdf_i.inputs["Metallic"].default_value = 0.85

    for obj in bpy.data.objects:
        if obj.type == 'MESH':
            obj.data.materials.clear()
            obj.data.materials.append(iron if "Stirrup" in obj.name else leather)

    out_s = os.path.join(EXT, "Horse", "EchoverseSaddle.glb")
    bpy.ops.export_scene.gltf(filepath=out_s, export_format="GLB", use_visible=True, export_yup=True)
    print("[Blender] Exported EchoverseSaddle.glb")

if __name__ == "__main__":
    export_ranger_fbx()
    export_soldier_anims_fbx()
    export_horse_and_saddle_glbs()
