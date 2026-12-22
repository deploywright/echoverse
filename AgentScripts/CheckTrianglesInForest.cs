using System.Text;
using UnityEngine;

namespace AgentInspect
{
    public static class CheckTrianglesInForest
    {
        public static string Run()
        {
            var sb = new StringBuilder();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Vector3 p = r.transform.position;
                if (p.x > -100f && p.x < -55f && p.z > -25f && p.z < 20f && (r.transform.root.name == "RegionD_Forest" || r.transform.root.name == "RegionE_Meadow"))
                {
                    if (r.name.Contains("LOD0") && r.bounds.size.y > 4f)
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        sb.AppendLine($"{r.transform.parent.name}/{r.name} pos={p:F1} size={r.bounds.size:F1} tris={(mf && mf.sharedMesh ? mf.sharedMesh.triangles.Length/3 : -1)}");
                    }
                }
            }
            // Also check Tree_ProFir_B prefab submesh edge lengths!
            var pb = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Tree_ProFir_B.prefab");
            if (pb != null)
            {
                sb.AppendLine("Tree_ProFir_B:");
                foreach (var mf in pb.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh;
                    var mr = mf.GetComponent<MeshRenderer>();
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        var tris = m.GetTriangles(s);
                        var verts = m.vertices;
                        float maxE = 0f;
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                            maxE = Mathf.Max(maxE, Vector3.Distance(verts[tris[t]], verts[tris[t+1]]), Vector3.Distance(verts[tris[t+1]], verts[tris[t+2]]));
                        sb.AppendLine($"  {mf.name} sub[{s}] mat={(s < mr.sharedMaterials.Length && mr.sharedMaterials[s] ? mr.sharedMaterials[s].name : "null")} tris={tris.Length/3} maxE={maxE:F2}");
                    }
                }
            }
            return sb.ToString();
        }
    }
}
