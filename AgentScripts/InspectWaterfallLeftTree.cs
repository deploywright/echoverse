using System.Text;
using UnityEngine;

namespace AgentInspect
{
    public static class InspectWaterfallLeftTree
    {
        public static string Run()
        {
            var sb = new StringBuilder();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Vector3 p = r.transform.position;
                if (p.x > -36f && p.x < -12f && p.z > 25f && p.z < 52f && r.bounds.size.y > 4f)
                {
                    sb.AppendLine($"WF_LEFT_TREE: {GetPath(r.transform)} pos={p:F1} size={r.bounds.size:F1}");
                    foreach (var m in r.sharedMaterials)
                        if (m) sb.AppendLine($"  mat={m.name} shader={m.shader.name} tex={(m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap")?.name : (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex")?.name : "none"))}");
                }
            }
            var mfGo = GameObject.Find("Tree_MatureFir_C_LOD0");
            if (mfGo != null)
            {
                var r = mfGo.GetComponent<Renderer>();
                sb.AppendLine($"FallCrown: {GetPath(mfGo.transform)} mat={(r && r.sharedMaterial ? r.sharedMaterial.name : "null")}");
            }
            // Check ALL tree objects in ALL regions that are NOT ProFir or MatureBroadleaf
            var unknown = new System.Collections.Generic.HashSet<string>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.name.Contains("LOD0") && r.bounds.size.y > 5f)
                {
                    string root = r.transform.parent ? r.transform.parent.name : r.name;
                    if (!root.Contains("ProFir") && !root.Contains("Broadleaf") && !root.Contains("Inn") && !root.Contains("House") && !root.Contains("Bridge") && !root.Contains("Gazebo") && !root.Contains("Windmill") && !root.Contains("Watermill") && !root.Contains("Blacksmith") && !root.Contains("WaterGate"))
                        unknown.Add($"{r.transform.root.name}/{root}/{r.name}");
                }
            }
            sb.AppendLine("Other tall LOD0 objects:");
            foreach (var u in unknown) sb.AppendLine("  " + u);
            return sb.ToString();
        }
        static string GetPath(Transform t) { string p = t.name; while (t.parent != null) { t = t.parent; p = t.name + "/" + p; } return p; }
    }
}
