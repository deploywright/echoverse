using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        [MenuItem("Echoverse/Build Full 600m Mountain Valley World")]
        public static string BuildValleyScene()
        {
            EnsureDirs();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Clear old scene objects cleanly
            foreach (var root in scene.GetRootGameObjects())
                UnityEngine.Object.DestroyImmediate(root);

            // Generate crisp URP particle textures + shaders/materials
            var dotTex = EnsureSoftDotTexture();
            var particleAlphaMat = EnsureParticleMaterial("ValleyParticleAlpha.mat", dotTex, additive: false);
            var particleAddMat = EnsureParticleMaterial("ValleyParticleAdditive.mat", dotTex, additive: true);
            var terrainMat = CreateValleyTerrainMaterial();
            var waterMat = CreateValleyWaterMaterial(isWaterfall: false);
            var waterfallMat = CreateValleyWaterMaterial(isWaterfall: true);
            var skyMat = CreateValleySkyMaterial();

            // Root container hierarchy
            var engineRoot = new GameObject("EchoverseWorldEngine");
            var hub = engineRoot.AddComponent<WorldEngineHub>();
            engineRoot.AddComponent<ValleyInteractableRegistrar>();
            var scenDir = engineRoot.AddComponent<WorldScenarioDirector>();
            var envVisual = engineRoot.AddComponent<ValleyEnvironmentVisualController>();
            var vegCtrl = engineRoot.AddComponent<ValleyVegetationController>();
            var fireCtrl = engineRoot.AddComponent<FireAndSmokeController>();
            var wildlifeCtrl = engineRoot.AddComponent<WildlifeSimulationController>();
            var physCtrl = engineRoot.AddComponent<PhysicalEventsController>();
            var mechCtrl = engineRoot.AddComponent<StructuresAndMechanicalController>();
            var musicCtrl = engineRoot.AddComponent<MusicReactiveController>();
            var eventCtrl = engineRoot.AddComponent<SpecialEventsController>();

            // Lighting & Volume
            BuildLightingAndVolume(envVisual, skyMat);

            // Terrain Mesh (600m x 600m, smooth analytical normals + guaranteed _Control splat) & NavMesh
            var terrainGo = BuildValleyTerrainMeshObject(terrainMat);

            // Water Surfaces (Lake, Plunge Pool, Main River, Tributary, Waterfall, Flood Sheet)
            BuildWaterBodies(envVisual, waterMat, waterfallMat);

            // Static & Mechanical/Structural Regions
            BuildRegionA_MountainCliffsAndRockfall(physCtrl, particleAlphaMat);
            BuildRegionB_HighlandLakeProps(mechCtrl);
            BuildRegionC_WaterfallMist(envVisual, particleAlphaMat);
            BuildRegionD_Forest(vegCtrl, particleAlphaMat);
            BuildRegionE_Meadow(wildlifeCtrl, particleAddMat);
            BuildRegionF_RiverAndFlocks(mechCtrl, wildlifeCtrl);
            BuildRegionG_RoadsAndBridges();
            BuildRegionH_WindmillHill(mechCtrl);
            BuildRegionI_WatermillAndGate(mechCtrl);
            BuildRegionJ_RuralSettlement(mechCtrl, fireCtrl, particleAlphaMat);
            BuildRegionK_Campsite(fireCtrl, particleAddMat, particleAlphaMat);
            BuildRegionL_CelebrationArea(eventCtrl, musicCtrl, particleAddMat);

            // Atmospheric Weather Particles & Ambient Audio
            BuildWeatherVfxAndAudio(envVisual);
            ConfigureMusicTracksAndAudio(musicCtrl);

            // Camera + UI Toolkit HUD
            var camDirector = BuildCameraAndUI(scenDir, musicCtrl);
            ConfigureRainbowVisual(eventCtrl);

            // Bake Runtime NavMesh cleanly onto Terrain MeshCollider
            var navSurface = terrainGo.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Volume;
            navSurface.size = new Vector3(520f, 120f, 520f);
            navSurface.center = new Vector3(0f, 55f, 0f);
            navSurface.BuildNavMesh();

            // Apply LODGroup culling on small details & GPU instancing on materials
            ApplyLodAndGpuInstancingOptimization();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "Full 600m Mountain Valley built and saved cleanly to Assets/Echoverse/Scenes/Echoverse.unity.";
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
            const int res = 257;
            const int aRes = 512;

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
                    float lakeDist = Mathf.Sqrt(Mathf.Pow((x - WorldTopology.HighlandLakeCenter.x) / WorldTopology.HighlandLakeRx, 2f) +
                                                Mathf.Pow((z - WorldTopology.HighlandLakeCenter.y) / WorldTopology.HighlandLakeRz, 2f));

                    float wGrass = 0.78f;
                    float wSoil = x < -35f ? 0.68f : 0.14f;
                    float roadCover = Mathf.Clamp01(1f - (roadDist - 2.1f) / 2.2f);
                    float villagePlaza = Mathf.Clamp01(1f - (Vector2.Distance(new Vector2(x, z), WorldTopology.SettlementCenter) - 20f) / 14f) * 0.52f;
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
            var m = LoadOrCreateMaterial(p, Shader.Find("Echoverse/ValleyTerrainDynamic"));
            m.SetTexture("_GrassTex", LoadTex("Assets/ThirdParty/AmbientCG/Grass004/Grass004_1K-JPG_Color.jpg"));
            m.SetTexture("_SoilTex", LoadTex("Assets/ThirdParty/AmbientCG/Ground037/Ground037_1K-JPG_Color.jpg"));
            m.SetTexture("_RoadTex", LoadTex("Assets/ThirdParty/AmbientCG/Gravel023/Gravel023_1K-JPG_Color.jpg"));
            m.SetTexture("_RockTex", LoadTex("Assets/ThirdParty/AmbientCG/Rock058/Rock058_1K-JPG_Color.jpg"));
            m.SetTexture("_MudTex", LoadTex("Assets/ThirdParty/AmbientCG/Ground106/Ground106_1K-JPG_Color.jpg"));
            m.SetTexture("_SnowTex", LoadTex("Assets/ThirdParty/AmbientCG/Snow006/Snow006_1K-JPG_Color.jpg"));
            m.SetTexture("_BurnTex", LoadTex("Assets/ThirdParty/AmbientCG/Asphalt033/Asphalt033_1K-JPG_Color.jpg"));
            m.SetFloat("_TileScale", 0.085f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateValleyWaterMaterial(bool isWaterfall)
        {
            string p = $"{MatDir}/{(isWaterfall ? "ValleyWaterfallMat.mat" : "ValleyWaterMat.mat")}";
            var m = LoadOrCreateMaterial(p, Shader.Find("Echoverse/ValleyWaterDynamic"));
            m.SetTexture("_RippleTex", LoadTex("Assets/Echoverse/Textures/WaterRipplesNormal.png"));
            m.SetTexture("_IceTex", LoadTex("Assets/ThirdParty/AmbientCG/Ice003/Ice003_1K-JPG_Color.jpg"));
            m.SetColor("_ShallowColor", isWaterfall ? new Color(0.55f, 0.78f, 0.88f, 0.84f) : new Color(0.14f, 0.48f, 0.56f, 0.80f));
            m.SetColor("_DeepColor", isWaterfall ? new Color(0.24f, 0.56f, 0.68f, 0.88f) : new Color(0.05f, 0.22f, 0.34f, 0.90f));
            m.SetColor("_FoamColor", new Color(0.90f, 0.96f, 1.0f, 0.90f));
            m.SetFloat("_FlowScale", isWaterfall ? 0.15f : 0.075f);
            m.SetFloat("_IsWaterfall", isWaterfall ? 1f : 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material CreateValleySkyMaterial()
        {
            string p = $"{MatDir}/ValleySkyProcedural.mat";
            var m = LoadOrCreateMaterial(p, Shader.Find("Echoverse/ValleySkyProcedural"));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ==================== WATER BODIES ====================

        private static void BuildWaterBodies(ValleyEnvironmentVisualController env, Material waterMat, Material waterfallMat)
        {
            var waterRoot = new GameObject("WaterBodies").transform;

            // 1. Highland Lake Disc
            var lakeMesh = BuildDiscMesh("HighlandLakeWater.asset", WorldTopology.HighlandLakeRx * 1.04f, WorldTopology.HighlandLakeRz * 1.04f, 40);
            var lakeGo = MakeMeshObj("HighlandLakeWater", lakeMesh, waterMat, waterRoot);
            lakeGo.transform.position = new Vector3(WorldTopology.HighlandLakeCenter.x, WorldTopology.HighlandLakeBaseSurfaceY, WorldTopology.HighlandLakeCenter.y);
            env.highlandLakeWater = lakeGo.transform;

            // 2. Plunge Pool Disc
            var poolMesh = BuildDiscMesh("PlungePoolWater.asset", 16f, 16f, 28);
            var poolGo = MakeMeshObj("PlungePoolWater", poolMesh, waterMat, waterRoot);
            poolGo.transform.position = new Vector3(WorldTopology.PlungePoolCenter.x, WorldTopology.PlungePoolBaseSurfaceY, WorldTopology.PlungePoolCenter.y);
            env.plungePoolWater = poolGo.transform;

            // 3. Main Meandering River Ribbon
            var riverMesh = BuildRiverRibbonMesh("MainRiverRibbon.asset", 56f, -278f, 84, z => WorldTopology.GetRiverCenterX(z), z => WorldTopology.GetRiverHalfWidth(z) * 1.15f, z => WorldTopology.GetRiverBaseSurfaceY(z));
            var riverGo = MakeMeshObj("MainRiverWater", riverMesh, waterMat, waterRoot);
            env.mainRiverWater = riverGo.transform;

            // 4. NE Tributary Stream Ribbon (hug sculpted terrain contour smoothly)
            var tribMesh = BuildRiverRibbonMesh("TributaryStreamRibbon.asset", 152f, 42f, 40,
                z => WorldTopology.GetTributaryCenterX(z),
                z => 3.8f,
                z => WorldTopology.SampleHeight(WorldTopology.GetTributaryCenterX(z), z) + 0.72f);
            var tribGo = MakeMeshObj("TributaryWater", tribMesh, waterMat, waterRoot);
            env.tributaryWater = tribGo.transform;

            // 5. Waterfall Curved Sheet
            var wfMesh = BuildWaterfallMesh("WaterfallSheet.asset");
            var wfGo = MakeMeshObj("WaterfallSheet", wfMesh, waterfallMat, waterRoot);
            env.waterfallSheet = wfGo.transform;

            // 6. Low Road Flood Plane
            var floodMesh = BuildDiscMesh("RoadFloodSheet.asset", 23f, 16f, 24);
            var floodGo = MakeMeshObj("RoadFloodWater", floodMesh, waterMat, waterRoot);
            floodGo.transform.position = new Vector3(WorldTopology.LowRoadFloodCenter.x, WorldTopology.LowRoadFloodBedY, WorldTopology.LowRoadFloodCenter.y);
            floodGo.SetActive(false);
            env.roadFloodWater = floodGo.transform;
            env.roadFloodRenderer = floodGo.GetComponent<MeshRenderer>();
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

        private static Mesh BuildWaterfallMesh(string assetName)
        {
            const int rows = 18;
            var m = new Mesh { name = assetName };
            var verts = new Vector3[(rows + 1) * 2];
            var uvs = new Vector2[(rows + 1) * 2];
            var tris = new int[rows * 6];
            for (int i = 0; i <= rows; i++)
            {
                float t = i / (float)rows;
                float z = Mathf.Lerp(91.5f, 57.5f, t);
                float baseY = Mathf.Lerp(39.3f, 13.0f, Mathf.Pow(t, 1.55f));
                float hw = Mathf.Lerp(4.2f, 6.2f, t);
                verts[i * 2 + 0] = new Vector3(-hw, baseY, z);
                verts[i * 2 + 1] = new Vector3(hw, baseY, z);
                uvs[i * 2 + 0] = new Vector2(0f, t);
                uvs[i * 2 + 1] = new Vector2(1f, t);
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

        private static void BuildRegionA_MountainCliffsAndRockfall(PhysicalEventsController phys, Material dustMat)
        {
            var p = new GameObject("RegionA_MountainRange").transform;
            Vector2[] cliffPos = {
                new Vector2(-140, 195), new Vector2(-82, 168), new Vector2(88, 162), new Vector2(142, 186),
                new Vector2(-28, 188), new Vector2(36, 178), new Vector2(-14, 86), new Vector2(14, 86),
                new Vector2(135, 154) // Natural rocky spring origin for Tributary!
            };
            for (int i = 0; i < cliffPos.Length; i++)
            {
                string pref = i % 3 == 0 ? "Rocks/Cliff_01.prefab" : "Rocks/Cliff_02.prefab";
                SpawnGrounded(pref, p, cliffPos[i].x, cliffPos[i].y, i * 47f, 0.85f + (i % 2) * 0.25f, -2.5f);
            }

            phys.rockfallBoulderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabRoot}/Rocks/RockfallBoulder.prefab");

            var originA = new GameObject("MountainRockfallOrigin");
            originA.transform.SetParent(p, false);
            originA.transform.position = new Vector3(-68f, WorldTopology.SampleHeight(-68f, 168f) + 8f, 168f);
            phys.mountainChuteOrigin = originA.transform;

            var originDrain = new GameObject("DrainageRockfallOrigin");
            originDrain.transform.SetParent(p, false);
            originDrain.transform.position = new Vector3(-68f, WorldTopology.SampleHeight(-68f, -38f) + 11f, -38f);
            phys.drainageChuteOrigin = originDrain.transform;

            phys.rockfallDustParticles = CreateEmitter("RockfallDustPS", p, originA.transform.position, dustMat, 140, 0f, 3.2f, 4.5f, new Color(0.62f, 0.56f, 0.48f, 0.55f), 2.5f);
            phys.rockSplashParticles = CreateEmitter("RockWaterSplashPS", p, new Vector3(-56f, WorldTopology.HighlandLakeBaseSurfaceY + 0.5f, 138f), dustMat, 120, 0f, 1.4f, 1.8f, new Color(0.84f, 0.93f, 0.99f, 0.85f), 3.2f);
            var spMain = phys.rockSplashParticles.main; spMain.startSpeed = 7.5f; spMain.gravityModifier = 1.1f;
        }

        private static void BuildRegionB_HighlandLakeProps(StructuresAndMechanicalController mech)
        {
            var p = new GameObject("RegionB_HighlandLake").transform;
            float lakeY = WorldTopology.HighlandLakeBaseSurfaceY;

            // Lakeside wooden pier at East shore (+32, +116)
            var pier = SpawnGrounded("Structures/Dock_Pier.prefab", p, 34f, 114f, -35f, 1.0f, -0.35f);
            var dockPos = pier.transform.position;
            dockPos.y = lakeY - 0.5f;
            pier.transform.position = dockPos;

            // Tethered boats on Highland Lake
            var boatA = SpawnPrefab("Props/Prop_Boat.prefab", p, new Vector3(24f, lakeY, 120f), Quaternion.Euler(0f, 118f, 0f), 1.1f);
            TagInteractable(boatA, "lake_boat", "Highland Lake Skiff", WorldObjectCategory.WatercraftOrProp, WorldRegionId.B_HighlandLake, "Moored wooden boat floating with local lake elevation and wave roll.");
            mech.buoyantObjects.Add(new BuoyantObjectEntry { ObjectId = "lake_boat", Transform = boatA.transform, IsLakeBody = true, AnchorPos = boatA.transform.position, Phase = 0.4f });

            var canoe = SpawnPrefab("Props/Prop_Canoe.prefab", p, new Vector3(18f, lakeY, 111f), Quaternion.Euler(0f, 45f, 0f), 1.0f);
            mech.buoyantObjects.Add(new BuoyantObjectEntry { ObjectId = "lake_canoe", Transform = canoe.transform, IsLakeBody = true, AnchorPos = canoe.transform.position, Phase = 1.9f });

            // Shoreline mossy boulders
            Vector2[] rocks = { new Vector2(-58, 122), new Vector2(-42, 152), new Vector2(28, 148), new Vector2(-65, 102) };
            for (int i = 0; i < rocks.Length; i++)
                SpawnGrounded(i % 2 == 0 ? "Rocks/Boulder_01.prefab" : "Rocks/Rock_Moss.prefab", p, rocks[i].x, rocks[i].y, i * 73f, 1.3f, -0.4f);
        }

        private static void BuildRegionC_WaterfallMist(ValleyEnvironmentVisualController env, Material alphaMat)
        {
            var p = new GameObject("RegionC_WaterfallAndStreams").transform;
            env.mistParticles = CreateEmitter("WaterfallMistPS", p, new Vector3(0f, WorldTopology.PlungePoolBaseSurfaceY + 2.2f, 57f), alphaMat, 300, 48f, 6.2f, 7.5f, new Color(0.88f, 0.94f, 0.98f, 0.34f), 2.8f);

            // Gorge boulders flanking waterfall plunge pool
            Vector2[] gorgeRocks = { new Vector2(-11, 66), new Vector2(11, 68), new Vector2(-14, 52), new Vector2(15, 54), new Vector2(20, 48) };
            for (int i = 0; i < gorgeRocks.Length; i++)
                SpawnGrounded("Rocks/Boulder_01.prefab", p, gorgeRocks[i].x, gorgeRocks[i].y, i * 52f, 1.4f, -0.5f);
        }

        private static void BuildRegionD_Forest(ValleyVegetationController veg, Material leafMat)
        {
            var p = new GameObject("RegionD_Forest").transform;
            var rand = new System.Random(2026);
            string[] pineVars = { "Nature/Tree_Pine.prefab", "Nature/Tree_Birch.prefab", "Nature/Tree_Oak.prefab", "Nature/Tree_BirchB.prefab", "Nature/Tree_OakB.prefab" };
            string[] snowVars = { "Nature/Tree_PineSnow.prefab", "Nature/Tree_BirchSnow.prefab", "Nature/Tree_OakSnow.prefab", "Nature/Tree_BirchSnow.prefab", "Nature/Tree_OakSnow.prefab" };

            int placed = 0;
            for (int i = 0; i < 480 && placed < 245; i++)
            {
                float x = Mathf.Lerp(-215f, 195f, (float)rand.NextDouble());
                float z = Mathf.Lerp(-195f, 170f, (float)rand.NextDouble());

                // Keep Settlement plateau, central Meadow, River, and Plaza open while foresting flanks densely
                if (x > -34f && x < 148f && z < 118f && z > -135f) continue;
                if (WorldTopology.GetRoadDistance(x, z) < 9.5f) continue;
                if (WorldTopology.IsInRiverOrLakeWater(x, z, out _)) continue;
                if (Vector2.Distance(new Vector2(x, z), WorldTopology.WindmillHillCenter) < 28f) continue;
                if (Vector2.Distance(new Vector2(x, z), WorldTopology.CampsiteCenter) < 17f) continue;

                int speciesIdx = i % pineVars.Length;
                bool isDecid = speciesIdx != 0;
                float scale = 0.85f + (float)rand.NextDouble() * 0.48f;
                var go = SpawnGrounded(pineVars[speciesIdx], p, x, z, (float)rand.NextDouble() * 360f, scale, -0.15f);

                // Add optional snow variant child for hero trees (every 3rd tree to keep drawcalls tight!)
                GameObject stdVis = go.transform.Find("Visual")?.gameObject;
                GameObject snowVis = null;
                if (placed % 2 == 0)
                {
                    var snowGo = SpawnPrefab(snowVars[speciesIdx], go.transform, Vector3.zero, Quaternion.identity, 1f);
                    snowGo.name = "SnowVariant";
                    snowVis = snowGo;
                    snowVis.SetActive(false);
                }

                veg.trees.Add(new ManagedTreeEntry
                {
                    TreeId = $"tree_{placed:D3}",
                    Root = go.transform,
                    IsDeciduous = isDecid,
                    StandardVisual = stdVis,
                    SnowVisual = snowVis,
                    FoliageRenderers = stdVis != null ? stdVis.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>(),
                    WindPhase = placed * 0.67f
                });

                // Scattered understory ferns, shrubs, stumps
                if (placed % 3 == 0)
                    SpawnGrounded(placed % 2 == 0 ? "Nature/Fern.prefab" : "Nature/Shrub.prefab", p, x + 2.2f, z - 1.8f, placed * 41f, 1.15f, -0.05f);
                placed++;
            }

            // 3 Designated Fallable Trees (one overlooking drainage channel / low road!)
            Vector2[] fallSpots = { new Vector2(-58f, -54f), new Vector2(-78f, -15f), new Vector2(-95f, 12f) };
            for (int f = 0; f < fallSpots.Length; f++)
            {
                var fg = SpawnGrounded("Nature/Tree_Fallable.prefab", p, fallSpots[f].x, fallSpots[f].y, f * 35f, 1.05f, -0.1f);
                fg.name = $"FallablePine_{f + 1}";
                var pivot = fg.transform.Find("TopplePivot");
                TagInteractable(fg, $"fallable_tree_{f + 1}", $"Fallable Pine Tree #{f + 1}", WorldObjectCategory.TreeOrVegetation, WorldRegionId.D_Forest, "Selectable woodland conifer that can topple into the valley.");
                veg.trees.Add(new ManagedTreeEntry
                {
                    TreeId = $"fallable_tree_{f + 1}",
                    Root = fg.transform,
                    TopplePivot = pivot,
                    IsDeciduous = false,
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

            veg.fallingLeavesParticles = CreateEmitter("AutumnFallingLeavesPS", p, new Vector3(-85f, 24f, 10f), leafMat, 450, 0f, 0.55f, 1.4f, new Color(0.88f, 0.48f, 0.14f, 0.9f), 45f);
        }

        private static void BuildRegionE_Meadow(WildlifeSimulationController wl, Material addMat)
        {
            var p = new GameObject("RegionE_Meadow").transform;
            var rand = new System.Random(4242);
            string[] flowers = { "Nature/Flower_A.prefab", "Nature/Flower_B.prefab", "Nature/Flower_C.prefab", "Nature/GrassTuft.prefab", "Nature/Bush_Green.prefab" };
            for (int i = 0; i < 95; i++)
            {
                float x = Mathf.Lerp(56f, 168f, (float)rand.NextDouble());
                float z = Mathf.Lerp(-24f, 76f, (float)rand.NextDouble());
                if (WorldTopology.GetRoadDistance(x, z) < 6f) continue;
                SpawnGrounded(flowers[i % flowers.Length], p, x, z, i * 51f, 0.9f + (float)rand.NextDouble() * 0.5f, -0.05f);
            }

            // Grazing Deer & Stag herd in Meadow + Fox & Wolf in Forest edge
            AddWildlifeAgent(wl, "Wildlife_Deer.prefab", "deer_meadow_1", "Meadow Doe #1", WildlifeKind.Deer, p, new Vector3(110f, 0f, 24f), new Vector3(-68f, 0f, 38f), 22f, 0.8f, 0.2f, WorldRegionId.E_Meadow);
            AddWildlifeAgent(wl, "Wildlife_Deer.prefab", "deer_meadow_2", "Meadow Doe #2", WildlifeKind.Deer, p, new Vector3(124f, 0f, 34f), new Vector3(-70f, 0f, 40f), 20f, 0.8f, 2.1f, WorldRegionId.E_Meadow);
            AddWildlifeAgent(wl, "Wildlife_Stag.prefab", "stag_meadow_1", "Valley Stag", WildlifeKind.Stag, p, new Vector3(116f, 0f, 12f), new Vector3(-72f, 0f, 36f), 24f, 0.85f, 4.0f, WorldRegionId.E_Meadow);
            AddWildlifeAgent(wl, "Wildlife_Fox.prefab", "fox_forest_1", "Woodland Fox", WildlifeKind.Fox, p, new Vector3(-86f, 0f, 6f), new Vector3(-75f, 0f, 32f), 18f, 1.0f, 1.1f, WorldRegionId.D_Forest);
            AddWildlifeAgent(wl, "Wildlife_Wolf.prefab", "wolf_ridge_1", "Timber Wolf", WildlifeKind.Wolf, p, new Vector3(-118f, 0f, 75f), new Vector3(-135f, 0f, 92f), 26f, 0.95f, 3.3f, WorldRegionId.D_Forest);

            // Meadow Bee swarm
            for (int b = 0; b < 3; b++)
            {
                Vector3 bp = new Vector3(106f + b * 8f, WorldTopology.SampleHeight(106f + b * 8f, 28f), 28f - b * 5f);
                AddWildlifeAgent(wl, "Wildlife_Bee.prefab", $"bee_{b}", "Meadow Bee", WildlifeKind.Bee, p, bp, bp, 4f, 1.8f, b * 2.1f, WorldRegionId.E_Meadow, snapTerrain: false);
            }

            // Nocturnal Fireflies
            wl.firefliesForest = CreateEmitter("FirefliesForestPS", p, new Vector3(-82f, WorldTopology.SampleHeight(-82f, 18f) + 2.5f, 18f), addMat, 120, 0f, 0.35f, 0.35f, new Color(0.75f, 1.0f, 0.35f, 0.95f), 22f);
            wl.firefliesMeadow = CreateEmitter("FirefliesMeadowPS", p, new Vector3(114f, WorldTopology.SampleHeight(114f, 22f) + 2.5f, 22f), addMat, 120, 0f, 0.35f, 0.35f, new Color(0.80f, 1.0f, 0.42f, 0.95f), 24f);
        }

        private static void BuildRegionF_RiverAndFlocks(StructuresAndMechanicalController mech, WildlifeSimulationController wl)
        {
            var p = new GameObject("RegionF_RiverBasin").transform;

            // River pier dock at (-14, -18)
            float dockZ = -18f;
            float dockX = WorldTopology.GetRiverCenterX(dockZ) + WorldTopology.GetRiverHalfWidth(dockZ) + 0.5f;
            var dock = SpawnPrefab("Structures/Dock_Small.prefab", p, new Vector3(dockX, WorldTopology.GetRiverBaseSurfaceY(dockZ) - 0.15f, dockZ), Quaternion.Euler(0f, -90f, 0f), 1.0f);

            // Tethered Rowboat & Drifting Raft & Logs/Barrels
            var rowboat = SpawnPrefab("Props/Prop_Rowboat.prefab", p, new Vector3(dockX - 3.6f, WorldTopology.GetRiverBaseSurfaceY(dockZ), dockZ - 2f), Quaternion.Euler(0f, 22f, 0f), 1.15f);
            TagInteractable(rowboat, "river_rowboat", "River Dock Rowboat", WorldObjectCategory.WatercraftOrProp, WorldRegionId.F_RiverBasin, "Tethered wooden rowboat rising and swaying with river flow.");
            mech.buoyantObjects.Add(new BuoyantObjectEntry { ObjectId = "river_rowboat", Transform = rowboat.transform, IsLakeBody = false, AnchorPos = rowboat.transform.position, Phase = 0.7f });

            var raft = SpawnPrefab("Props/Prop_Raft.prefab", p, new Vector3(WorldTopology.GetRiverCenterX(-40f), WorldTopology.GetRiverBaseSurfaceY(-40f), -40f), Quaternion.identity, 1.0f);
            TagInteractable(raft, "drifting_raft", "Timber River Raft", WorldObjectCategory.WatercraftOrProp, WorldRegionId.F_RiverBasin, "Buoyant timber raft drifting gently along the valley river current.");
            mech.buoyantObjects.Add(new BuoyantObjectEntry { ObjectId = "drifting_raft", Transform = raft.transform, IsLakeBody = false, AnchorPos = raft.transform.position, DriftsDownstream = true, Phase = 1.5f });

            var floatLog = SpawnPrefab("Nature/DeadTrunk_A.prefab", p, new Vector3(WorldTopology.GetRiverCenterX(12f), WorldTopology.GetRiverBaseSurfaceY(12f), 12f), Quaternion.Euler(0f, 82f, 0f), 0.75f);
            mech.buoyantObjects.Add(new BuoyantObjectEntry { ObjectId = "floating_log", Transform = floatLog.transform, IsLakeBody = false, AnchorPos = floatLog.transform.position, DriftsDownstream = true, Phase = 2.8f });

            // River & Lake Fish Schools
            for (int f = 0; f < 5; f++)
            {
                bool inLake = f < 2;
                Vector3 fp = inLake
                    ? new Vector3(WorldTopology.HighlandLakeCenter.x + (f - 0.5f) * 18f, WorldTopology.HighlandLakeBaseSurfaceY - 0.85f, WorldTopology.HighlandLakeCenter.y)
                    : new Vector3(WorldTopology.GetRiverCenterX(-12f - f * 20f), WorldTopology.GetRiverBaseSurfaceY(-12f - f * 20f) - 0.65f, -12f - f * 20f);
                AddWildlifeAgent(wl, f % 2 == 0 ? "Wildlife_FishA.prefab" : "Wildlife_FishB.prefab", $"fish_{f}", "River Trout", WildlifeKind.Fish, p, fp, fp, 6f, 0.7f, f * 1.4f, WorldRegionId.F_RiverBasin, snapTerrain: false);
            }

            // Flying Stork & Parrot Flocks gliding over Valley & Lake
            for (int b = 0; b < 5; b++)
            {
                bool isStork = b < 3;
                Vector3 bp = new Vector3((b - 2f) * 26f, 34f + b * 4f, 45f - b * 18f);
                AddWildlifeAgent(wl, isStork ? "Wildlife_Stork.prefab" : "Wildlife_Parrot.prefab", $"bird_{b}", isStork ? "Alpine Stork" : "Valley Bird", WildlifeKind.Bird, p, bp, new Vector3(-75f, 22f, 35f), 42f, 0.34f + b * 0.04f, b * 1.3f, WorldRegionId.F_RiverBasin, snapTerrain: false);
            }
        }

        private static void BuildRegionG_RoadsAndBridges()
        {
            var p = new GameObject("RegionG_RoadsAndBridges").transform;

            // Main Western Timber Bridge spanning River banks at Z = -72
            float bx1 = WorldTopology.GetRiverCenterX(-72f);
            float by1 = WorldTopology.GetRiverBaseSurfaceY(-72f) + 0.95f;
            var brWood = SpawnPrefab("Structures/Bridge_Wood.prefab", p, new Vector3(bx1, by1, -72f), Quaternion.identity, 1.0f);
            brWood.transform.localScale = new Vector3(2.65f, 1.45f, 1.25f); // Open deck X (West->East across river)
            TagInteractable(brWood, "bridge_west_wood", "Western Timber Bridge", WorldObjectCategory.Structure, WorldRegionId.G_RoadsAndBridges, "Spans the main river linking the flood-prone low road to the rural settlement.");

            // Upper Stone Bridge spanning River banks at Z = +22
            float bx2 = WorldTopology.GetRiverCenterX(22f);
            float by2 = WorldTopology.GetRiverBaseSurfaceY(22f) + 1.05f;
            var brStone = SpawnPrefab("Structures/Bridge_Stone.prefab", p, new Vector3(bx2, by2, 22f), Quaternion.identity, 1.0f);
            brStone.transform.localScale = new Vector3(2.45f, 1.45f, 1.20f);
            TagInteractable(brStone, "bridge_upper_stone", "Upper Stone Bridge", WorldObjectCategory.Structure, WorldRegionId.G_RoadsAndBridges, "Stone arch bridge linking campsite forest trail to the watermill.");

            // Low-road culvert marker & roadside boulders
            SpawnGrounded("Rocks/Rock_07.prefab", p, -62f, -62f, 25f, 1.4f, -0.3f);
            SpawnGrounded("Rocks/Rock_07.prefab", p, -38f, -66f, 80f, 1.2f, -0.3f);
        }

        private static void BuildRegionH_WindmillHill(StructuresAndMechanicalController mech)
        {
            var p = new GameObject("RegionH_WindmillHill").transform;
            Vector2 c = WorldTopology.WindmillHillCenter;

            var wm = SpawnGrounded("Mechanical/Mechanical_Windmill.prefab", p, c.x, c.y, 138f, 1.0f, -0.15f);
            mech.windmillBody = wm.transform;
            mech.windmillRotor = wm.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "MillRotor");
            TagInteractable(wm, "windmill_main", "Highland Windmill", WorldObjectCategory.Mechanical, WorldRegionId.H_WindmillHill, "Wind-driven timber mill; rotor speed couples directly to valley wind speed and gusts.");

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
            var gate = SpawnPrefab("Mechanical/Mechanical_WaterGate.prefab", p, new Vector3(WorldTopology.WaterGatePosXZ.x, 38.2f, WorldTopology.WaterGatePosXZ.y), Quaternion.identity, 1.45f);
            mech.waterGateLeaf = gate.transform.Find("GateLeaf");
            TagInteractable(gate, "water_gate", "Highland Lake Water Gate", WorldObjectCategory.Mechanical, WorldRegionId.I_WatermillAndGate, "Controllable sluice gate regulating water discharge from Highland Lake into Waterfall & River.");

            // Watermill along River Bank (+20, +40)
            Vector2 wPos = WorldTopology.WatermillCenter;
            var mill = SpawnGrounded("Mechanical/Mechanical_Watermill.prefab", p, wPos.x, wPos.y, 180f, 1.0f, -0.15f);
            mech.watermillWheelRotor = mill.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "WaterWheelRotor");
            TagInteractable(mill, "watermill_main", "Valley Sawmill & Waterwheel", WorldObjectCategory.Mechanical, WorldRegionId.I_WatermillAndGate, "Hydro-driven waterwheel rotating in proportion to downstream river flow and ice clearance.");
        }

        private static void BuildRegionJ_RuralSettlement(StructuresAndMechanicalController mech, FireAndSmokeController fireCtrl, Material smokeMat)
        {
            var p = new GameObject("RegionJ_RuralSettlement").transform;
            Vector2 c = WorldTopology.SettlementCenter;

            var inn = SpawnGrounded("Structures/Building_Inn.prefab", p, c.x - 16f, c.y + 10f, 165f, 1.0f, -0.1f);
            TagInteractable(inn, "settlement_inn", "Valley Inn", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Village inn with warm evening interior light, window glow, and linked chimney hearth smoke.");
            RegisterHouseLightsAndWindows(inn, mech);
            var innChimney = inn.transform.Find("ChimneyAnchor");
            if (innChimney != null) fireCtrl.innChimneySmoke = CreateEmitter("InnChimneySmokePS", innChimney, innChimney.position, smokeMat, 140, 14f, 4.2f, 2.2f, new Color(0.75f, 0.77f, 0.80f, 0.36f), 0.4f);

            var cA = SpawnGrounded("Structures/House_CottageA.prefab", p, c.x + 14f, c.y + 12f, 195f, 1.0f, -0.1f);
            TagInteractable(cA, "house_cottage_a", "Village Cottage North", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Timber-framed cottage reacting to twilight lighting and power outages.");
            RegisterHouseLightsAndWindows(cA, mech);

            var cB = SpawnGrounded("Structures/House_CottageB.prefab", p, c.x - 18f, c.y - 14f, 15f, 1.0f, -0.1f);
            RegisterHouseLightsAndWindows(cB, mech);

            var cC = SpawnGrounded("Structures/House_CottageC.prefab", p, c.x + 15f, c.y - 15f, -35f, 1.0f, -0.1f);
            RegisterHouseLightsAndWindows(cC, mech);

            var smith = SpawnGrounded("Structures/Building_Blacksmith.prefab", p, c.x + 26f, c.y - 1f, -95f, 1.0f, -0.1f);
            TagInteractable(smith, "settlement_blacksmith", "Village Blacksmith", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Forge workshop emitting steady chimney plume.");
            RegisterHouseLightsAndWindows(smith, mech);
            var smithChim = smith.transform.Find("ChimneyAnchor");
            if (smithChim != null) fireCtrl.blacksmithChimneySmoke = CreateEmitter("BlacksmithChimneySmokePS", smithChim, smithChim.position, smokeMat, 140, 16f, 4.0f, 2.4f, new Color(0.48f, 0.48f, 0.50f, 0.42f), 0.4f);

            var bellTower = SpawnGrounded("Mechanical/Mechanical_BellTower.prefab", p, c.x, c.y + 18f, 180f, 1.0f, -0.1f);
            TagInteractable(bellTower, "settlement_bell_tower", "Settlement Bell Tower", WorldObjectCategory.Mechanical, WorldRegionId.J_RuralSettlement, "Houses the animated valley bell triggered during ceremonies and special bell events.");
            mech.bellPivot = bellTower.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "BellPivot");
            var bellAudio = bellTower.AddComponent<AudioSource>();
            bellAudio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Bell.mp3");
            bellAudio.spatialBlend = 0.6f; bellAudio.playOnAwake = false;
            mech.bellAudioSource = bellAudio;

            SpawnGrounded("Structures/Structure_Well.prefab", p, c.x, c.y, 0f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_Cart.prefab", p, c.x - 5f, c.y - 8f, 45f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x + 6f, c.y - 4f, -45f, 1.0f, -0.05f);
            AddMovablePhysics(SpawnGrounded("Props/Prop_Barrel.prefab", p, c.x - 10f, c.y + 6f, 25f, 1.1f, 0.02f), 26f);
            AddMovablePhysics(SpawnGrounded("Props/Prop_Crate.prefab", p, c.x - 8.5f, c.y + 5.5f, -15f, 1.1f, 0.02f), 20f);

            // Roof rainwater drip emitters on Inn and Cottages
            foreach (var bldg in new[] { inn, cA, cB })
            {
                var drip = CreateEmitter($"{bldg.name}_RoofDripPS", bldg.transform, bldg.transform.position + Vector3.up * 4.4f, smokeMat, 120, 0f, 1.1f, 0.14f, new Color(0.76f, 0.86f, 0.96f, 0.65f), 2.8f);
                var dm = drip.main; dm.gravityModifier = 1.6f;
                mech.roofRainDripEmitters.Add(drip);
            }

            // Hanging lanterns swaying gently in wind under Inn & Blacksmith eaves
            var hangA = SpawnPrefab("Props/Prop_WoodenLantern.prefab", inn.transform, inn.transform.position + new Vector3(1.8f, 3.2f, -3.6f), Quaternion.identity, 1.25f);
            mech.hangingSwayObjects.Add(hangA.transform);
            var hangB = SpawnPrefab("Props/Prop_WoodenLantern.prefab", smith.transform, smith.transform.position + new Vector3(-2.4f, 3.0f, 0.8f), Quaternion.identity, 1.25f);
            mech.hangingSwayObjects.Add(hangB.transform);

            // Coherent Fenced Village Courtyard with Interactive Fence Gate, Doorway & Flush Shutters (no floating panels!)
            SpawnGrounded("Structures/Fence_Wood.prefab", p, c.x - 9f, c.y - 14f, 0f, 1.0f, -0.05f);
            SpawnGrounded("Structures/Fence_Wood.prefab", p, c.x - 3f, c.y - 14f, 0f, 1.0f, -0.05f);
            var fGate = SpawnGrounded("Structures/Interactive_FenceGate.prefab", p, c.x + 2.5f, c.y - 14f, 0f, 1.0f, -0.05f);
            TagInteractable(fGate, "settlement_fence_gate", "Village Courtyard Fence Gate", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Interactive timber courtyard gate responding to open/close controls.");
            mech.hingedFenceGates.Add(fGate.transform);
            SpawnGrounded("Structures/Fence_Wood.prefab", p, c.x + 8f, c.y - 14f, 0f, 1.0f, -0.05f);

            // Mount interactive door flush against Cottage A side entrance & shutters flush to Cottage A/Inn facade
            var doorWall = SpawnGrounded("Structures/Interactive_DoorWall.prefab", p, c.x + 11.2f, c.y + 9.2f, 15f, 0.92f, -0.05f);
            var doorPivot = doorWall.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "door");
            if (doorPivot != null) mech.hingedDoors.Add(doorPivot);
            TagInteractable(doorWall, "settlement_door", "Interactive Village Doorway", WorldObjectCategory.Structure, WorldRegionId.J_RuralSettlement, "Animated timber door mounted on Cottage North entrance.");

            var sh1 = SpawnGrounded("Structures/Interactive_WindowShutters.prefab", p, c.x - 11.8f, c.y + 7.2f, -15f, 0.88f, -0.05f);
            var sh2 = SpawnGrounded("Structures/Interactive_WindowShutters.prefab", p, c.x + 14.2f, c.y + 8.6f, 15f, 0.88f, -0.05f);
            mech.windShutters.Add(sh1.transform);
            mech.windShutters.Add(sh2.transform);

            // 6 Village Street Lantern Posts
            Vector2[] lampCoords = { new Vector2(c.x - 8f, c.y - 2f), new Vector2(c.x + 8f, c.y + 3f), new Vector2(c.x - 10f, c.y + 14f), new Vector2(c.x + 12f, c.y - 10f), new Vector2(c.x - 24f, c.y + 1f), new Vector2(c.x + 20f, c.y + 10f) };
            for (int l = 0; l < lampCoords.Length; l++)
            {
                var lamp = SpawnGrounded("Props/Prop_LanternPost.prefab", p, lampCoords[l].x, lampCoords[l].y, 0f, 1.0f, -0.05f);
                foreach (var pt in lamp.GetComponentsInChildren<Light>(true)) mech.streetAndInteriorLights.Add(pt);
            }
        }

        private static void BuildRegionK_Campsite(FireAndSmokeController fireCtrl, Material addMat, Material alphaMat)
        {
            var p = new GameObject("RegionK_Campsite").transform;
            Vector2 c = WorldTopology.CampsiteCenter;

            SpawnGrounded("Props/Prop_Tent.prefab", p, c.x - 6.5f, c.y + 4f, 125f, 1.0f, -0.08f);
            SpawnGrounded("Props/Prop_Tent.prefab", p, c.x - 7.5f, c.y - 5f, 75f, 1.0f, -0.08f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x + 3.8f, c.y - 1.2f, -65f, 1.0f, -0.05f);
            SpawnGrounded("Props/Prop_Bucket.prefab", p, c.x - 2.2f, c.y - 3.5f, 12f, 1.0f, -0.05f);

            // Exposed Campfire Pit (extinguished by heavy rain -> generates steam & burn ground!)
            var expPit = SpawnGrounded("Props/Prop_CampfirePit.prefab", p, c.x, c.y, 0f, 1.1f, -0.05f);
            TagInteractable(expPit, "camp_exposed", "Exposed Campsite Fire Pit", WorldObjectCategory.FireOrHearth, WorldRegionId.K_Campsite, "Open-air campfire vulnerable to rainfall; extinguishes with steam and chars ground when wet.");
            fireCtrl.exposedCampfire = AttachFireRig(expPit, "Exposed", addMat, alphaMat, false);
            fireCtrl.campfireSteamParticles = CreateEmitter("CampfireSteamPS", expPit.transform, expPit.transform.position + Vector3.up * 0.8f, alphaMat, 120, 0f, 2.4f, 1.6f, new Color(0.92f, 0.95f, 0.98f, 0.42f), 0.7f);

            // Sheltered Hearth inside Gazebo 13m north-east
            var gazebo = SpawnGrounded("Structures/Building_Gazebo.prefab", p, c.x + 11f, c.y + 8f, 30f, 1.15f, -0.1f);
            var shPit = SpawnGrounded("Props/Prop_CampfirePit.prefab", gazebo.transform, c.x + 11f, c.y + 8f, 0f, 0.9f, -0.05f);
            TagInteractable(gazebo, "camp_sheltered", "Sheltered Gazebo Hearth", WorldObjectCategory.FireOrHearth, WorldRegionId.K_Campsite, "Roofed timber gazebo keeping its stone hearth burning even during heavy thunderstorms.");
            fireCtrl.shelteredHearth = AttachFireRig(shPit, "Sheltered", addMat, alphaMat, true);

            // Adjacent Brush Firepile & scorchable shrubs for Fire Spread + Fire-Damaged Vegetation
            var brushPile = SpawnGrounded("Nature/DryBranches.prefab", p, c.x + 8f, c.y - 4f, 40f, 1.35f, -0.05f);
            fireCtrl.nearbyBrushFire = AttachFireRig(brushPile, "Brush", addMat, alphaMat, false);
            var bush1 = SpawnGrounded("Nature/Bush_Green.prefab", p, c.x + 9.5f, c.y - 5.2f, 18f, 1.1f, -0.05f);
            var bush2 = SpawnGrounded("Nature/Bush_Green.prefab", p, c.x + 6.4f, c.y - 5.6f, 82f, 1.0f, -0.05f);
            fireCtrl.scorchableVegetationNearCamp = bush1.GetComponentsInChildren<Renderer>(true).Concat(bush2.GetComponentsInChildren<Renderer>(true)).ToArray();
        }

        private static void BuildRegionL_CelebrationArea(SpecialEventsController evtCtrl, MusicReactiveController musicCtrl, Material addMat)
        {
            var p = new GameObject("RegionL_CelebrationArea").transform;
            Vector2 c = WorldTopology.CelebrationCenter;

            SpawnGrounded("Structures/Building_Gazebo.prefab", p, c.x, c.y, -45f, 1.25f, -0.1f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x - 10f, c.y - 6f, 25f, 1.1f, -0.05f);
            SpawnGrounded("Props/Prop_Bench.prefab", p, c.x + 9f, c.y - 7f, -25f, 1.1f, -0.05f);

            // Reactive Celebration Lantern Posts around Plaza
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                var lp = SpawnGrounded("Props/Prop_LanternPost.prefab", p, c.x + Mathf.Cos(a) * 14f, c.y + Mathf.Sin(a) * 14f, 0f, 1.0f, -0.05f);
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

            // Sky Lanterns Pool (12 glowing rising lanterns)
            var lanternsGrp = new GameObject("SkyLanternsGroup");
            lanternsGrp.transform.SetParent(p, false);
            for (int i = 0; i < 12; i++)
            {
                var lan = SpawnPrefab("Props/Prop_WoodenLantern.prefab", lanternsGrp.transform,
                    new Vector3(c.x + (i % 4 - 1.5f) * 6f, WorldTopology.SampleHeight(c.x, c.y) + 2.5f + (i / 4) * 3f, c.y + (i / 4 - 1f) * 6f),
                    Quaternion.identity, 1.6f);
                var glow = lan.AddComponent<Light>();
                glow.type = LightType.Point; glow.color = new Color(1.0f, 0.65f, 0.25f); glow.range = 16f; glow.intensity = 3.2f;
            }
            lanternsGrp.SetActive(false);
            evtCtrl.skyLanternsGroup = lanternsGrp.transform;

            // Fireworks Emitter + Sky Flash Light + SFX
            var fwOrigin = new Vector3(c.x - 16f, WorldTopology.SampleHeight(c.x, c.y) + 36f, c.y + 12f);
            evtCtrl.fireworksParticles = CreateEmitter("FireworksPS", p, fwOrigin, addMat, 400, 0f, 2.2f, 2.5f, new Color(1.0f, 0.72f, 0.35f, 1f), 14f);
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
            fwl.type = LightType.Point; fwl.range = 160f; fwl.intensity = 0f; fwl.enabled = false;
            evtCtrl.fireworksFlashLight = fwl;

            var fwAudio = fwLightGo.AddComponent<AudioSource>();
            fwAudio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Firework.mp3");
            fwAudio.spatialBlend = 0.4f; fwAudio.playOnAwake = false;
            evtCtrl.fireworkAudioSource = fwAudio;

            // Meteor Shower High-Altitude Emitter
            evtCtrl.meteorShowerParticles = CreateEmitter("MeteorShowerPS", p, new Vector3(0f, 130f, 110f), addMat, 120, 0f, 1.8f, 2.8f, new Color(0.82f, 0.94f, 1.0f, 0.95f), 110f);
            var mm = evtCtrl.meteorShowerParticles.main;
            mm.startSpeed = 48f;
            var tr = evtCtrl.meteorShowerParticles.trails;
            tr.enabled = true; tr.lifetime = 0.45f; tr.widthOverTrail = 0.6f;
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
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Echoverse/Config/EchoverseVolumeProfile.asset");
            if (profile != null) vol.sharedProfile = profile;
        }

        private static void BuildWeatherVfxAndAudio(ValleyEnvironmentVisualController env)
        {
            var p = new GameObject("WeatherVFXAndAudio").transform;
            var dotTex = EnsureSoftDotTexture();
            var alphaMat = EnsureParticleMaterial("ValleyParticleAlpha.mat", dotTex, false);
            var addMat = EnsureParticleMaterial("ValleyParticleAdditive.mat", dotTex, true);

            env.rainParticles = CreateEmitter("RainPS", p, new Vector3(0, 45, 0), alphaMat, 2500, 0f, 2.2f, 0.35f, new Color(0.75f, 0.85f, 0.96f, 0.55f), 42f);
            env.rainSplashParticles = CreateEmitter("RainGroundSplashPS", p, new Vector3(0, 14, 0), alphaMat, 600, 0f, 0.35f, 0.28f, new Color(0.84f, 0.91f, 0.98f, 0.58f), 26f);
            env.snowParticles = CreateEmitter("SnowPS", p, new Vector3(0, 45, 0), addMat, 1600, 0f, 8.5f, 0.25f, new Color(0.95f, 0.98f, 1.0f, 0.85f), 46f);
            env.hailParticles = CreateEmitter("HailPS", p, new Vector3(0, 45, 0), alphaMat, 1200, 0f, 2.0f, 0.22f, new Color(0.88f, 0.94f, 1.0f, 0.82f), 38f);
            env.dustParticles = CreateEmitter("DustPS", p, new Vector3(0, 20, 0), alphaMat, 400, 0f, 4.5f, 2.5f, new Color(0.74f, 0.65f, 0.50f, 0.22f), 34f);

            var rainAs = p.gameObject.AddComponent<AudioSource>();
            rainAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Rain.wav");
            rainAs.loop = true; rainAs.volume = 0f; rainAs.playOnAwake = false;
            env.rainAudioSource = rainAs;

            var waterGo = new GameObject("WaterAmbienceAudio");
            waterGo.transform.SetParent(p, false);
            waterGo.transform.position = new Vector3(0f, 16f, 48f);
            var waterAs = waterGo.AddComponent<AudioSource>();
            waterAs.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Water.wav");
            waterAs.loop = true; waterAs.volume = 0.22f; waterAs.spatialBlend = 0.4f; waterAs.playOnAwake = false;
            env.waterAudioSource = waterAs;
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
            cam.nearClipPlane = 0.4f;
            cam.farClipPlane = 1100f;
            cam.fieldOfView = 50f;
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

        // ==================== UTILITIES ====================

        private static FireSourceRig AttachFireRig(GameObject host, string label, Material addMat, Material alphaMat, bool sheltered)
        {
            Vector3 o = host.transform.position + Vector3.up * 0.65f;
            var flames = CreateEmitter($"{label}FlamesPS", host.transform, o, addMat, 90, 22f, 0.75f, 0.65f, new Color(1.0f, 0.48f, 0.12f, 0.92f), 0.35f);
            var fm = flames.main; fm.startSpeed = 1.8f;
            var v = flames.velocityOverLifetime; v.enabled = true; v.y = 2.4f;

            var smoke = CreateEmitter($"{label}SmokePS", host.transform, o + Vector3.up * 0.4f, alphaMat, 120, 14f, 3.6f, 1.35f, new Color(0.55f, 0.56f, 0.58f, 0.34f), 0.4f);
            var embers = CreateEmitter($"{label}EmbersPS", host.transform, o + Vector3.up * 0.3f, addMat, 60, 10f, 1.8f, 0.14f, new Color(1.0f, 0.72f, 0.20f, 1.0f), 0.45f);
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

        private static void RegisterHouseLightsAndWindows(GameObject house, StructuresAndMechanicalController mech)
        {
            foreach (var pt in house.GetComponentsInChildren<Light>(true))
                mech.streetAndInteriorLights.Add(pt);
            foreach (var r in house.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterials.Any(m => m != null && m.name.Contains("Window")))
                    mech.windowEmissionRenderers.Add(r);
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
            float y = WorldTopology.SampleHeight(x, z) + sinkY;
            return SpawnPrefab(prefabRel, parent, new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f), scale);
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

        private static ParticleSystem CreateEmitter(string name, Transform parent, Vector3 worldPos, Material mat, int maxParticles, float rate, float lifetime, float size, Color col, float shapeRadius)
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
                bool isSmallDetail = n.Contains("Flower") || n.Contains("GrassTuft") || n.Contains("Fern") || n.Contains("Shrub") || n.Contains("Bush");
                if (isSmallDetail && r.GetComponentInParent<LODGroup>() == null)
                {
                    var host = r.transform.parent != null ? r.transform.parent.gameObject : r.gameObject;
                    var lg = host.AddComponent<LODGroup>();
                    lg.SetLODs(new[] { new LOD(0.025f, host.GetComponentsInChildren<Renderer>(true)) });
                    lg.RecalculateBounds();
                }
            }
        }

        private static Texture2D LoadTex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
