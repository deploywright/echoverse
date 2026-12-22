using System.Text;
using UnityEngine;

namespace AgentInspect
{
    public static class InspectHighAltitude
    {
        public static string Check()
        {
            var sb = new StringBuilder();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.bounds.max.y > 46f && !r.name.StartsWith("ValleyTerrain") && !r.name.Contains("Sky") && !r.name.Contains("ProConifer") && !r.name.Contains("ProForest") && !r.name.Contains("Tree_"))
                    sb.AppendLine($"{r.name} ({r.GetType().Name}) pos={r.transform.position:F1} maxY={r.bounds.max.y:F1} mat={(r.sharedMaterial ? r.sharedMaterial.name : "null")}");
            }
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                sb.AppendLine($"PS: {ps.name} pos={ps.transform.position:F1} active={ps.gameObject.activeInHierarchy} playOnAwake={ps.main.playOnAwake} emission={ps.emission.enabled}");
            return sb.ToString();
        }
    }
}
