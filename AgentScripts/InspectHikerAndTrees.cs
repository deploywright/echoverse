using System.Text;
using UnityEngine;
using UnityEditor;

namespace AgentInspect
{
    public static class InspectHikerAndTrees
    {
        public static string Check()
        {
            var sb = new StringBuilder();
            var player = GameObject.Find("Player_Explorer");
            if (player != null)
            {
                var anim = player.GetComponentInChildren<Animator>(true);
                sb.AppendLine($"Player anim: {(anim ? anim.name : "null")} avatar={(anim && anim.avatar ? anim.avatar.name + " human=" + anim.avatar.isHuman + " valid=" + anim.avatar.isValid : "NULL")} ctrl={(anim && anim.runtimeAnimatorController ? anim.runtimeAnimatorController.name : "null")} rootBone={(anim ? anim.transform.name : "-")}");
                var lArm = Find(player.transform, "LeftArm");
                var lFore = Find(player.transform, "LeftForeArm");
                sb.AppendLine($"Player Armature check: LeftArm={(lArm ? GetRelPath(anim.transform, lArm) : "missing")} LeftForeArm={(lFore ? GetRelPath(anim.transform, lFore) : "missing")}");
            }
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Echoverse/Animations/Ranger_Idle.anim");
            if (idle != null)
            {
                var bindings = AnimationUtility.GetCurveBindings(idle);
                sb.AppendLine($"Ranger_Idle len={idle.length:F2} curves={bindings.Length}");
                int shown = 0;
                foreach (var b in bindings)
                    if ((b.path.Contains("LeftArm") || b.path.Contains("RightArm")) && shown < 10)
                    {
                        var c = AnimationUtility.GetEditorCurve(idle, b);
                        sb.AppendLine($"  curve {b.path}.{b.propertyName} v0={(c != null ? c.Evaluate(0f).ToString("F3") : "null")}");
                        shown++;
                    }
            }
            var boatIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Echoverse/Animations/Ranger_BoatSitIdle.anim");
            if (boatIdle != null)
            {
                var bindings = AnimationUtility.GetCurveBindings(boatIdle);
                sb.AppendLine($"Ranger_BoatSitIdle len={boatIdle.length:F2} curves={bindings.Length}");
                int shown = 0;
                foreach (var b in bindings)
                    if ((b.path.Contains("LeftUpLeg") || b.path.Contains("Hips") || b.path.Contains("LeftArm")) && shown < 12)
                    {
                        var c = AnimationUtility.GetEditorCurve(boatIdle, b);
                        sb.AppendLine($"  curve {b.path}.{b.propertyName} v0={(c != null ? c.Evaluate(0f).ToString("F3") : "null")}");
                        shown++;
                    }
            }
            // Check Horse tail bone curve
            var horseIdle = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Echoverse/Animations/Horse_Pro_Idle.anim");
            if (horseIdle == null)
                foreach (var g in AssetDatabase.FindAssets("t:AnimationClip Horse"))
                    sb.AppendLine("HorseClip: " + AssetDatabase.GUIDToAssetPath(g));

            // Check what black triangle tree prefabs are in RegionD_Forest
            var regD = GameObject.Find("RegionD_Forest");
            if (regD != null)
            {
                int proFirCount = 0, proConiferCount = 0, firMid = 0, pineYoung = 0, treeSmall = 0, coniferB = 0;
                foreach (Transform c in regD.transform)
                {
                    if (c.name.Contains("Tree_ProFir")) proFirCount++;
                    else if (c.name.StartsWith("ProConifer")) proConiferCount++;
                    else if (c.name.Contains("Tree_FirMid")) firMid++;
                    else if (c.name.Contains("Tree_PineYoung")) pineYoung++;
                    else if (c.name.Contains("Tree_Small")) treeSmall++;
                    else if (c.name.Contains("Conifer")) coniferB++;
                }
                sb.AppendLine($"RegionD counts: ProFir={proFirCount}, ProConiferSwapped={proConiferCount}, FirMid={firMid}, PineYoung={pineYoung}, TreeSmall={treeSmall}, OtherConifer={coniferB}");
            }

            // Check Tree_FirMid_A and Tree_ProFir_A material details
            foreach (var p in new[] { "Assets/Echoverse/Prefabs/Nature/Tree_ProFir_A.prefab", "Assets/Echoverse/Prefabs/Nature/Tree_FirMid_A.prefab", "Assets/Echoverse/Prefabs/Nature/Tree_PineYoung_A.prefab" })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go == null) { sb.AppendLine("MISSING " + p); continue; }
                sb.AppendLine("PREFAB " + p);
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    string ms = "";
                    foreach (var m in r.sharedMaterials)
                        if (m) ms += $"{m.name}[{m.shader.name},cut={(m.HasProperty("_Cutoff") ? m.GetFloat("_Cutoff").ToString("F2") : "-")}] ";
                    sb.AppendLine($"  {r.name}: {ms}");
                }
            }
            return sb.ToString();
        }
        static Transform Find(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; }
        static string GetRelPath(Transform root, Transform t) { string p = t.name; while (t.parent != null && t.parent != root) { t = t.parent; p = t.name + "/" + p; } return p; }
    }
}
