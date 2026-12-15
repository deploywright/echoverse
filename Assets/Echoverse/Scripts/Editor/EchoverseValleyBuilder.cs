using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Echoverse.Exploration;
using Echoverse.Systems;
using Echoverse.UI;
using Echoverse.World;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Echoverse.EditorTools
{
    public static class EchoverseValleyBuilder
    {
        private const string ScenePath = "Assets/Echoverse/Scenes/Echoverse.unity";
        private const string PrefabRoot = "Assets/Echoverse/Prefabs";
        private const string MeshDir = "Assets/Echoverse/Meshes/Valley";
        private const string MatDir = "Assets/Echoverse/Materials/Valley";
        private const string TexDir = "Assets/Echoverse/Textures";

        [MenuItem("Echoverse/Build Full 900m Immersive World")]
        public static string BuildValleyScene()
        {
            EnsureDirs();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Clear old scene objects cleanly
            foreach (var root in scene.GetRootGameObjects())
                UnityEngine.Object.DestroyImmediate(root);

            // Load specialized VFX textures + shaders/materials
            var vfxRainMat = EnsureParticleMaterial("VFX_RainStreakMat.mat", LoadVfxTex("VFX_RainStreak.png"), additive: false);
            var vfxMistMat = EnsureParticleMaterial("VFX_SoftMistMat.mat", LoadVfxTex("VFX_SoftMistNoise.png"), additive: false);
            var vfxFlameMat = EnsureParticleMaterial("VFX_FireFlameMat.mat", LoadVfxTex("VFX_FireFlame.png"), additive: true);
            var vfxSparkMat = EnsureParticleMaterial("VFX_SparkEmberMat.mat", LoadVfxTex("VFX_SparkEmber.png"), additive: true);
            var vfxSnowMat = EnsureParticleMaterial("VFX_SnowflakeMat.mat", LoadVfxTex("VFX_Snowflake.png"), additive: false);
            var vfxLeafMat = EnsureParticleMaterial("VFX_AutumnLeafMat.mat", LoadVfxTex("VFX_AutumnLeaf.png"), additive: false);
            var vfxSplashMat = EnsureParticleMaterial("VFX_SplashDropletMat.mat", LoadVfxTex("VFX_SplashDroplet.png"), additive: false);
            var vfxFireworkMat = EnsureParticleMaterial("VFX_FireworkStarMat.mat", LoadVfxTex("VFX_FireworkStar.png"), additive: true);

            var terrainMat = CreateValleyTerrainMaterial();
            var waterMat = CreateValleyWaterMaterial(isWaterfall: false);
            var waterfallMat = CreateValleyWaterMaterial(isWaterfall: true);
            var skyMat = CreateValleySkyMaterial();

            // Root container hierarchy
            var engineRoot = new GameObject("EchoverseWorldEngine");
            var hub = engineRoot.AddComponent<WorldEngineHub>();
            engineRoot.AddComponent<ExperienceModeManager>();
            engineRoot.AddComponent<ValleyInteractableRegistrar>();
            engineRoot.AddComponent<GroundPrintTrailSystem>();
            engineRoot.AddComponent<WaterAndWetnessFXSystem>();
            engineRoot.AddComponent<WorldMapOverlayController>();
            var qualityMgr = engineRoot.AddComponent<QualityPresetManager>();
            var scenDir = engineRoot.AddComponent<WorldScenarioDirector>();
            var envVisual = engineRoot.AddComponent<ValleyEnvironmentVisualController>();
            envVisual.qualityManager = qualityMgr;
            var vegCtrl = engineRoot.AddComponent<ValleyVegetationController>();
            var fireCtrl = engineRoot.AddComponent<FireAndSmokeController>();
            var wildlifeCtrl = engineRoot.AddComponent<WildlifeSimulationController>();
            var physCtrl = engineRoot.AddComponent<PhysicalEventsController>();
            var mechCtrl = engineRoot.AddComponent<StructuresAndMechanicalController>();
            var musicCtrl = engineRoot.AddComponent<MusicReactiveController>();
            var eventCtrl = engineRoot.AddComponent<SpecialEventsController>();

            var grassInstancer = engineRoot.AddComponent<ValleyGrassInstancer>();
            grassInstancer.grassClumpMesh = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Echoverse/Meshes/Valley/InstancedGrassClumpMesh.asset");
            grassInstancer.meadowGrassMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Echoverse/Materials/ThirdPartyFixed/Mat_MeadowGrass3D.mat");
            grassInstancer.targetGrassClumps = 68000;

            // Lighting, Reflection Probe, Volume & Lightning Bolt
            BuildLightingAndVolume(envVisual, skyMat);

            // Terrain Mesh (600m x 600m, 385x385 high-detail mesh + 1024x1024 splat) & NavMesh
            var terrainGo = BuildValleyTerrainMeshObject(terrainMat);

            // Water Surfaces (Lake, Plunge Pool, Main River, Tributary, Multi-Sheet Waterfall, Flood Sheet)
            BuildWaterBodies(envVisual, waterMat, waterfallMat);

            // Static & Mechanical/Structural Regions
            BuildRegionA_MountainCliffsAndRockfall(physCtrl, vfxMistMat, vfxSplashMat);
            BuildRegionB_HighlandLakeProps(mechCtrl);
            BuildRegionC_WaterfallMist(envVisual, vfxMistMat, vfxSplashMat);
            BuildRegionD_Forest(vegCtrl, vfxLeafMat);
            BuildRegionE_Meadow(wildlifeCtrl, vfxSparkMat);
            BuildRegionF_RiverAndFlocks(mechCtrl, wildlifeCtrl);
            BuildRegionG_RoadsAndBridges();
            BuildRegionH_WindmillHill(mechCtrl);
            BuildRegionI_WatermillAndGate(mechCtrl);
            BuildRegionJ_RuralSettlement(mechCtrl, fireCtrl, vfxMistMat, vfxSplashMat);
            BuildRegionK_Campsite(fireCtrl, vfxFlameMat, vfxMistMat, vfxSparkMat);
            BuildRegionL_CelebrationArea(eventCtrl, musicCtrl, vfxFireworkMat, vfxSparkMat);

            // Atmospheric Weather Particles & Ambient Audio
            BuildWeatherVfxAndAudio(envVisual, vfxRainMat, vfxSplashMat, vfxSnowMat, vfxMistMat);
            ConfigureMusicTracksAndAudio(musicCtrl);

            // Camera + UI Toolkit HUD + Playable Explorer, Horse & Boats
            var camDirector = BuildCameraAndUI(scenDir, musicCtrl);
            ConfigureRainbowVisual(eventCtrl);
            BuildExplorationActorsAndModes(camDirector);

            // Bake Runtime NavMesh cleanly onto 900m Terrain MeshCollider
            var navSurface = terrainGo.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Volume;
            navSurface.size = new Vector3(860f, 150f, 860f);
            navSurface.center = new Vector3(0f, 65f, 0f);
            navSurface.BuildNavMesh();

            // Apply LODGroup culling on small details & GPU instancing on materials
            ApplyLodAndGpuInstancingOptimization();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "Full 900m Immersive Mountain Valley built and saved cleanly to Assets/Echoverse/Scenes/Echoverse.unity.";
        }

        private static void EnsureDirs()
        {
            foreach (var d in new[] { MeshDir, MatDir, TexDir, "Assets/Echoverse/Terrain" })
                if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            AssetDatabase.Refresh();
        }

        // ==================== TERRAIN & MATERIALS ====================

        private static GameObject BuildValleyTerrainMeshObject(Material terrainMat)
        {
            const int res = 513;
            const int aRes = 1024;

            var mesh = new Mesh { name = "ValleyTerrainMesh", indexFormat = IndexFormat.UInt32 };
            var verts = new Vector3[res * res];
            var normals = new Vector3[res * res];
            var uvs = new Vector2[res * res];
            var tris = new int[(res - 1) * (res - 1) * 6];

            for (int iz = 0; iz < res; iz++)
            {
                float nz = iz / (float)(res - 1);
                float z = -WorldTopology.HalfSize + nz * WorldTopology.TerrainSize;
                for (int ix = 0; ix < res; ix++)
                {
                    float nx = ix / (float)(res - 1);
                    float x = -WorldTopology.HalfSize + nx * WorldTopology.TerrainSize;
                    float y = WorldTopology.SampleHeight(x, z);
                    int idx = iz * res + ix;
                    verts[idx] = new Vector3(x, y, z);
                    uvs[idx] = new Vector2(nx, nz);

                    float hL = WorldTopology.SampleHeight(x - 1.5f, z);
                    float hR = WorldTopology.SampleHeight(x + 1.5f, z);
                    float hD = WorldTopology.SampleHeight(x, z - 1.5f);
                    float hU = WorldTopology.SampleHeight(x, z + 1.5f);
                    normals[idx] = new Vector3(hL - hR, 3.0f, hD - hU).normalized;
                }
            }

            int ti = 0;
            for (int iz = 0; iz < res - 1; iz++)
            {
                for (int ix = 0; ix < res - 1; ix++)
                {
                    int v00 = iz * res + ix;
                    int v10 = v00 + 1;
                    int v01 = v00 + res;
                    int v11 = v01 + 1;
                    tris[ti++] = v00; tris[ti++] = v01; tris[ti++] = v10;
                    tris[ti++] = v10; tris[ti++] = v01; tris[ti++] = v11;
                }
            }
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            var savedMesh = SaveMeshAsset(mesh, "ValleyTerrainMesh.asset");

            // Bake high-res 512x512 Control RGBA texture
            var ctrlTex = new Texture2D(aRes, aRes, TextureFormat.RGBA32, false, true);
            var ctrlPixels = new Color[aRes * aRes];
            for (int iz = 0; iz < aRes; iz++)
            {
                float nz = iz / (float)(aRes - 1);
                float z = -WorldTopology.HalfSize + nz * WorldTopology.TerrainSize;
                for (int ix = 0; ix < aRes; ix++)
                {
                    float nx = ix / (float)(aRes - 1);
                    float x = -WorldTopology.HalfSize + nx * WorldTopology.TerrainSize;

                    float hL = WorldTopology.SampleHeight(x - 1.5f, z);
                    float hR = WorldTopology.SampleHeight(x + 1.5f, z);
                    float hD = WorldTopology.SampleHeight(x, z - 1.5f);
                    float hU = WorldTopology.SampleHeight(x, z + 1.5f);
                    float ny = new Vector3(hL - hR, 3.0f, hD - hU).normalized.y;
                    float steep = 1f - ny;

                    float roadDist = WorldTopology.GetRoadDistance(x, z);
                    float riverDist = z <= 64f ? Mathf.Abs(x - WorldTopology.GetRiverCenterX(z)) - WorldTopology.GetRiverHalfWidth(z) : 99f;
                    float lakeDist = WorldTopology.SampleLakeOrganicFactor(x, z);

                    float wGrass = 0.78f;
                    float wSoil = x < -35f ? 0.68f : 0.14f;
                    float roadCover = Mathf.Clamp01(1f - (roadDist - 1.9f) / 2.2f);
                    float villagePlaza = Mathf.Clamp01(1f - (Vector2.Distance(new Vector2(x, z), WorldTopology.SettlementCenter) - 21f) / 14f) * 0.56f;
                    float wShore = (riverDist < 4.2f ? Mathf.Clamp01(1f - riverDist / 4.2f) : 0f)
                                 + (lakeDist < 1.12f ? Mathf.Clamp01(1f - (lakeDist - 0.88f) / 0.24f) * 0.72f : 0f);
                    float wRoad = Mathf.Max(roadCover, Mathf.Max(villagePlaza, wShore * 0.82f));
                    wGrass *= (1f - wRoad * 0.92f);
                    wSoil  *= (1f - wRoad * 0.85f);
                    float wRock = Mathf.Clamp01((steep - 0.11f) * 4.2f) + (z > 152f ? 0.55f : 0f);

                    float sum = Mathf.Max(0.001f, wGrass + wSoil + wRoad + wRock);
                    ctrlPixels[iz * aRes + ix] = new Color(wGrass / sum, wSoil / sum, wRoad / sum, wRock / sum);
                }
            }
            ctrlTex.SetPixels(ctrlPixels);
            ctrlTex.Apply();
            string ctrlPath = "Assets/Echoverse/Terrain/ValleyControlMap.png";
            File.WriteAllBytes(ctrlPath, ctrlTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(ctrlTex);
            AssetDatabase.ImportAsset(ctrlPath, ImportAssetOptions.ForceUpdate);
            var tiCfg = AssetImporter.GetAtPath(ctrlPath) as TextureImporter;
            if (tiCfg != null)
            {
                tiCfg.sRGBTexture = false;
                tiCfg.wrapMode = TextureWrapMode.Clamp;
                tiCfg.textureCompression = TextureImporterCompression.Uncompressed;
                tiCfg.SaveAndReimport();
            }
            terrainMat.SetTexture("_Control", AssetDatabase.LoadAssetAtPath<Texture2D>(ctrlPath));
            EditorUtility.SetDirty(terrainMat);

            var tGo = new GameObject("ValleyTerrain");
            tGo.isStatic = true;
            tGo.AddComponent<MeshFilter>().sharedMesh = savedMesh;
            tGo.AddComponent<MeshRenderer>().sharedMaterial = terrainMat;
            tGo.AddComponent<MeshCollider>().sharedMesh = savedMesh;
            return tGo;
        }

        private static TerrainLayer MakeTerrainLayer(string name, string colorTexPath, float tileSize)
        {
            string p = $"Assets/Echoverse/Terrain/{name}.terrainlayer";
            var tl = AssetDatabase.LoadAssetAtPath<TerrainLayer>(p);
            if (tl == null)
            {
                tl = new TerrainLayer();
                AssetDatabase.CreateAsset(tl, p);
            }
            tl.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(colorTexPath);
            tl.tileSize = new Vector2(tileSize, tileSize);
            EditorUtility.SetDirty(tl);
            return tl;
        }

        private static Material CreateValleyTerrainMaterial()
        {
            string p = $"{MatDir}/ValleyTerrainDynamic.mat";
            string acg2k = "Assets/Echoverse/Art/External/Textures/AmbientCG2K";
            var m = LoadOrCreateMaterial(p, Shader.Find("Echoverse/ValleyTerrainDynamic"));
            m.SetTexture("_GrassTex",  LoadTex($"{acg2k}/Grass007/Grass007_2K-JPG_Color.jpg"));
            m.SetTexture("_GrassNorm", LoadTex($"{acg2k}/Grass007/Grass007_2K-JPG_NormalGL.jpg"));
            m.SetTexture("_SoilTex",   LoadTex("Assets/ThirdParty/PolyHaven/Textures/forest_leaves_02/forest_leaves_02_diffuse_2k.jpg") ?? LoadTex($"{acg2k}/Ground085/Ground085_2K-JPG_Color.jpg"));
            m.SetTexture("_SoilNorm",  LoadTex("Assets/ThirdParty/PolyHaven/Textures/forest_leaves_02/forest_leaves_02_nor_gl_2k.jpg") ?? LoadTex($"{acg2k}/Ground085/Ground085_2K-JPG_NormalGL.jpg"));
            m.SetTexture("_RoadTex",   LoadTex("Assets/ThirdParty/AmbientCG/Gravel023/Gravel023_1K-JPG_Color.jpg"));
            m.SetTexture("_RoadNorm",  LoadTex("Assets/ThirdParty/AmbientCG/Gravel023/Gravel023_1K-JPG_NormalGL.jpg"));
            m.SetTexture("_RockTex",   LoadTex($"{acg2k}/Rock063/Rock063_2K-JPG_Color.jpg"));
            m.SetTexture("_RockNorm",  LoadTex($"{acg2k}/Rock063/Rock063_2K-JPG_NormalGL.jpg"));
            m.SetTexture("_MossTex",   LoadTex($"{acg2k}/Moss002/Moss002_2K-JPG_Color.jpg"));
            m.SetTexture("_MudTex",    LoadTex("Assets/ThirdParty/PolyHaven/Textures/brown_mud_leaves_01/brown_mud_leaves_01_diffuse_2k.jpg") ?? LoadTex($"{acg2k}/Ground109/Ground109_2K-JPG_Color.jpg"));
            m.SetTexture("_MudNorm",   LoadTex("Assets/ThirdParty/PolyHaven/Textures/brown_mud_leaves_01/brown_mud_leaves_01_nor_gl_2k.jpg") ?? LoadTex($"{acg2k}/Ground109/Ground109_2K-JPG_NormalGL.jpg"));
            m.SetTexture("_SnowTex",   LoadTex($"{acg2k}/Snow014/Snow014_2K-JPG_Color.jpg"));
            m.SetTexture("_SnowNorm",  LoadTex($"{acg2k}/Snow014/Snow014_2K-JPG_NormalGL.jpg"));
            m.SetTexture("_BurnTex",   LoadTex("Assets/ThirdParty/AmbientCG/Asphalt033/Asphalt033_1K-JPG_Color.jpg"));
            m.SetFloat("_TileScale", 0.12f);
            m.SetFloat("_BumpStrength", 1.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateValleyWaterMaterial(bool isWaterfall)
        {
            string p = $"{MatDir}/{(isWaterfall ? "ValleyWaterfallMat.mat" : "ValleyWaterMat.mat")}";
            var m = LoadOrCreateMaterial(p, Shader.Find("Echoverse/ValleyWaterDynamic"));
            m.SetTexture("_RippleTex", LoadTex("Assets/Echoverse/Textures/WaterRipplesNormal.png"));
            m.SetTexture("_IceTex", LoadTex("Assets/ThirdParty/AmbientCG/Ice003/Ice003_1K-JPG_Color.jpg"));
            m.SetTexture("_IceNorm", LoadTex("Assets/ThirdParty/AmbientCG/Ice003/Ice003_1K-JPG_NormalGL.jpg"));
            m.SetColor("_ShallowColor", isWaterfall ? new Color(0.72f, 0.88f, 0.96f, 0.88f) : new Color(0.11f, 0.49f, 0.51f, 0.86f));
            m.SetColor("_DeepColor", isWaterfall ? new Color(0.32f, 0.62f, 0.74f, 0.92f) : new Color(0.03f, 0.16f, 0.25f, 0.96f));
            m.SetColor("_FoamColor", new Color(0.92f, 0.96f, 1.0f, 0.92f));
            m.SetFloat("_FlowScale", isWaterfall ? 0.16f : 0.085f);
            m.SetFloat("_IsWaterfall", isWaterfall ? 1f : 0f);
            m.SetFloat("_ShoreFeather", 0.52f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateValleySkyMaterial()
        {
            string p = $"{MatDir}/ValleySkyProcedural.mat";
            string hdriDir = "Assets/Echoverse/Art/External/HDRI";
            var m = LoadOrCreateMaterial(p, Shader.Find("Echoverse/ValleySkyProcedural"));
            m.SetTexture("_DayHDRI", LoadTex($"{hdriDir}/kloofendal_48d_partly_cloudy_puresky_2k.exr"));
            m.SetTexture("_SunsetHDRI", LoadTex($"{hdriDir}/qwantani_sunset_puresky_2k.exr"));
            m.SetTexture("_OvercastHDRI", LoadTex($"{hdriDir}/kloofendal_overcast_puresky_2k.exr"));
            m.SetTexture("_NightHDRI", LoadTex($"{hdriDir}/qwantani_night_puresky_2k.exr"));
            m.SetFloat("_HdriExposure", 0.85f);
            m.SetFloat("_UseHDRI", 1.0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ==================== WATER BODIES ====================

        private static void BuildWaterBodies(ValleyEnvironmentVisualController env, Material waterMat, Material waterfallMat)
        {
            var waterRoot = new GameObject("WaterBodies").transform;

            // 1. Organic Contoured Glacial Highland Tarn (clamped inside shoreline berm — never pokes through southern hill)
            var lakeMesh = BuildOrganicLakeMesh("HighlandLakeWater.asset", WorldTopology.HighlandLakeRx * 0.99f, WorldTopology.HighlandLakeRz * 0.96f, 64);
            var lakeGo = MakeMeshObj("HighlandLakeWater", lakeMesh, waterMat, waterRoot);
            lakeGo.transform.position = new Vector3(WorldTopology.HighlandLakeCenter.x, WorldTopology.HighlandLakeBaseSurfaceY, WorldTopology.HighlandLakeCenter.y);
            env.highlandLakeWater = lakeGo.transform;

            // 2. Plunge Pool Disc
            var poolMesh = BuildDiscMesh("PlungePoolWater.asset", 17.5f, 17.5f, 32);
            var poolGo = MakeMeshObj("PlungePoolWater", poolMesh, waterMat, waterRoot);
            poolGo.transform.position = new Vector3(WorldTopology.PlungePoolCenter.x, WorldTopology.PlungePoolBaseSurfaceY, WorldTopology.PlungePoolCenter.y);
            env.plungePoolWater = poolGo.transform;

            // 3. Main Meandering River Ribbon (900m valley reach)
            var riverMesh = BuildRiverRibbonMesh("MainRiverRibbon.asset", 56f, -438f, 144, z => WorldTopology.GetRiverCenterX(z), z => WorldTopology.GetRiverHalfWidth(z) * 1.15f, z => WorldTopology.GetRiverBaseSurfaceY(z));
            var riverGo = MakeMeshObj("MainRiverWater", riverMesh, waterMat, waterRoot);
            env.mainRiverWater = riverGo.transform;

            // 4. NE Tributary Stream Ribbon nested inside its deeply carved creek ravine (zero ground clipping!)
            var tribMesh = BuildRiverRibbonMesh("TributaryStreamRibbon.asset", 152f, 42f, 64,
                z => WorldTopology.GetTributaryCenterX(z),
                z => 2.25f,
                z => WorldTopology.SampleHeight(WorldTopology.GetTributaryCenterX(z), z) + 0.42f);
            var tribGo = MakeMeshObj("TributaryWater", tribMesh, waterMat, waterRoot);
            env.tributaryWater = tribGo.transform;

            // 5. Multi-Layered Parabolic Waterfall (Outer aerated curtain + Inner core + Flanking Cascade Ribbons)
            var wfMesh = BuildWaterfallMesh("WaterfallSheet.asset", 4.6f, 7.2f, 0f);
            var wfGo = MakeMeshObj("WaterfallSheet", wfMesh, waterfallMat, waterRoot);
            var wfInnerMesh = BuildWaterfallMesh("WaterfallInnerCore.asset", 3.1f, 5.2f, -0.55f);
            var wfInnerGo = MakeMeshObj("WaterfallInnerCore", wfInnerMesh, waterfallMat, wfGo.transform);
            wfInnerGo.transform.localPosition = new Vector3(0f, -0.35f, -0.65f);
            var wfSideLMesh = BuildWaterfallMesh("WaterfallSideL.asset", 1.8f, 3.2f, 0.35f);
            var wfSideL = MakeMeshObj("WaterfallSideL", wfSideLMesh, waterfallMat, wfGo.transform);
            wfSideL.transform.localPosition = new Vector3(-3.6f, -1.2f, -0.3f);
            var wfSideR = MakeMeshObj("WaterfallSideR", wfSideLMesh, waterfallMat, wfGo.transform);
            wfSideR.transform.localPosition = new Vector3(3.6f, -1.1f, -0.2f);
            env.waterfallSheet = wfGo.transform;

            // 6. Low Road Flood Basin Mesh (masked cleanly by terrain depth feathering)
            var floodMesh = BuildDiscMesh("RoadFloodSheet.asset", 27f, 19f, 32);
            var floodGo = MakeMeshObj("RoadFloodWater", floodMesh, waterMat, waterRoot);
            floodGo.transform.position = new Vector3(WorldTopology.LowRoadFloodCenter.x, WorldTopology.LowRoadFloodBedY, WorldTopology.LowRoadFloodCenter.y);
            floodGo.SetActive(false);
            env.roadFloodWater = floodGo.transform;
            env.roadFloodRenderer = floodGo.GetComponent<MeshRenderer>();
        }

        private static Mesh BuildOrganicLakeMesh(string assetName, float baseRx, float baseRz, int segs)
        {
            var m = new Mesh { name = assetName };
            var verts = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float dirX = Mathf.Cos(a);
                float dirZ = Mathf.Sin(a);
                // Solve radius factor where SampleLakeOrganicFactor ~= 0.98 along angle a
                float rScale = 0.98f;
                for (int step = 0; step < 3; step++)
                {
                    float wx = WorldTopology.HighlandLakeCenter.x + dirX * baseRx * rScale;
                    float wz = WorldTopology.HighlandLakeCenter.y + dirZ * baseRz * rScale;
                    float f = WorldTopology.SampleLakeOrganicFactor(wx, wz);
                    if (f > 0.2f) rScale *= Mathf.Clamp(0.98f / f, 0.74f, 1.16f);
                }
                float vx = dirX * baseRx * rScale;
                float vz = Mathf.Max(dirZ * baseRz * rScale, 94.0f - WorldTopology.HighlandLakeCenter.y);
                verts[i + 1] = new Vector3(vx, 0f, vz);
                uvs[i + 1] = new Vector2(0.5f + dirX * 0.5f, 0.5f + dirZ * 0.5f);
                int next = (i + 1) % segs;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return SaveMeshAsset(m, assetName);
        }

        private static Mesh BuildDiscMesh(string assetName, float rx, float rz, int segs)
        {
            var m = new Mesh { name = assetName };
            var verts = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
                uvs[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                int next = (i + 1) % segs;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return SaveMeshAsset(m, assetName);
        }

        private static Mesh BuildRiverRibbonMesh(string assetName, float zStart, float zEnd, int steps, Func<float, float> cxFn, Func<float, float> hwFn, Func<float, float> yFn)
        {
            var m = new Mesh { name = assetName };
            int vCount = (steps + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[steps * 6];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                float z = Mathf.Lerp(zStart, zEnd, t);
                float cx = cxFn(z);
                float hw = hwFn(z);
                float y = yFn(z);
                verts[i * 2 + 0] = new Vector3(cx - hw, y, z);
                verts[i * 2 + 1] = new Vector3(cx + hw, y, z);
                uvs[i * 2 + 0] = new Vector2(0f, t * 8f);
                uvs[i * 2 + 1] = new Vector2(1f, t * 8f);
                if (i < steps)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti + 0] = b; tris[ti + 1] = b + 2; tris[ti + 2] = b + 1;
                    tris[ti + 3] = b + 1; tris[ti + 4] = b + 2; tris[ti + 5] = b + 3;
                }
            }
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return SaveMeshAsset(m, assetName);
        }

        private static Mesh BuildWaterfallMesh(string assetName, float topHalfW, float botHalfW, float curveDepthOffset)
        {
            const int rows = 24;
            var m = new Mesh { name = assetName };
            var verts = new Vector3[(rows + 1) * 2];
            var uvs = new Vector2[(rows + 1) * 2];
            var tris = new int[rows * 6];
            for (int i = 0; i <= rows; i++)
            {
                float t = i / (float)rows;
                float z = Mathf.Lerp(91.5f, 57.5f, t) + Mathf.Sin(t * Mathf.PI) * curveDepthOffset;
                // Natural free-fall parabolic cascade trajectory
                float baseY = Mathf.Lerp(39.35f, 13.0f, t * t * 0.72f + t * 0.28f);
                float hw = Mathf.Lerp(topHalfW, botHalfW, t);
                verts[i * 2 + 0] = new Vector3(-hw, baseY, z);
                verts[i * 2 + 1] = new Vector3(hw, baseY, z);
                // uv.y: 1.0 at spillway crest -> 0.0 at plunge pool!
                uvs[i * 2 + 0] = new Vector2(0f, 1f - t);
                uvs[i * 2 + 1] = new Vector2(1f, 1f - t);
                if (i < rows)
                {
                    int b = i * 2;
                    int ti = i * 6;
                    tris[ti + 0] = b; tris[ti + 1] = b + 2; tris[ti + 2] = b + 1;
                    tris[ti + 3] = b + 1; tris[ti + 4] = b + 2; tris[ti + 5] = b + 3;
                }
            }
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            return SaveMeshAsset(m, assetName);
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string assetName)
        {
            string p = $"{MeshDir}/{assetName}";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (existing != null) AssetDatabase.DeleteAsset(p);
            AssetDatabase.CreateAsset(mesh, p);
            return AssetDatabase.LoadAssetAtPath<Mesh>(p);
        }

        // ==================== POPULATING REGIONS A - L ====================

        private static void BuildRegionA_MountainCliffsAndRockfall(PhysicalEventsController phys, Material dustMat, Material splashMat)
        {
            var p = new GameObject("RegionA_MountainRange").transform;
            Vector2[] cliffPos = {
                new Vector2(-142, 198), new Vector2(-84, 170), new Vector2(88, 164), new Vector2(142, 188),
                new Vector2(-36, 174), new Vector2(46, 172),
                new Vector2(136, 152), new Vector2(-185, 165), new Vector2(190, 165)
            };
            for (int i = 0; i < cliffPos.Length; i++)
            {
                string pref = i % 3 == 0 ? "Rocks/Boulder_NamaquaA.prefab" : (i % 3 == 1 ? "Rocks/Cliff_01.prefab" : "Rocks/Cliff_02.prefab");
                SpawnGrounded(pref, p, cliffPos[i].x, cliffPos[i].y, i * 47f, 1.35f + (i % 2) * 0.25f, -3.5f);
            }

            // Grounded scree boulders along northern foothills (zero floating!)
            for (int r = 0; r < 14; r++)
            {
                float rx = -170f + r * 26f;
                float rz = 128f + (r % 3) * 14f;
                if (WorldTopology.IsInRiverOrLakeWater(rx, rz, out _)) continue;
                SpawnGrounded(r % 2 == 0 ? "Rocks/Boulder_01.prefab" : "Rocks/Rock_MossB.prefab", p, rx, rz, r * 62f, 1.3f, -1.25f);
            }

            phys.rockfallBoulderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Rocks/RockfallBoulder.prefab");

            var originA = new GameObject("MountainRockfallOrigin");
            originA.transform.SetParent(p, false);
            originA.transform.position = new Vector3(-68f, WorldTopology.SampleHeight(-68f, 168f) + 6f, 168f);
            phys.mountainChuteOrigin = originA.transform;

            var originDrain = new GameObject("DrainageRockfallOrigin");
            originDrain.transform.SetParent(p, false);
            originDrain.transform.position = new Vector3(-68f, WorldTopology.SampleHeight(-68f, -38f) + 9f, -38f);
            phys.drainageChuteOrigin = originDrain.transform;

            phys.rockfallDustParticles = CreateEmitter("RockfallDustPS", p, originA.transform.position, dustMat, 140, 0f, 3.0f, 3.8f, new Color(0.58f, 0.52f, 0.45f, 0.42f), 2.5f);
            phys.rockSplashParticles = CreateEmitter("RockWaterSplashPS", p, new Vector3(-56f, WorldTopology.HighlandLakeBaseSurfaceY + 0.5f, 138f), splashMat, 140, 0f, 1.3f, 1.1f, new Color(0.86f, 0.94f, 1.0f, 0.85f), 3.0f);
            var spMain = phys.rockSplashParticles.main; spMain.startSpeed = 7.5f; spMain.gravityModifier = 1.1f;

            var impactAs = p.gameObject.AddComponent<AudioSource>();
            impactAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_ImpactHeavy_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Audio/Procedural/SFX_ImpactHeavy.wav");
            impactAs.spatialBlend = 0.5f; impactAs.playOnAwake = false;
            phys.impactAudioSource = impactAs;
        }

        private static void BuildRegionB_HighlandLakeProps(StructuresAndMechanicalController mech)
        {
            var p = new GameObject("RegionB_HighlandLake").transform;
            float lakeY = WorldTopology.HighlandLakeBaseSurfaceY;

            // Connected Walkable East Shore Timber Dock meeting the <= 12.5 deg Switchback Trailhead
            var dockExitAnchor = new GameObject("HighlandDockExitAnchor");
            dockExitAnchor.transform.SetParent(p, false);
            dockExitAnchor.transform.position = new Vector3(39.2f, lakeY + 0.42f, 122f);

            SpawnPrefab("Structures/Dock_Pier.prefab", p, new Vector3(34.5f, lakeY + 0.28f, 122f), Quaternion.identity, 1.0f);

            // Playable Highland Lake Rowboat moored cleanly right beside the East Shore Dock
            var boatA = SpawnPrefab("Props/Boat_PlayableLake.prefab", p, new Vector3(WorldTopology.HighlandLakeBoatSpawnXZ.x, lakeY - 0.08f, WorldTopology.HighlandLakeBoatSpawnXZ.y), Quaternion.Euler(0f, -68f, 0f), 1.0f);
            TagInteractable(boatA, "lake_boat", "Highland Lake Playable Rowboat", WorldObjectCategory.WatercraftOrProp, WorldRegionId.B_HighlandLake, "Controllable wooden boat moored at the East Shore Highland Dock. Press [E] to board and steer.");
            var lakeBoatCtrl = boatA.GetComponent<BoatController>();
            if (lakeBoatCtrl != null) lakeBoatCtrl.preferredDockExitAnchor = dockExitAnchor.transform;

            var canoe = SpawnPrefab("Props/Prop_Canoe.prefab", p, new Vector3(-28f, lakeY, 134f), Quaternion.Euler(0f, 45f, 0f), 1.05f);
            mech.buoyantObjects.Add(new BuoyantObjectEntry { ObjectId = "lake_canoe", Transform = canoe.transform, IsLakeBody = true, AnchorPos = canoe.transform.position, Phase = 1.9f });

            // Trail marker signposts along the Mountain Lake Switchback Trail for clear visual guidance
            for (int w = 0; w < WorldTopology.MountainLakeSwitchbackWaypoints.Length - 1; w++)
            {
                Vector3 wp = WorldTopology.MountainLakeSwitchbackWaypoints[w];
                Vector3 nxt = WorldTopology.MountainLakeSwitchbackWaypoints[w + 1];
                Vector3 side = Vector3.Cross(Vector3.up, (nxt - wp).normalized) * 3.6f;
                SpawnGrounded("Props/Prop_WoodenLantern.prefab", p, wp.x + side.x, wp.z + side.z, w * 40f, 0.9f, -0.05f);
            }

            // Deeply grounded lakeside mossy boulders & shore shrubs clear of East Dock
            Vector2[] rocks = { new Vector2(-58, 122), new Vector2(-42, 152), new Vector2(22, 150), new Vector2(-65, 102), new Vector2(-18, 97) };
            for (int i = 0; i < rocks.Length; i++)
            {
                SpawnGrounded(i % 2 == 0 ? "Rocks/Boulder_01.prefab" : "Rocks/Rock_MossB.prefab", p, rocks[i].x, rocks[i].y, i * 73f, 1.25f, -0.95f);
                SpawnGrounded("Nature/Shrub_Valley_A.prefab", p, rocks[i].x + 1.8f, rocks[i].y - 1.4f, i * 41f, 1.0f, -0.10f);
            }
        }

        private static void BuildRegionC_WaterfallMist(ValleyEnvironmentVisualController env, Material mistMat, Material splashMat)
        {
            var p = new GameObject("RegionC_WaterfallAndStreams").transform;

            // Low-alpha wispy billowing plunge mist (VFX_SoftMistNoise, NO solid white blobs!)
            env.mistParticles = CreateEmitter("WaterfallMistPS", p, new Vector3(0f, WorldTopology.PlungePoolBaseSurfaceY + 1.4f, 57.5f), mistMat, 220, 26f, 3.6f, 4.4f, new Color(0.90f, 0.95f, 0.98f, 0.14f), 3.8f);
            var mistV = env.mistParticles.velocityOverLifetime; mistV.enabled = true; mistV.y = 1.6f;

            // Crisp airborne plunge spray droplets using wispy mist material (zero square texture borders!)
            env.waterfallSprayParticles = CreateEmitter("WaterfallSprayPS", p, new Vector3(0f, WorldTopology.PlungePoolBaseSurfaceY + 0.7f, 57f), mistMat, 260, 46f, 1.15f, 0.92f, new Color(0.94f, 0.98f, 1.0f, 0.50f), 4.2f);
            var spM = env.waterfallSprayParticles.main; spM.startSpeed = 4.6f; spM.gravityModifier = 0.85f;

            // Towering solid 3D rocky gorge cliffs framing both flanks of the cascade (zero one-sided planar cuts!)
            Vector2[] gorgeWalls = { new Vector2(-16.0f, 80f), new Vector2(16.0f, 80f), new Vector2(-15.0f, 66f), new Vector2(15.0f, 66f) };
            for (int i = 0; i < gorgeWalls.Length; i++)
                SpawnGrounded(i % 2 == 0 ? "Rocks/Boulder_NamaquaA.prefab" : "Rocks/Boulder_NamaquaB.prefab", p, gorgeWalls[i].x, gorgeWalls[i].y, (i % 2 == 0 ? 15f : -15f) + i * 25f, 1.65f + (i % 2) * 0.2f, -2.4f);

            // Stepped granite amphitheater ledges & grounded boulders framing cascade & plunge rim
            Vector2[] gorgeCliffs = { new Vector2(-12.5f, 75f), new Vector2(12.5f, 75f), new Vector2(-13.5f, 61f), new Vector2(13.5f, 61f) };
            for (int i = 0; i < gorgeCliffs.Length; i++)
                SpawnGrounded(i % 2 == 0 ? "Rocks/Boulder_NamaquaA.prefab" : "Rocks/Boulder_NamaquaB.prefab", p, gorgeCliffs[i].x, gorgeCliffs[i].y, i * 65f, 1.45f, -1.65f);

            // Wet boulders deeply embedded around flat plunge pool floor rim
            Vector2[] gorgeRocks = { new Vector2(-13f, 55f), new Vector2(13f, 55f), new Vector2(-14f, 49f), new Vector2(14f, 49f), new Vector2(-10f, 58f), new Vector2(10f, 58f) };
            for (int i = 0; i < gorgeRocks.Length; i++)
            {
                SpawnGrounded(i % 2 == 0 ? "Rocks/Rock_Moss.prefab" : "Rocks/Boulder_01.prefab", p, gorgeRocks[i].x, gorgeRocks[i].y, i * 52f, 1.25f, -1.35f);
                SpawnGrounded("Nature/Fern.prefab", p, gorgeRocks[i].x + (i % 2 == 0 ? -1.4f : 1.4f), gorgeRocks[i].y - 1.2f, i * 35f, 1.35f, -0.1f);
            }
        }

        private static void BuildRegionD_Forest(ValleyVegetationController veg, Material leafMat)
        {
            var p = new GameObject("RegionD_Forest").transform;
            var rand = new System.Random(2026);
            // 100% REAL ARTIST-MODELED CC0 POLY HAVEN 3D LOD TREES (DENSE GREEN MATURE CONIFERS & BROADLEAFS)
            string[] treeVars =
            {
                "Nature/Tree_ConiferTall_A.prefab",
                "Nature/Tree_ConiferTall_B.prefab",
                "Nature/Tree_ConiferTall_C.prefab",
                "Nature/Tree_FirMid_A.prefab",
                "Nature/Tree_FirMid_B.prefab",
                "Nature/Tree_ConiferTall_B.prefab",
                "Nature/Tree_Broadleaf_A.prefab",
                "Nature/Tree_Broadleaf_B.prefab",
                "Nature/Tree_MatureFir_C.prefab"
            };
            string[] understory =
            {
                "Nature/Shrub_Valley_A.prefab",
                "Nature/Shrub_Valley_B.prefab",
                "Nature/Fern.prefab",
                "Nature/Shrub_Searsia.prefab",
                "Nature/Shrub.prefab",
                "Nature/MossPatch.prefab"
            };

            int placed = 0;
            for (int i = 0; i < 2400 && placed < 720; i++)
            {
                // Concentrate lush core forest groves around Western Woodlands & Campsite while still framing outer valley
                bool denseCore = (i % 3 != 0);
                float x = denseCore
                    ? Mathf.Lerp(-235f, 225f, (float)rand.NextDouble())
                    : Mathf.Lerp(-365f, 365f, (float)rand.NextDouble());
                float z = denseCore
                    ? Mathf.Lerp(-215f, 165f, (float)rand.NextDouble())
                    : Mathf.Lerp(-340f, 235f, (float)rand.NextDouble());

                // Keep Settlement plateau, central Meadow, Docks, River, and Celebration Plaza clear
                if (x > -24f && x < 145f && z < 112f && z > -134f) continue;
                if (WorldTopology.GetRoadDistance(x, z) < 7.2f) continue;
                if (WorldTopology.IsInRiverOrLakeWater(x, z, out _)) continue;
                if (Vector2.Distance(new Vector2(x, z), WorldTopology.WindmillHillCenter) < 28f) continue;
                if (Vector2.Distance(new Vector2(x, z), WorldTopology.CampsiteCenter) < 17f) continue;
                if (Vector2.Distance(new Vector2(x, z), WorldTopology.HighlandLakeTrailheadXZ) < 12f) continue;

                // Ecological treeline & slope check
                float y = WorldTopology.SampleHeight(x, z);
                if (y > 48f) continue;
                float ny = SampleSlopeY(x, z);
                if (ny < 0.86f) continue;

                int speciesIdx = i % treeVars.Length;
                bool isDecid = speciesIdx == 6 || speciesIdx == 7;
                float scale = (speciesIdx == 8 ? 0.92f : 1.24f) + (float)rand.NextDouble() * 0.42f;
                var go = SpawnGrounded(treeVars[speciesIdx], p, x, z, (float)rand.NextDouble() * 360f, scale, -0.22f);

                veg.trees.Add(new ManagedTreeEntry
                {
                    TreeId = $"tree_{placed:D3}",
                    Root = go.transform,
                    IsDeciduous = isDecid,
                    StandardVisual = go,
                    FoliageRenderers = go.GetComponentsInChildren<Renderer>(true),
                    WindPhase = placed * 0.67f
                });

                // Forest floor shrubs & natural detritus outside trails
                for (int u = 0; u < 2; u++)
                {
                    float ux = x + (float)(rand.NextDouble() * 6.5 - 3.25);
                    float uz = z + (float)(rand.NextDouble() * 6.5 - 3.25);
                    if (WorldTopology.GetRoadDistance(ux, uz) > 6.5f && !WorldTopology.IsInRiverOrLakeWater(ux, uz, out _))
                        SpawnGrounded(understory[(placed + u) % understory.Length], p, ux, uz, (placed + u) * 41f, 1.15f + (float)rand.NextDouble() * 0.4f, -0.10f);
                }
                if (placed % 7 == 0)
                    SpawnGrounded("Nature/TreeStump_B.prefab", p, x - 2.4f, z + 1.9f, placed * 29f, 1.1f, -0.14f);
                if (placed % 10 == 0)
                    SpawnGrounded("Nature/DeadTrunk_A.prefab", p, x + 3.0f, z - 2.4f, placed * 53f, 0.95f, -0.24f);
                if (placed % 9 == 0)
                    SpawnGrounded("Rocks/Rock_MossB.prefab", p, x - 2.8f, z - 2.0f, placed * 37f, 1.15f, -0.45f);
                placed++;
            }

            // Woodland clearing ring around Campsite (-75, 35) so tents & campfire sit inside real pines & ferns
            for (int cIdx = 0; cIdx < 16; cIdx++)
            {
                float ang = cIdx * Mathf.PI * 2f / 16f;
                float rad = 20f + (cIdx % 3) * 5.5f;
                float tx = WorldTopology.CampsiteCenter.x + Mathf.Cos(ang) * rad;
                float tz = WorldTopology.CampsiteCenter.y + Mathf.Sin(ang) * rad;
                if (WorldTopology.GetRoadDistance(tx, tz) < 5.8f || WorldTopology.IsInRiverOrLakeWater(tx, tz, out _)) continue;
                var cg = SpawnGrounded(cIdx % 2 == 0 ? "Nature/Tree_MatureFir_C.prefab" : "Nature/Tree_MatureFir_B.prefab", p, tx, tz, cIdx * 47f, 1.0f + (cIdx % 3) * 0.14f, -0.18f);
                veg.trees.Add(new ManagedTreeEntry
                {
                    TreeId = $"camp_ring_tree_{cIdx:D2}",
                    Root = cg.transform,
                    IsDeciduous = false,
                    StandardVisual = cg,
                    FoliageRenderers = cg.GetComponentsInChildren<Renderer>(true),
                    WindPhase = cIdx * 0.8f
                });
                SpawnGrounded("Nature/Fern.prefab", p, tx + 1.5f, tz - 1.3f, cIdx * 31f, 1.25f, -0.10f);
            }

            // 3 Designated Fallable Trees (one overlooking drainage channel / low road!)
            Vector2[] fallSpots = { new Vector2(-58f, -54f), new Vector2(-78f, -15f), new Vector2(-95f, 12f) };
            for (int f = 0; f < fallSpots.Length; f++)
            {
                var fg = SpawnGrounded("Nature/Tree_Fallable.prefab", p, fallSpots[f].x, fallSpots[f].y, f * 35f, 1.0f, -0.12f);
                fg.name = $"FallablePine_{f + 1}";
                var pivot = fg.transform.Find("TopplePivot");
                TagInteractable(fg, $"fallable_tree_{f + 1}", $"Fallable Pine Tree #{f + 1}", WorldObjectCategory.TreeOrVegetation, WorldRegionId.D_Forest, "Selectable woodland conifer that can topple into the valley.");
                veg.trees.Add(new ManagedTreeEntry
                {
                    TreeId = $"fallable_tree_{f + 1}",
                    Root = fg.transform,
                    TopplePivot = pivot,
                    IsDeciduous = false,
                    FoliageRenderers = fg.GetComponentsInChildren<Renderer>(true),
                    FallDirection = new Vector3(1f, 0f, -0.45f),
                    BlocksDrainage = f == 0,
                    WindPhase = f * 1.3f
                });
            }

            // Breakable branches lying/hanging on edge
            for (int b = 0; b < 4; b++)
            {
                float bx = -72f - b * 8f;
                float bz = -20f + b * 14f;
                float groundY = WorldTopology.SampleHeight(bx, bz);
                var br = SpawnPrefab("Nature/DryBranches.prefab", p, new Vector3(bx, groundY + 4.2f, bz), Quaternion.Euler(12f, b * 60f, 0f), 1.15f);
                br.name = $"BreakableBranch_{b + 1}";
                veg.breakableBranches.Add(new BreakableBranchEntry
                {
                    BranchId = $"branch_{b + 1}",
                    BranchTransform = br.transform,
                    RestLocalPosition = br.transform.localPosition,
                    RestLocalRotation = br.transform.localRotation,
                    LandingWorldPos = new Vector3(bx + 1.5f, groundY + 0.1f, bz + 0.5f)
                });
            }

            veg.fallingLeavesParticles = CreateEmitter("AutumnFallingLeavesPS", p, new Vector3(-85f, 24f, 10f), leafMat, 450, 0f, 0.72f, 1.5f, new Color(0.88f, 0.48f, 0.14f, 0.92f), 45f);
            var impactAs = p.gameObject.AddComponent<AudioSource>();
            impactAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_ImpactHeavy_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Audio/Procedural/SFX_ImpactHeavy.wav");
            impactAs.spatialBlend = 0.55f; impactAs.playOnAwake = false;
            veg.treeImpactAudioSource = impactAs;
        }

        private static void BuildRegionE_Meadow(WildlifeSimulationController wl, Material addMat)
        {
            var p = new GameObject("RegionE_Meadow").transform;
            var rand = new System.Random(4242);
            string[] flowers = { "Nature/Flower_Celandine.prefab", "Nature/Shrub_Sorrel.prefab", "Nature/Grass_Bermuda.prefab", "Nature/Weed_Plant.prefab", "Nature/Grass_Tall.prefab", "Nature/Shrub_Searsia.prefab" };
            for (int i = 0; i < 125; i++)
            {
                float x = Mathf.Lerp(56f, 168f, (float)rand.NextDouble());
                float z = Mathf.Lerp(-24f, 76f, (float)rand.NextDouble());
                if (WorldTopology.GetRoadDistance(x, z) < 6f) continue;
                SpawnGrounded(flowers[i % flowers.Length], p, x, z, i * 51f, 0.95f + (float)rand.NextDouble() * 0.55f, -0.05f);
            }

            // Grazing Deer & Stag herd in Meadow + Fox & Wolf in Forest edge
            AddWildlifeAgent(wl, "Wildlife/Wildlife_Deer.prefab", "deer_meadow_1", "Meadow Doe #1", WildlifeKind.Deer, p, new Vector3(110f, 0f, 24f), new Vector3(-68f, 0f, 38f), 22f, 0.8f, 0.2f, WorldRegionId.E_Meadow);
            AddWildlifeAgent(wl, "Wildlife/Wildlife_Deer.prefab", "deer_meadow_2", "Meadow Doe #2", WildlifeKind.Deer, p, new Vector3(124f, 0f, 34f), new Vector3(-70f, 0f, 40f), 20f, 0.8f, 2.1f, WorldRegionId.E_Meadow);
            AddWildlifeAgent(wl, "Wildlife/Wildlife_Stag.prefab", "stag_meadow_1", "Valley Stag", WildlifeKind.Stag, p, new Vector3(116f, 0f, 12f), new Vector3(-72f, 0f, 36f), 24f, 0.85f, 4.0f, WorldRegionId.E_Meadow);
            AddWildlifeAgent(wl, "Wildlife/Wildlife_FoxReal.prefab", "fox_forest_1", "Woodland Fox", WildlifeKind.Fox, p, new Vector3(-86f, 0f, 6f), new Vector3(-75f, 0f, 32f), 18f, 1.0f, 1.1f, WorldRegionId.D_Forest);
            AddWildlifeAgent(wl, "Wildlife/Wildlife_Wolf.prefab", "wolf_ridge_1", "Timber Wolf", WildlifeKind.Wolf, p, new Vector3(-118f, 0f, 75f), new Vector3(-135f, 0f, 92f), 26f, 0.95f, 3.3f, WorldRegionId.D_Forest);

            // Meadow Golden Pollen Shimmer (replaces toy-like oversized bee meshes cleanly!)
            CreateEmitter("MeadowPollenPS", p, new Vector3(112f, WorldTopology.SampleHeight(112f, 24f) + 1.4f, 24f), addMat, 90, 12f, 4.5f, 0.14f, new Color(1.0f, 0.92f, 0.55f, 0.45f), 20f);

            // Nocturnal Fireflies
            wl.firefliesForest = CreateEmitter("FirefliesForestPS", p, new Vector3(-82f, WorldTopology.SampleHeight(-82f, 18f) + 2.5f, 18f), addMat, 120, 0f, 0.35f, 0.35f, new Color(0.75f, 1.0f, 0.35f, 0.95f), 22f);
            wl.firefliesMeadow = CreateEmitter("FirefliesMeadowPS", p, new Vector3(114f, WorldTopology.SampleHeight(114f, 22f) + 2.5f, 22f), addMat, 120, 0f, 0.35f, 0.35f, new Color(0.80f, 1.0f, 0.42f, 0.95f), 24f);
        }

        private static void BuildRegionF_RiverAndFlocks(StructuresAndMechanicalController mech, WildlifeSimulationController wl)
        {
            var p = new GameObject("RegionF_RiverBasin").transform;

            // Natural riverbank mossy boulders, tall reeds & shore shrubs (keep bridges, river dock, and channel clear!)
            for (int ri = 0; ri < 24; ri++)
            {
                float rz = 46f - ri * 12f;
                if (Mathf.Abs(rz - WorldTopology.RiverDockEntryXZ.y) < 16f ||
                    Mathf.Abs(rz - 22f) < 9f ||
                    Mathf.Abs(rz + 72f) < 9f ||
                    Mathf.Abs(rz + 122f) < 9f) continue;
                float side = (ri % 2 == 0) ? -1f : 1f;
                if (Mathf.Abs(rz - (-18f)) < 7.0f && side > 0f) continue;
                float rx = WorldTopology.GetRiverCenterX(rz) + side * (WorldTopology.GetRiverHalfWidth(rz) + 3.2f);
                SpawnGrounded(ri % 3 == 0 ? "Rocks/Rock_MossB.prefab" : "Rocks/Rock_Moss.prefab", p, rx, rz, ri * 47f, 0.72f, -0.95f);
                if (ri % 2 == 0)
                    SpawnGrounded("Nature/Grass_Tall.prefab", p, rx + side * 0.9f, rz - 1.0f, ri * 31f, 1.25f, -0.08f);
            }

            // Playable River Dock Pier & Rowboat anchored cleanly at East waterline RiverDockEntryXZ (3.5, -38)
            float dockZ = WorldTopology.RiverDockEntryXZ.y;
            float dockY = WorldTopology.GetRiverBaseSurfaceY(dockZ);
            var riverDockExit = new GameObject("RiverDockExitAnchor");
            riverDockExit.transform.SetParent(p, false);
            riverDockExit.transform.position = new Vector3(WorldTopology.RiverDockEntryXZ.x, WorldTopology.SampleHeight(WorldTopology.RiverDockEntryXZ.x, dockZ) + 0.15f, dockZ);

            SpawnPrefab("Structures/Dock_Small.prefab", p, new Vector3(0.0f, dockY + 0.25f, dockZ), Quaternion.identity, 1.0f);
            var rowboat = SpawnPrefab("Props/Boat_PlayableRiver.prefab", p, new Vector3(WorldTopology.RiverBoatSpawnXZ.x, dockY - 0.08f, WorldTopology.RiverBoatSpawnXZ.y), Quaternion.Euler(0f, 18f, 0f), 1.0f);
            TagInteractable(rowboat, "river_rowboat", "Lower River Playable Rowboat", WorldObjectCategory.WatercraftOrProp, WorldRegionId.F_RiverBasin, "Controllable wooden river rowboat moored at the East River Pier.");
            var rBoatCtrl = rowboat.GetComponent<BoatController>();
            if (rBoatCtrl != null) rBoatCtrl.preferredDockExitAnchor = riverDockExit.transform;

            var raft = SpawnPrefab("Props/Prop_Raft.prefab", p, new Vector3(WorldTopology.GetRiverCenterX(-40f), WorldTopology.GetRiverBaseSurfaceY(-40f), -40f), Quaternion.identity, 1.0f);
            TagInteractable(raft, "drifting_raft", "Timber River Raft", WorldObjectCategory.WatercraftOrProp, WorldRegionId.F_RiverBasin, "Buoyant timber raft drifting gently along the valley river current.");
            mech.buoyantObjects.Add(new BuoyantObjectEntry { ObjectId = "drifting_raft", Transform = raft.transform, IsLakeBody = false, AnchorPos = raft.transform.position, DriftsDownstream = true, Phase = 1.5f });

            var floatLog = SpawnPrefab("Nature/DeadTrunk_A.prefab", p, new Vector3(WorldTopology.GetRiverCenterX(12f), WorldTopology.GetRiverBaseSurfaceY(12f), 12f), Quaternion.Euler(0f, 82f, 0f), 0.75f);
            mech.buoyantObjects.Add(new BuoyantObjectEntry { ObjectId = "floating_log", Transform = floatLog.transform, IsLakeBody = false, AnchorPos = floatLog.transform.position, DriftsDownstream = true, Phase = 2.8f });

            // River & Lake Fish Schools (close enough to shallow refracted surface to read clearly!)
            for (int f = 0; f < 6; f++)
            {
                bool inLake = f < 2;
                Vector3 fp = inLake
                    ? new Vector3(WorldTopology.HighlandLakeCenter.x + (f - 0.5f) * 14f, WorldTopology.HighlandLakeBaseSurfaceY - 0.45f, WorldTopology.HighlandLakeCenter.y)
                    : new Vector3(WorldTopology.GetRiverCenterX(-12f - f * 16f), WorldTopology.GetRiverBaseSurfaceY(-12f - f * 16f) - 0.42f, -12f - f * 16f);
                AddWildlifeAgent(wl, f % 2 == 0 ? "Wildlife/Wildlife_FishA.prefab" : "Wildlife/Wildlife_FishB.prefab", $"fish_{f}", "River Trout", WildlifeKind.Fish, p, fp, fp, 6f, 0.7f, f * 1.4f, WorldRegionId.F_RiverBasin, snapTerrain: false);
            }

            // Flying Stork & Parrot Flocks gliding over Valley & Lake
            for (int b = 0; b < 5; b++)
            {
                bool isStork = b < 3;
                Vector3 bp = new Vector3((b - 2f) * 24f, 34f + b * 4f, 42f - b * 16f);
                AddWildlifeAgent(wl, isStork ? "Wildlife/Wildlife_Stork.prefab" : "Wildlife/Wildlife_Parrot.prefab", $"bird_{b}", isStork ? "Alpine Stork" : "Valley Bird", WildlifeKind.Bird, p, bp, new Vector3(-75f, 22f, 35f), 42f, 0.34f + b * 0.04f, b * 1.3f, WorldRegionId.F_RiverBasin, snapTerrain: false);
            }
        }

        private static void BuildRegionG_RoadsAndBridges()
        {
            var p = new GameObject("RegionG_RoadsAndBridges").transform;

            // Main Western Timber Truss Bridge spanning River banks at Z = -72 (custom 14.6m span x 1.75 scale = 25m bank-to-bank)
            float bx1 = WorldTopology.GetRiverCenterX(-72f);
            float by1 = WorldTopology.GetRiverBaseSurfaceY(-72f) + 0.90f;
            var brWood = SpawnPrefab("Structures/Bridge_Wood.prefab", p, new Vector3(bx1, by1, -72f), Quaternion.identity, 1.0f);
            brWood.transform.localScale = new Vector3(1.85f, 1.25f, 1.15f);
            TagInteractable(brWood, "bridge_west_wood", "Western Timber Bridge", WorldObjectCategory.Structure, WorldRegionId.G_RoadsAndBridges, "Multi-truss timber bridge linking the flood-prone low road to the rural settlement.");

            // Upper Stone Arch Bridge spanning River banks at Z = +22
            float bx2 = WorldTopology.GetRiverCenterX(22f);
            float by2 = WorldTopology.GetRiverBaseSurfaceY(22f) + 1.05f;
            var brStone = SpawnPrefab("Structures/Bridge_Stone.prefab", p, new Vector3(bx2, by2, 22f), Quaternion.identity, 1.0f);
            brStone.transform.localScale = new Vector3(1.65f, 1.20f, 1.12f);
            TagInteractable(brStone, "bridge_upper_stone", "Upper Stone Bridge", WorldObjectCategory.Structure, WorldRegionId.G_RoadsAndBridges, "Stone masonry bridge linking campsite forest trail to the watermill.");

            // South Flood-Bypass Timber Bridge at Z = -122 (remains dry when Low Road floods!)
            float bx3 = WorldTopology.GetRiverCenterX(-122f);
            float by3 = WorldTopology.GetRiverBaseSurfaceY(-122f) + 0.95f;
            var brBypass = SpawnPrefab("Structures/Bridge_Wood.prefab", p, new Vector3(bx3, by3, -122f), Quaternion.identity, 1.0f);
            brBypass.transform.localScale = new Vector3(2.05f, 1.25f, 1.18f);
            TagInteractable(brBypass, "bridge_south_bypass", "South Flood Bypass Bridge", WorldObjectCategory.Structure, WorldRegionId.G_RoadsAndBridges, "All-weather southern timber bridge linking Settlement to Windmill Hill bypassing the flooded Low Road.");

            // Low-road drainage boulders & road verge stones
            SpawnGrounded("Rocks/Rock_07.prefab", p, -62f, -62f, 25f, 1.3f, -0.55f);
            SpawnGrounded("Rocks/Rock_07.prefab", p, -38f, -66f, 80f, 1.2f, -0.55f);
            SpawnGrounded("Rocks/Rock_MossB.prefab", p, -52f, -84f, 45f, 1.25f, -0.55f);
            SpawnGrounded("Nature/Shrub_Low.prefab", p, -66f, -64f, 15f, 1.2f, -0.08f);
        }

        private static void BuildRegionH_WindmillHill(StructuresAndMechanicalController mech)
        {
            var p = new GameObject("RegionH_WindmillHill").transform;
            Vector2 c = WorldTopology.WindmillHillCenter;

            var wm = SpawnGrounded("Mechanical/Mechanical_Windmill.prefab", p, c.x, c.y, 138f, 1.0f, -0.15f);
            mech.windmillBody = wm.transform;
            mech.windmillRotor = wm.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MillRotor");
            TagInteractable(wm, "windmill_main", "Highland Windmill", WorldObjectCategory.Mechanical, WorldRegionId.H_WindmillHill, "Wind-driven timber mill; rotor speed couples directly to valley wind speed and gusts.");

            var creakAs = wm.AddComponent<AudioSource>();
            creakAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_WoodCreak_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Audio/Procedural/SFX_WoodCreak.wav");
            creakAs.loop = true; creakAs.spatialBlend = 0.65f; creakAs.playOnAwake = false;
            mech.millCreakAudioSource = creakAs;

            // Wind flag + Wind chimes + Crates beside Windmill
            var flag = SpawnGrounded("Props/Prop_Flag.prefab", p, c.x + 8.5f, c.y + 4.5f, 0f, 1.0f, -0.1f);
            mech.windFlagsAndBanners.Add(flag.transform);

            var chimeHolder = SpawnGrounded("Props/Prop_LanternPost.prefab", p, c.x - 6.5f, c.y + 5.5f, 20f, 1.0f, -0.05f);
            mech.windChimes.Add(chimeHolder.transform);
            var chimeAudio = chimeHolder.AddComponent<AudioSource>();
            chimeAudio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_WindChimes.wav");
            chimeAudio.loop = true; chimeAudio.spatialBlend = 0.7f; chimeAudio.playOnAwake = false;
            mech.windChimeAudioSource = chimeAudio;

            var cr = SpawnGrounded("Props/Prop_Crate.prefab", p, c.x + 5f, c.y - 4f, 15f, 1.2f, 0.02f);
            AddMovablePhysics(cr, 22f);
            var br = SpawnGrounded("Props/Prop_Barrel.prefab", p, c.x + 6.5f, c.y - 3.2f, 40f, 1.15f, 0.02f);
            AddMovablePhysics(br, 26f);
        }

        private static void BuildRegionI_WatermillAndGate(StructuresAndMechanicalController mech)
        {
            var p = new GameObject("RegionI_WatermillAndGate").transform;

            // Water Gate at Lake Outlet Spillway (0, +92)
            var gate = SpawnPrefab("Mechanical/Mechanical_WaterGate.prefab", p, new Vector3(WorldTopology.WaterGatePosXZ.x, 38.2f, WorldTopology.WaterGatePosXZ.y), Quaternion.identity, 1.35f);
            mech.waterGateLeaf = gate.transform.Find("GateLeaf");
            mech.waterGateClosedLocalPos = new Vector3(0f, 1.05f, 0f);
            mech.waterGateOpenLocalPos = new Vector3(0f, 3.05f, 0f);
            TagInteractable(gate, "water_gate", "Highland Lake Water Gate", WorldObjectCategory.Mechanical, WorldRegionId.I_WatermillAndGate, "Controllable masonry sluice gate regulating water discharge from Highland Lake into Waterfall & River.");

            // Watermill along River Bank (+20, +40)
            Vector2 wPos = WorldTopology.WatermillCenter;
            var mill = SpawnGrounded("Mechanical/Mechanical_Watermill.prefab", p, wPos.x, wPos.y, 180f, 1.0f, -0.15f);
            mech.watermillWheelRotor = mill.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "WaterWheelRotor");
            TagInteractable(mill, "watermill_main", "Valley Sawmill & Waterwheel", WorldObjectCategory.Mechanical, WorldRegionId.I_WatermillAndGate, "Hydro-driven waterwheel rotating in proportion to downstream river flow and ice clearance.");
        }

        private static void BuildRegionJ_RuralSettlement(StructuresAndMechanicalController mech, FireAndSmokeController fireCtrl, Material smokeMat, Material splashMat)
        {
            var p = new GameObject("RegionJ_RuralSettlement").transform;
            Vector2 c = WorldTopology.SettlementCenter;

            var inn = SpawnGrounded("Structures/Building_Inn.prefab", p, c.x - 16f, c.y + 10f, 165f, 1.0f, -0.1f);
            TagInteractable(inn, "settlement_inn", "Valley Inn", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Village inn with warm evening interior light, window glow, and linked chimney hearth smoke.");
            RegisterHouseLightsDoorsAndWindows(inn, mech);
            var innChimney = inn.transform.Find("ChimneyAnchor");
            if (innChimney != null) fireCtrl.innChimneySmoke = CreateEmitter("InnChimneySmokePS", innChimney, innChimney.position, smokeMat, 140, 12f, 4.4f, 1.85f, new Color(0.74f, 0.76f, 0.80f, 0.20f), 0.35f);

            var cA = SpawnGrounded("Structures/House_CottageA.prefab", p, c.x + 14f, c.y + 12f, 195f, 1.0f, -0.1f);
            TagInteractable(cA, "settlement_door", "Village Cottage North", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Timber-framed cottage with hinged entrance door reacting to twilight lighting and wind.");
            RegisterHouseLightsDoorsAndWindows(cA, mech);

            var cB = SpawnGrounded("Structures/House_CottageB.prefab", p, c.x - 18f, c.y - 14f, 15f, 1.0f, -0.1f);
            TagInteractable(cB, "house_cottage_b", "Village Cottage West", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Stone-and-plaster riverside cottage.");
            RegisterHouseLightsDoorsAndWindows(cB, mech);

            var cC = SpawnGrounded("Structures/House_CottageC.prefab", p, c.x + 15f, c.y - 15f, -35f, 1.0f, -0.1f);
            RegisterHouseLightsDoorsAndWindows(cC, mech);

            var smith = SpawnGrounded("Structures/Building_Blacksmith.prefab", p, c.x + 26f, c.y - 1f, -95f, 1.0f, -0.1f);
            TagInteractable(smith, "settlement_blacksmith", "Village Blacksmith", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Forge workshop emitting steady chimney plume.");
            RegisterHouseLightsDoorsAndWindows(smith, mech);
            var smithChim = smith.transform.Find("ChimneyAnchor");
            if (smithChim != null) fireCtrl.blacksmithChimneySmoke = CreateEmitter("BlacksmithChimneySmokePS", smithChim, smithChim.position, smokeMat, 140, 14f, 4.2f, 2.0f, new Color(0.46f, 0.46f, 0.48f, 0.24f), 0.35f);

            var bellTower = SpawnGrounded("Mechanical/Mechanical_BellTower.prefab", p, c.x, c.y + 18f, 180f, 1.0f, -0.1f);
            TagInteractable(bellTower, "settlement_bell_tower", "Settlement Bell Tower", WorldObjectCategory.Mechanical, WorldRegionId.J_RuralSettlement, "Houses the animated valley bell triggered during ceremonies and special bell events.");
            mech.bellPivot = bellTower.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "BellPivot");
            var bellAudio = bellTower.AddComponent<AudioSource>();
            bellAudio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Bell.mp3");
            bellAudio.spatialBlend = 0.6f; bellAudio.playOnAwake = false;
            mech.bellAudioSource = bellAudio;

            SpawnGrounded("Structures/Structure_Well.prefab", p, c.x, c.y, 0f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_Cart.prefab", p, c.x - 6f, c.y - 6f, 45f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x - 12f, c.y + 4f, -15f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x + 5f, c.y - 2f, -45f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_PicnicTable.prefab", p, c.x - 6f, c.y + 4f, 18f, 1.0f, -0.05f);
            AddMovablePhysics(SpawnGrounded("Props/Prop_Barrel.prefab", p, c.x - 10f, c.y + 6f, 25f, 1.1f, 0.02f), 45f);
            AddMovablePhysics(SpawnGrounded("Props/Prop_Crate.prefab", p, c.x - 8.5f, c.y + 5.5f, -15f, 1.1f, 0.02f), 30f);

            // Garden shrubs & wildflowers around village courtyard
            SpawnGrounded("Nature/Shrub_Searsia.prefab", p, c.x - 12f, c.y + 13f, 20f, 0.9f, -0.1f);
            SpawnGrounded("Nature/Flower_Celandine.prefab", p, c.x + 10f, c.y + 10f, 65f, 1.05f, -0.05f);
            SpawnGrounded("Nature/Shrub_Sorrel.prefab", p, c.x - 11f, c.y + 8f, -25f, 1.05f, -0.05f);
            SpawnGrounded("Nature/Shrub_Bank.prefab", p, c.x + 12f, c.y - 12f, -35f, 1.1f, -0.08f);
            SpawnGrounded("Nature/Tree_Broadleaf_A.prefab", p, c.x - 28f, c.y + 18f, 40f, 0.95f, -0.14f);
            SpawnGrounded("Nature/Tree_Broadleaf_B.prefab", p, c.x + 32f, c.y + 16f, -55f, 0.95f, -0.14f);
            SpawnGrounded("Nature/Tree_FirMid_A.prefab", p, c.x + 28f, c.y - 24f, 110f, 1.05f, -0.12f);
            SpawnGrounded("Nature/Tree_ConiferTall_A.prefab", p, c.x - 26f, c.y - 24f, -30f, 0.90f, -0.14f);

            // Roof rainwater drip emitters on Inn and Cottages (using fine VFX_SplashDroplet)
            foreach (var bldg in new[] { inn, cA, cB })
            {
                var drip = CreateEmitter($"{bldg.name}_RoofDripPS", bldg.transform, bldg.transform.position + Vector3.up * 4.4f, splashMat, 120, 0f, 0.95f, 0.12f, new Color(0.78f, 0.88f, 0.98f, 0.65f), 2.8f);
                var dm = drip.main; dm.gravityModifier = 1.6f;
                mech.roofRainDripEmitters.Add(drip);
            }

            // Hanging lanterns swaying gently in wind under Inn & Blacksmith eaves
            var hangA = SpawnPrefab("Props/Prop_WoodenLantern.prefab", inn.transform, inn.transform.position + new Vector3(1.8f, 3.2f, -3.6f), Quaternion.identity, 1.25f);
            mech.hangingSwayObjects.Add(hangA.transform);
            var hangB = SpawnPrefab("Props/Prop_WoodenLantern.prefab", smith.transform, smith.transform.position + new Vector3(-2.4f, 3.0f, 0.8f), Quaternion.identity, 1.25f);
            mech.hangingSwayObjects.Add(hangB.transform);

            // Continuous Fenced Courtyard & Interactive Fence Gate along south courtyard edge
            for (int k = -8; k <= 8; k++)
            {
                if (k == 1) continue;
                float fx = k * 1.7f;
                SpawnGrounded("Structures/Fence_Wood.prefab", p, c.x + fx, c.y - 14f, 0f, 1.15f, -0.08f);
            }
            var fGate = SpawnGrounded("Structures/Interactive_FenceGate.prefab", p, c.x + 1.7f, c.y - 14f, 0f, 1.15f, -0.08f);
            TagInteractable(fGate, "settlement_fence_gate", "Village Courtyard Fence Gate", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Interactive timber courtyard gate responding to open/close controls.");
            mech.hingedFenceGates.Add(fGate.transform);

            // 6 Cast-Iron Village Street Lamps (Poly Haven street_lamp_01)
            Vector2[] lampCoords = { new Vector2(c.x - 8f, c.y - 2f), new Vector2(c.x + 8f, c.y + 3f), new Vector2(c.x - 10f, c.y + 14f), new Vector2(c.x + 12f, c.y - 10f), new Vector2(c.x - 24f, c.y + 1f), new Vector2(c.x + 20f, c.y + 10f) };
            for (int l = 0; l < lampCoords.Length; l++)
            {
                var lamp = SpawnGrounded("Props/Prop_LanternPost.prefab", p, lampCoords[l].x, lampCoords[l].y, l * 45f, 1.0f, -0.08f);
                foreach (var pt in lamp.GetComponentsInChildren<Light>(true)) mech.streetAndInteriorLights.Add(pt);
            }
        }

        private static void BuildRegionK_Campsite(FireAndSmokeController fireCtrl, Material flameMat, Material smokeMat, Material sparkMat)
        {
            var p = new GameObject("RegionK_Campsite").transform;
            Vector2 c = WorldTopology.CampsiteCenter;

            SpawnGrounded("Props/Prop_Tent.prefab", p, c.x - 6.5f, c.y + 4f, 125f, 1.0f, -0.08f);
            SpawnGrounded("Props/Prop_Tent.prefab", p, c.x - 7.5f, c.y - 5f, 75f, 1.0f, -0.08f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x + 3.8f, c.y - 1.2f, -65f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_PicnicTable.prefab", p, c.x - 2.5f, c.y + 5.8f, 22f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_Bucket.prefab", p, c.x - 2.2f, c.y - 3.5f, 12f, 1.0f, -0.05f);
            SpawnGrounded("Nature/TreeStump_B.prefab", p, c.x + 2.5f, c.y - 3.6f, 35f, 1.0f, -0.1f);
            SpawnGrounded("Props/Prop_Axe.prefab", p, c.x + 2.6f, c.y - 3.4f, 75f, 1.0f, 0.35f);

            // Exposed Campfire Pit (extinguished by heavy rain -> generates steam & burn ground!)
            var expPit = SpawnGrounded("Props/Prop_CampfirePit.prefab", p, c.x, c.y, 0f, 1.15f, -0.05f);
            TagInteractable(expPit, "camp_exposed", "Exposed Campsite Fire Pit", WorldObjectCategory.FireOrHearth, WorldRegionId.K_Campsite, "Open-air campfire vulnerable to rainfall; extinguishes with steam and chars ground when wet.");
            fireCtrl.exposedCampfire = AttachFireRig(expPit, "Exposed", flameMat, smokeMat, sparkMat, false);
            fireCtrl.campfireSteamParticles = CreateEmitter("CampfireSteamPS", expPit.transform, expPit.transform.position + Vector3.up * 0.7f, smokeMat, 120, 0f, 2.2f, 1.35f, new Color(0.92f, 0.95f, 0.98f, 0.24f), 0.6f);

            var crackleAs = expPit.AddComponent<AudioSource>();
            crackleAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_FireCrackle.wav");
            crackleAs.loop = true; crackleAs.spatialBlend = 0.7f; crackleAs.playOnAwake = false;
            fireCtrl.fireCrackleAudioSource = crackleAs;

            // Sheltered Hearth inside Gazebo 13m north-east
            var gazebo = SpawnGrounded("Structures/Building_Gazebo.prefab", p, c.x + 11f, c.y + 8f, 30f, 1.15f, -0.1f);
            var shPit = SpawnGrounded("Props/Prop_CampfirePit.prefab", gazebo.transform, c.x + 11f, c.y + 8f, 0f, 0.92f, -0.05f);
            TagInteractable(gazebo, "camp_sheltered", "Sheltered Gazebo Hearth", WorldObjectCategory.FireOrHearth, WorldRegionId.K_Campsite, "Roofed timber gazebo keeping its stone hearth burning even during heavy thunderstorms.");
            fireCtrl.shelteredHearth = AttachFireRig(shPit, "Sheltered", flameMat, smokeMat, sparkMat, true);

            // Adjacent Brush Firepile & scorchable shrubs (using Poly Haven shrubs!)
            var brushPile = SpawnGrounded("Nature/DryBranches.prefab", p, c.x + 8f, c.y - 4f, 40f, 1.35f, -0.05f);
            fireCtrl.nearbyBrushFire = AttachFireRig(brushPile, "Brush", flameMat, smokeMat, sparkMat, false);
            var bush1 = SpawnGrounded("Nature/Shrub_LargeA.prefab", p, c.x + 9.5f, c.y - 5.2f, 18f, 0.95f, -0.08f);
            var bush2 = SpawnGrounded("Nature/Shrub_Low.prefab", p, c.x + 6.4f, c.y - 5.6f, 82f, 1.15f, -0.08f);
            fireCtrl.scorchableVegetationNearCamp = bush1.GetComponentsInChildren<Renderer>(true).Concat(bush2.GetComponentsInChildren<Renderer>(true)).ToArray();
        }

        private static void BuildRegionL_CelebrationArea(SpecialEventsController evtCtrl, MusicReactiveController musicCtrl, Material fwMat, Material sparkMat)
        {
            var p = new GameObject("RegionL_CelebrationArea").transform;
            Vector2 c = WorldTopology.CelebrationCenter;

            SpawnGrounded("Structures/Building_Gazebo.prefab", p, c.x, c.y, -45f, 1.25f, -0.1f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x - 10f, c.y - 6f, 25f, 1.1f, -0.05f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x + 9f, c.y - 7f, -25f, 1.1f, -0.05f);
            SpawnGrounded("Nature/Flower_Gazania.prefab", p, c.x - 12f, c.y + 4f, 20f, 1.3f, -0.05f);
            SpawnGrounded("Nature/Flower_Ursinia.prefab", p, c.x + 12f, c.y + 5f, -30f, 1.3f, -0.05f);

            // Reactive Celebration Cast-Iron Lamp Posts around Plaza
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                var lp = SpawnGrounded("Props/Prop_LanternPost.prefab", p, c.x + Mathf.Cos(a) * 14f, c.y + Mathf.Sin(a) * 14f, 0f, 1.0f, -0.08f);
                foreach (var l in lp.GetComponentsInChildren<Light>(true)) musicCtrl.reactiveCelebrationLights.Add(l);
            }

            // Festival Decor Group (Banners + Flags toggled by Festival event)
            var festGrp = new GameObject("FestivalDecorGroup");
            festGrp.transform.SetParent(p, false);
            for (int i = 0; i < 4; i++)
            {
                float fx = c.x - 12f + i * 8f;
                float fz = c.y - 12f;
                var bPref = i % 2 == 0 ? "Props/Prop_BannerRed.prefab" : "Props/Prop_BannerGreen.prefab";
                var ban = SpawnGrounded(bPref, festGrp.transform, fx, fz, 180f, 1.3f, -0.05f);
                musicCtrl.reactivePulseProps.Add(ban.transform);
            }
            festGrp.SetActive(false);
            evtCtrl.festivalDecorGroup = festGrp;

            // Sky Lanterns Pool (12 glowing warm-lit paper lanterns rising over Celebration Plaza)
            var lanternGlowMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard")) { name = "Mat_SkyLanternGlow" };
            var warmPaperCol = new Color(1.0f, 0.72f, 0.22f);
            if (lanternGlowMat.HasProperty("_BaseColor")) lanternGlowMat.SetColor("_BaseColor", warmPaperCol);
            if (lanternGlowMat.HasProperty("_Color")) lanternGlowMat.SetColor("_Color", warmPaperCol);
            AssetDatabase.CreateAsset(lanternGlowMat, "Assets/Echoverse/Materials/ThirdPartyFixed/Mat_SkyLanternGlow.mat");

            var lanternsGrp = new GameObject("SkyLanternsGroup");
            lanternsGrp.transform.SetParent(p, false);
            for (int i = 0; i < 12; i++)
            {
                var lan = SpawnPrefab("Props/Prop_BrassLantern.prefab", lanternsGrp.transform,
                    new Vector3(c.x + (i % 4 - 1.5f) * 6.5f, WorldTopology.SampleHeight(c.x, c.y) + 4.5f + (i / 4) * 3.8f, c.y + (i / 4 - 1f) * 6.5f),
                    Quaternion.identity, 1.55f);
                var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                core.name = "PaperGlowCore";
                core.transform.SetParent(lan.transform, false);
                core.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                core.transform.localScale = new Vector3(0.56f, 0.68f, 0.56f);
                UnityEngine.Object.DestroyImmediate(core.GetComponent<Collider>());
                core.GetComponent<MeshRenderer>().sharedMaterial = lanternGlowMat;
                var glow = lan.AddComponent<Light>();
                glow.type = LightType.Point; glow.color = new Color(1.0f, 0.65f, 0.25f); glow.range = 18f; glow.intensity = 3.8f;
            }
            lanternsGrp.SetActive(false);
            evtCtrl.skyLanternsGroup = lanternsGrp.transform;

            // Fireworks Emitter + Sky Flash Light + SFX (crisp starbursts!)
            var fwOrigin = new Vector3(c.x - 16f, WorldTopology.SampleHeight(c.x, c.y) + 38f, c.y + 12f);
            evtCtrl.fireworksParticles = CreateEmitter("FireworksPS", p, fwOrigin, fwMat, 450, 0f, 2.2f, 2.6f, new Color(1.0f, 0.80f, 0.38f, 1f), 14f);
            var fwMain = evtCtrl.fireworksParticles.main;
            fwMain.startSpeed = 24f;
            fwMain.gravityModifier = 0.35f;
            var fwColor = evtCtrl.fireworksParticles.colorOverLifetime;
            fwColor.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.4f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.7f), 0.5f), new GradientColorKey(new Color(0.3f, 0.8f, 1f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            fwColor.color = grad;

            var fwLightGo = new GameObject("FireworksFlashLight");
            fwLightGo.transform.SetParent(p, false);
            fwLightGo.transform.position = fwOrigin;
            var fwl = fwLightGo.AddComponent<Light>();
            fwl.type = LightType.Point; fwl.range = 175f; fwl.intensity = 0f; fwl.enabled = false;
            evtCtrl.fireworksFlashLight = fwl;

            var fwAudio = fwLightGo.AddComponent<AudioSource>();
            fwAudio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Firework.mp3");
            fwAudio.spatialBlend = 0.4f; fwAudio.playOnAwake = false;
            evtCtrl.fireworkAudioSource = fwAudio;

            // Meteor Shower High-Altitude Emitter
            evtCtrl.meteorShowerParticles = CreateEmitter("MeteorShowerPS", p, new Vector3(0f, 130f, 110f), sparkMat, 140, 0f, 1.8f, 2.4f, new Color(0.84f, 0.94f, 1.0f, 0.96f), 110f);
            var mm = evtCtrl.meteorShowerParticles.main;
            mm.startSpeed = 48f;
            var tr = evtCtrl.meteorShowerParticles.trails;
            tr.enabled = true; tr.lifetime = 0.50f; tr.widthOverTrail = 0.65f;
        }

        private static void ConfigureRainbowVisual(SpecialEventsController evtCtrl)
        {
            var rainbowGo = new GameObject("DoubleRainbowArc");
            var mf = rainbowGo.AddComponent<MeshFilter>();
            var mr = rainbowGo.AddComponent<MeshRenderer>();

            const int segs = 40;
            var m = new Mesh { name = "RainbowArchMesh" };
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[(segs + 1) * 2];
            var cols = new Color[(segs + 1) * 2];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float a = t * Mathf.PI;
                verts[i * 2 + 0] = new Vector3(Mathf.Cos(a) * 58f, Mathf.Sin(a) * 38f, 0f);
                verts[i * 2 + 1] = new Vector3(Mathf.Cos(a) * 65f, Mathf.Sin(a) * 44f, 0f);
                uvs[i * 2 + 0] = new Vector2(0f, t);
                uvs[i * 2 + 1] = new Vector2(1f, t);
                cols[i * 2 + 0] = new Color(1f, 0.45f, 0.35f, 0.35f);
                cols[i * 2 + 1] = new Color(0.35f, 0.72f, 1.0f, 0.35f);
                if (i < segs)
                {
                    int b = i * 2; int ti = i * 6;
                    tris[ti + 0] = b; tris[ti + 1] = b + 2; tris[ti + 2] = b + 1;
                    tris[ti + 3] = b + 1; tris[ti + 4] = b + 2; tris[ti + 5] = b + 3;
                }
            }
            m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            mf.sharedMesh = SaveMeshAsset(m, "RainbowArchMesh.asset");

            var rMat = LoadOrCreateMaterial($"{MatDir}/ValleyRainbowMat.mat", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            rMat.SetColor("_BaseColor", new Color(1f, 0.86f, 0.92f, 0.32f));
            rMat.SetFloat("_Surface", 1f);
            rMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            rMat.renderQueue = 3100;
            mr.sharedMaterial = rMat;

            rainbowGo.transform.position = new Vector3(0f, 14f, 48f);
            rainbowGo.transform.rotation = Quaternion.Euler(0f, -15f, 0f);
            rainbowGo.SetActive(false);
            evtCtrl.rainbowArcVisual = rainbowGo;
        }

        // ==================== LIGHTING, WEATHER VFX, AUDIO, CAMERA & UI ====================

        private static void BuildLightingAndVolume(ValleyEnvironmentVisualController env, Material skyMat)
        {
            var sunGo = new GameObject("DirectionalSunLight");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.55f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, 28f, 0f);
            env.mainDirectionalLight = sun;
            env.skyMaterial = skyMat;

            var fillGo = new GameObject("MoonAndSkyFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.14f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(65f, -140f, 0f);
            env.nightMoonFillLight = fill;

            var volGo = new GameObject("ValleyPostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/DefaultVolumeProfile.asset");
            if (profile != null) vol.sharedProfile = profile;

            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

            // Branching 3D Storm Lightning Bolt LineRenderer
            var boltGo = new GameObject("StormLightningBolt");
            var lr = boltGo.AddComponent<LineRenderer>();
            lr.enabled = false;
            lr.startWidth = 1.6f;
            lr.endWidth = 0.45f;
            var boltMat = LoadOrCreateMaterial($"{MatDir}/LightningBoltMat.mat", Shader.Find("Universal Render Pipeline/Unlit"));
            boltMat.SetColor("_BaseColor", new Color(0.86f, 0.94f, 1.0f, 1.0f));
            lr.sharedMaterial = boltMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            env.lightningBoltRenderer = lr;
        }

        private static void BuildWeatherVfxAndAudio(ValleyEnvironmentVisualController env, Material rainMat, Material splashMat, Material snowMat, Material mistMat)
        {
            var p = new GameObject("WeatherVFXAndAudio").transform;

            // Fine realistic stretched rain droplets (never fat white bars!)
            env.rainParticles = CreateEmitter("RainPS", p, new Vector3(0, 45, 0), rainMat, 3000, 0f, 1.65f, 0.11f, new Color(0.84f, 0.90f, 0.96f, 0.52f), 44f);
            var rRend = env.rainParticles.GetComponent<ParticleSystemRenderer>();
            rRend.renderMode = ParticleSystemRenderMode.Stretch;
            rRend.lengthScale = 4.8f;
            rRend.velocityScale = 0.16f;

            env.rainSplashParticles = CreateEmitter("RainGroundSplashPS", p, new Vector3(0, 14, 0), splashMat, 600, 0f, 0.35f, 0.26f, new Color(0.84f, 0.91f, 0.98f, 0.56f), 26f);
            env.snowParticles = CreateEmitter("SnowPS", p, new Vector3(0, 45, 0), snowMat, 1600, 0f, 8.5f, 0.34f, new Color(0.95f, 0.98f, 1.0f, 0.88f), 46f);
            env.hailParticles = CreateEmitter("HailPS", p, new Vector3(0, 45, 0), splashMat, 1200, 0f, 2.0f, 0.20f, new Color(0.90f, 0.95f, 1.0f, 0.82f), 38f);
            env.dustParticles = CreateEmitter("DustPS", p, new Vector3(0, 20, 0), mistMat, 350, 0f, 4.5f, 2.4f, new Color(0.74f, 0.65f, 0.50f, 0.16f), 34f);

            var rainAs = p.gameObject.AddComponent<AudioSource>();
            rainAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Rain.wav");
            rainAs.loop = true; rainAs.volume = 0f; rainAs.playOnAwake = false;
            env.rainAudioSource = rainAs;

            var windAs = p.gameObject.AddComponent<AudioSource>();
            windAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Wind_Forest_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Wind.wav");
            windAs.loop = true; windAs.volume = 0f; windAs.playOnAwake = false;
            env.windAudioSource = windAs;

            var birdsAs = p.gameObject.AddComponent<AudioSource>();
            birdsAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Birds_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Audio/Procedural/SFX_Birds.wav");
            birdsAs.loop = true; birdsAs.volume = 0.24f; birdsAs.playOnAwake = false;
            env.birdsAudioSource = birdsAs;

            var thunderAs = p.gameObject.AddComponent<AudioSource>();
            thunderAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Thunder.wav");
            thunderAs.loop = false; thunderAs.volume = 0.85f; thunderAs.playOnAwake = false;
            env.thunderAudioSource = thunderAs;

            var waterGo = new GameObject("WaterAmbienceAudio");
            waterGo.transform.SetParent(p, false);
            waterGo.transform.position = new Vector3(0f, 16f, 54f);
            var waterAs = waterGo.AddComponent<AudioSource>();
            waterAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Waterfall_Real.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Water.wav");
            waterAs.loop = true; waterAs.volume = 0.26f; waterAs.spatialBlend = 0.55f; waterAs.maxDistance = 120f; waterAs.playOnAwake = false;
            env.waterAudioSource = waterAs;

            // Spatial Lower River flowing stream soundscape + Meadow spatial crickets loop
            var riverSfxGo = new GameObject("LowerRiverAmbienceAudio");
            riverSfxGo.transform.SetParent(p, false);
            riverSfxGo.transform.position = new Vector3(WorldTopology.GetRiverCenterX(-35f), 11f, -35f);
            var riverAs = riverSfxGo.AddComponent<AudioSource>();
            riverAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_River_Real.wav");
            riverAs.loop = true; riverAs.volume = 0.20f; riverAs.spatialBlend = 0.72f; riverAs.maxDistance = 85f; riverAs.playOnAwake = true;

            var cricketsGo = new GameObject("MeadowCricketsAudio");
            cricketsGo.transform.SetParent(p, false);
            cricketsGo.transform.position = new Vector3(110f, 16f, 20f);
            var cricketsAs = cricketsGo.AddComponent<AudioSource>();
            cricketsAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Echoverse/Art/Immersive/Audio/RealSFX/SFX_Crickets_Night_Real.wav");
            cricketsAs.loop = true; cricketsAs.volume = 0f; cricketsAs.spatialBlend = 0.65f; cricketsAs.maxDistance = 95f; cricketsAs.playOnAwake = false;
            env.cricketsAudioSource = cricketsAs;
        }

        private static void ConfigureMusicTracksAndAudio(MusicReactiveController musicCtrl)
        {
            var asrc = musicCtrl.gameObject.AddComponent<AudioSource>();
            asrc.loop = true; asrc.playOnAwake = false; asrc.volume = 0.82f;
            musicCtrl.musicAudioSource = asrc;
            musicCtrl.tracks = new List<MusicTrackEntry>
            {
                new MusicTrackEntry { TrackId = "Calm_Adding_the_Sun", DisplayTitle = "Adding the Sun (Calm)", SuggestedProfile = MusicProfileType.Calm, Clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/Calm_Adding_the_Sun.mp3") },
                new MusicTrackEntry { TrackId = "Epic_Action_Strike", DisplayTitle = "Action Strike (Epic)", SuggestedProfile = MusicProfileType.Epic, Clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/Epic_Action_Strike.mp3") },
                new MusicTrackEntry { TrackId = "Mysterious_Aquarium", DisplayTitle = "Aquarium (Mysterious)", SuggestedProfile = MusicProfileType.Mysterious, Clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/Mysterious_Aquarium.mp3") },
                new MusicTrackEntry { TrackId = "Celebration_Bavarian_Seascape", DisplayTitle = "Bavarian Seascape (Celebration)", SuggestedProfile = MusicProfileType.Celebration, Clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/Celebration_Bavarian_Seascape.mp3") }
            };
        }

        private static ValleyCameraDirector BuildCameraAndUI(WorldScenarioDirector scenDir, MusicReactiveController musicCtrl)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 1350f;
            cam.fieldOfView = 55f;
            camGo.transform.position = new Vector3(42f, 48f, -155f);
            camGo.transform.LookAt(new Vector3(0f, 18f, 30f));
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();
            var camDir = camGo.AddComponent<ValleyCameraDirector>();

            var uiGo = new GameObject("EchoverseWorldHUD");
            var uiDoc = uiGo.AddComponent<UIDocument>();
            uiDoc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/Echoverse/UI/EchoversePanelSettings.asset");
            uiDoc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Echoverse/UI/EchoverseWorldHUD.uxml");
            var hudCtrl = uiGo.AddComponent<EchoverseWorldHUDController>();
            hudCtrl.document = uiDoc;
            hudCtrl.scenarioDirector = scenDir;
            hudCtrl.musicController = musicCtrl;
            camDir.hudDocument = uiDoc;
            return camDir;
        }

        private static void BuildExplorationActorsAndModes(ValleyCameraDirector camDirector)
        {
            var actorsRoot = new GameObject("ExplorationActors").transform;

            // Playable Outdoor Explorer at Settlement Trailhead facing North-West valley panorama
            var playerGo = SpawnGrounded("Characters/Player_Explorer.prefab", actorsRoot,
                WorldTopology.PlayerStartXZ.x, WorldTopology.PlayerStartXZ.y, -28f, 1.0f, 0.05f);
            playerGo.name = "Player_Explorer";
            var playerCtrl = playerGo.GetComponent<PlayerCharacterController>();

            // Rideable Saddled Horse hitched nearby beside Settlement Trailhead
            var horseGo = SpawnGrounded("Characters/Horse_Rideable.prefab", actorsRoot,
                WorldTopology.HorseStartXZ.x, WorldTopology.HorseStartXZ.y, -18f, 1.0f, 0.05f);
            horseGo.name = "Horse_Rideable";
            var horseCtrl = horseGo.GetComponent<HorseController>();
            var horseMount = horseGo.GetComponent<HorseMountSystem>();
            if (horseMount != null) horseMount.player = playerCtrl;

            SpawnGrounded("Structures/Fence_Wood.prefab", actorsRoot, WorldTopology.HorseStartXZ.x - 1.4f, WorldTopology.HorseStartXZ.y + 1.4f, 25f, 0.85f, -0.05f);

            var uniCam = camDirector.gameObject.AddComponent<UnifiedCameraSystem>();
            uniCam.player = playerCtrl;
            uniCam.horse = horseCtrl;
            uniCam.boats = UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None);
            uniCam.directorCamera = camDirector;
            uniCam.SetCameraAngles(-28f, 12f);
        }

        // ==================== UTILITIES ====================

        private static FireSourceRig AttachFireRig(GameObject host, string label, Material flameMat, Material smokeMat, Material sparkMat, bool sheltered)
        {
            Vector3 o = host.transform.position + Vector3.up * 0.55f;
            var flames = CreateEmitter($"{label}FlamesPS", host.transform, o, flameMat, 90, 26f, 0.65f, 0.72f, new Color(1.0f, 0.65f, 0.25f, 0.95f), 0.30f);
            var fm = flames.main; fm.startSpeed = 1.6f;
            var v = flames.velocityOverLifetime; v.enabled = true; v.y = 2.2f;

            var smoke = CreateEmitter($"{label}SmokePS", host.transform, o + Vector3.up * 0.45f, smokeMat, 120, 12f, 3.8f, 1.35f, new Color(0.55f, 0.56f, 0.58f, 0.20f), 0.35f);
            var embers = CreateEmitter($"{label}EmbersPS", host.transform, o + Vector3.up * 0.25f, sparkMat, 60, 12f, 1.8f, 0.14f, new Color(1.0f, 0.72f, 0.20f, 1.0f), 0.40f);
            var pt = host.GetComponentInChildren<Light>(true);
            return new FireSourceRig
            {
                FireId = label,
                IsSheltered = sheltered,
                FlameParticles = flames,
                SmokeParticles = smoke,
                EmberParticles = embers,
                FireLight = pt,
                BaseLightIntensity = 5.5f
            };
        }

        private static void RegisterHouseLightsDoorsAndWindows(GameObject house, StructuresAndMechanicalController mech)
        {
            foreach (var pt in house.GetComponentsInChildren<Light>(true))
                mech.streetAndInteriorLights.Add(pt);
            foreach (var r in house.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterials.Any(m => m != null && m.name.Contains("Window")))
                    mech.windowEmissionRenderers.Add(r);
            foreach (var t in house.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "IntegratedDoorPivot") mech.hingedDoors.Add(t);
                else if (t.name == "ShutterPivotL") mech.windShutters.Add(t);
            }
        }

        private static void AddWildlifeAgent(WildlifeSimulationController wl, string prefabRel, string id, string displayName, WildlifeKind kind, Transform parent, Vector3 home, Vector3 shelter, float radius, float speed, float phase, WorldRegionId reg, bool snapTerrain = true)
        {
            if (snapTerrain) home.y = WorldTopology.SampleHeight(home.x, home.z);
            shelter.y = WorldTopology.SampleHeight(shelter.x, shelter.z);
            var go = SpawnPrefab(prefabRel, parent, home, Quaternion.Euler(0f, phase * 60f, 0f), 1f);
            go.name = displayName;
            TagInteractable(go, id, displayName, WorldObjectCategory.Wildlife, reg, $"Interactive {kind} agent with real state-machine reactions to weather, physical events, and nightfall.");
            wl.agents.Add(new WildlifeAgentEntry
            {
                Id = id, Kind = kind, Transform = go.transform,
                Animator = go.GetComponentInChildren<Animator>(true),
                HomePosition = home, ShelterPosition = shelter,
                RoamRadius = radius, OrbitSpeed = speed, Phase = phase
            });
        }

        private static GameObject SpawnGrounded(string prefabRel, Transform parent, float x, float z, float yaw, float scale, float sinkY = 0f)
        {
            float y = WorldTopology.SampleHeight(x, z);
            var hits = Physics.RaycastAll(new Vector3(x, 280f, z), Vector3.down, 360f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider != null && hits[i].collider.gameObject.name == "ValleyTerrain")
                {
                    y = hits[i].point.y;
                    break;
                }
            }
            return SpawnPrefab(prefabRel, parent, new Vector3(x, y + sinkY, z), Quaternion.Euler(0f, yaw, 0f), scale);
        }

        private static GameObject SpawnPrefab(string prefabRel, Transform parent, Vector3 pos, Quaternion rot, float scale)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/{prefabRel}");
            if (src == null)
            {
                var empty = new GameObject("Missing_" + prefabRel);
                empty.transform.SetParent(parent, false);
                empty.transform.SetPositionAndRotation(pos, rot);
                return empty;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.SetPositionAndRotation(pos, rot);
            if (!Mathf.Approximately(scale, 1f)) go.transform.localScale = src.transform.localScale * scale;
            return go;
        }

        private static void TagInteractable(GameObject go, string id, string title, WorldObjectCategory cat, WorldRegionId reg, string desc)
        {
            var io = go.GetComponent<InteractableWorldObject>();
            if (io == null) io = go.AddComponent<InteractableWorldObject>();
            io.Configure(id, title, cat, reg, desc);
        }

        private static GameObject MakeMeshObj(string name, Mesh mesh, Material mat, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        internal static ParticleSystem CreateEmitter(string name, Transform parent, Vector3 worldPos, Material mat, int maxParticles, float rate, float lifetime, float size, Color col, float shapeRadius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = maxParticles;
            main.startLifetime = lifetime;
            main.startSize = size;
            main.startColor = col;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = rate;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = shapeRadius;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        private static Texture2D EnsureSoftDotTexture()
        {
            string p = $"{TexDir}/ValleyParticleDot.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (existing != null) return existing;
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(s * 0.5f, s * 0.5f)) / (s * 0.5f);
                float a = Mathf.Clamp01(1f - d * d);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            tex.Apply();
            File.WriteAllBytes(p, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti != null) { ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        private static Material EnsureParticleMaterial(string name, Texture2D tex, bool additive)
        {
            string p = $"{MatDir}/{name}";
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = LoadOrCreateMaterial(p, sh);
            m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3050;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material LoadOrCreateMaterial(string path, Shader shader)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else m.shader = shader;
            return m;
        }

        private static void AddMovablePhysics(GameObject go, float mass)
        {
            if (go == null) return;
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 0.45f;
            rb.angularDamping = 0.6f;
        }

        private static void ApplyLodAndGpuInstancingOptimization()
        {
            var allRends = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            foreach (var r in allRends)
            {
                if (r == null) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m != null && !m.enableInstancing)
                        m.enableInstancing = true;
                }

                string n = r.transform.root.name + "/" + r.gameObject.name;
                bool isSmallDetail = n.Contains("Flower") || n.Contains("Grass") || n.Contains("Fern") || n.Contains("Shrub")
                    || n.Contains("Bush") || n.Contains("Moss") || n.Contains("Nettle") || n.Contains("Bark")
                    || n.Contains("Weed") || n.Contains("Searsia") || n.Contains("Sorrel") || n.Contains("Celandine")
                    || n.Contains("Bermuda") || n.Contains("Debris") || n.Contains("DryBranches");
                if (isSmallDetail)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r.GetComponentInParent<LODGroup>() == null)
                    {
                        var cur = r.transform;
                        while (cur.parent != null && cur.parent.parent != null && !cur.parent.name.StartsWith("Region"))
                            cur = cur.parent;
                        var host = cur.gameObject;
                        if (host.GetComponent<LODGroup>() == null)
                        {
                            var lg = host.AddComponent<LODGroup>();
                            lg.SetLODs(new[] { new LOD(0.035f, host.GetComponentsInChildren<Renderer>(true)) });
                            lg.RecalculateBounds();
                        }
                    }
                }
            }
        }

        private static float SampleSlopeY(float x, float z)
        {
            float hL = WorldTopology.SampleHeight(x - 1.5f, z);
            float hR = WorldTopology.SampleHeight(x + 1.5f, z);
            float hD = WorldTopology.SampleHeight(x, z - 1.5f);
            float hU = WorldTopology.SampleHeight(x, z + 1.5f);
            return new Vector3(hL - hR, 3.0f, hD - hU).normalized.y;
        }

        private static Texture2D LoadVfxTex(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Echoverse/Textures/VFX/{fileName}") ?? EnsureSoftDotTexture();
        }

        private static Texture2D LoadTex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
