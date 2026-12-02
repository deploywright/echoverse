using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace Echoverse.EditorTools
{
    public static class EchoverseAssetPrefabBuilder
    {
        private const string PrefabRoot = "Assets/Echoverse/Prefabs";
        private const string AnimRoot = "Assets/Echoverse/Animations";
        private const string FixedTexRoot = "Assets/Echoverse/Textures/ThirdPartyFixed";
        private const string FixedMatRoot = "Assets/Echoverse/Materials/ThirdPartyFixed";

        [MenuItem("Echoverse/Build Asset Prefabs & Animations")]
        public static string BuildAll()
        {
            EnsureFolders();

            int matFixes = FixAlphaCutoutAndMissingMaterials();
            var controllers = BuildWildlifeAnimators();
            var built = new List<string>();

            BuildNaturePrefabs(built);
            BuildRockPrefabs(built);
            BuildStructurePrefabs(built);
            BuildMechanicalPrefabs(built);
            BuildWildlifePrefabs(built, controllers);
            BuildPropPrefabs(built);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"Stage B Prefabs Built: {built.Count} prefabs, {controllers.Count} animators, {matFixes} material fixes.";
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                PrefabRoot,
                $"{PrefabRoot}/Nature",
                $"{PrefabRoot}/Rocks",
                $"{PrefabRoot}/Structures",
                $"{PrefabRoot}/Mechanical",
                $"{PrefabRoot}/Wildlife",
                $"{PrefabRoot}/Props",
                AnimRoot,
                FixedTexRoot,
                FixedMatRoot
            };
            foreach (var d in dirs)
            {
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            }
            AssetDatabase.Refresh();
        }

        private static int FixAlphaCutoutAndMissingMaterials()
        {
            int count = 0;

            // 1. Poly Haven fern_02 and shrub_01: combine _diff_1k.jpg + _alpha_1k.png into RGBA PNG
            var fernMat = CreateRgbaAlphaCutoutMaterial(
                "fern_02_Cutout",
                "Assets/ThirdParty/PolyHaven/Models/fern_02/textures/fern_02_diff_1k.jpg",
                "Assets/ThirdParty/PolyHaven/Models/fern_02/textures/fern_02_alpha_1k.png",
                $"{FixedTexRoot}/fern_02_rgba.png",
                new Color(0.95f, 1.0f, 0.92f),
                0.42f, 0.25f);
            if (fernMat != null) count++;

            var shrubMat = CreateRgbaAlphaCutoutMaterial(
                "shrub_01_Cutout",
                "Assets/ThirdParty/PolyHaven/Models/shrub_01/textures/shrub_01_diff_1k.jpg",
                "Assets/ThirdParty/PolyHaven/Models/shrub_01/textures/shrub_01_alpha_1k.png",
                $"{FixedTexRoot}/shrub_01_rgba.png",
                new Color(0.92f, 0.98f, 0.90f),
                0.40f, 0.20f);
            if (shrubMat != null) count++;

            // 2. AmbientCG textured bark material for CC0 Dead Pine & Fallen Logs
            var barkMat = CreateLitMaterial(
                "Bark012_Mat",
                "Assets/ThirdParty/AmbientCG/Bark012/Bark012_1K-JPG_Color.jpg",
                new Color(0.85f, 0.80f, 0.76f),
                0.18f,
                new Vector2(2f, 3f));
            if (barkMat != null) count++;

            var rockCragMat = CreateLitMaterial(
                "Rock058_Crag_Mat",
                "Assets/ThirdParty/AmbientCG/Rock058/Rock058_1K-JPG_Color.jpg",
                new Color(0.82f, 0.82f, 0.84f),
                0.22f,
                new Vector2(2f, 2f));
            if (rockCragMat != null) count++;

            var woodGateMat = CreateLitMaterial(
                "Wood049_Sluice_Mat",
                "Assets/ThirdParty/AmbientCG/Wood049/Wood049_1K-JPG_Color.jpg",
                new Color(0.75f, 0.65f, 0.56f),
                0.24f,
                new Vector2(2f, 2f));
            if (woodGateMat != null) count++;

            AssetDatabase.SaveAssets();
            return count;
        }

        private static Material CreateRgbaAlphaCutoutMaterial(
            string matName, string diffPath, string alphaPath, string outPngPath,
            Color tint, float cutoff, float smoothness)
        {
            Texture2D combined = AssetDatabase.LoadAssetAtPath<Texture2D>(outPngPath);
            if (combined == null)
            {
                EnsureReadableTexture(diffPath, true);
                EnsureReadableTexture(alphaPath, false);
                var diffTex = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
                var alphaTex = AssetDatabase.LoadAssetAtPath<Texture2D>(alphaPath);
                if (diffTex != null && alphaTex != null)
                {
                    int w = diffTex.width;
                    int h = diffTex.height;
                    var diffPixels = diffTex.GetPixels32();
                    var texOut = new Texture2D(w, h, TextureFormat.RGBA32, true, false);
                    var outPixels = new Color32[w * h];
                    for (int y = 0; y < h; y++)
                    {
                        float v = (y + 0.5f) / h;
                        for (int x = 0; x < w; x++)
                        {
                            float u = (x + 0.5f) / w;
                            Color c = diffPixels[y * w + x];
                            Color aCol = alphaTex.GetPixelBilinear(u, v);
                            byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(aCol.r * 255f), 0, 255);
                            outPixels[y * w + x] = new Color32((byte)(c.r * 255f), (byte)(c.g * 255f), (byte)(c.b * 255f), a);
                        }
                    }
                    texOut.SetPixels32(outPixels);
                    texOut.Apply();
                    File.WriteAllBytes(outPngPath, texOut.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(texOut);
                    AssetDatabase.ImportAsset(outPngPath, ImportAssetOptions.ForceUpdate);
                    var ti = AssetImporter.GetAtPath(outPngPath) as TextureImporter;
                    if (ti != null)
                    {
                        ti.alphaIsTransparency = true;
                        ti.sRGBTexture = true;
                        ti.mipmapEnabled = true;
                        ti.SaveAndReimport();
                    }
                    combined = AssetDatabase.LoadAssetAtPath<Texture2D>(outPngPath);
                }
            }

            string matPath = $"{FixedMatRoot}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", combined);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", cutoff);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Cull", 0f); // Double-sided foliage cards
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateLitMaterial(string matName, string diffPath, Color tint, float smoothness, Vector2 tiling)
        {
            string matPath = $"{FixedMatRoot}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureReadableTexture(string path, bool srgb)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            if (!ti.isReadable || ti.sRGBTexture != srgb)
            {
                ti.isReadable = true;
                ti.sRGBTexture = srgb;
                ti.SaveAndReimport();
            }
        }

        private static Dictionary<string, RuntimeAnimatorController> BuildWildlifeAnimators()
        {
            var result = new Dictionary<string, RuntimeAnimatorController>();

            // Quadruped species: integer parameter "State" (0=Idle, 1=Eat, 2=Walk, 3=Gallop)
            string[] quads = { "Deer", "Stag", "Fox", "Wolf" };
            foreach (var q in quads)
            {
                string glbPath = $"Assets/ThirdParty/Quaternius/Animals/{q}.glb";
                var clips = AssetDatabase.LoadAllAssetsAtPath(glbPath).OfType<AnimationClip>().ToList();
                var idleClip = CloneLoopingClip(FindClip(clips, "Idle"), $"{AnimRoot}/{q}_Idle.anim");
                var eatClip = CloneLoopingClip(FindClip(clips, "Eating") ?? idleClip, $"{AnimRoot}/{q}_Eating.anim");
                var walkClip = CloneLoopingClip(FindClip(clips, "Walk") ?? idleClip, $"{AnimRoot}/{q}_Walk.anim");
                var gallopClip = CloneLoopingClip(FindClip(clips, "Gallop") ?? walkClip, $"{AnimRoot}/{q}_Gallop.anim");

                string ctrlPath = $"{AnimRoot}/{q}.controller";
                var ctrl = CreateOrResetController(ctrlPath);
                ctrl.AddParameter("State", AnimatorControllerParameterType.Int);
                var sm = ctrl.layers[0].stateMachine;

                var stIdle = sm.AddState("Idle"); stIdle.motion = idleClip;
                var stEat = sm.AddState("Eat"); stEat.motion = eatClip;
                var stWalk = sm.AddState("Walk"); stWalk.motion = walkClip;
                var stGallop = sm.AddState("Gallop"); stGallop.motion = gallopClip;
                sm.defaultState = stIdle;

                AddIntTransition(sm, stIdle, 0);
                AddIntTransition(sm, stEat, 1);
                AddIntTransition(sm, stWalk, 2);
                AddIntTransition(sm, stGallop, 3);

                EditorUtility.SetDirty(ctrl);
                result[q] = ctrl;
            }

            // Single-clip flyers & swimmers
            var singleSpecies = new (string key, string glbPath, string clipMatch)[]
            {
                ("Fish1", "Assets/ThirdParty/Quaternius/Animals/Fish1.glb", "Swim"),
                ("Fish2", "Assets/ThirdParty/Quaternius/Animals/Fish2.glb", "Swim"),
                ("Bee",   "Assets/ThirdParty/Quaternius/Animals/Bee.glb",   "Flying"),
                ("Stork", "Assets/ThirdParty/ThreeJS/Stork.glb",            "stork"),
                ("Parrot","Assets/ThirdParty/ThreeJS/Parrot.glb",           "parrot")
            };
            foreach (var s in singleSpecies)
            {
                var clips = AssetDatabase.LoadAllAssetsAtPath(s.glbPath).OfType<AnimationClip>().ToList();
                var raw = FindClip(clips, s.clipMatch) ?? clips.FirstOrDefault();
                var loop = CloneLoopingClip(raw, $"{AnimRoot}/{s.key}_Loop.anim");
                var ctrl = CreateOrResetController($"{AnimRoot}/{s.key}.controller");
                var sm = ctrl.layers[0].stateMachine;
                var st = sm.AddState("Loop");
                st.motion = loop;
                sm.defaultState = st;
                EditorUtility.SetDirty(ctrl);
                result[s.key] = ctrl;
            }

            return result;
        }

        private static AnimationClip FindClip(List<AnimationClip> clips, string keyword)
        {
            var exact = clips.FirstOrDefault(c => c.name.EndsWith("|" + keyword, StringComparison.OrdinalIgnoreCase) || c.name.Equals(keyword, StringComparison.OrdinalIgnoreCase));
            return exact ?? clips.FirstOrDefault(c => c.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static AnimationClip CloneLoopingClip(AnimationClip source, string outPath)
        {
            if (source == null) return null;
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
            if (existing != null) AssetDatabase.DeleteAsset(outPath);

            var copy = UnityEngine.Object.Instantiate(source);
            copy.wrapMode = WrapMode.Loop;
            AssetDatabase.CreateAsset(copy, outPath);
            var settings = AnimationUtility.GetAnimationClipSettings(copy);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(copy, settings);
            EditorUtility.SetDirty(copy);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
        }

        private static AnimatorController CreateOrResetController(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path) != null)
                AssetDatabase.DeleteAsset(path);
            return AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        private static void AddIntTransition(AnimatorStateMachine sm, AnimatorState target, int val)
        {
            var t = sm.AddAnyStateTransition(target);
            t.hasExitTime = false;
            t.duration = 0.18f;
            t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.Equals, val, "State");
        }

        // ==================== PREFAB BUILDERS ====================

        private static void BuildNaturePrefabs(List<string> built)
        {
            var fernMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/fern_02_Cutout.mat");
            var shrubMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/shrub_01_Cutout.mat");
            var barkMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Bark012_Mat.mat");

            // Quaternius Trees (~9-11.5m real alpine valley scale)
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_Pine.prefab", "Assets/ThirdParty/Quaternius/Nature/PineTree_1.glb", 4.0f, true, AddCapsuleCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_PineSnow.prefab", "Assets/ThirdParty/Quaternius/Nature/PineTree_Snow_1.glb", 4.0f, true, AddCapsuleCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_Birch.prefab", "Assets/ThirdParty/Quaternius/Nature/BirchTree_1.glb", 3.1f, true, AddCapsuleCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_BirchB.prefab", "Assets/ThirdParty/Quaternius/Nature/BirchTree_2.glb", 3.2f, true, AddCapsuleCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_BirchAutumn.prefab", "Assets/ThirdParty/Quaternius/Nature/BirchTree_Autumn_1.glb", 3.1f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_BirchSnow.prefab", "Assets/ThirdParty/Quaternius/Nature/BirchTree_Snow_1.glb", 3.1f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_Oak.prefab", "Assets/ThirdParty/Quaternius/Nature/CommonTree_1.glb", 3.7f, true, AddCapsuleCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_OakB.prefab", "Assets/ThirdParty/Quaternius/Nature/CommonTree_2.glb", 3.6f, true, AddCapsuleCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_OakAutumn.prefab", "Assets/ThirdParty/Quaternius/Nature/CommonTree_Autumn_1.glb", 3.7f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_OakSnow.prefab", "Assets/ThirdParty/Quaternius/Nature/CommonTree_Snow_1.glb", 3.7f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Tree_DeadPine.prefab", "Assets/ThirdParty/CC0Tree/SM_DeadPineTree.fbx", 1.7f, true, barkMat, AddCapsuleCollider: true));

            // Composite Fallable Tree (trunk stump at base + toppleable trunk/canopy + detachable limb)
            var fallRoot = new GameObject("Tree_Fallable");
            var stump = InstantiateModelChild("Assets/ThirdParty/PolyHaven/Models/tree_stump_01/tree_stump_01.fbx", "Stump", fallRoot.transform, 1.3f, true);
            var topplePivot = new GameObject("TopplePivot");
            topplePivot.transform.SetParent(fallRoot.transform, false);
            topplePivot.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            var pineBody = InstantiateModelChild("Assets/ThirdParty/Quaternius/Nature/PineTree_1.glb", "Crown", topplePivot.transform, 3.8f, true);
            pineBody.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            var col = topplePivot.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 4.8f, 0f);
            col.radius = 0.55f;
            col.height = 9.6f;
            built.Add(SavePrefab(fallRoot, $"{PrefabRoot}/Nature/Tree_Fallable.prefab"));

            // Dead trunks, branches, stumps
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/DeadTrunk_A.prefab", "Assets/ThirdParty/PolyHaven/Models/dead_tree_trunk/dead_tree_trunk.fbx", 1.4f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/DeadTrunk_B.prefab", "Assets/ThirdParty/PolyHaven/Models/dead_tree_trunk_02/dead_tree_trunk_02.fbx", 1.4f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/DryBranches.prefab", "Assets/ThirdParty/PolyHaven/Models/dry_branches_medium_01/dry_branches_medium_01.fbx", 1.2f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/TreeStump.prefab", "Assets/ThirdParty/PolyHaven/Models/tree_stump_01/tree_stump_01.fbx", 1.25f, true, AddBoxCollider: true));

            // Bushes, ferns, shrubs, grass, flowers
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Bush_Green.prefab", "Assets/ThirdParty/Quaternius/Nature/Bush_1.glb", 1.45f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Bush_Berries.prefab", "Assets/ThirdParty/Quaternius/Nature/BushBerries_1.glb", 1.45f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Fern.prefab", "Assets/ThirdParty/PolyHaven/Models/fern_02/fern_02.fbx", 1.1f, true, fernMat));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Shrub.prefab", "Assets/ThirdParty/PolyHaven/Models/shrub_01/shrub_01.fbx", 1.2f, true, shrubMat));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/GrassTuft.prefab", "Assets/ThirdParty/PolyHaven/Models/grass_medium_01/grass_medium_01.fbx", 0.9f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Flower_A.prefab", "Assets/ThirdParty/Quaternius/Nature/Flower_1.glb", 0.9f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Flower_B.prefab", "Assets/ThirdParty/Quaternius/Nature/Flower_2.glb", 0.9f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Nature/Flower_C.prefab", "Assets/ThirdParty/Quaternius/Nature/Flower_3.glb", 0.9f, true));
        }

        private static void BuildRockPrefabs(List<string> built)
        {
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Boulder_01.prefab", "Assets/ThirdParty/PolyHaven/Models/boulder_01/boulder_01.fbx", 2.2f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Rock_07.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_07/rock_07.fbx", 1.8f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Rock_Moss.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_moss_set_01/rock_moss_set_01.fbx", 1.6f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Cliff_01.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_face_01/rock_face_01.fbx", 3.6f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Cliff_02.prefab", "Assets/ThirdParty/PolyHaven/Models/rock_face_02/rock_face_02.fbx", 3.6f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Rocks/Cliff_Mountain.prefab", "Assets/ThirdParty/PolyHaven/Models/namaqualand_cliff_01/namaqualand_cliff_01.fbx", 5.2f, true, AddBoxCollider: true));

            // Dynamic Rockfall Boulder prefab (for Region A rockfall events)
            var rf = new GameObject("RockfallBoulder");
            InstantiateModelChild("Assets/ThirdParty/PolyHaven/Models/boulder_01/boulder_01.fbx", "Mesh", rf.transform, 1.35f, false);
            var sc = rf.AddComponent<SphereCollider>();
            sc.radius = 0.85f;
            built.Add(SavePrefab(rf, $"{PrefabRoot}/Rocks/RockfallBoulder.prefab"));
        }

        private static void BuildStructurePrefabs(List<string> built)
        {
            built.Add(SaveStructurePrefab($"{PrefabRoot}/Structures/House_CottageA.prefab", "Assets/ThirdParty/Quaternius/Village/House_1.glb", 2.3f, new Vector3(0.8f, 7.6f, 0.6f), new Vector3(0f, 2.2f, 2.5f)));
            built.Add(SaveStructurePrefab($"{PrefabRoot}/Structures/House_CottageB.prefab", "Assets/ThirdParty/Quaternius/Village/House_2.glb", 2.3f, new Vector3(-0.7f, 7.4f, 0.4f), new Vector3(0f, 2.2f, 2.6f)));
            built.Add(SaveStructurePrefab($"{PrefabRoot}/Structures/House_CottageC.prefab", "Assets/ThirdParty/Quaternius/Village/House_3.glb", 2.3f, new Vector3(0.6f, 7.3f, -0.5f), new Vector3(0f, 2.2f, 2.4f)));
            built.Add(SaveStructurePrefab($"{PrefabRoot}/Structures/Building_Inn.prefab", "Assets/ThirdParty/Quaternius/Village/Inn.glb", 2.4f, new Vector3(1.1f, 8.2f, 0.8f), new Vector3(0f, 2.5f, 3.6f)));
            built.Add(SaveStructurePrefab($"{PrefabRoot}/Structures/Building_Blacksmith.prefab", "Assets/ThirdParty/Quaternius/Village/Blacksmith.glb", 2.3f, new Vector3(-0.8f, 6.2f, 0.5f), new Vector3(0f, 2.0f, 2.8f)));

            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Building_Gazebo.prefab", "Assets/ThirdParty/Quaternius/Village/Gazebo.glb", 3.6f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Structure_Well.prefab", "Assets/ThirdParty/Quaternius/Village/Well.glb", 2.1f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Fence_Wood.prefab", "Assets/ThirdParty/Quaternius/Village/Fence.glb", 1.8f, true, AddBoxCollider: true));

            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Bridge_Wood.prefab", "Assets/ThirdParty/Kenney/Nature/bridge_wood.glb", 9.5f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Bridge_Stone.prefab", "Assets/ThirdParty/Kenney/Nature/bridge_stone.glb", 10.5f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Dock_Pier.prefab", "Assets/ThirdParty/PolyHaven/Models/modular_wooden_pier/modular_wooden_pier.fbx", 0.52f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Dock_Small.prefab", "Assets/ThirdParty/Quaternius/Props/Dock_Long.glb", 0.42f, true, AddBoxCollider: true));

            // Interactive Wall + Hinged Door
            var doorWall = new GameObject("Interactive_DoorWall");
            var doorAsset = InstantiateModelChild("Assets/ThirdParty/Kenney/FantasyTown/wall-wood-door.glb", "DoorAssembly", doorWall.transform, 2.8f, true);
            doorWall.AddComponent<BoxCollider>().size = new Vector3(0.4f, 2.8f, 2.8f);
            doorWall.GetComponent<BoxCollider>().center = new Vector3(0f, 1.4f, 0f);
            built.Add(SavePrefab(doorWall, $"{PrefabRoot}/Structures/Interactive_DoorWall.prefab"));

            // Interactive Shutters Wall
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Interactive_WindowShutters.prefab", "Assets/ThirdParty/Kenney/FantasyTown/wall-wood-window-shutters.glb", 2.8f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Structures/Interactive_FenceGate.prefab", "Assets/ThirdParty/Kenney/FantasyTown/fence-gate.glb", 2.6f, true, AddBoxCollider: true));
        }

        private static void BuildMechanicalPrefabs(List<string> built)
        {
            // 1. Windmill (Quaternius Mill.glb already has separated child Mill_Blades)
            var wm = new GameObject("Mechanical_Windmill");
            var millModel = InstantiateModelChild("Assets/ThirdParty/Quaternius/Village/Mill.glb", "MillBody", wm.transform, 2.5f, true);
            var rotor = millModel.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains("Blades"));
            if (rotor != null) rotor.name = "MillRotor";
            var wmCol = wm.AddComponent<BoxCollider>();
            wmCol.center = new Vector3(0f, 5.5f, 0f);
            wmCol.size = new Vector3(7.0f, 11.0f, 6.2f);
            built.Add(SavePrefab(wm, $"{PrefabRoot}/Mechanical/Mechanical_Windmill.prefab"));

            // 2. Watermill (Quaternius Sawmill + Kenney watermill wheel on side)
            var wat = new GameObject("Mechanical_Watermill");
            InstantiateModelChild("Assets/ThirdParty/Quaternius/Village/Sawmill.glb", "SawmillBody", wat.transform, 2.3f, true);
            var wheelPivot = new GameObject("WaterWheelRotor");
            wheelPivot.transform.SetParent(wat.transform, false);
            wheelPivot.transform.localPosition = new Vector3(5.35f, 1.95f, 0.2f);
            var wheelMesh = InstantiateModelChild("Assets/ThirdParty/Kenney/FantasyTown/watermill.glb", "WheelVisual", wheelPivot.transform, 2.35f, false);
            wheelMesh.transform.localPosition = Vector3.zero;
            var watCol = wat.AddComponent<BoxCollider>();
            watCol.center = new Vector3(0f, 3.3f, 0f);
            watCol.size = new Vector3(9.8f, 6.6f, 7.6f);
            built.Add(SavePrefab(wat, $"{PrefabRoot}/Mechanical/Mechanical_Watermill.prefab"));

            // 3. Bell Tower (Quaternius Bell_Tower + separate animated Bell pivot)
            var bt = new GameObject("Mechanical_BellTower");
            InstantiateModelChild("Assets/ThirdParty/Quaternius/Village/Bell_Tower.glb", "TowerBody", bt.transform, 2.2f, true);
            var bellPivot = new GameObject("BellPivot");
            bellPivot.transform.SetParent(bt.transform, false);
            bellPivot.transform.localPosition = new Vector3(0f, 8.15f, 0f);
            var bellModel = InstantiateModelChild("Assets/ThirdParty/Quaternius/Village/Bell.glb", "BellMesh", bellPivot.transform, 1.95f, false);
            bellModel.transform.localPosition = new Vector3(0f, -1.2f, 0f);
            var btCol = bt.AddComponent<BoxCollider>();
            btCol.center = new Vector3(0f, 5.2f, 0f);
            btCol.size = new Vector3(4.2f, 10.4f, 4.6f);
            built.Add(SavePrefab(bt, $"{PrefabRoot}/Mechanical/Mechanical_BellTower.prefab"));

            // 4. Water Gate Sluice (Rock/stone frame + movable wood sluice leaf)
            var rockMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Rock058_Crag_Mat.mat");
            var woodMat = AssetDatabase.LoadAssetAtPath<Material>($"{FixedMatRoot}/Wood049_Sluice_Mat.mat");
            var gate = new GameObject("Mechanical_WaterGate");
            CreatePrimitivePart("LeftPier", PrimitiveType.Cube, gate.transform, new Vector3(-2.6f, 1.7f, 0f), new Vector3(1.1f, 3.4f, 1.6f), rockMat);
            CreatePrimitivePart("RightPier", PrimitiveType.Cube, gate.transform, new Vector3(2.6f, 1.7f, 0f), new Vector3(1.1f, 3.4f, 1.6f), rockMat);
            CreatePrimitivePart("TopBeam", PrimitiveType.Cube, gate.transform, new Vector3(0f, 3.45f, 0f), new Vector3(6.6f, 0.55f, 1.4f), woodMat);
            var leaf = CreatePrimitivePart("GateLeaf", PrimitiveType.Cube, gate.transform, new Vector3(0f, 1.25f, 0f), new Vector3(4.15f, 2.5f, 0.35f), woodMat);
            var gateCol = gate.AddComponent<BoxCollider>();
            gateCol.center = new Vector3(0f, 1.75f, 0f);
            gateCol.size = new Vector3(6.4f, 3.5f, 1.8f);
            built.Add(SavePrefab(gate, $"{PrefabRoot}/Mechanical/Mechanical_WaterGate.prefab"));
        }

        private static void BuildWildlifePrefabs(List<string> built, Dictionary<string, RuntimeAnimatorController> controllers)
        {
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_Deer.prefab", "Assets/ThirdParty/Quaternius/Animals/Deer.glb", 0.38f, true, controllers["Deer"]));
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_Stag.prefab", "Assets/ThirdParty/Quaternius/Animals/Stag.glb", 0.36f, true, controllers["Stag"]));
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_Fox.prefab", "Assets/ThirdParty/Quaternius/Animals/Fox.glb", 0.25f, true, controllers["Fox"]));
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_Wolf.prefab", "Assets/ThirdParty/Quaternius/Animals/Wolf.glb", 0.31f, true, controllers["Wolf"]));
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_FishA.prefab", "Assets/ThirdParty/Quaternius/Animals/Fish1.glb", 0.08f, false, controllers["Fish1"]));
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_FishB.prefab", "Assets/ThirdParty/Quaternius/Animals/Fish2.glb", 0.06f, false, controllers["Fish2"]));
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_Stork.prefab", "Assets/ThirdParty/ThreeJS/Stork.glb", 0.0085f, false, controllers["Stork"]));
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_Parrot.prefab", "Assets/ThirdParty/ThreeJS/Parrot.glb", 0.007f, false, controllers["Parrot"]));
            built.Add(SaveAnimatedPrefab($"{PrefabRoot}/Wildlife/Wildlife_Bee.prefab", "Assets/ThirdParty/Quaternius/Animals/Bee.glb", 0.055f, false, controllers["Bee"]));
        }

        private static void BuildPropPrefabs(List<string> built)
        {
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Tent.prefab", "Assets/ThirdParty/Quaternius/Survival/Tent.glb", 0.16f, true, AddBoxCollider: true));

            // Composite Campfire Pit (PolyHaven stones + Quaternius Bonfire logs + PointLight)
            var pit = new GameObject("Prop_CampfirePit");
            InstantiateModelChild("Assets/ThirdParty/PolyHaven/Models/stone_fire_pit/stone_fire_pit.fbx", "Stones", pit.transform, 1.3f, true);
            InstantiateModelChild("Assets/ThirdParty/Quaternius/Survival/Bonfire.glb", "Logs", pit.transform, 0.8f, true);
            var fireLightObj = new GameObject("FireLight");
            fireLightObj.transform.SetParent(pit.transform, false);
            fireLightObj.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            var fl = fireLightObj.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(1.0f, 0.56f, 0.20f);
            fl.range = 16f;
            fl.intensity = 4.5f;
            var pitCol = pit.AddComponent<SphereCollider>();
            pitCol.center = new Vector3(0f, 0.45f, 0f);
            pitCol.radius = 1.0f;
            built.Add(SavePrefab(pit, $"{PrefabRoot}/Props/Prop_CampfirePit.prefab"));

            // Lantern Post (Kenney lantern + PointLight)
            var lantern = new GameObject("Prop_LanternPost");
            InstantiateModelChild("Assets/ThirdParty/Kenney/FantasyTown/lantern.glb", "LanternMesh", lantern.transform, 2.0f, true);
            var llObj = new GameObject("LanternLight");
            llObj.transform.SetParent(lantern.transform, false);
            llObj.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            var ll = llObj.AddComponent<Light>();
            ll.type = LightType.Point;
            ll.color = new Color(1.0f, 0.72f, 0.34f);
            ll.range = 14f;
            ll.intensity = 3.2f;
            lantern.AddComponent<CapsuleCollider>().height = 3.1f;
            lantern.GetComponent<CapsuleCollider>().radius = 0.25f;
            lantern.GetComponent<CapsuleCollider>().center = new Vector3(0f, 1.55f, 0f);
            built.Add(SavePrefab(lantern, $"{PrefabRoot}/Props/Prop_LanternPost.prefab"));

            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_WoodenLantern.prefab", "Assets/ThirdParty/PolyHaven/Models/wooden_lantern_01/wooden_lantern_01.fbx", 1.2f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Barrel.prefab", "Assets/ThirdParty/PolyHaven/Models/wine_barrel_01/wine_barrel_01.fbx", 1.15f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Crate.prefab", "Assets/ThirdParty/PolyHaven/Models/wooden_crate_01/wooden_crate_01.fbx", 1.15f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Bucket.prefab", "Assets/ThirdParty/PolyHaven/Models/wooden_bucket_01/wooden_bucket_01.fbx", 1.2f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Bench.prefab", "Assets/ThirdParty/PolyHaven/Models/painted_wooden_bench/painted_wooden_bench.fbx", 1.15f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Cart.prefab", "Assets/ThirdParty/Quaternius/Village/Cart.glb", 1.8f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Flag.prefab", "Assets/ThirdParty/Kenney/Pirate/flag-high.glb", 1.6f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_BannerRed.prefab", "Assets/ThirdParty/Kenney/FantasyTown/banner-red.glb", 2.0f, true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_BannerGreen.prefab", "Assets/ThirdParty/Kenney/FantasyTown/banner-green.glb", 2.0f, true));

            // Floating boats/rafts/canoe (bottom-grounded at y=0, easy water level placement)
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Boat.prefab", "Assets/ThirdParty/Quaternius/Props/Boat.glb", 0.45f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Rowboat.prefab", "Assets/ThirdParty/Kenney/Pirate/boat-row-small.glb", 1.45f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Canoe.prefab", "Assets/ThirdParty/Kenney/Nature/canoe.glb", 3.4f, true, AddBoxCollider: true));
            built.Add(SaveGroundedModelPrefab($"{PrefabRoot}/Props/Prop_Raft.prefab", "Assets/ThirdParty/Quaternius/Survival/Raft.glb", 0.16f, true, AddBoxCollider: true));
        }

        // ==================== HELPERS ====================

        private static GameObject InstantiateModelChild(string assetPath, string name, Transform parent, float scale, bool groundToZero, Material overrideMat = null)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (src == null)
            {
                Debug.LogWarning($"Missing model asset: {assetPath}");
                var fallback = new GameObject(name);
                fallback.transform.SetParent(parent, false);
                return fallback;
            }
            var child = (GameObject)PrefabUtility.InstantiatePrefab(src);
            child.name = name;
            child.transform.SetParent(parent, false);
            child.transform.localScale = Vector3.one * scale;
            child.transform.localPosition = Vector3.zero;
            child.transform.localRotation = Quaternion.identity;

            if (overrideMat != null)
            {
                foreach (var r in child.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = overrideMat;
                    r.sharedMaterials = mats;
                }
            }

            if (groundToZero)
            {
                var bounds = ComputeWorldBounds(child);
                if (bounds.size.sqrMagnitude > 0.0001f)
                {
                    child.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                }
            }
            return child;
        }

        private static string SaveGroundedModelPrefab(
            string prefabPath, string modelPath, float scale, bool groundToZero,
            Material overrideMat = null, bool AddCapsuleCollider = false, bool AddBoxCollider = false)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var child = InstantiateModelChild(modelPath, "Visual", root.transform, scale, groundToZero, overrideMat);
            var b = ComputeWorldBounds(root);
            if (AddCapsuleCollider && b.size.sqrMagnitude > 0.0001f)
            {
                var cc = root.AddComponent<CapsuleCollider>();
                cc.center = new Vector3(0f, b.extents.y, 0f);
                cc.radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z) * 0.25f, 0.22f, 1.0f);
                cc.height = Mathf.Max(b.size.y, 1.0f);
            }
            else if (AddBoxCollider && b.size.sqrMagnitude > 0.0001f)
            {
                var bc = root.AddComponent<BoxCollider>();
                bc.center = b.center;
                bc.size = b.size;
            }
            return SavePrefab(root, prefabPath);
        }

        private static string SaveStructurePrefab(string prefabPath, string modelPath, float scale, Vector3 chimneyLocalOffset, Vector3 lightLocalOffset)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            InstantiateModelChild(modelPath, "BuildingMesh", root.transform, scale, true);
            var b = ComputeWorldBounds(root);
            var bc = root.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = b.size;

            var chimneyAnchor = new GameObject("ChimneyAnchor");
            chimneyAnchor.transform.SetParent(root.transform, false);
            chimneyAnchor.transform.localPosition = chimneyLocalOffset;

            var lightObj = new GameObject("InteriorWarmLight");
            lightObj.transform.SetParent(root.transform, false);
            lightObj.transform.localPosition = lightLocalOffset;
            var pt = lightObj.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.0f, 0.72f, 0.35f);
            pt.range = 15f;
            pt.intensity = 2.6f;

            return SavePrefab(root, prefabPath);
        }

        private static string SaveAnimatedPrefab(string prefabPath, string modelPath, float scale, bool groundToZero, RuntimeAnimatorController controller)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var child = InstantiateModelChild(modelPath, "Model", root.transform, scale, groundToZero);
            var anim = child.GetComponentInChildren<Animator>(true);
            if (anim == null) anim = child.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var b = ComputeWorldBounds(root);
            var sc = root.AddComponent<CapsuleCollider>();
            sc.center = b.center;
            sc.radius = Mathf.Max(0.25f, Mathf.Min(b.extents.x, b.extents.z));
            sc.height = Mathf.Max(0.4f, b.size.y);
            return SavePrefab(root, prefabPath);
        }

        private static GameObject CreatePrimitivePart(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static Bounds ComputeWorldBounds(GameObject root)
        {
            var rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static string SavePrefab(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return path;
        }
    }
}
