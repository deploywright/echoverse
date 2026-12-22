using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace AgentInspect
{
    public static class InspectTreesAndMats
    {
        public static string Run()
        {
            var sb = new StringBuilder();
            var d = GameObject.Find("RegionD_Forest");
            if (d != null)
            {
                var counts = new System.Collections.Generic.Dictionary<string, int>();
                var sampleShown = new System.Collections.Generic.HashSet<string>();
                foreach (Transform t in d.transform)
                {
                    string key = t.name;
                    counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
                    if (!sampleShown.Contains(key))
                    {
                        sampleShown.Add(key);
                        sb.AppendLine($"SAMPLE {key} pos={t.position:F2} scale={t.localScale:F2}");
                        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                        {
                            string mats = "";
                            foreach (var m in r.sharedMaterials)
                            {
                                if (m == null) { mats += "NULL,"; continue; }
                                Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null);
                                Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.magenta);
                                mats += $"{m.name}({m.shader.name}, tex={(tex ? tex.name : "NONE")}, col={col}) ";
                            }
                            sb.AppendLine($"  rend {r.name}: {mats}");
                        }
                    }
                }
                sb.AppendLine("RegionD_Forest counts:");
                foreach (var kv in counts) sb.AppendLine($"  {kv.Key}: {kv.Value}");
            }

            var vgi = UnityEngine.Object.FindFirstObjectByType<Echoverse.Systems.ValleyGrassInstancer>();
            if (vgi != null)
            {
                var m = vgi.meadowGrassMaterial;
                sb.AppendLine($"GrassInstancer: count={vgi.targetGrassClumps}, mesh={(vgi.grassClumpMesh ? vgi.grassClumpMesh.name : "null")}, mat={(m ? m.name + " shader=" + m.shader.name : "null")}");
                if (m != null)
                {
                    Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null);
                    Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.magenta);
                    sb.AppendLine($"  Grass mat tex={(tex ? tex.name : "NONE")}, col={col}, cutoff={(m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff").ToString() : "none")}");
                }
            }

            // Check stray wooden_lantern_01 objects
            foreach (var g in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g.name.Contains("wooden_lantern") || g.name.Contains("Barrel") || g.name.Contains("Crate") || g.name.Contains("Toolbox"))
                    sb.AppendLine($"PROP {g.name} parent={(g.transform.parent ? g.transform.parent.name : "ROOT")} pos={g.transform.position:F2}");
            }

            // Check Windmill & nearby trees
            var h = GameObject.Find("RegionH_WindmillHill");
            if (h != null)
                foreach (Transform t in h.transform)
                    sb.AppendLine($"RegionH: {t.name} pos={t.position:F2}");

            // Check RegionL_CelebrationArea lights & fire
            var regL = GameObject.Find("RegionL_CelebrationArea");
            if (regL != null)
            {
                sb.AppendLine("RegionL_CelebrationArea children:");
                foreach (Transform t in regL.transform)
                    sb.AppendLine($"  {t.name} pos={t.position:F2} active={t.gameObject.activeSelf} lights={t.GetComponentsInChildren<Light>(true).Length}");
            }

            File.WriteAllText("Temp/TreesAndMats.txt", sb.ToString());
            return $"OK ({sb.Length} chars)";
        }
    }
}
