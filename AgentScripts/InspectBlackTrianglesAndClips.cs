using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor;

namespace AgentInspect
{
    public static class InspectBlackTrianglesAndClips
    {
        public static string Run()
        {
            var sb = new StringBuilder();

            // 1. Check all AnimationControllers & Avatars
            foreach (var g in AssetDatabase.FindAssets("t:RuntimeAnimatorController", new[] { "Assets/Echoverse" }))
                sb.AppendLine("CTRL: " + AssetDatabase.GUIDToAssetPath(g));

            // 2. Inspect Horse_Rideable in scene
            var horse = GameObject.Find("Horse_Rideable");
            if (horse != null)
            {
                var anim = horse.GetComponentInChildren<Animator>(true);
                sb.AppendLine($"Scene Horse anim={(anim ? anim.name : "null")} avatar={(anim && anim.avatar ? anim.avatar.name : "NULL")} ctrl={(anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.name : "NULL")}");
            }

            // 3. Inspect Player_Explorer prefab itself
            var pPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Characters/Player_Explorer.prefab");
            if (pPrefab != null)
            {
                var pa = pPrefab.GetComponentInChildren<Animator>(true);
                sb.AppendLine($"Prefab Player anim={(pa ? pa.name : "null")} avatar={(pa && pa.avatar ? pa.avatar.name : "NULL")} ctrl={(pa && pa.runtimeAnimatorController ? pa.runtimeAnimatorController.name : "NULL")}");
            }
            var hPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Characters/Horse_Rideable.prefab");
            if (hPrefab != null)
            {
                var ha = hPrefab.GetComponentInChildren<Animator>(true);
                sb.AppendLine($"Prefab Horse anim={(ha ? ha.name : "null")} avatar={(ha && ha.avatar ? ha.avatar.name : "NULL")} ctrl={(ha && ha.runtimeAnimatorController ? ha.runtimeAnimatorController.name : "NULL")}");
            }

            // 4. Inspect Tree_ProFir_A & Tree_FirMid_A submesh triangle sizes and materials
            foreach (var path in new[] {
                "Assets/Echoverse/Prefabs/Nature/Tree_ProFir_A.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_FirMid_A.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_PineYoung_A.prefab"
            })
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (pf == null) continue;
                sb.AppendLine("TREE PREFAB: " + path);
                foreach (var mf in pf.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh;
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (m == null || mr == null) continue;
                    sb.AppendLine($"  {mf.name}: verts={m.vertexCount} submeshes={m.subMeshCount}");
                    var verts = m.vertices;
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        var tris = m.GetTriangles(s);
                        float maxEdge = 0f;
                        for (int t = 0; t + 2 < tris.Length; t += 3)
                        {
                            float e1 = Vector3.Distance(verts[tris[t]], verts[tris[t+1]]);
                            float e2 = Vector3.Distance(verts[tris[t+1]], verts[tris[t+2]]);
                            float e3 = Vector3.Distance(verts[tris[t+2]], verts[tris[t]]);
                            maxEdge = Mathf.Max(maxEdge, e1, e2, e3);
                        }
                        var mat = s < mr.sharedMaterials.Length ? mr.sharedMaterials[s] : null;
                        sb.AppendLine($"    sub[{s}] mat={(mat ? mat.name : "null")} tris={tris.Length/3} maxEdge={maxEdge:F2}m shader={(mat ? mat.shader.name : "-")}");
                    }
                }
            }

            // 5. Find floating ridge boulder near highland switchback ridge (Z in [135..170], X in [-55..15])
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.name.Contains("ValleyTerrain") || r.name.Contains("Water")) continue;
                Vector3 p = r.bounds.center;
                if (p.x > -60f && p.x < 18f && p.z > 130f && p.z < 175f && r.bounds.size.x > 1.5f)
                {
                    float gy = Echoverse.World.WorldTopology.SampleHeight(p.x, p.z);
                    if (r.bounds.min.y - gy > 0.35f)
                        sb.AppendLine($"RIDGE FLOATER: {r.transform.root.name}/{r.name} center={p:F1} minY={r.bounds.min.y:F2} topoY={gy:F2} diff={(r.bounds.min.y - gy):F2}");
                }
            }

            return sb.ToString();
        }

        public static string CheckControllersAndTail()
        {
            var sb = new StringBuilder();
            var rc = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Echoverse/Animations/RangerLocomotion.controller");
            var hc = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Echoverse/Animations/HorseLocomotion.controller");
            sb.AppendLine($"AssetDatabase: rc={(rc ? rc.name : "NULL")} hc={(hc ? hc.name : "NULL")}");

            var pPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Characters/Player_Explorer.prefab");
            if (pPf != null)
            {
                var anims = pPf.GetComponentsInChildren<Animator>(true);
                sb.AppendLine($"Player_Explorer.prefab Animator count={anims.Length}");
                foreach (var a in anims)
                    sb.AppendLine($"  {a.name}: ctrl={(a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "NULL")}");
            }
            var sceneP = GameObject.Find("Player_Explorer");
            if (sceneP != null)
            {
                var anims = sceneP.GetComponentsInChildren<Animator>(true);
                sb.AppendLine($"Scene Player_Explorer Animator count={anims.Length}");
                foreach (var a in anims)
                    sb.AppendLine($"  {a.name}: ctrl={(a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "NULL")}");
            }
            var hPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Characters/Horse_Rideable.prefab");
            if (hPf != null)
            {
                var anims = hPf.GetComponentsInChildren<Animator>(true);
                sb.AppendLine($"Horse_Rideable.prefab Animator count={anims.Length}");
                foreach (var a in anims)
                    sb.AppendLine($"  {a.name}: ctrl={(a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "NULL")}");
            }
            var sceneH = GameObject.Find("Horse_Rideable");
            if (sceneH != null)
            {
                var anims = sceneH.GetComponentsInChildren<Animator>(true);
                sb.AppendLine($"Scene Horse_Rideable Animator count={anims.Length}");
                foreach (var a in anims)
                    sb.AppendLine($"  {a.name}: ctrl={(a.runtimeAnimatorController ? a.runtimeAnimatorController.name : "NULL")}");
            }
            // Check Horse bones with "tail"
            if (sceneH != null)
                foreach (var t in sceneH.GetComponentsInChildren<Transform>(true))
                    if (t.name.ToLowerInvariant().Contains("tail"))
                        sb.AppendLine($"Horse Tail bone: {t.name} localRot={t.localRotation.eulerAngles:F1} childDir={(t.childCount > 0 ? (t.GetChild(0).position - t.position).normalized.ToString("F2") : "-")}");

            var hikerGlb = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Art/Professional/Characters/EchoverseHiker.glb");
            if (hikerGlb != null)
            {
                var ha = hikerGlb.GetComponentInChildren<Animator>(true);
                sb.AppendLine($"EchoverseHiker.glb Animator={(ha ? ha.name + " fileID=" + ha.GetInstanceID() : "NONE")}");
            }
            // Check serialized property m_Controller on Player_Explorer.prefab in memory!
            if (pPf != null)
            {
                var pa = pPf.GetComponentInChildren<Animator>(true);
                if (pa != null)
                {
                    var so = new SerializedObject(pa);
                    var sp = so.FindProperty("m_Controller");
                    sb.AppendLine($"Serialized m_Controller on Player_Explorer.prefab: objRef={(sp.objectReferenceValue ? sp.objectReferenceValue.name : "NULL")} instID={sp.objectReferenceInstanceIDValue}");
                }
            }
            return sb.ToString();
        }
    }
}
