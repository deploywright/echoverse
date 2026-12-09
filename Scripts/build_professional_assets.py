import os
import sys
import math
import random
from collections import deque
import bpy
import bmesh
import numpy as np
from mathutils import Euler, Matrix, Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
PRO_CHAR_DIR = os.path.join(REPO, "Assets", "Echoverse", "Art", "Professional", "Characters")
PRO_CHAR_TEX = os.path.join(PRO_CHAR_DIR, "Textures")
PRO_PROP_DIR = os.path.join(REPO, "Assets", "Echoverse", "Art", "Professional", "Props")
PRO_TREE_DIR = os.path.join(REPO, "Assets", "Echoverse", "Art", "Professional", "Trees")

for d in (PRO_CHAR_DIR, PRO_CHAR_TEX, PRO_PROP_DIR, PRO_TREE_DIR):
    os.makedirs(d, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_glb(filepath, selected_only=True, export_anims=False):
    bpy.ops.export_scene.gltf(
        filepath=filepath,
        export_format="GLB",
        use_selection=selected_only,
        export_apply=False,
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
        export_animations=export_anims,
        export_nla_strips=export_anims,
        export_nla_strips_merged_animation_name="",
        export_yup=True,
    )


# ---------------------------------------------------------------------------
# 1. HIKER RIGGED CHARACTER -> EchoverseHiker.glb (LOD0 + 10 Actions)
# ---------------------------------------------------------------------------
def build_hiker():
    src = os.path.join(REPO, "Assets", "ThirdParty", "Grab3D", "Hiker", "HikerRigged.glb")
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=src)

    # Save embedded 2K textures next to asset & unpack glTF MRO channels into Roughness / AO PNGs
    for img in list(bpy.data.images):
        lname = img.name.lower()
        if "rig_basecolor" in lname:
            out_p = os.path.join(PRO_CHAR_TEX, "T_Hiker_BaseColor.png")
            img.filepath_raw = out_p
            img.file_format = "PNG"
            img.save()
            print(f"[Hiker] Saved texture {out_p} ({img.size[0]}x{img.size[1]})")
        elif "rig_normal" in lname:
            out_p = os.path.join(PRO_CHAR_TEX, "T_Hiker_Normal.png")
            img.filepath_raw = out_p
            img.file_format = "PNG"
            img.save()
            print(f"[Hiker] Saved texture {out_p} ({img.size[0]}x{img.size[1]})")
        elif "rig_metallic-rig_roughness" in lname:
            w, h = img.size[0], img.size[1]
            arr = np.array(img.pixels[:], dtype=np.float32).reshape((h, w, 4))
            # glTF MetallicRoughnessOcclusion: R=AO, G=Roughness, B=Metallic
            for chan_name, chan_idx in (("T_Hiker_AO", 0), ("T_Hiker_Roughness", 1)):
                out_img = bpy.data.images.new(chan_name, width=w, height=h, alpha=False)
                out_img.colorspace_settings.name = "Non-Color"
                rgba = np.ones((h, w, 4), dtype=np.float32)
                val = arr[:, :, chan_idx]
                rgba[:, :, 0] = val
                rgba[:, :, 1] = val
                rgba[:, :, 2] = val
                out_img.pixels.foreach_set(rgba.ravel())
                out_p = os.path.join(PRO_CHAR_TEX, f"{chan_name}.png")
                out_img.filepath_raw = out_p
                out_img.file_format = "PNG"
                out_img.save()
                print(f"[Hiker] Saved channel texture {out_p} ({w}x{h})")

    # Remove helper Icosphere if present
    for o in list(bpy.data.objects):
        if "icosphere" in o.name.lower():
            bpy.data.objects.remove(o, do_unlink=True)

    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body = next(o for o in bpy.data.objects if o.type == "MESH")
    body.name = "Hiker_Body"

    # Decimate high-poly char1 (~300k -> ~28k tris) preserving skin weights and UVMap
    bpy.context.view_layer.objects.active = body
    body.select_set(True)
    dec = body.modifiers.new("HikerDecimate", "DECIMATE")
    dec.decimate_type = "COLLAPSE"
    dec.ratio = 0.095
    dec.use_collapse_triangulate = True
    # Move Decimate ABOVE Armature so skinning stays intact
    bpy.ops.object.modifier_move_to_index(modifier=dec.name, index=0)
    bpy.ops.object.modifier_apply(modifier=dec.name)
    for p in body.data.polygons:
        p.use_smooth = True
    tris = sum(max(1, len(p.vertices) - 2) for p in body.data.polygons)
    print(f"[Hiker] Decimated mesh tris={tris}, vgroups={len(body.vertex_groups)}")

    # Use uniform QUATERNION rotation mode across all bones (matches Walk & Run mocap curves cleanly)
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"

    def set_rest_pose():
        for pb in arm.pose.bones:
            pb.location = (0.0, 0.0, 0.0)
            pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
            pb.scale = (1.0, 1.0, 1.0)

    def make_pose_action(name, frame_end, key_fn):
        act = bpy.data.actions.new(name=name)
        arm.animation_data_create()
        arm.animation_data.action = act
        set_rest_pose()
        frames = sorted(set([0, frame_end // 4, frame_end // 2, (3 * frame_end) // 4, frame_end]))
        for f in frames:
            t = f / float(frame_end) if frame_end > 0 else 0.0
            set_rest_pose()
            pose_dict = key_fn(t)
            for bname, vals in pose_dict.items():
                if bname not in arm.pose.bones:
                    continue
                pb = arm.pose.bones[bname]
                if "loc" in vals:
                    pb.location = vals["loc"]
                    pb.keyframe_insert("location", frame=f)
                if "rot_deg" in vals:
                    rx, ry, rz = vals["rot_deg"]
                    pb.rotation_quaternion = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_quaternion()
                    pb.keyframe_insert("rotation_quaternion", frame=f)
        for fc in act.fcurves:
            for kp in fc.keyframe_points:
                kp.interpolation = "BEZIER"
        return act

    # Note local bone conventions verified on HikerRigged:
    # Hips: loc=(left_cm, up_cm, fwd_cm) -> location.y = -38 lowers hips -0.38m downward!
    # UpLeg: -X swings thigh FORWARD, -/+Z abducts outward (-10 on L / +10 on R)
    # Leg: +X bends knee BACK
    # Arm: +X swings arm FORWARD, -/+Z shifts elbow slightly inward/outward; ForeArm: +X bends elbow up
    def idle_fn(t):
        s = math.sin(t * 2.0 * math.pi)
        return {
            "Hips": {"loc": (0.0, 0.5 * s, 0.0), "rot_deg": (0.0, 1.5 * s, 0.0)},
            "Spine02": {"rot_deg": (1.0, 0.0, 0.0)},
            "Spine01": {"rot_deg": (1.2 + 0.8 * s, 0.0, 0.0)},
            "Spine": {"rot_deg": (-1.5 * s, 0.0, 0.0)},
            "LeftArm": {"rot_deg": (6.0 + 1.5 * s, 0.0, -4.0)},
            "RightArm": {"rot_deg": (6.0 - 1.5 * s, 0.0, 4.0)},
            "LeftForeArm": {"rot_deg": (12.0, 0.0, 0.0)},
            "RightForeArm": {"rot_deg": (12.0, 0.0, 0.0)},
            "LeftUpLeg": {"rot_deg": (-2.0, 0.0, -2.0)},
            "RightUpLeg": {"rot_deg": (-2.0, 0.0, 2.0)},
            "LeftLeg": {"rot_deg": (4.0, 0.0, 0.0)},
            "RightLeg": {"rot_deg": (4.0, 0.0, 0.0)},
        }

    def crouch_idle_fn(t):
        s = math.sin(t * 2.0 * math.pi)
        return {
            "Hips": {"loc": (0.0, -34.0 + 0.8 * s, -4.0), "rot_deg": (-12.0, 0.0, 0.0)},
            "Spine02": {"rot_deg": (14.0, 0.0, 0.0)},
            "Spine01": {"rot_deg": (10.0 + 1.2 * s, 0.0, 0.0)},
            "Spine": {"rot_deg": (8.0, 0.0, 0.0)},
            "Head": {"rot_deg": (-16.0, 0.0, 0.0)},
            "LeftUpLeg": {"rot_deg": (-68.0, 0.0, -6.0)},
            "RightUpLeg": {"rot_deg": (-64.0, 0.0, 6.0)},
            "LeftLeg": {"rot_deg": (88.0, 0.0, 0.0)},
            "RightLeg": {"rot_deg": (84.0, 0.0, 0.0)},
            "LeftFoot": {"rot_deg": (-18.0, 0.0, 0.0)},
            "RightFoot": {"rot_deg": (-18.0, 0.0, 0.0)},
            "LeftArm": {"rot_deg": (18.0, 0.0, -8.0)},
            "RightArm": {"rot_deg": (18.0, 0.0, 8.0)},
            "LeftForeArm": {"rot_deg": (38.0, 0.0, 0.0)},
            "RightForeArm": {"rot_deg": (38.0, 0.0, 0.0)},
        }

    def crouch_walk_fn(t):
        s = math.sin(t * 2.0 * math.pi)
        c = math.cos(t * 2.0 * math.pi)
        return {
            "Hips": {"loc": (1.5 * c, -33.0 + 2.0 * abs(c), -4.0), "rot_deg": (-14.0, 4.0 * s, 2.5 * c)},
            "Spine02": {"rot_deg": (15.0, -3.0 * s, 0.0)},
            "Spine01": {"rot_deg": (12.0, 0.0, 0.0)},
            "Head": {"rot_deg": (-14.0, 0.0, 0.0)},
            "LeftUpLeg": {"rot_deg": (-66.0 - 18.0 * s, 0.0, -6.0)},
            "RightUpLeg": {"rot_deg": (-66.0 + 18.0 * s, 0.0, 6.0)},
            "LeftLeg": {"rot_deg": (86.0 + 18.0 * max(0.0, s), 0.0, 0.0)},
            "RightLeg": {"rot_deg": (86.0 + 18.0 * max(0.0, -s), 0.0, 0.0)},
            "LeftFoot": {"rot_deg": (-16.0 - 10.0 * s, 0.0, 0.0)},
            "RightFoot": {"rot_deg": (-16.0 + 10.0 * s, 0.0, 0.0)},
            "LeftArm": {"rot_deg": (16.0 + 16.0 * s, 0.0, -8.0)},
            "RightArm": {"rot_deg": (16.0 - 16.0 * s, 0.0, 8.0)},
            "LeftForeArm": {"rot_deg": (42.0, 0.0, 0.0)},
            "RightForeArm": {"rot_deg": (42.0, 0.0, 0.0)},
        }

    def jump_fn(t):
        s = math.sin(t * 2.0 * math.pi)
        return {
            "Hips": {"loc": (0.0, 8.0 + 4.0 * abs(s), 0.0), "rot_deg": (-6.0, 0.0, 0.0)},
            "Spine02": {"rot_deg": (8.0, 0.0, 0.0)},
            "Spine": {"rot_deg": (6.0, 0.0, 0.0)},
            "LeftUpLeg": {"rot_deg": (-52.0, 0.0, -5.0)},
            "RightUpLeg": {"rot_deg": (-18.0, 0.0, 5.0)},
            "LeftLeg": {"rot_deg": (72.0, 0.0, 0.0)},
            "RightLeg": {"rot_deg": (32.0, 0.0, 0.0)},
            "LeftArm": {"rot_deg": (34.0 + 8.0 * s, 0.0, -18.0)},
            "RightArm": {"rot_deg": (28.0 - 8.0 * s, 0.0, 18.0)},
            "LeftForeArm": {"rot_deg": (44.0, 0.0, 0.0)},
            "RightForeArm": {"rot_deg": (44.0, 0.0, 0.0)},
        }

    def mount_idle_fn(t):
        s = math.sin(t * 2.0 * math.pi)
        return {
            "Hips": {"loc": (0.0, -14.0 + 0.6 * s, 0.0), "rot_deg": (-4.0, 0.0, 0.0)},
            "Spine02": {"rot_deg": (4.0, 0.0, 0.0)},
            "Spine01": {"rot_deg": (4.0 + 0.8 * s, 0.0, 0.0)},
            "Spine": {"rot_deg": (2.0, 0.0, 0.0)},
            "Head": {"rot_deg": (-3.0, 0.0, 0.0)},
            # Straddle horse saddle comfortably: thighs angled ~42 deg forward, abducted 20 deg outside ribs, shins down
            "LeftUpLeg": {"rot_deg": (-42.0, -10.0, -20.0)},
            "RightUpLeg": {"rot_deg": (-42.0, 10.0, 20.0)},
            "LeftLeg": {"rot_deg": (52.0, 0.0, 0.0)},
            "RightLeg": {"rot_deg": (52.0, 0.0, 0.0)},
            "LeftFoot": {"rot_deg": (-12.0, 0.0, 0.0)},
            "RightFoot": {"rot_deg": (-12.0, 0.0, 0.0)},
            # Hands centered inward near saddle pommel holding leather reins
            "LeftArm": {"rot_deg": (30.0, 16.0, -6.0)},
            "RightArm": {"rot_deg": (30.0, -16.0, 6.0)},
            "LeftForeArm": {"rot_deg": (48.0, 0.0, -18.0)},
            "RightForeArm": {"rot_deg": (48.0, 0.0, 18.0)},
        }

    def mount_ride_fn(t):
        s = math.sin(t * 2.0 * math.pi)
        c = math.cos(t * 2.0 * math.pi)
        return {
            "Hips": {"loc": (0.0, -13.0 + 2.4 * c, -1.5 * s), "rot_deg": (-8.0 + 3.0 * s, 0.0, 1.5 * c)},
            "Spine02": {"rot_deg": (7.0 - 2.5 * s, 0.0, 0.0)},
            "Spine01": {"rot_deg": (7.0, 0.0, 0.0)},
            "Spine": {"rot_deg": (5.0, 0.0, 0.0)},
            "Head": {"rot_deg": (-6.0 - 1.5 * s, 0.0, 0.0)},
            "LeftUpLeg": {"rot_deg": (-44.0 + 3.0 * c, -10.0, -20.0)},
            "RightUpLeg": {"rot_deg": (-44.0 + 3.0 * c, 10.0, 20.0)},
            "LeftLeg": {"rot_deg": (56.0 - 4.0 * c, 0.0, 0.0)},
            "RightLeg": {"rot_deg": (56.0 - 4.0 * c, 0.0, 0.0)},
            "LeftFoot": {"rot_deg": (-14.0, 0.0, 0.0)},
            "RightFoot": {"rot_deg": (-14.0, 0.0, 0.0)},
            "LeftArm": {"rot_deg": (34.0 + 5.0 * s, 16.0, -6.0)},
            "RightArm": {"rot_deg": (34.0 + 5.0 * s, -16.0, 6.0)},
            "LeftForeArm": {"rot_deg": (52.0 - 6.0 * s, 0.0, -18.0)},
            "RightForeArm": {"rot_deg": (52.0 - 6.0 * s, 0.0, 18.0)},
        }

    def boat_sit_idle_fn(t):
        s = math.sin(t * 2.0 * math.pi)
        return {
            # Seated comfortably on rowboat thwart bench: hips lowered -36cm in Y (downward!)
            "Hips": {"loc": (0.0, -36.0 + 0.5 * s, 0.0), "rot_deg": (-6.0, 0.0, 0.0)},
            "Spine02": {"rot_deg": (4.0, 0.0, 0.0)},
            "Spine01": {"rot_deg": (3.0 + 0.8 * s, 0.0, 0.0)},
            "Spine": {"rot_deg": (2.0, 0.0, 0.0)},
            "Head": {"rot_deg": (-2.0, 0.0, 0.0)},
            # Knees naturally hip-width forward, shins bent straight down onto floorboards
            "LeftUpLeg": {"rot_deg": (-80.0, -3.0, 0.0)},
            "RightUpLeg": {"rot_deg": (-80.0, 3.0, 0.0)},
            "LeftLeg": {"rot_deg": (82.0, 0.0, 0.0)},
            "RightLeg": {"rot_deg": (82.0, 0.0, 0.0)},
            "LeftFoot": {"rot_deg": (-10.0, 0.0, 0.0)},
            "RightFoot": {"rot_deg": (-10.0, 0.0, 0.0)},
            # Forearms forward gripping left/right inboard oar handles
            "LeftArm": {"rot_deg": (26.0 + 1.5 * s, 10.0, -6.0)},
            "RightArm": {"rot_deg": (26.0 + 1.5 * s, -10.0, 6.0)},
            "LeftForeArm": {"rot_deg": (48.0, 0.0, -12.0)},
            "RightForeArm": {"rot_deg": (48.0, 0.0, 12.0)},
        }

    def boat_row_fn(t):
        ang = t * 2.0 * math.pi
        pull = math.sin(ang)
        lift = math.cos(ang)
        return {
            "Hips": {"loc": (0.0, -36.0, 2.0 * pull), "rot_deg": (-6.0 - 8.0 * pull, 0.0, 0.0)},
            "Spine02": {"rot_deg": (6.0 + 10.0 * pull, 0.0, 0.0)},
            "Spine01": {"rot_deg": (5.0 + 8.0 * pull, 0.0, 0.0)},
            "Spine": {"rot_deg": (4.0 + 5.0 * pull, 0.0, 0.0)},
            "Head": {"rot_deg": (-6.0 - 12.0 * pull, 0.0, 0.0)},
            "LeftUpLeg": {"rot_deg": (-80.0 + 4.0 * pull, -3.0, 0.0)},
            "RightUpLeg": {"rot_deg": (-80.0 + 4.0 * pull, 3.0, 0.0)},
            "LeftLeg": {"rot_deg": (82.0 - 4.0 * pull, 0.0, 0.0)},
            "RightLeg": {"rot_deg": (82.0 - 4.0 * pull, 0.0, 0.0)},
            "LeftFoot": {"rot_deg": (-10.0, 0.0, 0.0)},
            "RightFoot": {"rot_deg": (-10.0, 0.0, 0.0)},
            "LeftArm": {"rot_deg": (34.0 + 24.0 * pull + 6.0 * lift, 12.0, -6.0)},
            "RightArm": {"rot_deg": (34.0 + 24.0 * pull + 6.0 * lift, -12.0, 6.0)},
            "LeftForeArm": {"rot_deg": (44.0 - 20.0 * pull + 8.0 * lift, 0.0, -14.0)},
            "RightForeArm": {"rot_deg": (44.0 - 20.0 * pull + 8.0 * lift, 0.0, 14.0)},
        }

    # Keep mocap Walk & Run normalized names
    existing_walk = bpy.data.actions.get("walk")
    existing_run = bpy.data.actions.get("run")
    if existing_walk:
        existing_walk.name = "Walk"
    if existing_run:
        existing_run.name = "Run"

    authored = [
        make_pose_action("Idle", 48, idle_fn),
        make_pose_action("Crouch_Idle", 40, crouch_idle_fn),
        make_pose_action("Crouch_Walk", 28, crouch_walk_fn),
        make_pose_action("Jump", 24, jump_fn),
        make_pose_action("Mount_Idle", 40, mount_idle_fn),
        make_pose_action("Mount_Ride", 24, mount_ride_fn),
        make_pose_action("Boat_Sit_Idle", 48, boat_sit_idle_fn),
        make_pose_action("Boat_Row", 32, boat_row_fn),
    ]
    all_actions = [a for a in ([existing_walk, existing_run] + authored) if a is not None]

    # Geometry check for Boat_Sit_Idle vs Mount_Idle vs Idle
    for test_act_name in ("Idle", "Mount_Idle", "Boat_Sit_Idle", "Boat_Row"):
        act = next((a for a in all_actions if a.name == test_act_name), None)
        if not act:
            continue
        arm.animation_data.action = act
        bpy.context.scene.frame_set(int(act.frame_range[0]))
        bpy.context.view_layer.update()
        def wpos(bname):
            return tuple(round(v, 3) for v in (arm.matrix_world @ arm.pose.bones[bname].head))
        print(
            f"[HikerPose:{test_act_name}] Hips={wpos('Hips')} "
            f"L_Knee={wpos('LeftLeg')} R_Knee={wpos('RightLeg')} "
            f"L_Foot={wpos('LeftFoot')} L_Hand={wpos('LeftHand')}"
        )

    # Clear active action & push all actions onto NLA tracks for clean glTF export
    arm.animation_data_create()
    arm.animation_data.action = None
    for t in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(t)
    for act in all_actions:
        trk = arm.animation_data.nla_tracks.new()
        trk.name = act.name
        strip = trk.strips.new(act.name, int(act.frame_range[0]), act)
        strip.action_frame_start = act.frame_range[0]
        strip.action_frame_end = act.frame_range[1]

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    body.select_set(True)
    bpy.context.view_layer.objects.active = arm
    out_glb = os.path.join(PRO_CHAR_DIR, "EchoverseHiker.glb")
    export_glb(out_glb, selected_only=True, export_anims=True)
    print(f"[Hiker] Exported {out_glb} with {len(all_actions)} clips: {[a.name for a in all_actions]}")


# ---------------------------------------------------------------------------
# 2. REALISTIC BAY HORSE + TACK (Coat Bake + Hair Normal + Subsurf + Bridle)
# ---------------------------------------------------------------------------
def build_horse_and_tack():
    src = os.path.join(REPO, "Assets", "Echoverse", "Art", "Immersive", "Horse", "EchoverseHorse.glb")
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=src)

    for o in list(bpy.data.objects):
        if "icosphere" in o.name.lower():
            bpy.data.objects.remove(o, do_unlink=True)

    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    horse = next(o for o in bpy.data.objects if o.type == "MESH")
    horse.name = "Horse_Body"

    # Subdivide Horse mesh smoothly ABOVE Armature modifier so anatomy becomes dense & organic
    bpy.context.view_layer.objects.active = horse
    bpy.ops.object.select_all(action="DESELECT")
    horse.select_set(True)
    sub = horse.modifiers.new("HorseSubsurf", "SUBSURF")
    sub.levels = 1
    sub.render_levels = 1
    bpy.ops.object.modifier_move_to_index(modifier=sub.name, index=0)
    bpy.ops.object.modifier_apply(modifier=sub.name)
    for p in horse.data.polygons:
        p.use_smooth = True

    # Soften & organically drape the rigid extruded mane crest along the horse's neck
    # (preserves 100% of bone skin weights while eliminating the stiff vertical bar silhouette)
    col_attr = horse.data.color_attributes.get("Color.002")
    if col_attr is not None:
        vert_lum = {}
        for poly in horse.data.polygons:
            for li in poly.loop_indices:
                vi = horse.data.loops[li].vertex_index
                c = col_attr.data[li].color
                lum = 0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]
                if vi not in vert_lum or lum < vert_lum[vi]:
                    vert_lum[vi] = lum
        adjusted_mane = 0
        for v in horse.data.vertices:
            wp = horse.matrix_world @ v.co
            # Upper neck mane crest region in Blender space (-Y forward, +Z up)
            if -1.06 <= wp.y <= -0.28 and abs(wp.x) < 0.085 and vert_lum.get(v.index, 1.0) < 0.14:
                # Neck crest baseline rises linearly from withers (y=-0.28, z=1.50) to poll (y=-1.04, z=1.86)
                t_neck = max(0.0, min(1.0, (-0.28 - wp.y) / 0.76))
                crest_base_z = 1.49 + t_neck * 0.36
                excess_z = wp.z - crest_base_z
                if excess_z > 0.004:
                    # Smooth taper at poll & withers ends so mane blends seamlessly into head & shoulders
                    end_taper = math.sin(max(0.0, min(1.0, t_neck)) * math.pi) ** 0.55
                    # Organic multi-frequency hair lock ripples
                    lock_wave = (
                        0.011 * math.sin(wp.y * 26.0 + 0.4)
                        + 0.006 * math.cos(wp.y * 49.0 - 0.8)
                    ) * end_taper
                    # Lower the rigid mohawk height and drape softly to the right side of the neck (+X)
                    new_z = wp.z - excess_z * (0.46 - 0.14 * end_taper) + lock_wave * 0.65
                    drape_x = excess_z * (0.58 * end_taper) + lock_wave * 0.5
                    # Slightly narrow the crest width so it reads as layered hair strands, not a thick tube
                    new_x = wp.x * 0.72 + drape_x
                    v.co = horse.matrix_world.inverted() @ Vector((new_x, wp.y, new_z))
                    adjusted_mane += 1
        horse.data.update()
        print(f"[Horse] Softened and draped {adjusted_mane} mane crest vertices")

    # Re-project clean non-overlapping Smart UVs across entire 0..1 texture space so zero faces collide!
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.025)
    bpy.ops.object.mode_set(mode="OBJECT")
    print(f"[Horse] Smoothed + SmartUV mesh verts={len(horse.data.vertices)}, tris={sum(max(1, len(p.vertices)-2) for p in horse.data.polygons)}")

    # Bake Color.002 vertex colors into a 2048x2048 raw coat map using Cycles Emit bake
    tex_size = 2048
    raw_img = bpy.data.images.new("HorseCoatRaw", width=tex_size, height=tex_size, alpha=False)
    raw_img.colorspace_settings.name = "sRGB"

    bake_mat = bpy.data.materials.new("HorseBakeMat")
    bake_mat.use_nodes = True
    nt = bake_mat.node_tree
    nt.nodes.clear()
    n_out = nt.nodes.new("ShaderNodeOutputMaterial")
    n_emit = nt.nodes.new("ShaderNodeEmission")
    n_attr = nt.nodes.new("ShaderNodeAttribute")
    n_attr.attribute_name = "Color.002"
    n_tex = nt.nodes.new("ShaderNodeTexImage")
    n_tex.image = raw_img
    nt.links.new(n_attr.outputs["Color"], n_emit.inputs["Color"])
    nt.links.new(n_emit.outputs["Emission"], n_out.inputs["Surface"])

    horse.data.materials.clear()
    horse.data.materials.append(bake_mat)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 2
    scene.cycles.bake_type = "EMIT"
    scene.render.bake.margin = 24
    scene.render.bake.use_clear = True

    nt.nodes.active = n_tex
    bpy.ops.object.bake(type="EMIT")

    raw_path = os.path.join(PRO_CHAR_TEX, "T_Horse_CoatRaw.png")
    raw_img.filepath_raw = raw_path
    raw_img.file_format = "PNG"
    raw_img.save()

    # Load baked coat array & enhance with realistic bay coat hair grain, normal map, and roughness map
    arr = np.array(raw_img.pixels[:], dtype=np.float32).reshape((tex_size, tex_size, 4))
    rgb = arr[:, :, :3]
    lum = 0.2126 * rgb[:, :, 0] + 0.7152 * rgb[:, :, 1] + 0.0722 * rgb[:, :, 2]

    # Multi-frequency directional coat hair & dapples (horizontal & vertical blend aligned with UVs)
    rng = np.random.default_rng(42)
    yy, xx = np.mgrid[0:tex_size, 0:tex_size]
    noise_fine = rng.normal(0.0, 1.0, (tex_size, tex_size)).astype(np.float32)
    # Directional blur along X/Y creates sleek coat hair streaks
    hair_streak = (
        np.roll(noise_fine, 1, axis=1) + np.roll(noise_fine, 2, axis=1)
        + np.roll(noise_fine, -1, axis=1) + np.roll(noise_fine, -2, axis=1)
        + 0.5 * noise_fine
    ) / 4.5
    dapple = (
        np.sin(xx * (2.0 * math.pi / 48.0)) * np.cos(yy * (2.0 * math.pi / 42.0)) * 0.5
        + np.sin((xx + yy) * (2.0 * math.pi / 76.0)) * 0.5
    ).astype(np.float32)

    # Identify coat vs black mane/tail/hoof mask from baked vertex colors
    is_coat = np.clip((lum - 0.08) / 0.20, 0.0, 1.0)
    is_dark = 1.0 - is_coat

    # Enrich chestnut-bay tone: warmer saturation on coat + subtle dorsal sheen + deep ebony mane/hooves
    coat_boost = np.stack([
        rgb[:, :, 0] * (1.08 + 0.045 * hair_streak + 0.025 * dapple * is_coat),
        rgb[:, :, 1] * (0.98 + 0.035 * hair_streak + 0.020 * dapple * is_coat),
        rgb[:, :, 2] * (0.86 + 0.025 * hair_streak + 0.015 * dapple * is_coat),
    ], axis=-1)
    # Subtle contrast on dark mane/tail strands without washing out into grey
    dark_detail = np.stack([
        rgb[:, :, 0] + is_dark * (0.012 * hair_streak),
        rgb[:, :, 1] + is_dark * (0.010 * hair_streak),
        rgb[:, :, 2] + is_dark * (0.008 * hair_streak),
    ], axis=-1)
    albedo = np.clip(coat_boost * is_coat[:, :, None] + dark_detail * is_dark[:, :, None], 0.015, 0.96)

    # Heightfield -> Tangent-space normal map
    height = (0.018 * hair_streak * (0.6 + 1.4 * is_dark)) + (0.008 * dapple * is_coat)
    gx = np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)
    gy = np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)
    nx = -gx * 8.0
    ny = -gy * 8.0
    nz = np.ones_like(nx)
    nlen = np.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
    nrm = np.stack([(nx / nlen) * 0.5 + 0.5, (ny / nlen) * 0.5 + 0.5, (nz / nlen) * 0.5 + 0.5], axis=-1)

    # Roughness: coat ~0.44 (healthy sheen), dark points ~0.38 (glossy mane/hooves), noise modulation
    rough = np.clip(0.44 * is_coat + 0.36 * is_dark + 0.05 * hair_streak, 0.22, 0.78)

    def save_np_png(name, data_rgb_or_gray):
        img = bpy.data.images.new(name, width=tex_size, height=tex_size, alpha=False)
        img.colorspace_settings.name = "sRGB" if "BaseColor" in name else "Non-Color"
        rgba = np.ones((tex_size, tex_size, 4), dtype=np.float32)
        if data_rgb_or_gray.ndim == 2:
            rgba[:, :, 0] = data_rgb_or_gray
            rgba[:, :, 1] = data_rgb_or_gray
            rgba[:, :, 2] = data_rgb_or_gray
        else:
            rgba[:, :, :3] = data_rgb_or_gray
        img.pixels.foreach_set(rgba.ravel())
        out_p = os.path.join(PRO_CHAR_TEX, f"{name}.png")
        img.filepath_raw = out_p
        img.file_format = "PNG"
        img.save()
        return img, out_p

    base_img, base_p = save_np_png("T_Horse_BaseColor", albedo)
    nrm_img, nrm_p = save_np_png("T_Horse_Normal", nrm)
    rgh_img, rgh_p = save_np_png("T_Horse_Roughness", rough)
    print(f"[Horse] Baked 2K coat/normal/roughness -> {base_p}")

    # Assign clean PBR material for GLB export (will be swapped to Echoverse/RealisticSurfacePBR in Unity)
    mat_horse = bpy.data.materials.new("Mat_Horse_Pro")
    mat_horse.use_nodes = True
    nt = mat_horse.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Specular IOR Level"].default_value = 0.45
    t_b = nt.nodes.new("ShaderNodeTexImage"); t_b.image = base_img
    t_r = nt.nodes.new("ShaderNodeTexImage"); t_r.image = rgh_img
    t_n = nt.nodes.new("ShaderNodeTexImage"); t_n.image = nrm_img
    n_map = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(t_b.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(t_r.outputs["Color"], bsdf.inputs["Roughness"])
    nt.links.new(t_n.outputs["Color"], n_map.inputs["Color"])
    nt.links.new(n_map.outputs["Normal"], bsdf.inputs["Normal"])

    horse.data.materials.clear()
    horse.data.materials.append(mat_horse)

    # Ensure all horse actions are NLA tracked
    arm.animation_data_create()
    arm.animation_data.action = None
    for trk in list(arm.animation_data.nla_tracks):
        arm.animation_data.nla_tracks.remove(trk)
    for act in bpy.data.actions:
        trk = arm.animation_data.nla_tracks.new()
        trk.name = act.name
        s = trk.strips.new(act.name, int(act.frame_range[0]), act)
        s.action_frame_start = act.frame_range[0]
        s.action_frame_end = act.frame_range[1]

    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    horse.select_set(True)
    bpy.context.view_layer.objects.active = arm
    out_horse = os.path.join(PRO_CHAR_DIR, "EchoverseHorse_Pro.glb")
    export_glb(out_horse, selected_only=True, export_anims=True)
    print(f"[Horse] Exported {out_horse}")

    # Rebuild Saddle with clean UVs + sculpted contoured saddle blanket + export Bridle + Reins
    saddle_src = os.path.join(REPO, "Assets", "Echoverse", "Art", "Immersive", "Horse", "EchoverseSaddle.glb")
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=saddle_src)
    for o in bpy.data.objects:
        if o.type == "MESH":
            # Lift Seat and Horn slightly (+0.024m) so the saddle tree always clears the horse's spine even at peak gallop
            oname = o.name.lower()
            if "seat" in oname or "horn" in oname:
                for v in o.data.vertices:
                    v.co.z += 0.024
            bm = bmesh.new()
            bm.from_mesh(o.data)
            uv_layer = bm.loops.layers.uv.verify()
            for f in bm.faces:
                n = f.normal
                for l in f.loops:
                    co = l.vert.co
                    if abs(n.z) > 0.65:
                        l[uv_layer].uv = (co.x * 2.5, co.y * 2.5)
                    elif abs(n.x) > 0.65:
                        l[uv_layer].uv = (co.y * 2.5, co.z * 2.5)
                    else:
                        l[uv_layer].uv = (co.x * 2.5, co.z * 2.5)
            bm.to_mesh(o.data)
            bm.free()
            for p in o.data.polygons:
                p.use_smooth = True

    # Add a contoured saddle pad/blanket wrapping cleanly over the horse's withers and ribcage beneath the saddle skirts
    pad_obj = bpy.data.objects.new("SaddlePad", bpy.data.meshes.new("SaddlePadMesh"))
    bpy.context.collection.objects.link(pad_obj)
    bm_pad = bmesh.new()
    nu_p, nv_p = 10, 11
    pad_outer = []
    pad_inner = []
    for iu in range(nu_p):
        u = iu / float(nu_p - 1)
        py = -0.34 + u * 0.72  # -0.34 (withers) to +0.38 (loin)
        row_o, row_i = [], []
        for iv in range(nv_p):
            v = -1.0 + 2.0 * (iv / float(nv_p - 1))
            ang = v * math.pi * 0.48
            # Barrel radius matches horse ribcage (~0.23m half-width), draping smoothly down the sides
            px = math.sin(ang) * 0.255
            pz = (math.cos(ang) - 1.0) * 0.30 + 0.008
            n_out = Vector((math.sin(ang), 0.0, math.cos(ang))).normalized()
            row_o.append(bm_pad.verts.new(Vector((px, py, pz)) + n_out * 0.016))
            row_i.append(bm_pad.verts.new(Vector((px, py, pz)) - n_out * 0.006))
        pad_outer.append(row_o)
        pad_inner.append(row_i)
    for iu in range(nu_p - 1):
        for iv in range(nv_p - 1):
            bm_pad.faces.new((pad_outer[iu][iv], pad_outer[iu + 1][iv], pad_outer[iu + 1][iv + 1], pad_outer[iu][iv + 1]))
            bm_pad.faces.new((pad_inner[iu][iv], pad_inner[iu][iv + 1], pad_inner[iu + 1][iv + 1], pad_inner[iu + 1][iv]))
        bm_pad.faces.new((pad_outer[iu][0], pad_inner[iu][0], pad_inner[iu + 1][0], pad_outer[iu + 1][0]))
        bm_pad.faces.new((pad_outer[iu][-1], pad_outer[iu + 1][-1], pad_inner[iu + 1][-1], pad_inner[iu][-1]))
    for iv in range(nv_p - 1):
        bm_pad.faces.new((pad_outer[0][iv], pad_outer[0][iv + 1], pad_inner[0][iv + 1], pad_inner[0][iv]))
        bm_pad.faces.new((pad_outer[-1][iv], pad_inner[-1][iv], pad_inner[-1][iv + 1], pad_outer[-1][iv + 1]))
    bmesh.ops.recalc_face_normals(bm_pad, faces=bm_pad.faces)
    uv_p = bm_pad.loops.layers.uv.verify()
    for f in bm_pad.faces:
        for l in f.loops:
            l[uv_p].uv = (l.vert.co.y * 2.5, l.vert.co.x * 2.5)
    bm_pad.to_mesh(pad_obj.data)
    bm_pad.free()
    for p in pad_obj.data.polygons:
        p.use_smooth = True

    bpy.ops.object.select_all(action="SELECT")
    out_saddle = os.path.join(PRO_CHAR_DIR, "EchoverseSaddle_Pro.glb")
    export_glb(out_saddle, selected_only=True, export_anims=False)
    print(f"[Saddle] Exported {out_saddle} (with contoured SaddlePad & lifted Seat/Horn)")

    # Build Horse Head Bridle + Steel Snaffle Bit + Dual Leather Reins anchored around local origin = horse 'head' joint
    # Remember from EchoverseHorse head joint in Blender: head=(-0.0, -0.95?, ~1.6), nose=(0.0, -1.403, 1.525) ->
    # Offset in horse-head space (-Y forward, +Z up)
    clear_scene()
    bridle_obj = bpy.data.objects.new("HorseBridle", bpy.data.meshes.new("HorseBridleMesh"))
    bpy.context.collection.objects.link(bridle_obj)
    mat_leather = bpy.data.materials.new("Mat_BridleLeather")
    mat_iron = bpy.data.materials.new("Mat_BitIron")
    bridle_obj.data.materials.append(mat_leather)
    bridle_obj.data.materials.append(mat_iron)

    bm = bmesh.new()

    def add_strap_ring(pts, width=0.018, thickness=0.006, mat_idx=0, closed=False):
        n_pts = len(pts)
        rings = []
        for i, p in enumerate(pts):
            p_prev = pts[(i - 1) % n_pts] if closed else pts[max(0, i - 1)]
            p_next = pts[(i + 1) % n_pts] if closed else pts[min(n_pts - 1, i + 1)]
            tvec = (Vector(p_next) - Vector(p_prev)).normalized()
            side = tvec.cross(Vector((0, 0, 1)))
            if side.length < 0.01:
                side = tvec.cross(Vector((1, 0, 0)))
            side.normalize()
            upv = side.cross(tvec).normalized()
            c = Vector(p)
            ring = [
                bm.verts.new(c - side * (width * 0.5) - upv * (thickness * 0.5)),
                bm.verts.new(c + side * (width * 0.5) - upv * (thickness * 0.5)),
                bm.verts.new(c + side * (width * 0.5) + upv * (thickness * 0.5)),
                bm.verts.new(c - side * (width * 0.5) + upv * (thickness * 0.5)),
            ]
            rings.append(ring)
        seg_count = n_pts if closed else n_pts - 1
        for i in range(seg_count):
            r0 = rings[i]
            r1 = rings[(i + 1) % n_pts]
            for k in range(4):
                kn = (k + 1) % 4
                f = bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
                f.material_index = mat_idx

    # Local coordinates centered at Horse root in Blender (-Y forward, +Z up) OR head-relative:
    # Let's anchor directly to horse root rest pose so Bridle sits flush on noseband/muzzle/ears, AND reins sweep cleanly back to pommel!
    # Head poll ~ (0, -1.04, 1.88), Ear base ~ (0, -1.00, 1.92), Browband ~ (0, -1.16, 1.80), Noseband ~ (0, -1.33, 1.59), Bit ~ (0, -1.39, 1.48), Pommel ~ (0, -0.24, 1.54)
    # Browband strap across forehead
    brow_pts = [(-0.11, -1.04, 1.82), (-0.09, -1.14, 1.82), (0.0, -1.18, 1.83), (0.09, -1.14, 1.82), (0.11, -1.04, 1.82)]
    add_strap_ring(brow_pts, 0.022, 0.008, 0, False)
    # Noseband loop around muzzle
    nose_pts = [
        (0.0, -1.40, 1.62), (0.085, -1.37, 1.58), (0.075, -1.32, 1.49),
        (0.0, -1.29, 1.46), (-0.075, -1.32, 1.49), (-0.085, -1.37, 1.58),
    ]
    add_strap_ring(nose_pts, 0.022, 0.008, 0, True)
    # Cheek straps (L & R) from poll down to bit ring
    for sx in (-1.0, 1.0):
        cheek_pts = [
            (sx * 0.06, -0.96, 1.92), (sx * 0.11, -1.06, 1.82),
            (sx * 0.10, -1.22, 1.66), (sx * 0.082, -1.38, 1.49),
        ]
        add_strap_ring(cheek_pts, 0.018, 0.007, 0, False)
        # Reins draping gently from bit ring back to pommel horn/neck crest
        rein_pts = [
            (sx * 0.086, -1.40, 1.48), (sx * 0.14, -1.22, 1.38),
            (sx * 0.17, -0.92, 1.36), (sx * 0.14, -0.58, 1.42),
            (sx * 0.04, -0.26, 1.54),
        ]
        add_strap_ring(rein_pts, 0.015, 0.006, 0, False)
        # Iron bit ring at each side of mouth
        ring_pts = []
        for a in range(12):
            th = a * 2.0 * math.pi / 12.0
            ring_pts.append((sx * 0.086, -1.39 + 0.026 * math.cos(th), 1.48 + 0.026 * math.sin(th)))
        add_strap_ring(ring_pts, 0.007, 0.007, 1, True)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        for l in f.loops:
            l[uv_layer].uv = (l.vert.co.y * 4.0, l.vert.co.z * 4.0)
    bm.to_mesh(bridle_obj.data)
    bm.free()
    for p in bridle_obj.data.polygons:
        p.use_smooth = True

    bpy.ops.object.select_all(action="SELECT")
    out_bridle = os.path.join(PRO_CHAR_DIR, "EchoverseBridle_Pro.glb")
    export_glb(out_bridle, selected_only=True, export_anims=False)
    print(f"[Bridle] Exported {out_bridle}")


# ---------------------------------------------------------------------------
# 3. CLINKER WOODEN ROWBOAT + PIVOTED OARS + IRON ROWLOCKS
# ---------------------------------------------------------------------------
def build_rowboat():
    clear_scene()

    mat_hull = bpy.data.materials.new("Mat_BoatHullPlanks")
    mat_oak = bpy.data.materials.new("Mat_BoatOakTrim")
    mat_iron = bpy.data.materials.new("Mat_BoatIron")

    hull_obj = bpy.data.objects.new("Rowboat_Hull", bpy.data.meshes.new("RowboatHullMesh"))
    bpy.context.collection.objects.link(hull_obj)
    hull_obj.data.materials.append(mat_hull)
    hull_obj.data.materials.append(mat_oak)
    hull_obj.data.materials.append(mat_iron)

    bm = bmesh.new()

    # Hull parametric surface in Blender (-Y forward -> bow at y=-1.92, stern at y=+1.82; +Z up)
    # Total length = 3.74m, beam = 1.38m, gunwale z = +0.52m, keel z = -0.10m
    n_u = 18  # stations stern -> bow
    n_v = 11  # across hull starboard -> keel -> port (-1..+1)

    def hull_point(u, v):
        # u in [0,1]: 0 = stern, 1 = bow; v in [-1, 1]: -1 = port gunwale, 0 = keel, +1 = starboard gunwale
        y = 1.82 * (1.0 - u) - 1.92 * u
        # Half-beam curve: square-stern tapered slightly -> broad midships -> pointed bow
        t_bow = math.sin(min(1.0, (1.0 - u) * 1.18) * math.pi * 0.5)
        stern_taper = 0.52 + 0.48 * math.sin(min(1.0, u * 3.0) * math.pi * 0.5)
        half_beam = 0.70 * (t_bow ** 0.72) * stern_taper
        half_beam = max(0.035, half_beam)
        sheer_lift = 0.14 * ((u - 0.48) * 2.0) ** 2
        gunwale_z = 0.46 + sheer_lift
        keel_z = -0.10 + 0.16 * max(0.0, (u - 0.72) / 0.28) ** 2

        av = abs(v)
        sign_v = -1.0 if v < 0 else 1.0
        # Clinker lapstrake step profile along hull sides (subtle stepped ledges!)
        clinker_step = 0.012 * math.sin(av * math.pi * 6.0) if 0.12 < av < 0.96 else 0.0
        x = sign_v * half_beam * (math.sin(av * math.pi * 0.5) ** 0.75) + sign_v * clinker_step
        z = keel_z + (gunwale_z - keel_z) * (av ** 1.55)
        return Vector((x, y, z))

    # Build thick double-sided planked hull shell (outer + inner shell separated by 0.028m thickness)
    outer_grid = []
    inner_grid = []
    for iu in range(n_u):
        u = iu / float(n_u - 1)
        row_o = []
        row_i = []
        for iv in range(n_v):
            v = -1.0 + 2.0 * (iv / float(n_v - 1))
            po = hull_point(u, v)
            # Inward hull thickness vector
            nrm_in = Vector((-math.copysign(0.024, v) if abs(v) > 0.08 else 0.0, 0.0, 0.024))
            pi = po + nrm_in
            row_o.append(bm.verts.new(po))
            row_i.append(bm.verts.new(pi))
        outer_grid.append(row_o)
        inner_grid.append(row_i)

    for iu in range(n_u - 1):
        for iv in range(n_v - 1):
            # outer skin
            f1 = bm.faces.new((outer_grid[iu][iv], outer_grid[iu + 1][iv], outer_grid[iu + 1][iv + 1], outer_grid[iu][iv + 1]))
            f1.material_index = 0
            # inner skin (reversed winding)
            f2 = bm.faces.new((inner_grid[iu][iv], inner_grid[iu][iv + 1], inner_grid[iu + 1][iv + 1], inner_grid[iu + 1][iv]))
            f2.material_index = 0
        # Cap port & starboard gunwales
        fg_l = bm.faces.new((outer_grid[iu][0], inner_grid[iu][0], inner_grid[iu + 1][0], outer_grid[iu + 1][0]))
        fg_l.material_index = 1
        fg_r = bm.faces.new((outer_grid[iu][-1], outer_grid[iu + 1][-1], inner_grid[iu + 1][-1], inner_grid[iu][-1]))
        fg_r.material_index = 1

    # Helper: compute exact hull half-width at a given (y, z) so interior seats/floorboards NEVER protrude
    def hull_u_from_y(y_val):
        return max(0.0, min(1.0, (1.82 - y_val) / (1.82 + 1.92)))

    def hull_outer_half_width(u_val, z_val):
        t_bow = math.sin(min(1.0, (1.0 - u_val) * 1.18) * math.pi * 0.5)
        stern_taper = 0.52 + 0.48 * math.sin(min(1.0, u_val * 3.0) * math.pi * 0.5)
        half_beam = max(0.035, 0.70 * (t_bow ** 0.72) * stern_taper)
        sheer_lift = 0.14 * ((u_val - 0.48) * 2.0) ** 2
        gunwale_z = 0.46 + sheer_lift
        keel_z = -0.10 + 0.16 * max(0.0, (u_val - 0.72) / 0.28) ** 2
        if z_val <= keel_z:
            return 0.0
        frac = max(0.0, min(1.0, (z_val - keel_z) / max(0.001, gunwale_z - keel_z)))
        av = frac ** (1.0 / 1.55)
        return half_beam * (math.sin(av * math.pi * 0.5) ** 0.75)

    # Cap stern transom SOLIDLY (iu = 0, y = +1.82): outer transom board, inner transom board, and top rail cap
    # outer_grid[0] and inner_grid[0] form a symmetric U-profile (iv=0 port gunwale .. iv=5 keel .. iv=10 starboard gunwale)
    mid_iv = n_v // 2
    transom_in_verts = []
    for iv in range(n_v):
        v_pos = inner_grid[0][iv].co.copy()
        v_pos.y -= 0.034  # 3.4cm solid oak transom thickness inward toward bow
        transom_in_verts.append(bm.verts.new(v_pos))

    # Connect inner hull rim at stern to inset inner transom plane
    for iv in range(n_v - 1):
        ft_rim = bm.faces.new((inner_grid[0][iv], inner_grid[0][iv + 1], transom_in_verts[iv + 1], transom_in_verts[iv]))
        ft_rim.material_index = 1

    # Solid outer transom plank faces + solid inner transom plank faces (watertight U-closure)
    for k in range(mid_iv):
        l0, l1 = k, k + 1
        r0, r1 = n_v - 1 - k, n_v - 2 - k
        if l1 == r1:
            # Bottom triangle meeting at keel (iv = mid_iv)
            fo = bm.faces.new((outer_grid[0][l0], outer_grid[0][l1], outer_grid[0][r0]))
            fi = bm.faces.new((transom_in_verts[r0], transom_in_verts[l1], transom_in_verts[l0]))
        else:
            fo = bm.faces.new((outer_grid[0][l0], outer_grid[0][l1], outer_grid[0][r1], outer_grid[0][r0]))
            fi = bm.faces.new((transom_in_verts[r0], transom_in_verts[r1], transom_in_verts[l1], transom_in_verts[l0]))
        fo.material_index = 0
        fi.material_index = 1

    # Cap top transom rail between port & starboard gunwale corners
    ft_top = bm.faces.new((outer_grid[0][0], outer_grid[0][-1], transom_in_verts[-1], transom_in_verts[0]))
    ft_top.material_index = 1
    # Cap thin stern edge between outer_grid[0] and inner_grid[0] at gunwale corners
    bm.faces.new((outer_grid[0][0], transom_in_verts[0], inner_grid[0][0])).material_index = 1
    bm.faces.new((outer_grid[0][-1], inner_grid[0][-1], transom_in_verts[-1])).material_index = 1

    # Cap bow stem edge (iu = n_u - 1) so no slit opens at the pointed bow
    for iv in range(n_v - 1):
        fb = bm.faces.new((outer_grid[-1][iv], inner_grid[-1][iv], inner_grid[-1][iv + 1], outer_grid[-1][iv + 1]))
        fb.material_index = 1

    interior_verts = []

    def add_box(center, size, mat_idx=1, track_interior=False):
        mat = Matrix.Translation(center) @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
        ret = bmesh.ops.create_cube(bm, size=1.0, matrix=mat)
        for v in ret["verts"]:
            if track_interior:
                interior_verts.append(v)
            for f in v.link_faces:
                f.material_index = mat_idx

    # Solid stern deck bench, midships rowing thwart bench, bow seat — widths strictly clamped inside inner hull!
    def add_fitted_bench(y_center, depth_y, z_center, thickness_z, mat_idx=1):
        # Evaluate minimum hull width across the front & back edges of the bench at its bottom Z
        z_bot = z_center - thickness_z * 0.5
        w_min = min(
            hull_outer_half_width(hull_u_from_y(y_center - depth_y * 0.5), z_bot),
            hull_outer_half_width(hull_u_from_y(y_center + depth_y * 0.5), z_bot),
        )
        safe_width = max(0.18, (w_min - 0.042) * 2.0)
        add_box((0.0, y_center, z_center), (safe_width, depth_y, thickness_z), mat_idx, track_interior=True)

    add_fitted_bench(1.36, 0.50, 0.28, 0.045, 1)   # Stern seat
    add_fitted_bench(0.05, 0.34, 0.28, 0.048, 1)   # Main rowing thwart bench (seat!)
    add_fitted_bench(-1.02, 0.36, 0.28, 0.045, 1)  # Bow seat
    add_box((0.0, -0.02, -0.115), (0.065, 3.45, 0.065), 1, track_interior=False)  # Exterior oak keel

    # Slotted duckboard floorboards clamped strictly inside lower bilge width
    fb_z = -0.015
    fb_half_y = 0.88
    fb_y_center = 0.18
    for p_idx in range(-2, 3):
        px = p_idx * 0.11
        # Compute safe length where bilge at fb_z is wider than |px| + 0.045 + hull thickness
        req_hw = abs(px) + 0.048 + 0.045
        y_lo, y_hi = fb_y_center - fb_half_y, fb_y_center + fb_half_y
        while y_lo < fb_y_center and hull_outer_half_width(hull_u_from_y(y_lo), fb_z - 0.012) < req_hw:
            y_lo += 0.05
        while y_hi > fb_y_center and hull_outer_half_width(hull_u_from_y(y_hi), fb_z - 0.012) < req_hw:
            y_hi -= 0.05
        if y_hi - y_lo > 0.25:
            add_box((px, 0.5 * (y_lo + y_hi), fb_z), (0.088, y_hi - y_lo, 0.024), 0, track_interior=True)

    # Curved interior oak frame ribs hugging the inner hull profile (NEVER poking through exterior hull!)
    rib_half_y = 0.016
    rib_depth = 0.026
    for iu in range(2, n_u - 2, 2):
        u = iu / float(n_u - 1)
        # Build a smooth 9-point curved rib following the inner skin from v=-0.86 to v=+0.86
        v_samples = [-0.86 + (1.72 * k / 8.0) for k in range(9)]
        rib_rings = []
        for v in v_samples:
            po = hull_point(u, v)
            # Inward normal toward boat centerline & up
            n_in = Vector((-math.copysign(0.75, v) if abs(v) > 0.06 else 0.0, 0.0, 0.66)).normalized()
            p_base = po + n_in * 0.036  # sits strictly on/inside inner hull skin
            p_top = p_base + n_in * rib_depth
            ring = [
                bm.verts.new(Vector((p_base.x, p_base.y - rib_half_y, p_base.z))),
                bm.verts.new(Vector((p_base.x, p_base.y + rib_half_y, p_base.z))),
                bm.verts.new(Vector((p_top.x, p_top.y + rib_half_y, p_top.z))),
                bm.verts.new(Vector((p_top.x, p_top.y - rib_half_y, p_top.z))),
            ]
            interior_verts.extend(ring)
            rib_rings.append(ring)
        for k in range(len(rib_rings) - 1):
            r0, r1 = rib_rings[k], rib_rings[k + 1]
            for s in range(4):
                sn = (s + 1) % 4
                f_rib = bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
                f_rib.material_index = 1
        # Cap rib ends
        bm.faces.new(list(reversed(rib_rings[0]))).material_index = 1
        bm.faces.new(rib_rings[-1]).material_index = 1

    # Self-verify zero interior vertices protrude outside the outer hull shell
    protruding = 0
    for iv_v in interior_verts:
        co = iv_v.co
        u_c = hull_u_from_y(co.y)
        outer_hw = hull_outer_half_width(u_c, co.z)
        if abs(co.x) > outer_hw - 0.008:
            protruding += 1
    print(f"[Rowboat] PROTRUSION_CHECK: {protruding} protruding interior vertices (checked {len(interior_verts)} verts)")
    if protruding > 0:
        raise RuntimeError(f"Rowboat interior protrusion check failed: {protruding} vertices outside hull!")

    # Iron U-rowlocks at port & starboard gunwale (exact match with Unity +/-0.68m X, 0.52m Y, 0.34m Z -> Blender x=+-0.68, y=-0.34, z=0.52)
    rowlock_pos_l = Vector((-0.68, -0.34, 0.52))
    rowlock_pos_r = Vector((0.68, -0.34, 0.52))
    for rp in (rowlock_pos_l, rowlock_pos_r):
        add_box((rp.x, rp.y, rp.z - 0.03), (0.04, 0.04, 0.07), 2)
        add_box((rp.x, rp.y - 0.035, rp.z + 0.02), (0.025, 0.022, 0.06), 2)
        add_box((rp.x, rp.y + 0.035, rp.z + 0.02), (0.025, 0.022, 0.06), 2)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        for l in f.loops:
            co = l.vert.co
            if abs(n.z) > 0.6:
                l[uv_layer].uv = (co.x * 1.4, co.y * 1.4)
            else:
                l[uv_layer].uv = (co.y * 1.4, co.z * 1.4)
    bm.to_mesh(hull_obj.data)
    bm.free()
    for p in hull_obj.data.polygons:
        p.use_smooth = True

    # Two separately pivoted Wooden Oars (Oar_Left / Oar_Right) at rowlocks so BoatController animates rowing strokes cleanly!
    oars = []
    for side_name, pivot, sign in (("Oar_Left", rowlock_pos_l, -1.0), ("Oar_Right", rowlock_pos_r, 1.0)):
        oar = bpy.data.objects.new(side_name, bpy.data.meshes.new(f"{side_name}Mesh"))
        bpy.context.collection.objects.link(oar)
        oar.data.materials.append(mat_oak)
        oar.parent = hull_obj
        oar.location = pivot
        bm_o = bmesh.new()
        # Inboard handle goes toward +0/-sign*0.58 along X (inside hull near seated hands!), shaft extends outward to +-1.55m!
        # Slightly pitched downward toward water (-24 deg) so blades rest right near water surface at rest
        dir_out = Vector((sign * 0.94, 0.08, -0.34)).normalized()
        up_vec = Vector((0.0, 0.0, 1.0))
        fwd_vec = dir_out.cross(up_vec).normalized()
        up_vec = fwd_vec.cross(dir_out).normalized()

        # Shaft cylinders segments: handle (-0.60..-0.44), loom (-0.44..+1.02), blade (+1.02..+1.52)
        stations = [
            (-0.62, 0.017, 0.017), (-0.45, 0.021, 0.021),
            (-0.35, 0.024, 0.024), (0.85, 0.022, 0.022),
            (1.02, 0.055, 0.010), (1.36, 0.082, 0.008), (1.54, 0.068, 0.006),
        ]
        rings = []
        for dist, rx, ry in stations:
            c = dir_out * dist
            r_verts = []
            for k in range(10):
                th = k * 2.0 * math.pi / 10.0
                r_verts.append(bm_o.verts.new(c + fwd_vec * (rx * math.cos(th)) + up_vec * (ry * math.sin(th))))
            rings.append(r_verts)
        for i in range(len(rings) - 1):
            r0, r1 = rings[i], rings[i + 1]
            for k in range(10):
                kn = (k + 1) % 10
                bm_o.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
        bm_o.faces.new(list(reversed(rings[0])))
        bm_o.faces.new(rings[-1])
        bmesh.ops.recalc_face_normals(bm_o, faces=bm_o.faces)
        uv_o = bm_o.loops.layers.uv.verify()
        for f in bm_o.faces:
            for l in f.loops:
                l[uv_o].uv = (l.vert.co.length * 1.5, l.vert.co.z * 2.0)
        bm_o.to_mesh(oar.data)
        bm_o.free()
        for p in oar.data.polygons:
            p.use_smooth = True
        oars.append(oar)

    bpy.ops.object.select_all(action="DESELECT")
    hull_obj.select_set(True)
    for o in oars:
        o.select_set(True)
    bpy.context.view_layer.objects.active = hull_obj
    out_boat = os.path.join(PRO_PROP_DIR, "EchoverseRowboat.glb")
    export_glb(out_boat, selected_only=True, export_anims=False)
    print(f"[Rowboat] Exported {out_boat} (hull tris={len(hull_obj.data.polygons)}, pivoted Oar_Left/Oar_Right)")


# ---------------------------------------------------------------------------
# 4. LUSH CONIFER LODs WITHOUT TWIG-CARD COLLAPSE
# ---------------------------------------------------------------------------
def build_trees():
    src = os.path.join(REPO, "Assets", "ThirdParty", "PolyHaven", "Benchmark", "fir_canopy_single", "fir_canopy_single.gltf")
    if not os.path.exists(src):
        print("[Trees] Missing fir_canopy_single.gltf, skipping.")
        return

    variants = [
        ("Tree_ProFir_A", 1.00, 1.00, 42),
        ("Tree_ProFir_B", 0.88, 1.12, 99),
    ]
    lods = [
        ("LOD0", 0.08, 0.085, 1.18),  # ~34k tris: intact twig cards scaled 1.18x for lush RDR2 pine volume
        ("LOD1", 0.035, 0.035, 1.32), # ~14k tris
        ("LOD2", 0.015, 0.015, 1.48), # ~5.5k tris
    ]

    for var_name, xy_scale, z_scale, seed in variants:
        for lod_name, bark_ratio, twig_keep_frac, twig_card_scale in lods:
            clear_scene()
            bpy.ops.import_scene.gltf(filepath=src)
            src_obj = next(o for o in bpy.data.objects if o.type == "MESH")
            src_obj.name = f"{var_name}_{lod_name}"

            # Apply natural silhouette variation before separating
            for v in src_obj.data.vertices:
                v.co.x *= xy_scale
                v.co.y *= xy_scale
                v.co.z *= z_scale

            # Separate by material so bark decimates cleanly while twig cards thin ONLY by intact island!
            bpy.context.view_layer.objects.active = src_obj
            bpy.ops.object.select_all(action="DESELECT")
            src_obj.select_set(True)
            bpy.ops.mesh.separate(type="MATERIAL")

            parts = [o for o in bpy.data.objects if o.type == "MESH"]
            rng = random.Random(seed)
            kept_parts = []
            for p in parts:
                mat_name = (p.data.materials[0].name.lower() if p.data.materials else "")
                if "twig" in mat_name:
                    # Thin intact connected twig cards so NO polygon collapses into toothpicks!
                    bm = bmesh.new()
                    bm.from_mesh(p.data)
                    bm.verts.ensure_lookup_table()
                    visited = set()
                    delete_verts = []
                    for start_v in bm.verts:
                        if start_v.index in visited:
                            continue
                        comp = []
                        q = deque([start_v])
                        visited.add(start_v.index)
                        while q:
                            cur = q.popleft()
                            comp.append(cur)
                            for e in cur.link_edges:
                                nxt = e.other_vert(cur)
                                if nxt.index not in visited:
                                    visited.add(nxt.index)
                                    q.append(nxt)
                        if rng.random() > twig_keep_frac:
                            delete_verts.extend(comp)
                        elif twig_card_scale != 1.0 and comp:
                            centroid = sum((v.co for v in comp), Vector((0.0, 0.0, 0.0))) / float(len(comp))
                            for v in comp:
                                v.co = centroid + (v.co - centroid) * twig_card_scale
                    if delete_verts:
                        bmesh.ops.delete(bm, geom=delete_verts, context="VERTS")
                    bm.to_mesh(p.data)
                    bm.free()
                else:
                    bpy.context.view_layer.objects.active = p
                    bpy.ops.object.select_all(action="DESELECT")
                    p.select_set(True)
                    dec = p.modifiers.new("BarkDecimate", "DECIMATE")
                    dec.ratio = bark_ratio
                    dec.use_collapse_triangulate = True
                    bpy.ops.object.modifier_apply(modifier=dec.name)
                if len(p.data.polygons) > 0:
                    kept_parts.append(p)
                else:
                    bpy.data.objects.remove(p, do_unlink=True)

            bpy.ops.object.select_all(action="DESELECT")
            for p in kept_parts:
                p.select_set(True)
            bpy.context.view_layer.objects.active = kept_parts[0]
            bpy.ops.object.join()
            joined = bpy.context.active_object
            joined.name = f"{var_name}_{lod_name}"
            for poly in joined.data.polygons:
                poly.use_smooth = True

            tris = sum(max(1, len(p.vertices) - 2) for p in joined.data.polygons)
            out_path = os.path.join(PRO_TREE_DIR, f"{var_name}_{lod_name}.glb")
            export_glb(out_path, selected_only=True, export_anims=False)
            print(f"[Trees] Exported {out_path} (tris={tris})")


if __name__ == "__main__":
    only = None
    if "--only" in sys.argv:
        idx = sys.argv.index("--only")
        if idx + 1 < len(sys.argv):
            only = set(t.strip().lower() for t in sys.argv[idx + 1].split(",") if t.strip())
    if only is None or "hiker" in only:
        build_hiker()
    if only is None or "horse" in only:
        build_horse_and_tack()
    if only is None or "rowboat" in only:
        build_rowboat()
    if only is None or "trees" in only:
        build_trees()
    print("=== PROFESSIONAL HERO ASSETS COMPLETE ===")
