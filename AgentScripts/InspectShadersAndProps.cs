using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;

namespace AgentInspect
{
    public static class InspectShadersAndProps
    {
        public static string Run()
        {
            var sb = new StringBuilder();

            // 1. Check ProFir materials & textures
            string[] prefabs = {
                "Assets/Echoverse/Prefabs/Nature/Tree_ProFir_A.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_ProFir_B.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_ConiferTall_A.prefab",
                "Assets/Echoverse/Prefabs/Props/Prop_LanternPost.prefab"
            };
            foreach (var p in prefabs)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go == null) { sb.AppendLine($"MISSING PREFAB: {p}"); continue; }
                sb.AppendLine($"PREFAB: {p}");
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    sb.AppendLine($"  child {r.name} active={r.gameObject.activeSelf} localPos={r.transform.localPosition:F2} bounds={r.bounds.size:F2}");
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        string surf = m.HasProperty("_Surface") ? m.GetFloat("_Surface").ToString() : "-";
                        string clip = m.HasProperty("_AlphaClip") ? m.GetFloat("_AlphaClip").ToString() : "-";
                        string cull = m.HasProperty("_Cull") ? m.GetFloat("_Cull").ToString() : "-";
                        string cut = m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff").ToString() : "-";
                        Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null);
                        sb.AppendLine($"    mat={m.name} shader={m.shader.name} tex={(t ? t.name : "none")} surf={surf} alphaClip={clip} cull={cull} cutoff={cut}");
                    }
                }
            }

            // 2. Check GrassClump_Diff texture RGB brightness
            var grassTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Echoverse/Textures/Custom/GrassClump_Diff.png");
            if (grassTex != null)
            {
                sb.AppendLine($"GrassClump_Diff found: {grassTex.width}x{grassTex.height}");
            }
            var grassMats = AssetDatabase.FindAssets("t:Material Grass");
            foreach (var guid in grassMats)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null)
                {
                    Texture t = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : (m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null);
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                    sb.AppendLine($"GrassMat {path}: shader={m.shader.name} tex={(t ? t.name : "none")} baseCol={c} sss={(m.HasProperty("_SubsurfaceColor") ? m.GetColor("_SubsurfaceColor").ToString() : "-")}");
                }
            }

            // 3. Check Terrain Material properties
            var terrObj = GameObject.Find("ValleyTerrain");
            if (terrObj != null)
            {
                var mr = terrObj.GetComponentInChildren<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null)
                {
                    var tm = mr.sharedMaterial;
                    sb.AppendLine($"TerrainMat: {tm.name} shader={tm.shader.name}");
                    for (int i = 0; i < ShaderUtil.GetPropertyCount(tm.shader); i++)
                    {
                        string pname = ShaderUtil.GetPropertyName(tm.shader, i);
                        var ptype = ShaderUtil.GetPropertyType(tm.shader, i);
                        if (ptype == ShaderUtil.ShaderPropertyType.Float || ptype == ShaderUtil.ShaderPropertyType.Range)
                            sb.AppendLine($"  {pname} = {tm.GetFloat(pname)}");
                        else if (ptype == ShaderUtil.ShaderPropertyType.Color)
                            sb.AppendLine($"  {pname} = {tm.GetColor(pname)}");
                        else if (ptype == ShaderUtil.ShaderPropertyType.TexEnv)
                            sb.AppendLine($"  {pname} = {(tm.GetTexture(pname) ? tm.GetTexture(pname).name : "null")}");
                    }
                }
            }

            // 4. Check wooden_lantern_01 parent chain in scene (why at 44, 39.5, 125.6)
            foreach (var g in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g.name == "Prop_LanternPost")
                {
                    var rs = g.GetComponentsInChildren<Renderer>(true);
                    sb.AppendLine($"Prop_LanternPost at {g.transform.position:F2} parent={(g.transform.parent ? g.transform.parent.name : "ROOT")} renderers={rs.Length} activeRends={CountActive(rs)}");
                }
            }

            File.WriteAllText("Temp/ShadersAndProps.txt", sb.ToString());
            return $"OK ({sb.Length} chars)";
        }

        private static int CountActive(Renderer[] rs)
        {
            int n = 0; foreach (var r in rs) if (r.gameObject.activeSelf && r.enabled) n++; return n;
        }

        public static string InspectGateAndWaterfall()
        {
            var sb = new StringBuilder();
            var g = GameObject.Find("Mechanical_WaterGate");
            if (g != null)
            {
                sb.AppendLine($"WaterGate pos={g.transform.position:F2} rot={g.transform.eulerAngles:F1} scale={g.transform.localScale:F2}");
                foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                    sb.AppendLine($"  {r.name}: boundsMin={r.bounds.min:F2} max={r.bounds.max:F2} mat={(r.sharedMaterial ? r.sharedMaterial.name : "null")}");
            }
            var w = GameObject.Find("WaterfallSheet");
            if (w != null)
            {
                var r = w.GetComponentInChildren<Renderer>(true);
                sb.AppendLine($"WaterfallSheet pos={w.transform.position:F2} boundsMin={(r ? r.bounds.min.ToString("F2") : "none")} max={(r ? r.bounds.max.ToString("F2") : "none")}");
            }
            var pp = GameObject.Find("PlungePoolWater");
            if (pp != null)
            {
                var r = pp.GetComponentInChildren<Renderer>(true);
                sb.AppendLine($"PlungePoolWater pos={pp.transform.position:F2} rend={(r ? r.GetType().Name : "null")} boundsMin={(r ? r.bounds.min.ToString("F2") : "none")} max={(r ? r.bounds.max.ToString("F2") : "none")}");
            }
            // Also check Rock_WaterfallCliff_A and Rock_GorgeWall_A mesh bounds
            string[] mpaths = {
                "Assets/ThirdParty/PolyHaven/Models/coastal_cliff_04/coastal_cliff_04.fbx",
                "Assets/ThirdParty/PolyHaven/Models/coastal_cliff_01/coastal_cliff_01.fbx"
            };
            foreach (var asset in AssetDatabase.FindAssets("Rock_WaterfallCliff_A"))
            {
                var p = AssetDatabase.GUIDToAssetPath(asset);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null)
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh) sb.AppendLine($"Mesh {p} -> {mf.sharedMesh.name}: bounds={mf.sharedMesh.bounds.size:F2}");
            }
            // Check HorseStartXZ distance to Building_Inn
            var inn = GameObject.Find("Building_Inn");
            if (inn != null)
            {
                var b = inn.GetComponentInChildren<Collider>();
                sb.AppendLine($"Building_Inn collider bounds: min={b.bounds.min:F2} max={b.bounds.max:F2}");
            }
            return sb.ToString();
        }

        public static string InspectHikerArms()
        {
            var sb = new StringBuilder();
            var p = GameObject.Find("Player_Explorer");
            if (p == null) return "no player";
            foreach (var name in new[] { "LeftShoulder", "LeftArm", "LeftForeArm", "RightShoulder", "RightArm", "RightForeArm" })
            {
                Transform found = null;
                foreach (var t in p.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) { found = t; break; }
                if (found != null)
                {
                    Vector3 childDir = found.childCount > 0 ? (found.GetChild(0).position - found.position).normalized : Vector3.zero;
                    sb.AppendLine($"{name}: localRot={found.localRotation.eulerAngles:F1} quat={found.localRotation} childDirWS={childDir:F2} localUp={found.up:F2} localRight={found.right:F2} localFwd={found.forward:F2}");
                }
            }
            return sb.ToString();
        }
    }
}
