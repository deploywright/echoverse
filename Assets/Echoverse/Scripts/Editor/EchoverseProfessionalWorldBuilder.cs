using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Echoverse.Exploration;
using Echoverse.Systems;
using Echoverse.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Echoverse.EditorTools
{
    public static class EchoverseProfessionalWorldBuilder
    {
        public const string BaseScenePath = "Assets/Echoverse/Scenes/Echoverse.unity";
        public const string ProSceneDir = "Assets/Echoverse/Scenes/ProfessionalWorld";
        public const string ProScenePath = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
        private const string ProMeshDir = "Assets/Echoverse/Meshes/Valley/Pro";
        private const string ProMatDir = "Assets/Echoverse/Materials/Professional";
        private const string ProTexDir = "Assets/Echoverse/Textures/Professional";

        [MenuItem("Echoverse/Build Canonical Professional World Scene")]
        public static string BuildCanonicalWorld()
        {
            Directory.CreateDirectory(ProSceneDir);
            Directory.CreateDirectory(ProMeshDir);
            Directory.CreateDirectory(ProMatDir);
            Directory.CreateDirectory(ProTexDir);

            // Open pristine baseline Echoverse.unity and IMMEDIATELY clone to ProScenePath so Echoverse.unity is never mutated
            Scene baseScene = EditorSceneManager.OpenScene(BaseScenePath, OpenSceneMode.Single);
            if (!baseScene.IsValid())
                return $"BUILD_ERROR: Failed to open base scene {BaseScenePath}";
            EditorSceneManager.SaveScene(baseScene, ProScenePath);
            Scene scene = EditorSceneManager.OpenScene(ProScenePath, OpenSceneMode.Single);

            int terrainVerts = RebuildHighRes4TileUsgsTerrain();
            RegroundExistingNatureAndRocksToTerrain();
            int gorgeProps = RebuildWaterfallGorgeAndCascade();
            int shoreProps = RebuildTributaryAndShorelines();
            int forestProps = EnrichMultiLayerForestAndGrass();
            WireHeroAnchorsLightingAndBuildSettings();

            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ProScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return $"PRO_WORLD_BUILT: scene={ProScenePath}, terrainVerts={terrainVerts}, gorgeProps={gorgeProps}, shoreProps={shoreProps}, forestAdded={forestProps}";
        }

        private static int RebuildHighRes4TileUsgsTerrain()
        {
            var terrRoot = GameObject.Find("ValleyTerrain");
            if (terrRoot == null)
                terrRoot = new GameObject("ValleyTerrain");

            // Strip coarse legacy single-mesh components on parent while preserving transform
            var oldMf = terrRoot.GetComponent<MeshFilter>();
            if (oldMf != null) UnityEngine.Object.DestroyImmediate(oldMf);
            var oldMr = terrRoot.GetComponent<MeshRenderer>();
            if (oldMr != null) UnityEngine.Object.DestroyImmediate(oldMr);
            var oldMc = terrRoot.GetComponent<MeshCollider>();
            if (oldMc != null) UnityEngine.Object.DestroyImmediate(oldMc);
            for (int i = terrRoot.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(terrRoot.transform.GetChild(i).gameObject);

            // 1. Bake 2048x2048 Global Splat Control Map across [-450, +450]
            string controlPath = $"{ProTexDir}/ValleyControlMap_Pro.png";
            Texture2D controlTex = BakeGlobalControlMap2048(controlPath);

            // 2. Build Material copying base ValleyTerrainDynamic with global world-UV mapping & upgraded 2K maps
            Material baseMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ValleyTerrainDynamic.mat")
                ?? FindMaterialInAssets("ValleyTerrainDynamic");
            string proMatPath = $"{ProMatDir}/Mat_ValleyTerrain_Pro.mat";
            Material proMat = AssetDatabase.LoadAssetAtPath<Material>(proMatPath);
            Shader terrShader = Shader.Find("Echoverse/ValleyTerrain");
            if (proMat == null)
            {
                proMat = baseMat != null ? new Material(baseMat) : new Material(terrShader);
                AssetDatabase.CreateAsset(proMat, proMatPath);
            }
            else if (baseMat != null)
            {
                proMat.CopyPropertiesFromMaterial(baseMat);
            }
            if (terrShader != null) proMat.shader = terrShader;
            proMat.SetTexture("_Control", controlTex);
            proMat.SetFloat("_UseMeshControlUV", 0f); // Use global world (posWS.xz + 450) / 900 seamlessly across 4 tiles!
            proMat.SetFloat("_BumpStrength", 0.92f);

            // Upgrade trail/forest/mud textures cleanly if available
            var pebbles = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Echoverse/Art/External/Textures/dry_river_pebbles_diff_2k.jpg")
                ?? AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/dry_river_pebbles/dry_river_pebbles_diff_2k.jpg");
            var pebblesN = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/dry_river_pebbles/dry_river_pebbles_nor_gl_2k.jpg");
            if (pebbles != null) proMat.SetTexture("_RoadTex", pebbles);
            if (pebblesN != null) proMat.SetTexture("_RoadNorm", pebblesN);
            var mudLeaves = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/brown_mud_leaves_01/brown_mud_leaves_01_diff_2k.jpg");
            var mudLeavesN = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/PolyHaven/Textures/brown_mud_leaves_01/brown_mud_leaves_01_nor_gl_2k.jpg");
            if (mudLeaves != null) proMat.SetTexture("_MudTex", mudLeaves);
            if (mudLeavesN != null) proMat.SetTexture("_MudNorm", mudLeavesN);
            EditorUtility.SetDirty(proMat);

            // 3. Build 4 seamlessly stitched 513x513 quadrant tiles (total 1025x1025 = 0.879m grid spacing!)
            const int N = 513;
            int totalVerts = 0;
            var quads = new (string name, float minX, float maxX, float minZ, float maxZ)[]
            {
                ("ValleyTerrain_SW", -450f, 0f, -450f, 0f),
                ("ValleyTerrain_SE", 0f, 450f, -450f, 0f),
                ("ValleyTerrain_NW", -450f, 0f, 0f, 450f),
                ("ValleyTerrain_NE", 0f, 450f, 0f, 450f),
            };

            foreach (var q in quads)
            {
                string meshAsset = $"{ProMeshDir}/{q.name}.asset";
                Mesh mesh = BuildTerrainTileMesh(q.name, q.minX, q.maxX, q.minZ, q.maxZ, N);
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshAsset);
                if (existing != null) AssetDatabase.DeleteAsset(meshAsset);
                AssetDatabase.CreateAsset(mesh, meshAsset);
                mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAsset);

                var child = new GameObject(q.name);
                child.transform.SetParent(terrRoot.transform, false);
                child.layer = terrRoot.layer;
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = child.AddComponent<MeshRenderer>();
                mr.sharedMaterial = proMat;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                var mc = child.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                totalVerts += mesh.vertexCount;
            }
            return totalVerts;
        }

        private static Mesh BuildTerrainTileMesh(string name, float minX, float maxX, float minZ, float maxZ, int N)
        {
            var verts = new Vector3[N * N];
            var norms = new Vector3[N * N];
            var uvs = new Vector2[N * N];
            const float eps = 0.75f;

            for (int iz = 0; iz < N; iz++)
            {
                float tz = iz / (float)(N - 1);
                float z = Mathf.Lerp(minZ, maxZ, tz);
                for (int ix = 0; ix < N; ix++)
                {
                    float tx = ix / (float)(N - 1);
                    float x = Mathf.Lerp(minX, maxX, tx);
                    float y = WorldTopology.SampleHeight(x, z);
                    int idx = iz * N + ix;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2((x + 450f) / 900f, (z + 450f) / 900f);

                    float hL = WorldTopology.SampleHeight(x - eps, z);
                    float hR = WorldTopology.SampleHeight(x + eps, z);
                    float hD = WorldTopology.SampleHeight(x, z - eps);
                    float hU = WorldTopology.SampleHeight(x, z + eps);
                    norms[idx] = new Vector3(hL - hR, 2f * eps, hD - hU).normalized;
                }
            }

            int[] tris = new int[(N - 1) * (N - 1) * 6];
            int t = 0;
            for (int iz = 0; iz < N - 1; iz++)
            {
                for (int ix = 0; ix < N - 1; ix++)
                {
                    int i0 = iz * N + ix;
                    int i1 = i0 + 1;
                    int i2 = i0 + N;
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            var mesh = new Mesh
            {
                name = name,
                indexFormat = IndexFormat.UInt32
            };
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static string RebakeSmoothControlMap()
        {
            string controlPath = $"{ProTexDir}/ValleyControlMap_Pro.png";
            BakeGlobalControlMap2048(controlPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"REBAKED_CONTROLMAP: {controlPath}";
        }

        [MenuItem("Echoverse/Rebuild Prefabs & Build Professional World Release")]
        public static void RebuildHeroPrefabsAndBuildRelease()
        {
            string prefabSummary = EchoverseAssetPrefabBuilder.BuildAll();
            Debug.Log($"[RebuildHeroPrefabsAndBuildRelease] {prefabSummary}");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            BuildProfessionalWorldRelease();
        }

        [MenuItem("Echoverse/Build Professional World Standalone Release")]
        public static void BuildProfessionalWorldRelease()
        {
            RebakeSmoothControlMap();
            FixProFirPrefabMaterials();
            EchoverseAssetPrefabBuilder.UpgradeAllFoliageAndPlasterMaterials();

            // Sync canonical Horse_Rideable start position & saddle/seat fit in Echoverse_ProfessionalWorld.unity
            Scene proScene = EditorSceneManager.OpenScene(ProScenePath, OpenSceneMode.Single);
            if (proScene.IsValid())
            {
                var horseGo = GameObject.Find("Horse_Rideable");
                if (horseGo != null)
                {
                    horseGo.transform.position = new Vector3(
                        WorldTopology.HorseStartXZ.x,
                        WorldTopology.SampleHeight(WorldTopology.HorseStartXZ.x, WorldTopology.HorseStartXZ.y),
                        WorldTopology.HorseStartXZ.y);
                    var saddleTr = horseGo.transform.Find("HorseSaddle");
                    if (saddleTr != null)
                    {
                        saddleTr.localPosition = new Vector3(0f, 1.497f, 0.02f);
                        saddleTr.localRotation = Quaternion.identity;
                        saddleTr.localScale = Vector3.one * 0.94f;
                        var saddleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Mat_HorseSaddle.mat");
                        var ironMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Arch_Iron_Mat.mat") ?? saddleMat;
                        foreach (var r in saddleTr.GetComponentsInChildren<Renderer>(true))
                        {
                            bool isMetal = r.name.ToLowerInvariant().Contains("stirrup");
                            if (saddleMat != null) r.sharedMaterial = isMetal ? ironMat : saddleMat;
                        }
                        EditorUtility.SetDirty(saddleTr.gameObject);
                    }
                    var seatTr = horseGo.transform.Find("RiderSeat");
                    if (seatTr != null)
                    {
                        seatTr.localPosition = new Vector3(0f, 0.855f, 0.02f);
                        EditorUtility.SetDirty(seatTr.gameObject);
                    }
                    EditorUtility.SetDirty(horseGo);
                }
                FixProFirMaterialsInScene();
                DressUpperWaterGateAbutments();
                EditorSceneManager.MarkSceneDirty(proScene);
                EditorSceneManager.SaveScene(proScene, ProScenePath);
            }

            // Ensure canonical Professional World scene is index 0 in EditorBuildSettings
            var list = EditorBuildSettings.scenes.Where(s =>
                !string.Equals(s.path, ProScenePath, StringComparison.OrdinalIgnoreCase)).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ProScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();

            string repoRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outDir = Path.Combine(repoRoot, "Builds", "ProfessionalWorld");
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "Echoverse.exe");

            UnityEditor.PlayerSettings.enableFrameTimingStats = true;
            string beforeIntegrity = DevFootageEditorTools.VerifyArchiveIntegrity();
            var opts = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(opts);
            string afterIntegrity = DevFootageEditorTools.VerifyArchiveIntegrity();
            Debug.Log($"PRO_WORLD_BUILD: result={report.summary.result}, errors={report.summary.totalErrors}, warnings={report.summary.totalWarnings}, sizeBytes={report.summary.totalSize}, path={exePath} | before=({beforeIntegrity}) | after=({afterIntegrity})");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }

        private static void DressUpperWaterGateAbutments()
        {
            var regC = GameObject.Find("RegionC_WaterfallAndStreams");
            if (regC == null) regC = new GameObject("RegionC_WaterfallAndStreams");

            for (int i = regC.transform.childCount - 1; i >= 0; i--)
            {
                Transform ch = regC.transform.GetChild(i);
                if (ch.name.StartsWith("WaterGateAbutmentRock_", StringComparison.Ordinal))
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }

            GameObject[] rockPrefabs =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Boulder_NamaquaA.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Boulder_NamaquaB.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Rock_Moss.prefab")
            };

            Vector3[] specs =
            {
                new Vector3(-7.4f, 91.5f, 1.48f),
                new Vector3(-9.8f, 93.0f, 1.62f),
                new Vector3(-7.8f, 89.2f, 1.30f),
                new Vector3( 7.4f, 91.5f, 1.48f),
                new Vector3( 9.8f, 93.0f, 1.62f),
                new Vector3( 7.8f, 89.2f, 1.30f)
            };
            float[] yaws = { 24f, 142f, -48f, -31f, -155f, 56f };

            for (int i = 0; i < specs.Length; i++)
            {
                GameObject pf = rockPrefabs[i % rockPrefabs.Length];
                if (pf == null) continue;
                float x = specs[i].x;
                float z = specs[i].y;
                float sc = specs[i].z;
                float y = WorldTopology.SampleHeight(x, z) - 1.6f;

                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                go.name = $"WaterGateAbutmentRock_{i}";
                go.transform.SetParent(regC.transform, false);
                go.transform.position = new Vector3(x, y, z);
                go.transform.rotation = Quaternion.Euler(4f * (i % 2 == 0 ? 1f : -1f), yaws[i], 3f * (i % 2 == 0 ? -1f : 1f));
                go.transform.localScale = new Vector3(sc, sc * 1.12f, sc);
                foreach (var c in go.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
                EditorUtility.SetDirty(go);
            }
        }

        private static void FixProFirPrefabMaterials()
        {
            var barkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Foliage/fir_tree_01_bark_URP.mat");
            var trunkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Foliage/fir_tree_01_trunk_c_URP.mat") ?? barkMat;
            var twigMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Foliage/fir_tree_01_twig_URP.mat");
            if (barkMat == null || twigMat == null)
            {
                Debug.LogWarning("[FixProFirPrefabMaterials] Missing fir_tree_01_*_URP materials!");
                return;
            }

            string[] prefabPaths =
            {
                "Assets/Echoverse/Prefabs/Nature/Tree_ProFir_A.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_ProFir_B.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_MatureFir_B.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_MatureFir_C.prefab"
            };
            foreach (string path in prefabPaths)
            {
                if (!File.Exists(path)) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                int fixedSlots = ApplyProFirMaterialsToHierarchy(root, barkMat, trunkMat, twigMat);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                Debug.Log($"[FixProFirPrefabMaterials] {path}: reassigned {fixedSlots} material slots cleanly.");
            }
            AssetDatabase.SaveAssets();
        }

        private static void FixProFirMaterialsInScene()
        {
            var barkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Foliage/fir_tree_01_bark_URP.mat");
            var trunkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Foliage/fir_tree_01_trunk_c_URP.mat") ?? barkMat;
            var twigMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Foliage/fir_tree_01_twig_URP.mat");
            if (barkMat == null || twigMat == null) return;

            int fixedCount = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mr == null) continue;
                Transform t = mr.transform;
                bool isProFir = false;
                while (t != null)
                {
                    string n = t.name;
                    if (n.Contains("ProFir") || n.Contains("ProConifer") || n.Contains("ProForest") || n.Contains("MatureFir"))
                    {
                        isProFir = true;
                        break;
                    }
                    t = t.parent;
                }
                if (!isProFir)
                {
                    // Also guard against any broken/Error shader slot on other scene trees
                    var sm = mr.sharedMaterials;
                    bool hasBroken = false;
                    for (int si = 0; si < sm.Length; si++)
                    {
                        if (sm[si] == null || sm[si].shader == null || sm[si].shader.name.Contains("Error"))
                        {
                            hasBroken = true;
                            break;
                        }
                    }
                    if (!hasBroken) continue;
                }
                fixedCount += ApplyProFirMaterialsToRenderer(mr, barkMat, trunkMat, twigMat);
            }
            Debug.Log($"[FixProFirMaterialsInScene] Reassigned {fixedCount} ProFir scene material slots.");
        }

        private static int ApplyProFirMaterialsToHierarchy(GameObject root, Material barkMat, Material trunkMat, Material twigMat)
        {
            int count = 0;
            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                count += ApplyProFirMaterialsToRenderer(mr, barkMat, trunkMat, twigMat);
            return count;
        }

        private static int ApplyProFirMaterialsToRenderer(MeshRenderer mr, Material barkMat, Material trunkMat, Material twigMat)
        {
            var mf = mr.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            var cur = mr.sharedMaterials;
            int subCount = mesh != null ? Mathf.Max(1, mesh.subMeshCount) : cur.Length;
            var next = new Material[subCount];

            // Find the largest submesh index as fallback for twig canopy if material names were stripped
            int largestSub = -1;
            uint largestIdx = 0;
            if (mesh != null)
            {
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    uint ic = mesh.GetIndexCount(s);
                    if (ic > largestIdx) { largestIdx = ic; largestSub = s; }
                }
            }

            int fixedSlots = 0;
            for (int i = 0; i < subCount; i++)
            {
                Material existing = i < cur.Length ? cur[i] : null;
                string mName = existing != null ? existing.name.ToLowerInvariant() : string.Empty;
                if (mName.Contains("twig") || mName.Contains("leaf") || mName.Contains("needle"))
                    next[i] = twigMat;
                else if (mName.Contains("trunk"))
                    next[i] = trunkMat;
                else if (mName.Contains("bark") || mName.Contains("dead"))
                    next[i] = barkMat;
                else
                    next[i] = (i == largestSub) ? twigMat : barkMat;
                fixedSlots++;
            }
            mr.sharedMaterials = next;
            EditorUtility.SetDirty(mr);
            return fixedSlots;
        }

        private static Texture2D BakeGlobalControlMap2048(string assetPath)
        {
            const int H = 513;
            var hGrid = new float[H * H];
            for (int hz = 0; hz < H; hz++)
            {
                float wz = Mathf.Lerp(-450f, 450f, hz / (float)(H - 1));
                for (int hx = 0; hx < H; hx++)
                {
                    float wx = Mathf.Lerp(-450f, 450f, hx / (float)(H - 1));
                    hGrid[hz * H + hx] = WorldTopology.SampleHeight(wx, wz);
                }
            }
            float SampleFast(float wx, float wz)
            {
                float fx = Mathf.Clamp01((wx + 450f) / 900f) * (H - 1);
                float fz = Mathf.Clamp01((wz + 450f) / 900f) * (H - 1);
                int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, H - 2);
                int z0 = Mathf.Clamp(Mathf.FloorToInt(fz), 0, H - 2);
                float tx = fx - x0;
                float tz = fz - z0;
                return Mathf.Lerp(
                    Mathf.Lerp(hGrid[z0 * H + x0], hGrid[z0 * H + x0 + 1], tx),
                    Mathf.Lerp(hGrid[(z0 + 1) * H + x0], hGrid[(z0 + 1) * H + x0 + 1], tx),
                    tz);
            }

            const int S = 2048;
            var pixels = new Color32[S * S];

            for (int pz = 0; pz < S; pz++)
            {
                float z = Mathf.Lerp(-450f, 450f, pz / (float)(S - 1));
                for (int px = 0; px < S; px++)
                {
                    float x = Mathf.Lerp(-450f, 450f, px / (float)(S - 1));
                    float h = SampleFast(x, z);
                    float hR = SampleFast(x + 1.5f, z);
                    float hU = SampleFast(x, z + 1.5f);
                    Vector3 n = new Vector3(h - hR, 1.5f, h - hU).normalized;
                    float slope = 1f - n.y;

                    float forestNoise = Mathf.PerlinNoise(x * 0.022f + 1.9f, z * 0.022f + 5.3f);
                    bool inWater = WorldTopology.IsInRiverOrLakeWater(x, z, out _);
                    float roadDist = WorldTopology.GetRoadDistance(x, z);
                    float settleDist = Vector2.Distance(new Vector2(x, z), WorldTopology.SettlementCenter);

                    float wRoad = 1f - SmoothStep(1.8f, 4.2f, roadDist);
                    if (settleDist < 24f) wRoad = Mathf.Max(wRoad, 1f - SmoothStep(12f, 24f, settleDist));

                    float wRock = Mathf.Max(
                        SmoothStep(0.14f, 0.34f, slope),
                        SmoothStep(38f, 64f, h) * 0.85f);
                    if (inWater) wRock = Mathf.Max(wRock, 0.72f);

                    float westWoodWeight = Mathf.Lerp(0.24f, 0.48f, SmoothStep(-55f, -5f, -x));
                    float forestBias = SmoothStep(12f, 55f, Mathf.Abs(x) - 25f) * 0.35f + westWoodWeight;
                    float wSoil = Mathf.Clamp01((forestNoise * 0.85f + forestBias) * (1f - wRoad) * (1f - wRock));
                    if (inWater) wSoil = Mathf.Max(wSoil, 0.25f);

                    float wGrass = Mathf.Clamp01(1f - Mathf.Min(1f, wRoad + wRock + wSoil * 0.78f));
                    float sum = Mathf.Max(0.001f, wGrass + wSoil + wRoad + wRock);

                    byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(wGrass / sum * 255f), 0, 255);
                    byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(wSoil / sum * 255f), 0, 255);
                    byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(wRoad / sum * 255f), 0, 255);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(wRock / sum * 255f), 0, 255);
                    pixels[pz * S + px] = new Color32(r, g, b, a);
                }
            }

            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true, true);
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);

            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                ti.sRGBTexture = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 2048;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static void RegroundExistingNatureAndRocksToTerrain()
        {
            // Ground nature across mountain, forest, meadow, lake shore, and windmill slopes
            string[] scatterRoots = { "RegionA_MountainRange", "RegionB_HighlandLake", "RegionD_Forest", "RegionE_Meadow", "RegionF_RiverBasin", "RegionH_WindmillHill", "RegionI_WatermillAndGate", "RegionK_Campsite", "RegionL_CelebrationArea" };
            var proFirA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Tree_ProFir_A.prefab");
            var proFirB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Tree_ProFir_B.prefab");
            int swapIdx = 0;

            foreach (string rName in scatterRoots)
            {
                var root = GameObject.Find(rName);
                if (root == null) continue;
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                {
                    Transform ch = root.transform.GetChild(i);
                    string ln = ch.name.ToLowerInvariant();
                    if (ln.Contains("ps") || ln.Contains("leaf") || ln.Contains("audio") || ln.Contains("rockfall") || ln.Contains("cairn")
                        || ln.Contains("dock") || ln.Contains("boat") || ln.Contains("canoe") || ln.Contains("raft")
                        || ln.Contains("fish") || ln.Contains("trout") || ln.Contains("stork") || ln.Contains("bird")
                        || ln.Contains("windmill") || ln.Contains("watermill") || ln.Contains("watergate")
                        || ln.Contains("flag") || ln.Contains("lanternpost") || ln.Contains("tent") || ln.Contains("campfire")
                        || ln.Contains("gazebo") || ln.Contains("bench") || ln.Contains("barrel") || ln.Contains("crate")
                        || ln.Contains("skylantern") || ln.Contains("festival") || ln.Contains("firework") || ln.Contains("meteor")
                        || ln.Contains("drybranches"))
                        continue;

                    // Remove any stray trees clipping inside Windmill Hill landmark radius
                    if (Vector2.Distance(new Vector2(ch.position.x, ch.position.z), WorldTopology.WindmillHillCenter) < 12.5f &&
                        (ln.Contains("tree") || ln.Contains("pine") || ln.Contains("fir") || ln.Contains("shrub")))
                    {
                        UnityEngine.Object.DestroyImmediate(ch.gameObject);
                        continue;
                    }

                    // Upgrade legacy sparse or broken-alpha conifers (ConiferTall, FirMid, PineYoung) into clean lush ProFir trees
                    bool isBrokenConifer = ln.Contains("tree_conifertall") || ln.Contains("tree_firmid") || ln.Contains("tree_pineyoung");
                    if (isBrokenConifer && (proFirA != null || proFirB != null))
                    {
                        Vector3 tp = ch.position;
                        Quaternion tr = ch.rotation;
                        float baseSc = Mathf.Clamp(ch.localScale.y * 1.12f, 0.85f, 1.85f);
                        UnityEngine.Object.DestroyImmediate(ch.gameObject);
                        var pf = ((swapIdx++ % 2) == 0 ? proFirA : proFirB) ?? proFirA ?? proFirB;
                        if (pf != null)
                        {
                            var repl = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                            repl.name = $"ProConifer_{swapIdx}_{pf.name}";
                            repl.transform.SetParent(root.transform, false);
                            tp.y = WorldTopology.SampleHeight(tp.x, tp.z) - 0.18f;
                            repl.transform.position = tp;
                            repl.transform.rotation = tr;
                            repl.transform.localScale = Vector3.one * baseSc;
                        }
                        continue;
                    }

                    Vector3 p = ch.position;
                    float sink = ln.Contains("rock") || ln.Contains("cliff") || ln.Contains("boulder") ? 0.35f
                               : (ln.Contains("tree") || ln.Contains("pine") || ln.Contains("fir") ? 0.22f : 0.06f);
                    p.y = WorldTopology.SampleHeight(p.x, p.z) - sink;
                    ch.position = p;
                }
            }

            // Place Player & Horse cleanly at canonical non-overlapping start coordinates
            var playerGo = GameObject.Find("Player_Explorer");
            if (playerGo != null)
            {
                Vector3 pp = new Vector3(WorldTopology.PlayerStartXZ.x, WorldTopology.SampleHeight(WorldTopology.PlayerStartXZ.x, WorldTopology.PlayerStartXZ.y), WorldTopology.PlayerStartXZ.y);
                playerGo.transform.position = pp;
            }
            var horseGo = GameObject.Find("Horse_Rideable");
            if (horseGo != null)
            {
                Vector3 hp = new Vector3(WorldTopology.HorseStartXZ.x, WorldTopology.SampleHeight(WorldTopology.HorseStartXZ.x, WorldTopology.HorseStartXZ.y), WorldTopology.HorseStartXZ.y);
                horseGo.transform.position = hp;
                horseGo.transform.eulerAngles = new Vector3(0f, -135f, 0f);
            }

            // Clean up industrial metal barrel/crate in rustic Village & remove stray bare-dirt ground lanterns outside posts/gazebos
            var regJ = GameObject.Find("RegionJ_RuralSettlement");
            if (regJ != null)
            {
                for (int i = regJ.transform.childCount - 1; i >= 0; i--)
                {
                    var ch = regJ.transform.GetChild(i);
                    if (ch.name == "Prop_Barrel" || ch.name == "Prop_Crate")
                        ch.gameObject.SetActive(false);
                }
            }
            foreach (var l in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.name == "wooden_lantern_01" && l.transform.parent != null && l.transform.parent.name == "Visual")
                {
                    // Hide loose dirt-road trail lanterns that lack posts (keep building/inn/blacksmith porch lanterns!)
                    Transform rootParent = l.transform.parent.parent;
                    if (rootParent != null && !rootParent.name.Contains("Inn") && !rootParent.name.Contains("House") && !rootParent.name.Contains("Blacksmith"))
                        rootParent.gameObject.SetActive(false);
                }
            }
        }

        private static int RebuildWaterfallGorgeAndCascade()
        {
            var regC = GameObject.Find("RegionC_WaterfallAndStreams");
            if (regC == null) regC = new GameObject("RegionC_WaterfallAndStreams");

            // Clear old placeholder gorge rocks around [X:-28..28, Z:50..102] while keeping Mist/Spray PS
            for (int i = regC.transform.childCount - 1; i >= 0; i--)
            {
                Transform ch = regC.transform.GetChild(i);
                if (ch.name.Contains("PS") || ch.name.Contains("Mist") || ch.name.Contains("Spray")) continue;
                Vector3 p = ch.position;
                if (Mathf.Abs(p.x) < 28f && p.z > 48f && p.z < 104f)
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }

            int placed = 0;
            var boulderA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Boulder_NamaquaA.prefab");
            var boulderB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Boulder_NamaquaB.prefab");
            var rockMoss = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Rock_Moss.prefab");
            var boulderMoss = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Rock_BouldersMoss.prefab");
            var screeMoss = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Rock_ScreeMoss.prefab");

            void PlaceGorgeRock(GameObject pf, string rName, Vector3 pos, Vector3 euler, Vector3 scale, bool keepCollider = false)
            {
                if (pf == null) return;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                go.name = rName;
                go.transform.SetParent(regC.transform, false);
                go.transform.position = pos;
                go.transform.eulerAngles = euler;
                go.transform.localScale = scale;
                if (!keepCollider)
                {
                    foreach (var c in go.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);
                }
                placed++;
            }

            // Solid 3D granite canyon boulders flanking Waterfall chute (X = +/-10.5..15.5, Z = 55..85; NEVER protruding into Highland Lake or trails!)
            float[] zLevels = { 84f, 78f, 72f, 65f, 58f };
            for (int i = 0; i < zLevels.Length; i++)
            {
                float z = zLevels[i];
                float tDrop = Mathf.InverseLerp(58f, 84f, z);
                float baseY = Mathf.Lerp(13.2f, 33.8f, Mathf.Pow(tDrop, 1.25f));
                float wallX = Mathf.Lerp(13.2f, 10.6f, tDrop);

                var wPf = (i % 3 == 0 ? boulderA : (i % 3 == 1 ? boulderB : rockMoss)) ?? boulderMoss;
                var ePf = (i % 3 == 1 ? boulderA : (i % 3 == 2 ? boulderB : rockMoss)) ?? boulderMoss;
                float wSc = Mathf.Lerp(1.75f, 1.35f, tDrop);
                float wy = WorldTopology.SampleHeight(-wallX, z) - 2.4f;
                float ey = WorldTopology.SampleHeight(+wallX, z) - 2.4f;
                PlaceGorgeRock(wPf, $"GorgeWall_W_{i}",
                    new Vector3(-wallX, wy, z), new Vector3(4f, 65f + i * 38f, -3f), new Vector3(wSc, wSc * 1.45f, wSc));
                PlaceGorgeRock(ePf, $"GorgeWall_E_{i}",
                    new Vector3(wallX, ey, z), new Vector3(-4f, -72f - i * 34f, 3f), new Vector3(wSc, wSc * 1.45f, wSc));

                // Wet mossy ledges grounded squarely on gorge slopes
                float lwY = WorldTopology.SampleHeight(-wallX * 0.65f, z + 0.8f) - 1.5f;
                float leY = WorldTopology.SampleHeight(wallX * 0.65f, z - 0.8f) - 1.5f;
                PlaceGorgeRock(boulderMoss ?? boulderA, $"GorgeLedge_W_{i}",
                    new Vector3(-wallX * 0.65f, lwY, z + 0.8f), new Vector3(0f, i * 52f, 0f), new Vector3(0.95f, 0.95f, 0.95f));
                PlaceGorgeRock(boulderMoss ?? boulderB, $"GorgeLedge_E_{i}",
                    new Vector3(wallX * 0.65f, leY, z - 0.8f), new Vector3(0f, i * 67f, 0f), new Vector3(0.95f, 0.95f, 0.95f));
            }

            // Plunge pool boulder apron framing (0, 13.6, 56) while keeping open central channel to river
            for (int k = 0; k < 8; k++)
            {
                float ang = (k / 7f) * Mathf.PI * 1.15f - Mathf.PI * 0.075f;
                float sideX = Mathf.Cos(ang) * 14.5f;
                if (Mathf.Abs(sideX) < 6.5f) continue;
                float bz = 53f + Mathf.Sin(ang) * 7.5f;
                float by = WorldTopology.SampleHeight(sideX, bz);
                PlaceGorgeRock(k % 2 == 0 ? boulderMoss : screeMoss, $"PlungeBoulder_{k}",
                    new Vector3(sideX, by - 0.5f, bz), new Vector3(0f, k * 41f, 0f), Vector3.one * 1.25f);
            }

            GroundFloatingGorgeAndAbutmentRocks();

            // Sculpted 3-tier stepped waterfall cascade sheet
            var wfGo = GameObject.Find("WaterfallSheet");
            if (wfGo != null)
            {
                Mesh wfMesh = BuildSculptedCascadeMesh("WaterfallCascade_Pro");
                string wfAsset = $"{ProMeshDir}/WaterfallCascade_Pro.asset";
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(wfAsset);
                if (old != null) AssetDatabase.DeleteAsset(wfAsset);
                AssetDatabase.CreateAsset(wfMesh, wfAsset);
                wfGo.GetComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(wfAsset);
                wfGo.transform.position = Vector3.zero;
                wfGo.transform.rotation = Quaternion.identity;
                wfGo.transform.localScale = Vector3.one;
            }

            // Update mist & spray particles and plunge impact ring cleanly
            var mist = GameObject.Find("WaterfallMistPS");
            if (mist != null) mist.transform.position = new Vector3(0f, 14.2f, 59.5f);
            var spray = GameObject.Find("WaterfallSprayPS");
            if (spray != null) spray.transform.position = new Vector3(0f, 23.0f, 72.5f);

            var plungeWater = GameObject.Find("PlungePoolWater");
            if (plungeWater != null)
            {
                var mr = plungeWater.GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.HasProperty("_CascadeImpact"))
                {
                    mr.sharedMaterial.SetVector("_CascadeImpact", new Vector4(0f, 58f, 12.5f, 0.94f));
                    EditorUtility.SetDirty(mr.sharedMaterial);
                }
            }

            return placed;
        }

        private static Mesh BuildSculptedCascadeMesh(string name)
        {
            const int rows = 26;
            const int cols = 10;
            var verts = new Vector3[rows * cols];
            var norms = new Vector3[rows * cols];
            var uvs = new Vector2[rows * cols];
            var tris = new int[(rows - 1) * (cols - 1) * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)(rows - 1); // 0 = crest at Z=91.5, 1 = plunge pool at Z=57.5
                float z = Mathf.Lerp(91.5f, 57.5f, v);
                // Natural 3-tier parabolic profile stepping from dam crest -> upper lip -> main cliff drop -> apron
                float yBase = Mathf.Lerp(38.95f, 13.45f, Mathf.Pow(v, 1.25f));
                float stepLedge = Mathf.Sin(v * Mathf.PI * 3.0f) * 1.15f * Mathf.Sin(v * Mathf.PI);
                float halfW = Mathf.Lerp(2.25f, 5.15f, Mathf.Pow(v, 0.85f));

                for (int c = 0; c < cols; c++)
                {
                    float u = c / (float)(cols - 1);
                    float xNorm = u * 2f - 1f;
                    float x = xNorm * halfW;
                    // Arch center forward slightly for natural cylindrical cascade ribbon volume
                    float bow = (1f - xNorm * xNorm) * 0.45f * Mathf.Sin(v * Mathf.PI);
                    int idx = r * cols + c;
                    verts[idx] = new Vector3(x, yBase + stepLedge, z - bow);
                    norms[idx] = new Vector3(xNorm * 0.25f, 0.38f, -0.90f).normalized;
                    uvs[idx] = new Vector2(u, v * 3.5f);
                }
            }

            int t = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int i0 = r * cols + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + cols;
                    int i3 = i2 + 1;
                    tris[t++] = i0; tris[t++] = i2; tris[t++] = i1;
                    tris[t++] = i1; tris[t++] = i2; tris[t++] = i3;
                }
            }

            var m = new Mesh { name = name };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        public static void RebuildTributaryRibbonOnly()
        {
            var trib = GameObject.Find("TributaryWater");
            if (trib == null) return;

            const int rows = 76;
            const int cols = 7;
            const int confluenceRows = 10;
            var centerXZ = new Vector2[rows];
            var perpXZ = new Vector2[rows];
            var wy = new float[rows];

            Vector2 p0 = new Vector2(14.5f, 55.5f);
            Vector2 p1 = new Vector2(19.5f, 54.5f);
            Vector2 p2 = new Vector2(24.0f, 54.0f);
            Vector2 p3 = new Vector2(WorldTopology.GetTributaryCenterX(54f), 54f);

            for (int r = 0; r < rows; r++)
            {
                if (r <= confluenceRows)
                {
                    float t = r / (float)confluenceRows;
                    float omt = 1f - t;
                    centerXZ[r] = (omt * omt * omt) * p0
                                + (3f * omt * omt * t) * p1
                                + (3f * omt * t * t) * p2
                                + (t * t * t) * p3;
                }
                else
                {
                    float vMain = (r - confluenceRows) / (float)(rows - 1 - confluenceRows);
                    float z = Mathf.Lerp(54f, 151f, vMain);
                    centerXZ[r] = new Vector2(WorldTopology.GetTributaryCenterX(z), z);
                }
            }

            for (int r = 0; r < rows; r++)
            {
                Vector2 prev = centerXZ[Mathf.Max(0, r - 1)];
                Vector2 next = centerXZ[Mathf.Min(rows - 1, r + 1)];
                Vector2 tan = (next - prev);
                tan = tan.sqrMagnitude > 0.0001f ? tan.normalized : Vector2.up;
                perpXZ[r] = new Vector2(-tan.y, tan.x);

                float hCenter = WorldTopology.SampleHeight(centerXZ[r].x, centerXZ[r].y);
                if (r <= 8)
                {
                    float blend = r / 8f;
                    wy[r] = Mathf.Lerp(13.26f, Mathf.Min(13.95f, hCenter + 0.28f), blend);
                }
                else
                {
                    float hL = WorldTopology.SampleHeight(centerXZ[r].x + perpXZ[r].x * 3.6f, centerXZ[r].y + perpXZ[r].y * 3.6f);
                    float hR = WorldTopology.SampleHeight(centerXZ[r].x - perpXZ[r].x * 3.6f, centerXZ[r].y - perpXZ[r].y * 3.6f);
                    float clampedBankY = Mathf.Min(hCenter + 0.28f, Mathf.Min(hL, hR) - 0.08f);
                    wy[r] = Mathf.Max(hCenter + 0.12f, clampedBankY);
                }
            }

            for (int pass = 0; pass < 3; pass++)
            {
                float[] smoothed = (float[])wy.Clone();
                for (int r = 1; r < rows - 1; r++)
                    smoothed[r] = wy[r - 1] * 0.25f + wy[r] * 0.50f + wy[r + 1] * 0.25f;
                smoothed[0] = 13.26f;
                wy = smoothed;
            }
            for (int r = 1; r < rows; r++)
            {
                if (wy[r] < wy[r - 1]) wy[r] = wy[r - 1];
            }

            var verts = new Vector3[rows * cols];
            var uvs = new Vector2[rows * cols];
            var tris = new int[(rows - 1) * (cols - 1) * 6];

            for (int r = 0; r < rows; r++)
            {
                float v = r / (float)(rows - 1);
                float halfW = r <= confluenceRows
                    ? Mathf.Lerp(2.75f, 2.45f, r / (float)confluenceRows)
                    : Mathf.Lerp(2.45f, 1.85f, Mathf.InverseLerp(54f, 151f, centerXZ[r].y));

                for (int c = 0; c < cols; c++)
                {
                    float u = c / (float)(cols - 1);
                    float lat;
                    if (c == 0) lat = -halfW - 0.85f;
                    else if (c == cols - 1) lat = halfW + 0.85f;
                    else lat = (((c - 1) / (float)(cols - 3)) * 2f - 1f) * halfW;

                    float vx = centerXZ[r].x + perpXZ[r].x * lat;
                    float vz = centerXZ[r].y + perpXZ[r].y * lat;
                    float hTerr = WorldTopology.SampleHeight(vx, vz);

                    float vy;
                    if (c == 0 || c == cols - 1)
                        vy = Mathf.Min(wy[r] - 0.20f, hTerr - 0.35f);
                    else
                        vy = wy[r];

                    if (r == 0) vy -= 0.08f;
                    else if (r >= rows - 2) vy = hTerr - 0.45f;

                    int idx = r * cols + c;
                    verts[idx] = new Vector3(vx, vy, vz);
                    uvs[idx] = new Vector2(u, v * 16f);
                }
            }

            int tIdx = 0;
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int i0 = r * cols + c;
                    int i1 = i0 + 1;
                    int i2 = i0 + cols;
                    int i3 = i2 + 1;
                    tris[tIdx++] = i0; tris[tIdx++] = i2; tris[tIdx++] = i1;
                    tris[tIdx++] = i1; tris[tIdx++] = i2; tris[tIdx++] = i3;
                }
            }

            var mesh = new Mesh { name = "TributaryRibbon_Pro" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            Directory.CreateDirectory(ProMeshDir);
            string tribAsset = $"{ProMeshDir}/TributaryRibbon_Pro.asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(tribAsset);
            if (old != null) AssetDatabase.DeleteAsset(tribAsset);
            AssetDatabase.CreateAsset(mesh, tribAsset);
            AssetDatabase.SaveAssets();

            var mf = trib.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(tribAsset);
            trib.transform.position = Vector3.zero;
            trib.transform.rotation = Quaternion.identity;
            trib.transform.localScale = Vector3.one;
            EditorUtility.SetDirty(trib);
        }

        public static string GroundFloatingGorgeAndAbutmentRocks()
        {
            int grounded = 0;
            int pruned = 0;
            var allObjects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var root in allObjects)
            {
                if (root == null || !root.scene.IsValid()) continue;
                string rn = root.name;
                bool isTargetRockRoot = rn.StartsWith("GorgeWall_", StringComparison.Ordinal)
                    || rn.StartsWith("GorgeLedge_", StringComparison.Ordinal)
                    || rn.StartsWith("PlungeBoulder_", StringComparison.Ordinal)
                    || rn.StartsWith("WaterGateAbutmentRock_", StringComparison.Ordinal);
                if (!isTargetRockRoot) continue;

                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (mr == null || !mr.enabled) continue;
                    Bounds b = mr.bounds;
                    float groundY = WorldTopology.SampleHeight(b.center.x, b.center.z);
                    if (b.min.y > groundY - 0.10f)
                    {
                        float gap = b.min.y - groundY;
                        if (gap > 4.0f && mr.transform.parent != null && mr.transform.parent.childCount > 1)
                        {
                            mr.gameObject.SetActive(false);
                            EditorUtility.SetDirty(mr.gameObject);
                            pruned++;
                        }
                        else
                        {
                            float deltaY = (groundY - 0.45f) - b.min.y;
                            mr.transform.position += new Vector3(0f, deltaY, 0f);
                            EditorUtility.SetDirty(mr.transform);
                            grounded++;
                        }
                    }
                }
            }
            return $"Grounded={grounded}, Pruned={pruned}";
        }

        private static int RebuildTributaryAndShorelines()
        {
            // 1. Rebuild TributaryWater as a recessed, bank-tucked stream flowing cleanly into PlungePoolWater
            RebuildTributaryRibbonOnly();

            // 2. Dress Lake & River Shorelines cleanly with grounded boulders, gravel scree, reeds & ferns
            int added = 0;
            var regB = GameObject.Find("RegionB_HighlandLake");
            var regF = GameObject.Find("RegionF_RiverBasin");
            var rockMoss = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Rock_BouldersMoss.prefab");
            var screeMoss = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Rocks/Rock_ScreeMoss.prefab");
            var grassTall = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Grass_Tall.prefab");
            var fern = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Fern.prefab");

            var rng = new System.Random(20261208);

            // Highland Lake organic perimeter clusters (keeping East Dock & Switchback trailhead open!)
            if (regB != null)
            {
                for (int i = 0; i < 48; i++)
                {
                    float ang = (i / 48f) * Mathf.PI * 2f;
                    float rx = WorldTopology.HighlandLakeCenter.x + Mathf.Cos(ang) * (WorldTopology.HighlandLakeRx * 1.03f);
                    float rz = WorldTopology.HighlandLakeCenter.y + Mathf.Sin(ang) * (WorldTopology.HighlandLakeRz * 1.05f);
                    if (Vector2.Distance(new Vector2(rx, rz), WorldTopology.HighlandLakeDockEntryXZ) < 9.5f) continue;
                    if (Vector2.Distance(new Vector2(rx, rz), WorldTopology.WaterGatePosXZ) < 12f) continue;
                    if (WorldTopology.GetRoadDistance(rx, rz) < 3.6f) continue;

                    float ry = WorldTopology.SampleHeight(rx, rz);
                    if (ry < WorldTopology.HighlandLakeBaseSurfaceY - 0.6f || ry > WorldTopology.HighlandLakeBaseSurfaceY + 5.5f) continue;

                    GameObject pf = (i % 3 == 0) ? rockMoss : (i % 3 == 1 ? screeMoss : grassTall);
                    if (pf == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    go.name = $"LakeShore_{i}_{pf.name}";
                    go.transform.SetParent(regB.transform, false);
                    go.transform.position = new Vector3(rx, ry - 0.14f, rz);
                    go.transform.eulerAngles = new Vector3(0f, (float)rng.NextDouble() * 360f, 0f);
                    go.transform.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.30f, (float)rng.NextDouble());
                    added++;
                }
            }

            // Lower River shore boulders & reeds (keeping dock & bridge corridors clear!)
            if (regF != null)
            {
                for (int i = 0; i < 42; i++)
                {
                    float rz = Mathf.Lerp(-180f, 48f, i / 41f);
                    float cx = WorldTopology.GetRiverCenterX(rz);
                    float hw = WorldTopology.GetRiverHalfWidth(rz);
                    float side = (i % 2 == 0) ? -1f : 1f;
                    float rx = cx + side * (hw + Mathf.Lerp(1.2f, 3.8f, (float)rng.NextDouble()));
                    if (Vector2.Distance(new Vector2(rx, rz), WorldTopology.RiverDockEntryXZ) < 8.5f) continue;
                    if (WorldTopology.GetRoadDistance(rx, rz) < 4.2f) continue;

                    float ry = WorldTopology.SampleHeight(rx, rz);
                    GameObject pf = (i % 3 == 0) ? screeMoss : (i % 3 == 1 ? fern : grassTall);
                    if (pf == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    go.name = $"RiverShore_{i}_{pf.name}";
                    go.transform.SetParent(regF.transform, false);
                    go.transform.position = new Vector3(rx, ry - 0.10f, rz);
                    go.transform.eulerAngles = new Vector3(0f, (float)rng.NextDouble() * 360f, 0f);
                    go.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.40f, (float)rng.NextDouble());
                    added++;
                }
            }

            return added;
        }

        private static int EnrichMultiLayerForestAndGrass()
        {
            var regD = GameObject.Find("RegionD_Forest");
            if (regD == null) regD = new GameObject("RegionD_Forest");

            var proFirA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Tree_ProFir_A.prefab");
            var proFirB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Tree_ProFir_B.prefab");
            var broadA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Tree_MatureBroadleaf_A.prefab");
            var firMid = proFirA;
            var youngPine = proFirB;
            var fern = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Fern.prefab");
            var searsia = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/Shrub_Searsia.prefab");
            var moss = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/MossPatch.prefab");
            var deadTrunk = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Nature/DeadTrunk_B.prefab");

            var rng = new System.Random(20261209);
            int added = 0;
            var newTrees = new List<(GameObject go, bool isDeciduous)>();

            // Clustered multi-layer ecological forest stands framing West Woodland, East Valley Slopes, Windmill Ridge, and Highland Rim
            for (int c = 0; c < 68; c++)
            {
                // Pick cluster core biased toward woodland flanks and ridges outside cleared valley road corridors
                bool west = c % 2 == 0;
                float cx = west
                    ? Mathf.Lerp(-245f, -34f, (float)rng.NextDouble())
                    : Mathf.Lerp(42f, 245f, (float)rng.NextDouble());
                float cz = Mathf.Lerp(-175f, 170f, (float)rng.NextDouble());

                if (!IsValidForestScatterXZ(cx, cz)) continue;

                int clusterTrees = 3 + rng.Next(4); // 3-6 trees per natural stand
                for (int t = 0; t < clusterTrees; t++)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float rad = Mathf.Lerp(2.2f, 12.5f, (float)rng.NextDouble());
                    float tx = cx + Mathf.Cos(ang) * rad;
                    float tz = cz + Mathf.Sin(ang) * rad;
                    if (!IsValidForestScatterXZ(tx, tz)) continue;

                    float ty = WorldTopology.SampleHeight(tx, tz);
                    float slope = EstimateSlopeNorm(tx, tz);
                    if (slope > 0.28f || ty > 72f) continue;

                    GameObject pf;
                    bool isDecid = false;
                    int roll = rng.Next(100);
                    if (roll < 38) pf = proFirA;
                    else if (roll < 70) pf = proFirB;
                    else if (roll < 82) pf = firMid;
                    else if (roll < 92) pf = youngPine;
                    else { pf = broadA; isDecid = true; }

                    if (pf == null) continue;
                    var treeGo = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    treeGo.name = $"ProForest_C{c}_T{t}_{pf.name}";
                    treeGo.transform.SetParent(regD.transform, false);
                    treeGo.transform.position = new Vector3(tx, ty - 0.16f, tz);
                    treeGo.transform.eulerAngles = new Vector3(
                        Mathf.Lerp(-2.5f, 2.5f, (float)rng.NextDouble()),
                        (float)rng.NextDouble() * 360f,
                        Mathf.Lerp(-2.5f, 2.5f, (float)rng.NextDouble()));
                    float sc = (pf == proFirA || pf == proFirB) && roll >= 70
                        ? Mathf.Lerp(0.62f, 0.92f, (float)rng.NextDouble())
                        : Mathf.Lerp(0.88f, 1.42f, (float)rng.NextDouble());
                    treeGo.transform.localScale = Vector3.one * sc;
                    newTrees.Add((treeGo, isDecid));
                    added++;

                    // Ground understory pocket right beneath tree canopy
                    for (int u = 0; u < 2; u++)
                    {
                        float uAng = (float)rng.NextDouble() * Mathf.PI * 2f;
                        float uDist = Mathf.Lerp(1.1f, 3.8f, (float)rng.NextDouble());
                        float ux = tx + Mathf.Cos(uAng) * uDist;
                        float uz = tz + Mathf.Sin(uAng) * uDist;
                        if (!IsValidForestScatterXZ(ux, uz)) continue;
                        float uy = WorldTopology.SampleHeight(ux, uz);
                        GameObject upf = (u == 0) ? (rng.Next(2) == 0 ? fern : searsia) : (rng.Next(3) == 0 ? deadTrunk : moss);
                        if (upf == null) continue;
                        var uGo = (GameObject)PrefabUtility.InstantiatePrefab(upf);
                        uGo.name = $"ProUnderstory_{added}_{upf.name}";
                        uGo.transform.SetParent(regD.transform, false);
                        uGo.transform.position = new Vector3(ux, uy - 0.08f, uz);
                        uGo.transform.eulerAngles = new Vector3(0f, (float)rng.NextDouble() * 360f, 0f);
                        uGo.transform.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.35f, (float)rng.NextDouble());
                        added++;
                    }
                }
            }

            // Register newly spawned ProFir/Broadleaf trees onto ValleyVegetationController
            var veg = UnityEngine.Object.FindFirstObjectByType<ValleyVegetationController>();
            if (veg != null && newTrees.Count > 0)
            {
                var so = new SerializedObject(veg);
                var arr = so.FindProperty("trees");
                if (arr != null && arr.isArray)
                {
                    int baseIdx = arr.arraySize;
                    arr.arraySize = baseIdx + newTrees.Count;
                    for (int i = 0; i < newTrees.Count; i++)
                    {
                        var el = arr.GetArrayElementAtIndex(baseIdx + i);
                        var entry = newTrees[i];
                        el.FindPropertyRelative("TreeId").stringValue = entry.go.name;
                        el.FindPropertyRelative("Root").objectReferenceValue = entry.go.transform;
                        el.FindPropertyRelative("IsDeciduous").boolValue = entry.isDeciduous;
                        var rends = entry.go.GetComponentsInChildren<Renderer>(true)
                            .Where(r => r.sharedMaterials.Any(m => m != null && (m.name.Contains("twig") || m.name.Contains("leaves") || m.name.Contains("shrub"))))
                            .ToArray();
                        var folProp = el.FindPropertyRelative("FoliageRenderers");
                        if (folProp != null && folProp.isArray)
                        {
                            folProp.arraySize = rends.Length;
                            for (int ri = 0; ri < rends.Length; ri++)
                                folProp.GetArrayElementAtIndex(ri).objectReferenceValue = rends[ri];
                        }
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(veg);
                }
            }

            // Boost instanced meadow grass clump budget (uses RenderPipelineManager.beginCameraRendering)
            var grass = UnityEngine.Object.FindFirstObjectByType<ValleyGrassInstancer>();
            if (grass != null)
            {
                grass.targetGrassClumps = 74000;
                EditorUtility.SetDirty(grass);
            }

            return added;
        }

        private static void WireHeroAnchorsLightingAndBuildSettings()
        {
            // Upgrade foliage cutout materials (mip coverage + sunlit olive grass + warm limestone plaster)
            EchoverseAssetPrefabBuilder.UpgradeAllFoliageAndPlasterMaterials();

            // Guarantee scene Player_Explorer & Horse_Rideable wire live AnimatorControllers (never dangling GUID!)
            var rangerCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Echoverse/Animations/RangerLocomotion.controller");
            var playerComp = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            if (playerComp != null && rangerCtrl != null)
            {
                var pAnim = playerComp.GetComponentInChildren<Animator>(true);
                if (pAnim != null)
                {
                    pAnim.runtimeAnimatorController = rangerCtrl;
                    pAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    playerComp.animator = pAnim;
                    EditorUtility.SetDirty(pAnim);
                    EditorUtility.SetDirty(playerComp);
                }
            }
            var horseCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Echoverse/Animations/HorseLocomotion.controller");
            var horseComp = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            if (horseComp != null && horseCtrl != null)
            {
                var hAnim = horseComp.GetComponentInChildren<Animator>(true);
                if (hAnim != null)
                {
                    hAnim.runtimeAnimatorController = horseCtrl;
                    hAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    horseComp.horseAnimator = hAnim;
                    EditorUtility.SetDirty(hAnim);
                    EditorUtility.SetDirty(horseComp);
                }
            }

            // Fix all bridges in scene so walkways have smooth approach ramps + open deck colliders (never 2.2m solid walls!)
            var bridges = new List<GameObject>();
            foreach (var g in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g != null && g.scene.IsValid() && (g.name == "Bridge_Stone" || g.name == "Bridge_Wood"))
                    bridges.Add(g);
            }
            foreach (var g in bridges)
            {
                if (g == null) continue;
                if (g.name == "Bridge_Stone")
                    EchoverseAssetPrefabBuilder.EnsureWalkableBridgeColliders(g, 15.2f, 4.9f, 0.93f);
                else if (g.name == "Bridge_Wood")
                    EchoverseAssetPrefabBuilder.EnsureWalkableBridgeColliders(g, 14.4f, 4.2f, 0.79f);
            }

            // Connect Boat deckExitAnchor to nearby pier decks so players step smoothly onto docks or dry beach
            var lakeBoat = GameObject.Find("Boat_PlayableLake")?.GetComponent<BoatController>();
            var lakeDock = GameObject.Find("Dock_Pier")?.transform;
            if (lakeBoat != null && lakeDock != null)
            {
                lakeBoat.deckExitAnchor = lakeDock.Find("ShoreApproachRamp") ?? lakeDock;
                EditorUtility.SetDirty(lakeBoat);
            }
            var riverBoat = GameObject.Find("Boat_PlayableRiver")?.GetComponent<BoatController>();
            var riverDock = GameObject.Find("Dock_Small")?.transform;
            if (riverBoat != null && riverDock != null)
            {
                riverBoat.deckExitAnchor = riverDock.Find("ShoreApproachRamp") ?? riverDock;
                EditorUtility.SetDirty(riverBoat);
            }

            // Ensure ValleyEnvironmentVisualController has waterfallImpactPool + ReflectionProbe + higher grass target
            var visCtrl = UnityEngine.Object.FindFirstObjectByType<ValleyEnvironmentVisualController>();
            if (visCtrl != null)
            {
                var plunge = GameObject.Find("PlungePoolWater")?.GetComponent<Renderer>();
                if (plunge != null) visCtrl.waterfallImpactPool = plunge;

                var probeGo = GameObject.Find("ValleyReflectionProbe");
                if (probeGo == null)
                {
                    probeGo = new GameObject("ValleyReflectionProbe");
                    probeGo.transform.position = new Vector3(0f, 48f, 0f);
                }
                var probe = probeGo.GetComponent<ReflectionProbe>();
                if (probe == null) probe = probeGo.AddComponent<ReflectionProbe>();
                if (probe != null)
                {
                    probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
                    probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
                    probe.size = new Vector3(720f, 220f, 720f);
                    probe.resolution = 256;
                    visCtrl.valleyReflectionProbe = probe;
                }
                EditorUtility.SetDirty(visCtrl);
            }

            var grassInst = UnityEngine.Object.FindFirstObjectByType<ValleyGrassInstancer>();
            if (grassInst != null)
            {
                grassInst.targetGrassClumps = 86000;
                EditorUtility.SetDirty(grassInst);
            }

            // Add warm night celebration light inside Building_Gazebo & keep minor street/lantern point lights shadow-free
            var gazebo = GameObject.Find("Building_Gazebo");
            if (gazebo != null)
            {
                var gzLightTr = gazebo.transform.Find("GazeboCelebrationWarmLight");
                var gzGo = gzLightTr != null ? gzLightTr.gameObject : new GameObject("GazeboCelebrationWarmLight");
                gzGo.transform.SetParent(gazebo.transform, false);
                gzGo.transform.localPosition = new Vector3(0f, 3.2f, 0f);
                var gzLight = gzGo.GetComponent<Light>();
                if (gzLight == null) gzLight = gzGo.AddComponent<Light>();
                gzLight.type = LightType.Point;
                gzLight.color = new Color(1.0f, 0.72f, 0.36f, 1f);
                gzLight.intensity = 6.5f;
                gzLight.range = 24f;
                gzLight.shadows = LightShadows.None;
            }
            var skyLanterns = GameObject.Find("SkyLanternsGroup");
            if (skyLanterns != null)
            {
                foreach (var l in skyLanterns.GetComponentsInChildren<Light>(true))
                    l.shadows = LightShadows.None;
            }

            // Ensure crisp soft directional sun shadows & single active AudioListener
            var sunGo = GameObject.Find("DirectionalSunLight");
            var sun = sunGo != null ? sunGo.GetComponent<Light>() : null;
            if (sun != null)
            {
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.86f;
                sun.shadowBias = 0.04f;
                sun.shadowNormalBias = 0.35f;
                EditorUtility.SetDirty(sun);
            }

            var listeners = UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
            Camera mainCam = Camera.main;
            foreach (var al in listeners)
            {
                if (mainCam != null && al.gameObject != mainCam.gameObject)
                    al.enabled = false;
            }
            if (mainCam != null && mainCam.GetComponent<AudioListener>() == null)
                mainCam.gameObject.AddComponent<AudioListener>();

            // Set canonical scene first (index 0) in EditorBuildSettings while preserving SampleScene & Echoverse untouched on disk
            var list = EditorBuildSettings.scenes.Where(s =>
                !string.Equals(s.path, ProScenePath, StringComparison.OrdinalIgnoreCase)).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ProScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static bool IsValidForestScatterXZ(float x, float z)
        {
            if (x < -380f || x > 380f || z < -340f || z > 220f) return false;
            if (WorldTopology.IsInRiverOrLakeWater(x, z, out _)) return false;
            if (WorldTopology.GetRoadDistance(x, z) < 4.6f) return false;
            if (Mathf.Abs(x) < 26f && z > 46f && z < 106f) return false; // Waterfall Gorge clear
            if (Vector2.Distance(new Vector2(x, z), WorldTopology.SettlementCenter) < 38f) return false;
            if (Vector2.Distance(new Vector2(x, z), WorldTopology.WindmillHillCenter) < 24f) return false;
            if (Vector2.Distance(new Vector2(x, z), WorldTopology.WatermillCenter) < 20f) return false;
            if (Vector2.Distance(new Vector2(x, z), WorldTopology.CampsiteCenter) < 18f) return false;
            if (Vector2.Distance(new Vector2(x, z), WorldTopology.CelebrationCenter) < 20f) return false;
            if (Vector2.Distance(new Vector2(x, z), WorldTopology.RiverDockEntryXZ) < 11f) return false;
            if (Vector2.Distance(new Vector2(x, z), WorldTopology.HighlandLakeDockEntryXZ) < 12f) return false;
            var pGo = GameObject.Find("Player_Explorer");
            if (pGo != null && Vector2.Distance(new Vector2(x, z), new Vector2(pGo.transform.position.x, pGo.transform.position.z)) < 10f) return false;
            var hGo = GameObject.Find("Horse_Rideable");
            if (hGo != null && Vector2.Distance(new Vector2(x, z), new Vector2(hGo.transform.position.x, hGo.transform.position.z)) < 10f) return false;
            return true;
        }

        private static float EstimateSlopeNorm(float x, float z)
        {
            float hL = WorldTopology.SampleHeight(x - 1.5f, z);
            float hR = WorldTopology.SampleHeight(x + 1.5f, z);
            float hD = WorldTopology.SampleHeight(x, z - 1.5f);
            float hU = WorldTopology.SampleHeight(x, z + 1.5f);
            Vector3 n = new Vector3(hL - hR, 3.0f, hD - hU).normalized;
            return 1f - n.y;
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));
            return t * t * (3f - 2f * t);
        }

        private static Material FindMaterialInAssets(string exactName)
        {
            foreach (var guid in AssetDatabase.FindAssets($"t:Material {exactName}"))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m != null && m.name == exactName) return m;
            }
            return null;
        }
    }
}
