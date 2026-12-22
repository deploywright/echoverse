using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Echoverse.World;
using Echoverse.Exploration;

namespace AgentInspect
{
    public static class ProWorldSceneScan
    {
        public static string Scan()
        {
            var sb = new StringBuilder();
            var scene = SceneManager.GetActiveScene();
            sb.AppendLine($"Scene: {scene.name} ({scene.path})");
            foreach (var r in scene.GetRootGameObjects())
                sb.AppendLine($"ROOT: {r.name} active={r.activeSelf} children={r.transform.childCount}");

            sb.AppendLine("\nLarge non-terrain Colliders (> 12m size in X or Z):");
            foreach (var col in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (col.name.StartsWith("ValleyTerrain")) continue;
                var b = col.bounds;
                if (b.size.x > 12f || b.size.z > 12f)
                    sb.AppendLine($"  {GetPath(col.transform)} ({col.GetType().Name}, trig={col.isTrigger}) center={b.center:F1} size={b.size:F1} layer={LayerMask.LayerToName(col.gameObject.layer)}");
            }

            sb.AppendLine("\nApproach colliders near (-18..15, -124..-119) and (-45..45, 18..130):");
            foreach (var col in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (col.name.StartsWith("ValleyTerrain")) continue;
                var b = col.bounds;
                if ((b.max.x >= -25 && b.min.x <= 25 && b.max.z >= -130 && b.min.z <= -115) ||
                    (b.max.x >= -40 && b.min.x <= 42 && b.max.z >= 15 && b.min.z <= 130))
                {
                    if (col.name.Contains("Bridge") || col.name.Contains("Dock") || col.name.Contains("Gorge") || b.size.x > 6f || b.size.z > 6f)
                        sb.AppendLine($"  [{GetPath(col.transform)}] min={b.min:F2} max={b.max:F2} size={b.size:F2}");
                }
            }

            // Also check all renderers in ALL roots for >0.8m vertical offset vs topoY
            sb.AppendLine("\nOutlier root objects (minY - topoY > 0.8 or < -1.8, excluding terrain/water/sky/particles):");
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.StartsWith("ValleyTerrain") || root.name.Contains("Sky") || root.name.Contains("Camera") || root.name.Contains("Engine")) continue;
                int shown = 0;
                foreach (Transform t in root.transform)
                {
                    if (t.name.Contains("Water") || t.name.Contains("Stream") || t.name.Contains("Waterfall") || t.name.Contains("PS") || t.name.Contains("Snow") || t.name.Contains("Mist")) continue;
                    var rs = t.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length == 0) continue;
                    Bounds cb = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) cb.Encapsulate(rs[i].bounds);
                    float gy = WorldTopology.SampleHeight(cb.center.x, cb.center.z);
                    float diff = cb.min.y - gy;
                    if ((diff > 0.8f || diff < -1.8f) && shown < 25)
                    {
                        shown++;
                        sb.AppendLine($"  [{root.name}] {t.name} pos={t.position:F2} boundsMinY={cb.min.y:F2} topoY={gy:F2} diff={diff:F2}");
                    }
                }
            }

            File.WriteAllText("Temp/ProWorldSceneScan.txt", sb.ToString());
            return $"OK ({sb.Length} chars)";
        }

        private static string GetPath(Transform t)
        {
            string p = t.name;
            while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }
}
