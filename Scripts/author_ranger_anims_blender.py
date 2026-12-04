import bpy
import math
import os
from mathutils import Euler, Quaternion, Vector

FBX_PATH = os.path.abspath("Assets/Echoverse/Art/Immersive/Characters/EchoverseRanger.fbx")

def reset_pose(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = 'XYZ'
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.location = (0.0, 0.0, 0.0)

def deg(x, y, z):
    return (math.radians(x), math.radians(y), math.radians(z))

def key_all(arm, frame, bones):
    for bname in bones:
        pb = arm.pose.bones.get(bname)
        if pb is None:
            continue
        pb.keyframe_insert(data_path="rotation_euler", frame=frame)
        if bname == "pelvis":
            pb.keyframe_insert(data_path="location", frame=frame)

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX_PATH)

    arm = None
    for o in bpy.data.objects:
        if o.type == 'ARMATURE':
            arm = o
            break
    if arm is None:
        raise RuntimeError("No armature found in EchoverseRanger.fbx")

    # Clear existing actions
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)

    anim_bones = [
        "pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "Head",
        "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l",
        "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r",
        "thigh_l", "calf_l", "foot_l", "ball_l",
        "thigh_r", "calf_r", "foot_r", "ball_r",
    ]

    if arm.animation_data is None:
        arm.animation_data_create()

    def build_action(name, frame_end, pose_fn, verify=False):
        act = bpy.data.actions.new(name=name)
        act.use_fake_user = True
        arm.animation_data.action = act
        bpy.context.scene.frame_start = 1
        bpy.context.scene.frame_end = frame_end
        for f in range(1, frame_end + 1):
            t = (f - 1) / float(frame_end - 1) if frame_end > 1 else 0.0
            reset_pose(arm)
            pose_fn(arm, t)
            bpy.context.view_layer.update()
            if verify and f == 1:
                print(f"=== VERIFY POSE {name} (f=1) ===")
                for bn in ["pelvis", "spine_02", "upperarm_l", "lowerarm_l", "upperarm_r", "lowerarm_r", "thigh_l", "calf_l", "foot_l", "thigh_r", "calf_r"]:
                    pb = arm.pose.bones[bn]
                    d = (arm.matrix_world @ pb.tail - arm.matrix_world @ pb.head).normalized()
                    print(f"  {bn:12s} world_dir=({d.x:+.2f}, {d.y:+.2f}, {d.z:+.2f})")
            key_all(arm, f, anim_bones)
        return act

    # Note local bone axes observed from EchoverseRanger.fbx:
    # World: +X=Left, -X=Right, -Y=Front, +Z=Up
    # upperarm_l: +Z rot bends Backward/Forward? Wait: local Z=(0,-1,0) [Front], X=(0,0,-1) [Down], Y=(1,0,0) [Left].
    # Rot_Z(-74 deg) brings arm +Y down toward -Z world! After Z(-74), local X=(+0.96,0,-0.28)? No, local X still=(0,0,-1)?
    #Wait: Rot_Z(theta) transforms X->cos*X + sin*Y; Y->-sin*X + cos*Y; Z->Z.
    # For forearm bend FORWARD (-Y world): local Z=(0,-1,0) is Front, X=(0,0,-1) is Down, Y=(1,0,0) is Forearm.
    # Rot_Y or Rot_X: Rot_X(alpha) maps Y -> cos*Y + sin*Z! Since Z is Front (0,-1,0), positive +X rot bends forearm FORWARD (-Y)!
    #Wait: when upperarm rotates Z(-74), forearm Y now points DOWN (0.28, 0, -0.96), X is (-0.96, 0, -0.28), Z is still (0, -1, 0) [Front]!
    # So around forearm's own local X, +alpha maps forearm Y toward Z [Front]! Wait: Rot_X(+25) moves forearm forward (-Y)!
    # And thigh_l: X=(1,0,0) [Left], Y=(0,0,-1) [Down], Z=(0,1,0) [Back].
    # Rot_X(-alpha) bends thigh FORWARD (-Y)! Rot_Z(-beta) spreads left thigh outward (+X)!
    # calf_l: X=(1,0,0), Y=(0,0.11,-0.99), Z=(0,0.99,0.11). Rot_X(+alpha) bends knee BACKWARD (+Z/+Y)!

    def pose_idle(arm, t):
        s = math.sin(t * 2.0 * math.pi)
        arm.pose.bones["pelvis"].location = (0.0, 0.0, 0.008 * s)
        arm.pose.bones["spine_01"].rotation_euler = deg(1.5 * s, 0.0, 0.0)
        arm.pose.bones["spine_02"].rotation_euler = deg(2.0 * s, 0.0, 0.0)
        arm.pose.bones["Head"].rotation_euler = deg(-2.0 * s, 0.0, 0.0)
        # Arms down naturally at sides (~14 deg out from hips, slight elbow bend)
        arm.pose.bones["clavicle_l"].rotation_euler = deg(0.0, 0.0, 8.0)
        arm.pose.bones["clavicle_r"].rotation_euler = deg(0.0, 0.0, -8.0)
        arm.pose.bones["upperarm_l"].rotation_euler = deg(0.0, 0.0, -76.0 + 1.5 * s)
        arm.pose.bones["upperarm_r"].rotation_euler = deg(0.0, 0.0, 76.0 - 1.5 * s)
        arm.pose.bones["lowerarm_l"].rotation_euler = deg(16.0, 0.0, 0.0)
        arm.pose.bones["lowerarm_r"].rotation_euler = deg(16.0, 0.0, 0.0)
        # Relaxed natural stance (tiny knee softness, feet flat)
        arm.pose.bones["thigh_l"].rotation_euler = deg(-3.0, 0.0, -2.5)
        arm.pose.bones["thigh_r"].rotation_euler = deg(-3.0, 0.0, 2.5)
        arm.pose.bones["calf_l"].rotation_euler = deg(6.0, 0.0, 0.0)
        arm.pose.bones["calf_r"].rotation_euler = deg(6.0, 0.0, 0.0)

    def pose_walk(arm, t):
        ph = t * 2.0 * math.pi
        s = math.sin(ph)
        c = math.cos(ph)
        arm.pose.bones["pelvis"].location = (0.0, 0.0, -0.025 * abs(c))
        arm.pose.bones["pelvis"].rotation_euler = deg(0.0, 4.0 * s, 0.0)
        arm.pose.bones["spine_02"].rotation_euler = deg(5.0, -5.0 * s, 0.0)
        # Arms swing opposite legs
        arm.pose.bones["clavicle_l"].rotation_euler = deg(0.0, 0.0, 8.0)
        arm.pose.bones["clavicle_r"].rotation_euler = deg(0.0, 0.0, -8.0)
        arm.pose.bones["upperarm_l"].rotation_euler = deg(-22.0 * s, 0.0, -76.0)
        arm.pose.bones["upperarm_r"].rotation_euler = deg(22.0 * s, 0.0, 76.0)
        arm.pose.bones["lowerarm_l"].rotation_euler = deg(24.0 + 10.0 * max(0.0, -s), 0.0, 0.0)
        arm.pose.bones["lowerarm_r"].rotation_euler = deg(24.0 + 10.0 * max(0.0, s), 0.0, 0.0)
        # Alternating stride
        arm.pose.bones["thigh_l"].rotation_euler = deg(-26.0 * s, 0.0, -1.5)
        arm.pose.bones["thigh_r"].rotation_euler = deg(26.0 * s, 0.0, 1.5)
        arm.pose.bones["calf_l"].rotation_euler = deg(10.0 + 34.0 * max(0.0, -c), 0.0, 0.0)
        arm.pose.bones["calf_r"].rotation_euler = deg(10.0 + 34.0 * max(0.0, c), 0.0, 0.0)
        arm.pose.bones["foot_l"].rotation_euler = deg(8.0 * s, 0.0, 0.0)
        arm.pose.bones["foot_r"].rotation_euler = deg(-8.0 * s, 0.0, 0.0)

    def pose_run(arm, t):
        ph = t * 2.0 * math.pi
        s = math.sin(ph)
        c = math.cos(ph)
        arm.pose.bones["pelvis"].location = (0.0, 0.0, -0.045 * abs(c))
        arm.pose.bones["pelvis"].rotation_euler = deg(6.0, 6.0 * s, 0.0)
        arm.pose.bones["spine_02"].rotation_euler = deg(14.0, -8.0 * s, 0.0)
        arm.pose.bones["Head"].rotation_euler = deg(-12.0, 0.0, 0.0)
        arm.pose.bones["clavicle_l"].rotation_euler = deg(0.0, 0.0, 8.0)
        arm.pose.bones["clavicle_r"].rotation_euler = deg(0.0, 0.0, -8.0)
        arm.pose.bones["upperarm_l"].rotation_euler = deg(-42.0 * s, 0.0, -74.0)
        arm.pose.bones["upperarm_r"].rotation_euler = deg(42.0 * s, 0.0, 74.0)
        arm.pose.bones["lowerarm_l"].rotation_euler = deg(72.0, 0.0, 0.0)
        arm.pose.bones["lowerarm_r"].rotation_euler = deg(72.0, 0.0, 0.0)
        arm.pose.bones["thigh_l"].rotation_euler = deg(-48.0 * s - 8.0, 0.0, -2.0)
        arm.pose.bones["thigh_r"].rotation_euler = deg(48.0 * s - 8.0, 0.0, 2.0)
        arm.pose.bones["calf_l"].rotation_euler = deg(18.0 + 68.0 * max(0.0, -c), 0.0, 0.0)
        arm.pose.bones["calf_r"].rotation_euler = deg(18.0 + 68.0 * max(0.0, c), 0.0, 0.0)

    def pose_mount_base(arm, bob_y, pitch):
        arm.pose.bones["pelvis"].location = (0.0, bob_y, 0.0)
        arm.pose.bones["spine_01"].rotation_euler = deg(6.0 + pitch, 0.0, 0.0)
        arm.pose.bones["spine_02"].rotation_euler = deg(4.0 + pitch * 0.5, 0.0, 0.0)
        arm.pose.bones["Head"].rotation_euler = deg(-6.0, 0.0, 0.0)
        # Reins hold forward naturally
        arm.pose.bones["clavicle_l"].rotation_euler = deg(0.0, 0.0, 6.0)
        arm.pose.bones["clavicle_r"].rotation_euler = deg(0.0, 0.0, -6.0)
        arm.pose.bones["upperarm_l"].rotation_euler = deg(24.0, 0.0, -68.0)
        arm.pose.bones["upperarm_r"].rotation_euler = deg(24.0, 0.0, 68.0)
        arm.pose.bones["lowerarm_l"].rotation_euler = deg(58.0, 0.0, 0.0)
        arm.pose.bones["lowerarm_r"].rotation_euler = deg(58.0, 0.0, 0.0)
        # Straddle horse saddle: thighs angled forward (-52 deg) & abducted (~28 deg), knees bent back (~62 deg)
        arm.pose.bones["thigh_l"].rotation_euler = deg(-52.0, 0.0, -28.0)
        arm.pose.bones["thigh_r"].rotation_euler = deg(-52.0, 0.0, 28.0)
        arm.pose.bones["calf_l"].rotation_euler = deg(62.0, 0.0, 0.0)
        arm.pose.bones["calf_r"].rotation_euler = deg(62.0, 0.0, 0.0)
        arm.pose.bones["foot_l"].rotation_euler = deg(-14.0, 0.0, 0.0)
        arm.pose.bones["foot_r"].rotation_euler = deg(-14.0, 0.0, 0.0)

    build_action("Idle", 60, pose_idle, verify=True)
    build_action("Walk", 30, pose_walk)
    build_action("Run", 20, pose_run)
    build_action("Mount_Idle", 40, lambda a, t: pose_mount_base(a, 0.012 * math.sin(t * 2.0 * math.pi), 1.5 * math.sin(t * 2.0 * math.pi)), verify=True)
    build_action("Mount_Ride", 24, lambda a, t: pose_mount_base(a, 0.035 * math.sin(t * 2.0 * math.pi), 4.5 * math.cos(t * 2.0 * math.pi)))

    # Set rest-near-Idle on frame 1
    bpy.context.scene.frame_set(1)
    arm.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.view_layer.update()

    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=False,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True,
        add_leaf_bones=False,
        path_mode='AUTO',
    )
    print("SUCCESS: Exported 5 actions directly on", FBX_PATH, "Actions:", [a.name for a in bpy.data.actions])

if __name__ == "__main__":
    main()
