using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using Echoverse.World;
using Echoverse.Exploration;
using Echoverse.Systems;

namespace AgentInspect
{
    public static class ProWorldInspect
    {
        public static string DiagnoseScene()
        {
            var sb = new StringBuilder();

            // 1. Waterfall & ValleyEnvironmentVisualController
            var vis = UnityEngine.Object.FindFirstObjectByType<ValleyEnvironmentVisualController>();
            if (vis == null)
            {
                sb.AppendLine("VISUAL_CTRL: NULL");
            }
            else
            {
                var fields = vis.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                sb.AppendLine("VISUAL_CTRL fields (Renderer/Transform/GameObject/Material):");
                foreach (var f in fields)
                {
                    if (typeof(Component).IsAssignableFrom(f.FieldType) || typeof(GameObject).IsAssignableFrom(f.FieldType))
                    {
                        var val = f.GetValue(vis);
                        sb.AppendLine($"  {f.Name} ({f.FieldType.Name}) = {(val == null || val.Equals(null) ? "NULL/MISSING" : val.ToString())}");
                    }
                }
            }

            var gorge = GameObject.Find("RegionC_WaterfallGorge");
            if (gorge != null)
            {
                sb.AppendLine("RegionC_WaterfallGorge children:");
                foreach (Transform t in gorge.GetComponentsInChildren<Transform>(true))
                    sb.AppendLine($"  {t.name} pos={t.position} active={t.gameObject.activeSelf}");
            }

            // 2. Shadow-casting lights
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int dirShadows = 0, extraShadows = 0;
            sb.AppendLine("Shadow-casting additional lights:");
            foreach (var l in lights)
            {
                if (l.shadows != LightShadows.None)
                {
                    if (l.type == LightType.Directional) dirShadows++;
                    else
                    {
                        extraShadows++;
                        sb.AppendLine($"  {l.name} type={l.type} shadows={l.shadows} res={l.shadowResolution} range={l.range} pos={l.transform.position}");
                    }
                }
            }
            sb.AppendLine($"Total lights={lights.Length}, dirShadows={dirShadows}, extraShadows={extraShadows}");

            // 3. Player & Horse ground / overlap probes
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            if (player != null)
            {
                float py = WorldTopology.SampleHeight(player.transform.position.x, player.transform.position.z);
                sb.AppendLine($"Player pos={player.transform.position} topoY={py:F2} active={player.gameObject.activeInHierarchy}");
            }
            if (horse != null)
            {
                float hy = WorldTopology.SampleHeight(horse.transform.position.x, horse.transform.position.z);
                var cc = horse.GetComponent<CharacterController>();
                var rb = horse.GetComponent<Rigidbody>();
                var agent = horse.GetComponent<NavMeshAgent>();
                sb.AppendLine($"Horse pos={horse.transform.position} topoY={hy:F2} cc={(cc ? cc.enabled.ToString() : "none")} rb={(rb ? rb.isKinematic.ToString() : "none")} agent={(agent ? agent.enabled.ToString() : "none")}");
                sb.AppendLine($"Horse flags: alignFront={horse.alignFrontHooves} alignHind={horse.alignHindHooves} gait={horse.CurrentGait} speed={horse.CurrentSpeedMetersPerSec}");
                var cols = Physics.OverlapSphere(horse.transform.position + Vector3.up * 0.8f, 2.5f);
                foreach (var c in cols)
                {
                    if (!c.transform.IsChildOf(horse.transform) && !c.name.StartsWith("ValleyTerrain"))
                        sb.AppendLine($"  Horse nearby collider: {c.name} (layer={LayerMask.LayerToName(c.gameObject.layer)}, trigger={c.isTrigger}) at {c.bounds.center} size={c.bounds.size}");
                }
            }

            // 4. Waypoint probes for failing PlayableValley routes
            Vector2[] probeWaypoints = {
                new Vector2(-32.57f, 22.00f),
                new Vector2(-20.28f, -122.00f),
                new Vector2(32.00f, 103.00f),
                new Vector2(38.00f, 122.00f),
                new Vector2(29.00f, 121.50f),
                new Vector2(34.50f, 122.00f)
            };
            sb.AppendLine("Failing Waypoint Ground & Obstacle Probes:");
            foreach (var wp in probeWaypoints)
            {
                float ty = WorldTopology.SampleHeight(wp.x, wp.y);
                Vector3 pos = new Vector3(wp.x, ty, wp.y);
                bool inWater = WorldTopology.IsInRiverOrLakeWater(wp.x, wp.y, out float waterY);
                float hx = WorldTopology.SampleHeight(wp.x + 1f, wp.y) - WorldTopology.SampleHeight(wp.x - 1f, wp.y);
                float hz = WorldTopology.SampleHeight(wp.x, wp.y + 1f) - WorldTopology.SampleHeight(wp.x, wp.y - 1f);
                float slopeDeg = Mathf.Atan(Mathf.Sqrt(hx * hx + hz * hz) * 0.5f) * Mathf.Rad2Deg;
                sb.AppendLine($"  WP ({wp.x:F2}, {wp.y:F2}): topoY={ty:F2}, slope={slopeDeg:F1}deg, water={inWater}(y={waterY:F2})");
                foreach (var c in Physics.OverlapSphere(pos + Vector3.up * 1.2f, 5.0f))
                {
                    if (!c.name.StartsWith("ValleyTerrain"))
                        sb.AppendLine($"    Near collider: {GetPath(c.transform)} type={c.GetType().Name} trigger={c.isTrigger} bounds=({c.bounds.min.ToString("F1")}..{c.bounds.max.ToString("F1")})");
                }
                // Check raycast terrain vs topoY
                if (Physics.Raycast(new Vector3(wp.x, 300f, wp.y), Vector3.down, out RaycastHit hit, 400f, ~0, QueryTriggerInteraction.Ignore))
                    sb.AppendLine($"    Top raycast hit: {GetPath(hit.collider.transform)} y={hit.point.y:F2} normal={hit.normal:F2}");
            }

            // 5. Also sample along segment approaching (-32.57, 22), (-20.28, -122), (32, 103), (38, 122)
            // Find where the 29.3m / 32.5m / 21.9m / 3.98m stop circles are!
            sb.AppendLine("Buildings & DOCK material/ground check:");
            string[] structNames = { "Inn", "Building_Inn", "Dock_Pier", "Dock_Small", "LakeDock", "RiverDock" };
            foreach (var sn in structNames)
            {
                var go = GameObject.Find(sn);
                if (go == null) continue;
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                sb.AppendLine($"  Found {sn} at {go.transform.position}: renderers={renderers.Length}");
                foreach (var r in renderers)
                {
                    var b = r.bounds;
                    float gy = WorldTopology.SampleHeight(b.center.x, b.center.z);
                    string matNames = "";
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) { matNames += "NULL,"; continue; }
                        bool hasTex = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null;
                        bool hasMainTex = m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null;
                        matNames += $"{m.name}[shader={m.shader.name},baseTex={hasTex},mainTex={hasMainTex}], ";
                    }
                    sb.AppendLine($"    {r.name}: boundsY=({b.min.y:F2}..{b.max.y:F2}) topoY={gy:F2} mats={matNames}");
                }
            }

            // Check RegionJ_Settlement all buildings & props grounding
            var regJ = GameObject.Find("RegionJ_Settlement");
            if (regJ != null)
            {
                sb.AppendLine("RegionJ_Settlement buildings & large objects:");
                foreach (Transform child in regJ.transform)
                {
                    var rs = child.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length == 0) continue;
                    Bounds cb = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) cb.Encapsulate(rs[i].bounds);
                    float gy = WorldTopology.SampleHeight(cb.center.x, cb.center.z);
                    sb.AppendLine($"  {child.name} pos={child.position:F2} minY={cb.min.y:F2} topoY={gy:F2} diff={cb.min.y - gy:F2}");
                }
            }

            // Check all Regions B, G, H, I, K, L for floating/buried renderers > 0.6m off terrain
            string[] regions = { "RegionB_River", "RegionG_Overlook", "RegionH_Rockfall", "RegionI_Campsite", "RegionK_Wildlife", "RegionL_Lighting" };
            foreach (var rn in regions)
            {
                var rg = GameObject.Find(rn);
                if (rg == null) { sb.AppendLine($"{rn}: NOT FOUND"); continue; }
                int badCount = 0;
                sb.AppendLine($"{rn} children grounding outliers (|minY - topoY| > 0.6m):");
                foreach (Transform child in rg.transform)
                {
                    var rs = child.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length == 0) continue;
                    Bounds cb = rs[0].bounds;
                    for (int i = 1; i < rs.Length; i++) cb.Encapsulate(rs[i].bounds);
                    float gy = WorldTopology.SampleHeight(cb.center.x, cb.center.z);
                    float diff = cb.min.y - gy;
                    if (Mathf.Abs(diff) > 0.6f)
                    {
                        badCount++;
                        if (badCount <= 12)
                            sb.AppendLine($"  {child.name} pos={child.position:F2} minY={cb.min.y:F2} topoY={gy:F2} diff={diff:F2}");
                    }
                }
                sb.AppendLine($"  Total >0.6m outliers in {rn}: {badCount}");
            }

            string outPath = "Temp/ProWorldDiagnosis.txt";
            File.WriteAllText(outPath, sb.ToString());
            return $"Wrote {outPath} ({sb.Length} chars)";
        }

        private static string GetPath(Transform t)
        {
            string p = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                p = t.name + "/" + p;
            }
            return p;
        }
    }
}
