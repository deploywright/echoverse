import bpy, os, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
M2M = os.path.join(ROOT, "Temp", "M2MSource")
EXT = os.path.join(ROOT, "Assets", "Echoverse", "Art", "Immersive")

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def inspect_file(label, path):
    reset_scene()
    if path.endswith(".blend"):
        bpy.ops.wm.open_mainfile(filepath=path)
    elif path.endswith((".glb", ".gltf")):
        bpy.ops.import_scene.gltf(filepath=path)
    armatures = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    acts = [a.name for a in bpy.data.actions]
    mats = [m.name for m in bpy.data.materials]
    print(f"=== {label} ===")
    print("  Armatures:", [(a.name, len(a.data.bones), [b.name for b in a.data.bones[:8]]) for a in armatures])
    print("  Meshes:", [(m.name, len(m.data.vertices), len(m.data.polygons)) for m in meshes[:8]])
    print("  Actions:", acts[:20])
    print("  Materials:", mats[:12])

if __name__ == "__main__":
    inspect_file("M2M_Horse.glb", os.path.join(EXT, "Horse", "M2M_Horse.glb"))
    inspect_file("model-horse.blend", os.path.join(M2M, "3d-models", "model-horse.blend"))
    inspect_file("Saddle_Simple.glb", os.path.join(EXT, "Horse", "Saddle_Simple.glb"))
    inspect_file("Male_Ranger.gltf", os.path.join(EXT, "Characters", "Male_Ranger.gltf"))
    inspect_file("Soldier.glb", os.path.join(EXT, "Characters", "Soldier.glb"))
    inspect_file("Mount_Idle.blend", os.path.join(M2M, "rigs", "human", "mounts", "Mount_Idle.blend"))
    inspect_file("model-eagle.blend", os.path.join(M2M, "3d-models", "model-eagle.blend"))
    inspect_file("model-deer.blend", os.path.join(M2M, "3d-models", "model-deer.blend"))
    inspect_file("model-real-wolf.blend", os.path.join(M2M, "3d-models", "model-real-wolf.blend"))
