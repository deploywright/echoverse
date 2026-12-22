using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Echoverse.EditorTools
{
    // Player builds discard CPU mesh data. Include each scan in the physics
    // bake before stripping, without modifying the source scene or glTF.
    public sealed class RiverStoneBuildProcessor : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || scene.name != "Echoverse_ProfessionalWorld") return;
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var part in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = part.sharedMesh;
                if (!mesh || !mesh.name.StartsWith("rock_moss_set_01_rock")) continue;
                var cluster = part.transform.parent;
                while (cluster && cluster.name != "Rock_Moss") cluster = cluster.parent;
                if (!cluster || !cluster.parent || cluster.parent.name != "RegionF_RiverBasin" ||
                    !cluster.GetComponent<BoxCollider>()) continue;
                if (!part.TryGetComponent<MeshCollider>(out var stone))
                    stone = part.gameObject.AddComponent<MeshCollider>();
                stone.sharedMesh = mesh;
                count++;
            }
            Debug.Log($"River stone colliders prepared for physics bake: {count}");
        }
    }
}
