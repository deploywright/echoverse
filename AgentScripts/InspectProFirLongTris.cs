using System.Text;
using UnityEngine;
using UnityEditor;

namespace AgentInspect
{
    public static class InspectProFirLongTris
    {
        public static string Run()
        {
            var sb = new StringBuilder();
            foreach (var p in new[] { "Assets/Echoverse/Prefabs/Nature/Tree_ProFir_A.prefab", "Assets/Echoverse/Prefabs/Nature/Tree_ProFir_B.prefab" })
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var mf = pf.GetComponentInChildren<MeshFilter>();
                var mr = mf.GetComponent<MeshRenderer>();
                var m = mf.sharedMesh;
                var v = m.vertices;
                sb.AppendLine(p + " bounds=" + m.bounds);
                for (int s = 0; s < m.subMeshCount; s++)
                {
                    var tris = m.GetTriangles(s);
                    int big = 0;
                    string sample = "";
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        Vector3 a = v[tris[t]], b = v[tris[t+1]], c = v[tris[t+2]];
                        float mx = Mathf.Max(Vector3.Distance(a,b), Vector3.Distance(b,c), Vector3.Distance(c,a));
                        if (mx > 0.7f)
                        {
                            big++;
                            if (big <= 4) sample += $"[({a.x:F1},{a.y:F1},{a.z:F1})-({b.x:F1},{b.y:F1},{b.z:F1})-({c.x:F1},{c.y:F1},{c.z:F1}) L={mx:F2}] ";
                        }
                    }
                    sb.AppendLine($"  sub[{s}] {mr.sharedMaterials[s]?.name}: tris={tris.Length/3}, edges>0.7m={big} {sample}");
                }
            }
            return sb.ToString();
        }
    }
}
