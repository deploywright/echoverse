using System;
using System.Collections.Generic;
using System.IO;
using Echoverse.Exploration;
using Echoverse.EditorTools;
using Echoverse.Systems;
using Echoverse.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Echoverse.Editor
{
    public static class EchoverseArtBenchmark
    {
        private const string Root = "Assets/Echoverse/ArtBenchmark";
        private const string Prefabs = "Assets/Echoverse/Prefabs/";
        private const string GroundTextures = "Assets/ThirdParty/PolyHaven/Textures/";
        private const string HikerModelPath = "Assets/ThirdParty/Grab3D/Hiker/HikerRigged.glb";
        private const float Size = 128f;
        private const float WaterLevel = 2.5f;

        [MenuItem("Echoverse/Professional World/Create Art Benchmark")]
        public static void Create() => CreateForest(overcast: false, characterStudy: false);

        [MenuItem("Echoverse/Professional World/Create Overcast Forest Study")]
        public static void CreateOvercastForest() => CreateForest(overcast: true, characterStudy: false);

        [MenuItem("Echoverse/Professional World/Create Outdoor Character Study")]
        public static void CreateCharacterStudy() => CreateForest(overcast: true, characterStudy: true);

        [MenuItem("Echoverse/Professional World/Create Hiker Traversal Study")]
        public static void CreateHikerTraversal() => CreateForest(overcast: true, characterStudy: false, hikerTraversal: true);

        private static void CreateForest(bool overcast, bool characterStudy, bool hikerTraversal = false)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            if (!AssetDatabase.IsValidFolder(Root))
                AssetDatabase.CreateFolder("Assets/Echoverse", "ArtBenchmark");
            string studyName = overcast ? "ForestStreamOvercast" : "ForestStreamMaterials";
            string uniquePath = AssetDatabase.GenerateUniqueAssetPath(Root + "/" + studyName);
            string folderGuid = AssetDatabase.CreateFolder(Root, Path.GetFileName(uniquePath));
            string folder = AssetDatabase.GUIDToAssetPath(folderGuid);
            if (string.IsNullOrEmpty(folder))
                throw new IOException("Could not create the forest and stream benchmark asset folder.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            TerrainData terrain = CreateTerrain(folder);
            CreateStream(folder);
            PlaceForest(terrain);
            Camera camera = CreateLightingAndCamera(terrain);
            if (overcast)
                ApplyOvercastLighting(folder);
            GameObject character = null;
            if (characterStudy)
                character = PlaceCharacterCandidate(terrain, camera, folder);
            else
            {
                PlayerCharacterController player = CreateExploration(terrain, camera);
                if (hikerTraversal)
                    AttachHiker(player, folder);
            }
            string sceneName = characterStudy ? "Echoverse_OutdoorCharacterStudy" : "Echoverse_ArtBenchmark";
            if (!EditorSceneManager.SaveScene(scene, folder + "/" + sceneName + ".unity"))
                throw new IOException("Could not save the forest and stream benchmark.");
            AssetDatabase.SaveAssets();

            if (Application.isBatchMode)
                CaptureViews(terrain, camera, character: character);
        }

        [MenuItem("Echoverse/Professional World/Create Mountain Study")]
        public static void CreateMountainStudy()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            const int resolution = 513;
            const float extent = 2493.798f;
            const float minimumElevation = 2115f;
            const float elevationRange = 870f;
            var source = Load<TextAsset>(Root + "/Source/TetonFoothills3DEP.bytes");
            if (source.bytes.Length != resolution * resolution * sizeof(float))
                throw new IOException("Unexpected 3DEP terrain raster size.");

            string uniquePath = AssetDatabase.GenerateUniqueAssetPath(Root + "/MountainStudy");
            string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(Root, Path.GetFileName(uniquePath)));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var data = new TerrainData
            {
                heightmapResolution = resolution,
                alphamapResolution = 2048,
                size = new Vector3(extent, elevationRange, extent)
            };
            var heights = new float[resolution, resolution];
            using (var reader = new BinaryReader(new MemoryStream(source.bytes)))
                for (int z = 0; z < resolution; z++)
                for (int x = 0; x < resolution; x++)
                    heights[z, x] = (reader.ReadSingle() - minimumElevation) / elevationRange;
            data.SetHeights(0, 0, heights);
            float originalCrossSlope = MeasureMountainCrossSlope(data);
            ShapeMountainTrail(data, heights);
            Debug.Log(FormattableString.Invariant(
                $"Mountain trail sampled cross slope: {originalCrossSlope:F2} -> {MeasureMountainCrossSlope(data):F2} degrees."));
            AssetDatabase.CreateAsset(data, folder + "/MountainTerrain.asset");
            PaintMountainGround(folder, data);
            GameObject mountain = Terrain.CreateTerrainGameObject(data);
            mountain.name = "3DEP ridge and valley terrain";
            Terrain mountainTerrain = mountain.GetComponent<Terrain>();
            Shader terrainShader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            if (terrainShader == null)
                throw new InvalidOperationException("URP Terrain Lit is required for the mountain study.");
            var terrainMaterial = new Material(terrainShader) { name = "Mountain terrain" };
            AssetDatabase.CreateAsset(terrainMaterial, folder + "/MountainTerrain.mat");
            mountainTerrain.materialTemplate = terrainMaterial;
            mountainTerrain.drawInstanced = true;
            mountainTerrain.heightmapPixelError = 2f;
            mountainTerrain.Flush();
            PlaceMountainTrailDetails(data);
            Camera camera = CreateLightingAndCamera(data);
            RenderSettings.fogDensity = 0.00032f;
            camera.farClipPlane = 4800f;
            SetMountainView(camera, data, new Vector2(0.24f, 0.76f), new Vector2(0.63f, 0.35f), 12f);
            CreateExploration(data, camera, mountain: true);
            if (!EditorSceneManager.SaveScene(scene, folder + "/Echoverse_CurvedMountainTraversal.unity"))
                throw new IOException("Could not save the mountain study.");
            AssetDatabase.SaveAssets();

            if (Application.isBatchMode)
                CaptureViews(data, camera, mountain: true);
        }

        [MenuItem("Echoverse/Professional World/Create Lake Study")]
        public static void CreateLakeStudy()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            string unique = AssetDatabase.GenerateUniqueAssetPath(Root + "/LakeStudy");
            string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(Root, Path.GetFileName(unique)));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            const int resolution = 257;
            const float lakeHeight = 5f;
            const int paintResolution = 512;
            var data = new TerrainData
            {
                heightmapResolution = resolution,
                alphamapResolution = paintResolution,
                size = new Vector3(Size, 28f, Size)
            };
            AssetDatabase.CreateAsset(data, folder + "/LakeTerrain.asset");
            var heights = new float[resolution, resolution];
            for (int row = 0; row < resolution; row++)
            for (int col = 0; col < resolution; col++)
            {
                float x = col * Size / (resolution - 1);
                float z = row * Size / (resolution - 1);
                float basin = new Vector2((x - 64f) / 39f, (z - 64f) / 44f).magnitude;
                float landingBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 18f, Mathf.Abs(x - 64f)));
                float irregularity = (Noise(x, z, 0.05f, 19f) - 0.5f) * 0.16f
                    + (Noise(x, z, 0.024f, 87f) - 0.5f) * 0.25f * landingBlend;
                float shore = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1.24f, basin + irregularity));
                heights[row, col] = (1.1f + shore * (8.5f + Noise(x, z, 0.025f, 62f) * 6f)) / data.size.y;
            }
            data.SetHeights(0, 0, heights);
            float shoreZ = 20f;
            while (shoreZ < 63f && data.GetInterpolatedHeight(0.5f, (shoreZ + 0.25f) / Size) > lakeHeight + 0.1f)
                shoreZ += 0.25f;
            float trailEnd = shoreZ - 1f;
            float trailHeight = data.GetInterpolatedHeight(0.5f, trailEnd / Size);
            for (int row = 0; row < resolution; row++)
            for (int col = 0; col < resolution; col++)
            {
                float x = col * Size / (resolution - 1);
                float z = row * Size / (resolution - 1);
                if (z > trailEnd)
                    continue;
                float distance = Mathf.Abs(x - LakeApproachX(z, trailEnd));
                float blend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 2.6f, distance));
                float grade = trailHeight + (trailEnd - z) * 0.17f;
                heights[row, col] = Mathf.Lerp(heights[row, col], grade / data.size.y, blend);
            }
            data.SetHeights(0, 0, heights);
            data.terrainLayers = new[]
            {
                CreateGroundLayer(folder, "dry_river_pebbles", 3.2f),
                CreateGroundLayer(folder, "brown_mud_leaves_01", 3.8f),
                CreateGroundLayer(folder, "forest_leaves_02", 5.2f)
            };
            var paint = new float[paintResolution, paintResolution, 3];
            for (int row = 0; row < paintResolution; row++)
            for (int col = 0; col < paintResolution; col++)
            {
                float u = (col + 0.5f) / paintResolution;
                float v = (row + 0.5f) / paintResolution;
                float height = data.GetInterpolatedHeight(u, v) - lakeHeight;
                float noise = Noise(u * Size, v * Size, 0.22f, 45f);
                float upland = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 3.2f, height + noise * 0.9f));
                float wetBank = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.75f, 0.6f, height + noise * 0.4f));
                paint[row, col, 2] = upland * 0.9f;
                paint[row, col, 1] = (1f - paint[row, col, 2]) * wetBank * Mathf.Lerp(0.32f, 0.88f, noise);
                if (v * Size <= trailEnd)
                {
                    float edge = Mathf.Abs(u * Size - LakeApproachX(v * Size, trailEnd)) + (noise - 0.5f) * 0.45f;
                    float tread = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.65f, edge));
                    paint[row, col, 2] *= 1f - tread;
                    paint[row, col, 1] = Mathf.Lerp(paint[row, col, 1], 0.86f, tread);
                }
                paint[row, col, 0] = 1f - paint[row, col, 1] - paint[row, col, 2];
            }
            data.SetAlphamaps(0, 0, paint);
            var ground = Terrain.CreateTerrainGameObject(data);
            var surface = ground.AddComponent<ExplorationSurface>();
            surface.terrain = ground.GetComponent<Terrain>();
            surface.terrain.Flush();
            surface.waterHeight = lakeHeight;
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Lake surface";
            water.transform.position = new Vector3(64f, lakeHeight, 64f);
            water.transform.localScale = new Vector3(10f, 1f, 11f);
            UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
            water.GetComponent<Renderer>().sharedMaterial = Load<Material>("Assets/Echoverse/Materials/Valley/ValleyWaterMat.mat");

            var random = new Random(916);
            var vegetation = new GameObject("Rocky lake shore").transform;
            GameObject[] rocks = LoadVariants("rock_moss_set_02");
            GameObject[] trees = LoadPrefabs("Nature/Tree_ConiferTall_A", "Nature/Tree_MatureFir_B");
            GameObject[] grasses = LoadVariants("grass_medium_01");
            for (int i = 0; i < 180; i++)
            {
                float x = Range(random, 12f, 116f);
                float z = Range(random, 12f, 116f);
                float y = data.GetInterpolatedHeight(x / Size, z / Size);
                if (y < lakeHeight - 0.1f || (Mathf.Abs(x - 64f) < 6f && z < 40f))
                    continue;
                float patch = Noise(x, z, 0.13f, 78f);
                GameObject[] variants = y > lakeHeight + 1.8f && patch > 0.56f ? trees :
                    y > lakeHeight + 0.2f && patch > 0.43f ? grasses : rocks;
                Spawn(variants[random.Next(variants.Length)], vegetation, data, random, x, z, 0.65f, 1.25f, -0.08f);
            }

            var approach = new GameObject("Lake approach waypoints").transform;
            for (int i = 0; i <= 8; i++)
            {
                float z = Mathf.Lerp(4f, trailEnd, i / 8f);
                float x = LakeApproachX(z, trailEnd);
                var point = new GameObject($"Approach {i + 1}").transform;
                point.SetParent(approach);
                point.position = new Vector3(x, data.GetInterpolatedHeight(x / Size, z / Size), z);
                if (i < 6)
                {
                    Spawn(trees[i % trees.Length], vegetation, data, random, x - 5f, z, 0.8f, 1.1f);
                    Spawn(trees[(i + 1) % trees.Length], vegetation, data, random, x + 5.5f, z + 1.3f, 0.75f, 1.15f);
                }
            }
            float peakApproachGrade = 0f;
            Vector3 previousSample = approach.GetChild(0).position;
            for (float z = 4.25f; z <= trailEnd; z += 0.25f)
            {
                float x = LakeApproachX(z, trailEnd);
                var sample = new Vector3(x, data.GetInterpolatedHeight(x / Size, z / Size), z);
                Vector3 segment = sample - previousSample;
                peakApproachGrade = Mathf.Max(peakApproachGrade,
                    Mathf.Atan2(Mathf.Abs(segment.y), new Vector2(segment.x, segment.z).magnitude) * Mathf.Rad2Deg);
                previousSample = sample;
            }
            Debug.Log(FormattableString.Invariant($"Lake approach sampled peak grade: {peakApproachGrade:F2} degrees."));
            var landing = new GameObject("Dry landing").transform;
            landing.position = new Vector3(64f, data.GetInterpolatedHeight(0.5f, (shoreZ - 1f) / Size), shoreZ - 1f);
            var pier = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Prefabs + "Structures/Dock_Small.prefab"));
            pier.name = "Lakeside timber landing";
            pier.transform.SetPositionAndRotation(new Vector3(61.3f, lakeHeight + 0.30f, shoreZ + 0.5f),
                Quaternion.Euler(0f, 90f, 0f));
            Vector3 rampFoot = pier.transform.TransformPoint(new Vector3(4.5f, 0.02f, 0f));
            Vector3 rampTop = rampFoot - Vector3.forward * 7f;
            rampTop.x = LakeApproachX(rampTop.z, trailEnd);
            rampTop.y = data.GetInterpolatedHeight(rampTop.x / Size, rampTop.z / Size) + 0.04f;
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ramp.name = "Graded timber approach";
            Vector3 rampForward = (rampFoot - rampTop).normalized;
            ramp.transform.rotation = Quaternion.LookRotation(rampForward, Vector3.up);
            ramp.transform.position = (rampTop + rampFoot) * 0.5f - ramp.transform.up * 0.09f;
            ramp.transform.localScale = new Vector3(2.35f, 0.18f, Vector3.Distance(rampTop, rampFoot) + 0.15f);
            Transform plank = pier.transform.Find("DeckPlank_14");
            if (plank != null)
                ramp.GetComponent<Renderer>().sharedMaterial = plank.GetComponent<Renderer>().sharedMaterial;
            var rampEntry = new GameObject("Lake ramp entry").transform;
            rampEntry.position = rampTop;
            var player = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Prefabs + "Characters/Player_Explorer.prefab"));
            player.transform.position = landing.position;
            var exploration = player.GetComponent<PlayerCharacterController>();
            exploration.explorationSurface = surface;
            PrefabUtility.RecordPrefabInstancePropertyModifications(exploration);
            var boat = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Prefabs + "Props/Boat_PlayableLake.prefab"));
            boat.transform.SetPositionAndRotation(new Vector3(64f, lakeHeight, shoreZ + 2.8f), Quaternion.identity);
            var navigation = boat.GetComponent<BoatController>();
            navigation.preferredDockExitAnchor = landing;
            var deckExit = new GameObject("Deck boarding point").transform;
            deckExit.SetParent(pier.transform, false);
            deckExit.localPosition = new Vector3(-2.3f, 0f, 0f);
            navigation.deckExitAnchor = deckExit;
            navigation.explorationSurface = surface;
            PrefabUtility.RecordPrefabInstancePropertyModifications(navigation);
            new GameObject("Experience mode").AddComponent<ExperienceModeManager>();
            var camera = CreateLightingAndCamera(data);
            var follow = camera.gameObject.AddComponent<UnifiedCameraSystem>();
            follow.player = exploration;
            follow.boats = new[] { navigation };
            SetView(camera, data, 57f, shoreZ - 5f, 3.2f, 74f, shoreZ + 19f);
            var environment = new GameObject("Lake environment");
            environment.AddComponent<WorldEngineHub>();
            var weather = environment.AddComponent<ValleyEnvironmentVisualController>();
            weather.explorationSurface = surface;
            weather.mainDirectionalLight = RenderSettings.sun;
            var sky = new Material(Load<Material>("Assets/Echoverse/Materials/Valley/ValleySkyProcedural.mat"));
            sky.SetFloat("_NightHdriExposure", 0.12f);
            AssetDatabase.CreateAsset(sky, folder + "/LakeSky.mat");
            weather.skyMaterial = sky;
            var moon = new GameObject("Moon fill").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0f;
            weather.nightMoonFillLight = moon;
            weather.localNightLights = new[]
            {
                PlaceLakeLantern(rampTop + ramp.transform.right * 1.5f, environment.transform),
                PlaceLakeLantern(pier.transform.TransformPoint(new Vector3(-2.3f, 0f, 1.04f)), environment.transform)
            };
            weather.rainAudioSource = environment.AddComponent<AudioSource>();
            weather.rainAudioSource.clip = Load<AudioClip>("Assets/ThirdParty/CC0Audio/SFX_Rain.wav");
            weather.rainAudioSource.loop = true;
            weather.rainAudioSource.volume = 0f;
            weather.rainAudioSource.playOnAwake = false;
            weather.rainParticles = EchoverseValleyBuilder.CreateEmitter("Lake rain", environment.transform,
                camera.transform.position + Vector3.up * 22f,
                Load<Material>("Assets/Echoverse/Materials/Valley/VFX_RainStreakMat.mat"),
                3000, 0f, 1.65f, 0.11f, new Color(0.84f, 0.90f, 0.96f, 0.52f), 44f);
            var rainRenderer = weather.rainParticles.GetComponent<ParticleSystemRenderer>();
            rainRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            rainRenderer.lengthScale = 4.8f;
            rainRenderer.velocityScale = 0.16f;
            if (!EditorSceneManager.SaveScene(scene, folder + "/Echoverse_LakeStudy.unity"))
                throw new IOException("Could not save the lake study.");
            AssetDatabase.SaveAssets();
            if (Application.isBatchMode)
                CaptureViews(data, camera, lake: true);
        }

        private static float LakeApproachX(float z, float end) =>
            64f + 2.4f * Mathf.Sin(Mathf.InverseLerp(4f, end, z) * Mathf.PI);

        [MenuItem("Echoverse/Professional World/Create Waterfall Study")]
        public static void CreateWaterfallStudy()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            string unique = AssetDatabase.GenerateUniqueAssetPath(Root + "/WaterfallStudy");
            string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(Root, Path.GetFileName(unique)));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            const int resolution = 257;
            const float waterHeight = 3f;
            var plungePoint = new Vector3(64.2f, waterHeight, 60.6f);
            var data = new TerrainData { heightmapResolution = resolution, size = new Vector3(Size, 28f, Size) };
            var heights = new float[resolution, resolution];
            for (int row = 0; row < resolution; row++)
            for (int col = 0; col < resolution; col++)
            {
                float x = col * Size / (resolution - 1);
                float z = row * Size / (resolution - 1);
                float channel = Mathf.Abs(x - 64f + 1.6f * Mathf.Sin(z * 0.09f));
                float bank = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6f, 24f, channel));
                float bluff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(66f, 73f, z));
                float basin = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.64f, 1.18f,
                    new Vector2((x - 64f) / 13f, (z - 53f) / 15f).magnitude));
                heights[row, col] = (1.5f + basin * 2.5f + bank * 6f + bluff * 11f
                    + bank * Noise(x, z, 0.065f, 13f) * 3.8f) / data.size.y;
            }
            data.SetHeights(0, 0, heights);
            AssetDatabase.CreateAsset(data, folder + "/GorgeTerrain.asset");
            data.terrainLayers = new[] { CreateGroundLayer(folder, "brown_mud_leaves_01", 4f) };
            Terrain.CreateTerrainGameObject(data).name = "Gorge and plunge basin";
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Plunge pool";
            water.transform.position = new Vector3(64f, waterHeight, 53f);
            water.transform.localScale = new Vector3(3f, 1f, 3.4f);
            UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
            var poolMaterial = new Material(Load<Material>("Assets/Echoverse/Materials/Valley/ValleyWaterMat.mat"));
            poolMaterial.SetVector("_CascadeImpact", new Vector4(plungePoint.x, plungePoint.z, 4.5f, 1f));
            poolMaterial.SetFloat("_ShoreFoamStrength", 0.42f);
            poolMaterial.SetFloat("_ShoreFoamBreakup", 0.8f);
            AssetDatabase.CreateAsset(poolMaterial, folder + "/PlungePool.mat");
            water.GetComponent<Renderer>().sharedMaterial = poolMaterial;

            var cliffs = new GameObject("Rock ledges").transform;
            GameObject cliffA = Load<GameObject>("Assets/ThirdParty/PolyHaven/Models/coastal_cliff_01/coastal_cliff_01.gltf");
            GameObject cliffB = Load<GameObject>("Assets/ThirdParty/PolyHaven/Models/coastal_cliff_04/coastal_cliff_04.gltf");
            FitCliff(cliffA, new Vector3(58.4f, 6.6f, 65.8f), new Vector3(9f, 8f, 9f), 16f);
            FitCliff(cliffB, new Vector3(69.2f, 7.1f, 65.6f), new Vector3(10f, 9f, 9f), -21f);
            FitCliff(cliffB, new Vector3(60.3f, 9.0f, 69.4f), new Vector3(7f, 6f, 7f), 38f);
            FitCliff(cliffA, new Vector3(68.2f, 10.1f, 70.4f), new Vector3(8f, 6f, 7f), -48f);
            FitCliff(cliffB, new Vector3(64f, 5.8f, 65.2f), new Vector3(5.4f, 5.1f, 4.5f), 5f);

            var waterMaterial = new Material(Load<Material>("Assets/Echoverse/Materials/Valley/ValleyWaterfallMat.mat"));
            AssetDatabase.CreateAsset(waterMaterial, folder + "/Cascade.mat");
            var center = new[]
            {
                new Vector3(64f, 14.85f, 75f), new Vector3(64f, 14.55f, 71.6f),
                new Vector3(64.2f, 12.3f, 66.7f), new Vector3(64.3f, 8.45f, 65.5f),
                new Vector3(64.45f, 8.35f, 63.5f), new Vector3(64.2f, 5.9f, 62.3f),
                plungePoint - Vector3.up * 0.12f
            };
            waterMaterial.SetColor("_FoamColor", new Color(0.71f, 0.84f, 0.87f, 0.8f));
            var cascade = CreateCascadeSurface(folder, center, plungePoint, waterMaterial);
            var mistRoot = new GameObject("Cascade spray and mist").transform;
            var mistMaterial = Load<Material>("Assets/Echoverse/Materials/Valley/VFX_SoftMistMat.mat");
            var mist = EchoverseValleyBuilder.CreateEmitter("Plunge cloud", mistRoot, plungePoint + Vector3.up * 0.25f,
                mistMaterial, 180, 28f, 2.3f, 2.1f, new Color(0.84f, 0.92f, 0.96f, 0.26f), 1.8f);
            var spray = EchoverseValleyBuilder.CreateEmitter("Ledge spray", mistRoot, new Vector3(64.25f, 8.4f, 65.2f),
                mistMaterial, 100, 24f, 0.8f, 0.74f, new Color(0.87f, 0.94f, 0.98f, 0.45f), 1.15f);
            var environment = new GameObject("Gorge environment");
            environment.AddComponent<WorldEngineHub>();
            var weather = environment.AddComponent<ValleyEnvironmentVisualController>();
            weather.waterfallSheet = cascade;
            weather.waterfallImpactPool = water.GetComponent<Renderer>();
            weather.mistParticles = mist;
            weather.waterfallSprayParticles = spray;

            var random = new Random(607);
            var verge = new GameObject("Gorge conifers and rocks").transform;
            GameObject[] conifers = LoadPrefabs("Nature/Tree_MatureFir_B", "Nature/Tree_ConiferTall_A");
            GameObject[] rocks = LoadVariants("rock_moss_set_02");
            for (int i = 0; i < 95; i++)
            {
                float x = Range(random, 36f, 93f);
                float z = Range(random, 35f, 99f);
                if (Mathf.Abs(x - 64f) < 9f || data.GetInterpolatedHeight(x / Size, z / Size) < waterHeight)
                    continue;
                GameObject[] assets = i % 3 == 0 ? conifers : rocks;
                Spawn(assets[random.Next(assets.Length)], verge, data, random, x, z, 0.65f, 1.55f, -0.08f);
            }
            var camera = CreateLightingAndCamera(data);
            camera.transform.position = new Vector3(75f, 7.3f, 45f);
            camera.transform.LookAt(new Vector3(64f, 8.1f, 65f));
            if (!EditorSceneManager.SaveScene(scene, folder + "/Echoverse_WaterfallStudy.unity"))
                throw new IOException("Could not save the waterfall study.");
            AssetDatabase.SaveAssets();
            if (Application.isBatchMode)
            {
                mist.Simulate(1.8f);
                spray.Simulate(0.9f);
                CaptureViews(data, camera, lake: true, singleViewName: "WaterfallPool");
            }

            void FitCliff(GameObject asset, Vector3 position, Vector3 size, float yaw)
            {
                var rock = (GameObject)PrefabUtility.InstantiatePrefab(asset, cliffs);
                rock.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                Renderer[] renderers = rock.GetComponentsInChildren<Renderer>();
                Bounds bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers)
                    bounds.Encapsulate(renderer.bounds);
                float uniform = Mathf.Min(size.x / bounds.size.x,
                    Mathf.Min(size.y / bounds.size.y, size.z / bounds.size.z));
                rock.transform.localScale = Vector3.one * uniform;
                bounds = renderers[0].bounds;
                foreach (Renderer renderer in renderers)
                    bounds.Encapsulate(renderer.bounds);
                rock.transform.position += position - bounds.center;
            }
        }

        private static Transform CreateCascadeSurface(string folder, Vector3[] center, Vector3 origin, Material material)
        {
            const int columns = 9;
            var vertices = new Vector3[center.Length * columns];
            var uv = new Vector2[vertices.Length];
            var indices = new int[(center.Length - 1) * (columns - 1) * 6];
            for (int i = 0; i < center.Length; i++)
            for (int column = 0; column < columns; column++)
            {
                int vertex = i * columns + column;
                float u = column / (float)(columns - 1);
                float width = Mathf.Lerp(2.5f, 3.7f, i / (float)(center.Length - 1));
                float lateral = (u - 0.5f) * width + (Noise(i, column, 0.31f, 11f) - 0.5f) * 0.32f;
                float ripple = (Noise(i, column, 0.45f, 81f) - 0.5f) * 0.36f;
                vertices[vertex] = center[i] - origin + new Vector3(lateral, ripple * 0.42f, ripple);
                uv[vertex] = new Vector2(u, i / (float)(center.Length - 1));
                if (i == 0 || column == columns - 1) continue;
                int a = (i - 1) * columns + column;
                int t = ((i - 1) * (columns - 1) + column) * 6;
                indices[t] = a;
                indices[t + 1] = a + 1;
                indices[t + 2] = vertex;
                indices[t + 3] = a + 1;
                indices[t + 4] = vertex + 1;
                indices[t + 5] = vertex;
            }
            var mesh = new Mesh { name = "Stepped cascade surface", vertices = vertices, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, folder + "/CascadeSurface.asset");
            var ribbon = new GameObject(mesh.name);
            ribbon.transform.position = origin;
            ribbon.AddComponent<MeshFilter>().sharedMesh = mesh;
            ribbon.AddComponent<MeshRenderer>().sharedMaterial = material;
            return ribbon.transform;
        }

        private static Light PlaceLakeLantern(Vector3 position, Transform parent)
        {
            var post = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(Prefabs + "Props/Prop_LanternPost.prefab"), parent);
            post.transform.position = position;
            return post.GetComponentInChildren<Light>(true);
        }

        [MenuItem("Echoverse/Professional World/Create Playable World Revision")]
        public static void CreatePlayableWorldRevision()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            const string scenes = "Assets/Echoverse/Scenes";
            var scene = EditorSceneManager.OpenScene(scenes + "/Echoverse.unity", OpenSceneMode.Single);
            var visuals = UnityEngine.Object.FindFirstObjectByType<ValleyEnvironmentVisualController>();
            if (visuals == null || visuals.plungePoolWater == null || visuals.waterfallSheet == null)
                throw new InvalidOperationException("The valley scene is missing its water presentation.");

            var pool = visuals.plungePoolWater.GetComponent<Renderer>();
            var sheet = visuals.waterfallSheet.GetComponent<MeshFilter>();
            if (pool == null || pool.sharedMaterial == null || sheet == null || sheet.sharedMesh == null)
                throw new InvalidOperationException("The valley scene is missing a plunge pool material or waterfall mesh.");

            var bounds = sheet.sharedMesh.bounds;
            var impact = sheet.transform.TransformPoint(bounds.center.x, bounds.min.y, bounds.min.z);
            string folderPath = AssetDatabase.GenerateUniqueAssetPath(scenes + "/ProfessionalWorld");
            string folder = AssetDatabase.GUIDToAssetPath(AssetDatabase.CreateFolder(scenes, Path.GetFileName(folderPath)));
            var material = new Material(pool.sharedMaterial);
            material.SetVector("_CascadeImpact", new Vector4(impact.x, impact.z, 7f, 1f));
            AssetDatabase.CreateAsset(material, folder + "/PlungePool.mat");
            pool.sharedMaterial = material;
            visuals.waterfallImpactPool = pool;

            var cascadeRenderer = sheet.GetComponent<MeshRenderer>();
            var cascadeMaterial = new Material(cascadeRenderer.sharedMaterial);
            cascadeMaterial.SetFloat("_CascadeBreakup", 0.72f);
            AssetDatabase.CreateAsset(cascadeMaterial, folder + "/Cascade.mat");
            var ribbons = CreateValleyCascadeRibbons(sheet.sharedMesh);
            AssetDatabase.CreateAsset(ribbons, folder + "/CascadeRibbons.asset");
            sheet.sharedMesh = ribbons;
            cascadeRenderer.sharedMaterial = cascadeMaterial;
            foreach (var layer in visuals.waterfallSheet.GetComponentsInChildren<MeshRenderer>(true))
                layer.enabled = layer == cascadeRenderer;

            ConnectUpperStoneBridge();
            ConnectSouthTimberBridge();
            PaintWestWoodlandTrail(folder);
            DressWestWoodlandTrail();
            PlantWestWoodlandCanopy();
            DressValleyVerge("East valley meadow verge", new Rect(86f, -40f, 47f, 69f), 64, 409);
            DressValleyVerge("Highland lake approach verge", new Rect(40f, 108f, 33f, 37f), 48, 443);

            if (!EditorSceneManager.SaveScene(scene, folder + "/Echoverse_ProfessionalWorld.unity", saveAsCopy: true))
                throw new IOException("Could not save the playable world revision.");
            AssetDatabase.SaveAssets();
            Debug.Log($"Saved {folder} with a flow-driven plunge pool centered at ({impact.x:F2}, {impact.z:F2}).");
            if (Application.isBatchMode)
            {
                var view = new GameObject("Woodland review camera").AddComponent<Camera>();
                view.fieldOfView = 57f;
                view.transform.position = new Vector3(-41f, WorldTopology.SampleHeight(-41f, 27f) + 1.65f, 27f);
                view.transform.LookAt(new Vector3(-67f, WorldTopology.SampleHeight(-67f, 33f) + 1.45f, 33f));
                CaptureViews(null, view, lake: true, singleViewName: "WestWoodlandTrail");
                UnityEngine.Object.DestroyImmediate(view.gameObject);
            }
        }

        private static void ConnectUpperStoneBridge()
        {
            var bridge = GameObject.Find("Bridge_Stone").transform;
            var deck = bridge.Find("Deck");
            var deckRenderer = deck.GetComponent<MeshRenderer>();
            var deckBox = bridge.GetComponent<BoxCollider>();
            deckBox.center = deck.localPosition;
            deckBox.size = deck.localScale;
            ConnectBridgeApproaches(bridge, deckRenderer.bounds, deckRenderer.sharedMaterial);
        }

        private static void ConnectSouthTimberBridge()
        {
            Transform bridge = null;
            foreach (var marker in UnityEngine.Object.FindObjectsByType<InteractableWorldObject>(FindObjectsSortMode.None))
                if (marker.ObjectId == "bridge_south_bypass")
                    bridge = marker.transform;
            if (bridge == null) throw new InvalidOperationException("South timber bridge is missing.");

            Bounds deck = default;
            Material material = null;
            foreach (Transform child in bridge)
            {
                if (!child.name.StartsWith("Plank_", StringComparison.Ordinal)) continue;
                var renderer = child.GetComponent<MeshRenderer>();
                if (material == null)
                {
                    material = renderer.sharedMaterial;
                    deck = renderer.bounds;
                }
                else
                    deck.Encapsulate(renderer.bounds);
            }
            if (material == null) throw new InvalidOperationException("South timber bridge has no deck planks.");
            var collider = bridge.GetComponent<BoxCollider>();
            collider.center = bridge.InverseTransformPoint(deck.center);
            collider.size = bridge.InverseTransformVector(deck.size);
            ConnectBridgeApproaches(bridge, deck, material);
        }

        private static void ConnectBridgeApproaches(Transform bridge, Bounds bounds, Material material)
        {
            var terrain = GameObject.Find("ValleyTerrain").GetComponent<MeshCollider>();
            Physics.SyncTransforms();

            foreach (int side in new[] { -1, 1 })
            {
                float edgeX = side < 0 ? bounds.min.x : bounds.max.x;
                float landingX = edgeX + side * 5.5f;
                float z = bounds.center.z;
                var ray = new Ray(new Vector3(landingX, 100f, z), Vector3.down);
                if (!terrain.Raycast(ray, out RaycastHit ground, 120f))
                    throw new InvalidOperationException("Bridge approach has no terrain landing.");

                var top = new Vector3(edgeX - side * 0.025f, bounds.max.y, z);
                var bottom = new Vector3(landingX, ground.point.y - 0.06f, z);
                var approach = GameObject.CreatePrimitive(PrimitiveType.Cube);
                approach.name = bridge.name + (side < 0 ? " west approach" : " east approach");
                approach.transform.SetParent(bridge.parent);
                var axis = side < 0 ? top - bottom : bottom - top;
                approach.transform.rotation = Quaternion.FromToRotation(Vector3.right, axis.normalized);
                approach.transform.position = (top + bottom) * 0.5f - approach.transform.up * 0.18f;
                approach.transform.localScale = new Vector3(axis.magnitude, 0.36f, bounds.size.z);
                approach.GetComponent<MeshRenderer>().sharedMaterial = material;
            }
        }

        private static void PaintWestWoodlandTrail(string folder)
        {
            var renderer = GameObject.Find("ValleyTerrain").GetComponent<MeshRenderer>();
            var source = (Texture2D)renderer.sharedMaterial.GetTexture("_Control");
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            var control = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true)
            {
                name = "Valley control map with woodland tread",
                wrapMode = TextureWrapMode.Clamp
            };
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                control.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }

            var weights = control.GetPixels();
            for (int row = 0; row < control.height; row++)
            {
                float z = WorldTopology.TerrainSize * row / (control.height - 1) - WorldTopology.HalfSize;
                if (z < 13f || z > 53f) continue;
                for (int column = 0; column < control.width; column++)
                {
                    float x = WorldTopology.TerrainSize * column / (control.width - 1) - WorldTopology.HalfSize;
                    if (x < -78f || x > -27f) continue;
                    float distance = WorldTopology.GetRoadDistance(x, z);
                    float region = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-78f, -68f, x))
                        * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-27f, -36f, x));
                    float verge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 12f, distance));
                    float edge = 1.65f + (Noise(x, z, 0.31f, 58f) - 0.5f) * 1.05f;
                    float tread = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge, edge + 1.15f, distance));
                    int index = row * control.width + column;
                    var woodland = Color.Lerp(new Color(0.32f, 0.68f, 0f, 0f),
                        new Color(0.04f, 0.30f, 0.66f, 0f), tread);
                    weights[index] = Color.Lerp(weights[index], woodland, region * verge * 0.93f);
                }
            }
            control.SetPixels(weights);
            control.Apply(false);
            AssetDatabase.CreateAsset(control, folder + "/ValleyControl.asset");
            var material = new Material(renderer.sharedMaterial);
            material.SetTexture("_Control", control);
            material.SetFloat("_UseMeshControlUV", 1f);
            AssetDatabase.CreateAsset(material, folder + "/ValleyTerrain.mat");
            renderer.sharedMaterial = material;
        }

        private static void PlantWestWoodlandCanopy()
        {
            var terrain = GameObject.Find("ValleyTerrain").GetComponent<MeshCollider>();
            var vegetation = UnityEngine.Object.FindFirstObjectByType<ValleyVegetationController>();
            var root = new GameObject("West woodland mature fir canopy").transform;
            GameObject[] firs = LoadPrefabs("Nature/Tree_MatureFir_B", "Nature/Tree_MatureFir_C");
            Vector2[] sites =
            {
                new Vector2(-42f, 17f), new Vector2(-49f, 20f), new Vector2(-53f, 15f),
                new Vector2(-60f, 22f), new Vector2(-64f, 17f), new Vector2(-69f, 23f),
                new Vector2(-42f, 37f), new Vector2(-49f, 40f), new Vector2(-57f, 43f),
                new Vector2(-63f, 47f), new Vector2(-70f, 44f)
            };
            var random = new Random(577);
            int placed = 0;
            foreach (Vector2 site in sites)
            {
                if (WorldTopology.GetRoadDistance(site.x, site.y) < 5.5f ||
                    Vector2.Distance(site, WorldTopology.CampsiteCenter) < 11f ||
                    WorldTopology.IsInRiverOrLakeWater(site.x, site.y, out _))
                    continue;
                var ray = new Ray(new Vector3(site.x, 100f, site.y), Vector3.down);
                if (!terrain.Raycast(ray, out RaycastHit ground, 120f) || ground.normal.y < 0.70f)
                    continue;

                var fir = (GameObject)PrefabUtility.InstantiatePrefab(firs[placed % firs.Length], root);
                fir.transform.SetPositionAndRotation(ground.point - Vector3.up * 0.15f,
                    Quaternion.Euler(0f, Range(random, 0f, 360f), 0f));
                fir.transform.localScale *= Range(random, 0.84f, 1.12f);
                vegetation.trees.Add(new ManagedTreeEntry
                {
                    TreeId = $"west_woodland_fir_{placed:D2}",
                    Root = fir.transform,
                    StandardVisual = fir,
                    FoliageRenderers = fir.GetComponentsInChildren<Renderer>(true),
                    WindPhase = placed * 0.67f
                });
                placed++;
            }
            Debug.Log($"West woodland mature canopy: {placed} managed LOD firs.");
        }

        private static void DressWestWoodlandTrail()
        {
            var terrain = GameObject.Find("ValleyTerrain").GetComponent<MeshCollider>();
            var root = new GameObject("West woodland trail understory").transform;
            GameObject[] ferns = LoadVariants("fern_02");
            GameObject[] rocks = LoadVariants("rock_moss_set_02");
            GameObject[] grasses = LoadVariants("grass_medium_01");
            var random = new Random(353);
            int placed = 0;
            float minimumRoadDistance = float.PositiveInfinity;
            Physics.SyncTransforms();

            for (int candidate = 0; candidate < 420 && placed < 82; candidate++)
            {
                float x = Range(random, -69f, -34f);
                float z = Range(random, 21f, 45f);
                float roadDistance = WorldTopology.GetRoadDistance(x, z);
                if (roadDistance < 2.9f || roadDistance > 13f ||
                    Vector2.Distance(new Vector2(x, z), WorldTopology.CampsiteCenter) < 12f ||
                    WorldTopology.IsInRiverOrLakeWater(x, z, out _) ||
                    Noise(x, z, 0.33f, 78f) < 0.35f)
                    continue;
                if (!terrain.Raycast(new Ray(new Vector3(x, 100f, z), Vector3.down), out RaycastHit ground, 120f)
                    || ground.normal.y < 0.85f)
                    continue;

                GameObject[] species = candidate % 7 == 0 ? rocks : candidate % 3 == 0 ? grasses : ferns;
                var plant = UnityEngine.Object.Instantiate(species[random.Next(species.Length)], root);
                plant.transform.SetPositionAndRotation(ground.point - Vector3.up * 0.045f,
                    Quaternion.Euler(0f, Range(random, 0f, 360f), 0f));
                plant.transform.localScale *= Range(random, 0.55f, 0.95f);
                foreach (var collider in plant.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                minimumRoadDistance = Mathf.Min(minimumRoadDistance, roadDistance);
                placed++;
            }
            Debug.Log($"West woodland understory: {placed} placements; minimum center distance from route {minimumRoadDistance:F2} m.");
        }

        private static void DressValleyVerge(string name, Rect area, int limit, int seed)
        {
            var terrain = GameObject.Find("ValleyTerrain").GetComponent<MeshCollider>();
            var root = new GameObject(name).transform;
            GameObject[] grasses = LoadVariants("grass_medium_01");
            GameObject[] rocks = LoadVariants("rock_moss_set_02");
            var random = new Random(seed);
            int placed = 0;
            for (int candidate = 0; candidate < limit * 15 && placed < limit; candidate++)
            {
                float x = Range(random, area.xMin, area.xMax);
                float z = Range(random, area.yMin, area.yMax);
                var point = new Vector2(x, z);
                float distance = WorldTopology.GetRoadDistance(x, z);
                if (distance < 4.2f || distance > 16f ||
                    Vector2.Distance(point, WorldTopology.HighlandLakeDockEntryXZ) < 8f ||
                    Vector2.Distance(point, WorldTopology.HighlandLakeTrailheadXZ) < 6f ||
                    WorldTopology.IsInRiverOrLakeWater(x, z, out _) ||
                    Noise(x, z, 0.19f, seed) < 0.46f)
                    continue;
                if (!terrain.Raycast(new Ray(new Vector3(x, 100f, z), Vector3.down), out RaycastHit ground, 120f)
                    || ground.normal.y < 0.86f)
                    continue;

                bool rock = candidate % 5 == 0;
                GameObject[] variants = rock ? rocks : grasses;
                var prop = UnityEngine.Object.Instantiate(variants[random.Next(variants.Length)], root);
                prop.transform.SetPositionAndRotation(ground.point - Vector3.up * (rock ? 0.14f : 0.035f),
                    Quaternion.Euler(0f, Range(random, 0f, 360f), 0f));
                prop.transform.localScale *= rock ? Range(random, 0.45f, 0.85f) : Range(random, 1.1f, 1.75f);
                foreach (var collider in prop.GetComponentsInChildren<Collider>(true))
                    collider.enabled = false;
                placed++;
            }
            Debug.Log($"{name}: {placed} grounded placements.");
        }

        private static Mesh CreateValleyCascadeRibbons(Mesh sheet)
        {
            const int ribbonCount = 3;
            var shape = sheet.vertices;
            var sheetTriangles = sheet.triangles;
            var vertices = new Vector3[shape.Length * ribbonCount];
            var uv = new Vector2[vertices.Length];
            var indices = new int[sheetTriangles.Length * ribbonCount];
            int rows = shape.Length / 2;

            for (int ribbon = 0; ribbon < ribbonCount; ribbon++)
            {
                int offset = ribbon * shape.Length;
                for (int row = 0; row < rows; row++)
                {
                    float descent = row / (float)(rows - 1);
                    float center = 0.50f + (ribbon - 1) * Mathf.Lerp(0.19f, 0.26f, descent);
                    center += Mathf.Sin(descent * 8f + ribbon * 1.7f) * 0.024f;
                    float halfWidth = Mathf.Lerp(0.09f, 0.11f, descent) - Mathf.Abs(ribbon - 1) * 0.02f;
                    halfWidth *= 0.9f + Mathf.Sin(descent * 14f + ribbon) * 0.1f;

                    int vertex = row * 2;
                    Vector3 left = shape[vertex];
                    Vector3 right = shape[vertex + 1];
                    var depth = Vector3.forward * (Mathf.Abs(ribbon - 1) * Mathf.Sin(descent * Mathf.PI) * 0.6f);
                    vertices[offset + vertex] = Vector3.Lerp(left, right, center - halfWidth) + depth;
                    vertices[offset + vertex + 1] = Vector3.Lerp(left, right, center + halfWidth) + depth;
                    uv[offset + vertex] = new Vector2(0f, 1f - descent);
                    uv[offset + vertex + 1] = new Vector2(1f, 1f - descent);
                }
                for (int i = 0; i < sheetTriangles.Length; i++)
                    indices[ribbon * sheetTriangles.Length + i] = offset + sheetTriangles[i];
            }

            var mesh = new Mesh { name = "Valley cascade ribbons", vertices = vertices, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        [MenuItem("Echoverse/Professional World/Build Open Forest Benchmark")]
        public static void BuildForestBenchmark()
        {
            string scene = EditorSceneManager.GetActiveScene().path;
            if (Application.isBatchMode)
            {
                string[] args = System.Environment.GetCommandLineArgs();
                int sceneArgument = Array.IndexOf(args, "-forestBenchmarkScene");
                if (sceneArgument < 0 || sceneArgument + 1 >= args.Length)
                    throw new ArgumentException("Provide a benchmark scene with -forestBenchmarkScene.");
                scene = args[sceneArgument + 1].Replace('\\', '/');
            }

            if (!scene.StartsWith(Root + "/", StringComparison.Ordinal) ||
                (Path.GetFileName(scene) != "Echoverse_ArtBenchmark.unity" &&
                 Path.GetFileName(scene) != "Echoverse_MountainTraversal.unity" &&
                 Path.GetFileName(scene) != "Echoverse_CurvedMountainTraversal.unity" &&
                 Path.GetFileName(scene) != "Echoverse_LakeStudy.unity") ||
                AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                throw new ArgumentException("Select a generated forest benchmark scene before building.");

            BuildBenchmarkPlayer(scene, "ArtBenchmark", "Echoverse_ArtBenchmark");
        }

        public static void BuildHistoricalRegression() =>
            BuildBenchmarkPlayer("Assets/Echoverse/Scenes/Echoverse.unity", "HistoricalRegression", "Echoverse");

        [MenuItem("Echoverse/Professional World/Build Playable World")]
        public static void BuildPlayableWorld() =>
            BuildBenchmarkPlayer("Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity",
                "ProfessionalWorld", "Echoverse_ProfessionalWorld");

        private static void BuildBenchmarkPlayer(string scene, string category, string executable)
        {
            string output = Path.Combine("Builds", category, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(output);
            bool originalFrameTiming = PlayerSettings.enableFrameTimingStats;
            BuildReport report;
            try
            {
                PlayerSettings.enableFrameTimingStats = true;
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { scene },
                    target = BuildTarget.StandaloneWindows64,
                    locationPathName = Path.Combine(output, executable + ".exe"),
                    options = BuildOptions.None
                });
            }
            finally
            {
                PlayerSettings.enableFrameTimingStats = originalFrameTiming;
            }
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Windows player build failed: {report.summary.result}.");

            Debug.Log($"Windows player build saved at {report.summary.outputPath}.");
        }

        private static TerrainLayer CreateMountainSurface(string folder, TerrainData terrain)
        {
            const int resolution = 1024;
            var texture = new Texture2D(resolution, resolution, TextureFormat.RGB24, false);
            var pixels = new Color32[resolution * resolution];
            var meadow = new Color(0.29f, 0.32f, 0.21f);
            var scree = new Color(0.37f, 0.34f, 0.28f);
            var exposedRock = new Color(0.36f, 0.37f, 0.36f);
            for (int z = 0; z < resolution; z++)
            for (int x = 0; x < resolution; x++)
            {
                float u = x / (resolution - 1f);
                float v = z / (resolution - 1f);
                float elevation = terrain.GetInterpolatedHeight(u, v);
                float slope = terrain.GetSteepness(u, v);
                float macro = Noise(u, v, 22f, 51f);
                float gravel = Mathf.InverseLerp(320f, 830f, elevation + (macro - 0.5f) * 170f);
                float rock = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 43f, slope + (macro - 0.5f) * 15f));
                float detail = Noise(u, v, 340f, 63f);
                pixels[z * resolution + x] = Color.Lerp(Color.Lerp(meadow, scree, gravel), exposedRock, rock)
                    * (0.76f + 0.37f * macro + 0.15f * detail);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            string texturePath = folder + "/MountainMacroColor.png";
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            var layer = new TerrainLayer
            {
                diffuseTexture = Load<Texture2D>(texturePath),
                tileSize = new Vector2(terrain.size.x, terrain.size.z),
                smoothness = 0.08f
            };
            AssetDatabase.CreateAsset(layer, folder + "/MountainMacroSurface.terrainlayer");
            return layer;
        }

        private static void PaintMountainGround(string folder, TerrainData terrain)
        {
            terrain.terrainLayers = new[]
            {
                CreateMountainSurface(folder, terrain),
                CreateGroundLayer(folder, "brown_mud_leaves_01", 3.7f),
                CreateGroundLayer(folder, "dry_river_pebbles", 2.8f)
            };
            int resolution = terrain.alphamapResolution;
            var weights = new float[resolution, resolution, 3];
            Vector2 start = ForestBenchmarkTraversal.CurvedMountainTrailPoint(0);
            Vector2 end = ForestBenchmarkTraversal.CurvedMountainTrailPoint(13);
            for (int row = 0; row < resolution; row++)
            for (int col = 0; col < resolution; col++)
            {
                float u = (col + 0.5f) / resolution;
                float v = (row + 0.5f) / resolution;
                float x = u * terrain.size.x;
                float z = v * terrain.size.z;
                Vector2 center = MountainTrailCenter(x, start.x, end.x);
                float distance = Vector2.Distance(new Vector2(x, z), center);
                float mottling = Noise(x, z, 0.15f, 41f);
                float vicinity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 95f, distance));
                float brokenEdge = distance + (mottling - 0.5f) * 1.15f;
                float tread = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 2.6f, brokenEdge));
                float verge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 5.5f, brokenEdge));
                float scree = Mathf.InverseLerp(28f, 49f, terrain.GetSteepness(u, v) + mottling * 8f);
                float gravel = vicinity * Mathf.Max(tread * 0.87f, scree * mottling * 0.46f);
                float earth = vicinity * (1f - gravel) * Mathf.Max(verge * 0.70f, mottling * 0.34f);
                weights[row, col, 0] = 1f - gravel - earth;
                weights[row, col, 1] = earth;
                weights[row, col, 2] = gravel;
            }
            terrain.SetAlphamaps(0, 0, weights);
        }

        private static void PlaceMountainTrailDetails(TerrainData terrain)
        {
            var group = new GameObject("Talus and meadow patches").transform;
            GameObject[] rocks = LoadVariants("rock_moss_set_02");
            GameObject[] grass = LoadVariants("grass_medium_01");
            var random = new Random(812);
            Vector2 start = ForestBenchmarkTraversal.CurvedMountainTrailPoint(0);
            Vector2 end = ForestBenchmarkTraversal.CurvedMountainTrailPoint(13);
            for (int i = 0; i < 150; i++)
            {
                float x = Range(random, start.x - 12f, end.x + 12f);
                float z = MountainTrailCenter(x, start.x, end.x).y
                    + Range(random, 5f, 55f) * (random.Next(2) == 0 ? -1f : 1f);
                if (Noise(x, z, 0.095f, 128f) < 0.4f)
                    continue;
                float slope = terrain.GetSteepness(x / terrain.size.x, z / terrain.size.z);
                bool talus = slope > 19f || i % 4 == 0;
                GameObject[] variants = talus ? rocks : grass;
                Spawn(variants[random.Next(variants.Length)], group, terrain, random, x, z,
                    talus ? 0.8f : 0.5f, talus ? 2.3f : 1.2f, talus ? -0.18f : 0f);
            }
        }

        private static Vector2 MountainTrailCenter(float x, float startX, float endX)
        {
            float index = Mathf.InverseLerp(startX, endX, x) * 13f;
            int segment = Mathf.Min(12, Mathf.FloorToInt(index));
            return Vector2.Lerp(ForestBenchmarkTraversal.CurvedMountainTrailPoint(segment),
                ForestBenchmarkTraversal.CurvedMountainTrailPoint(segment + 1), index - segment);
        }

        private static void ShapeMountainTrail(TerrainData terrain, float[,] source)
        {
            const int resolution = 1025;
            Vector3 originalSize = terrain.size;
            float extent = originalSize.x;
            float spacing = extent / (resolution - 1);
            float verticalScale = terrain.size.y;
            Vector2 start = ForestBenchmarkTraversal.CurvedMountainTrailPoint(0);
            Vector2 end = ForestBenchmarkTraversal.CurvedMountainTrailPoint(13);
            var heights = new float[resolution, resolution];
            for (int col = 0; col < resolution; col++)
            {
                float x = col * spacing;
                Vector2 center = MountainTrailCenter(x, start.x, end.x);
                float centerHeight = Sample(center.x, center.y);
                float sideGrade = Mathf.Clamp((Sample(center.x, center.y + 2f)
                    - Sample(center.x, center.y - 2f)) * verticalScale / 4f, -0.1f, 0.1f);
                for (int row = 0; row < resolution; row++)
                {
                    float z = row * spacing;
                    float original = Sample(x, z);
                    float blend = 1f - Mathf.SmoothStep(0f, 1f,
                        Mathf.InverseLerp(2.8f, 9f, Vector2.Distance(new Vector2(x, z), center)));
                    float tread = centerHeight + (z - center.y) * sideGrade / verticalScale;
                    heights[row, col] = Mathf.Lerp(original, tread, blend);
                }
            }
            terrain.heightmapResolution = resolution;
            terrain.size = originalSize;
            terrain.SetHeights(0, 0, heights);

            float Sample(float x, float z)
            {
                int last = source.GetLength(0) - 1;
                float u = Mathf.Clamp01(x / extent) * last;
                float v = Mathf.Clamp01(z / extent) * last;
                int col = Mathf.Min(last - 1, Mathf.FloorToInt(u));
                int row = Mathf.Min(last - 1, Mathf.FloorToInt(v));
                return Mathf.Lerp(
                    Mathf.Lerp(source[row, col], source[row, col + 1], u - col),
                    Mathf.Lerp(source[row + 1, col], source[row + 1, col + 1], u - col), v - row);
            }
        }

        private static float MeasureMountainCrossSlope(TerrainData terrain)
        {
            Vector2 start = ForestBenchmarkTraversal.CurvedMountainTrailPoint(0);
            Vector2 end = ForestBenchmarkTraversal.CurvedMountainTrailPoint(13);
            float peak = 0f;
            for (int i = 0; i <= 260; i++)
            {
                float x = Mathf.Lerp(start.x, end.x, i / 260f);
                Vector2 center = MountainTrailCenter(x, start.x, end.x);
                float u = center.x / terrain.size.x;
                float left = terrain.GetInterpolatedHeight(u, (center.y - 1f) / terrain.size.z);
                float right = terrain.GetInterpolatedHeight(u, (center.y + 1f) / terrain.size.z);
                peak = Mathf.Max(peak, Mathf.Atan(Mathf.Abs(right - left) / 2f) * Mathf.Rad2Deg);
            }
            return peak;
        }

        private static void SetMountainView(Camera camera, TerrainData terrain, Vector2 start, Vector2 target, float eye)
        {
            camera.transform.position = new Vector3(start.x * terrain.size.x,
                terrain.GetInterpolatedHeight(start.x, start.y) + eye, start.y * terrain.size.z);
            camera.transform.LookAt(new Vector3(target.x * terrain.size.x,
                terrain.GetInterpolatedHeight(target.x, target.y), target.y * terrain.size.z));
        }

        private static float Noise(float x, float z, float frequency, float seed)
        {
            return Mathf.PerlinNoise(x * frequency + seed, z * frequency + seed * 0.37f);
        }

        private static float StreamX(float z) => 37f + 7f * Mathf.Sin(z * 0.044f) + 2.5f * Mathf.Sin(z * 0.095f);
        private static float StreamWidth(float z) => 2.4f + 2.15f * Noise(13f, z, 0.068f, 44f);
        private static float TrailX(float z) => StreamX(z) + 12f + 3f * Mathf.Sin(z * 0.061f + 1f);

        private static TerrainData CreateTerrain(string folder)
        {
            const int heightResolution = 257;
            const int paintResolution = 512;
            const float heightRange = 28f;
            var data = new TerrainData
            {
                heightmapResolution = heightResolution,
                alphamapResolution = paintResolution,
                size = new Vector3(Size, heightRange, Size),
                terrainLayers = new[]
                {
                    CreateGroundLayer(folder, "forest_leaves_02", 2.8f),
                    CreateGroundLayer(folder, "brown_mud_leaves_01", 3.6f),
                    CreateGroundLayer(folder, "dry_river_pebbles", 2.15f),
                    Load<TerrainLayer>("Assets/Echoverse/Terrain/TL_Grass.terrainlayer")
                }
            };

            var heights = new float[heightResolution, heightResolution];
            for (int row = 0; row < heightResolution; row++)
            for (int col = 0; col < heightResolution; col++)
            {
                float x = col * Size / (heightResolution - 1);
                float z = row * Size / (heightResolution - 1);
                float lateral = x - StreamX(z);
                float insideBend = Mathf.Sin(z * 0.044f + 0.35f) * Mathf.Sign(lateral);
                float shelfWidth = Mathf.Lerp(1.05f, 2.55f, insideBend * 0.5f + 0.5f);
                float streamDistance = Mathf.Abs(lateral) / StreamWidth(z);
                float trailDistance = Mathf.Abs(x - TrailX(z));
                float bankOffset = 0.55f * (Noise(x, z, 0.11f, 68f) - 0.5f);
                float bank = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.41f, shelfWidth, streamDistance + bankOffset));
                float hills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 47f, Mathf.Abs(x - StreamX(z))));
                float trailBlend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.05f, 3.4f, trailDistance));
                float relief = Noise(x, z, 0.031f, 23f) * 3.4f + Noise(x, z, 0.09f, 71f) * 0.9f;
                float bed = 1.78f + 0.38f * Noise(x, z, 0.17f, 31f);
                float gravelBar = Mathf.SmoothStep(0f, 0.40f, Mathf.Max(insideBend, 0f))
                    * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 1.0f, streamDistance))
                    * Noise(x, z, 0.085f, 22f);
                float height = Mathf.Lerp(bed + gravelBar, 2.83f + relief * 0.60f, bank);
                height += hills * (4.5f + 14f * Noise(x, z, 0.019f, 63f));
                float trailCenter = TrailX(z);
                float trailHills = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 47f, trailCenter - StreamX(z)));
                float grade = 2.83f + Noise(trailCenter, z, 0.031f, 23f) * 2.04f
                    + trailHills * (4.5f + 14f * Noise(trailCenter, z, 0.019f, 63f));
                float crown = Mathf.Max(0f, 1f - trailDistance / 1.7f) * 0.06f;
                heights[row, col] = Mathf.Lerp(grade + crown, height, trailBlend) / heightRange;
            }

            data.SetHeights(0, 0, heights);
            var weights = new float[paintResolution, paintResolution, 4];
            for (int row = 0; row < paintResolution; row++)
            for (int col = 0; col < paintResolution; col++)
            {
                float u = col / (paintResolution - 1f);
                float v = row / (paintResolution - 1f);
                float x = u * Size;
                float z = v * Size;
                float edge = Mathf.Abs(x - TrailX(z)) + (Noise(x, z, 0.49f, 64f) - 0.5f) * 0.72f;
                float path = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.75f, 1.7f, edge));
                float shore = 1f - Mathf.InverseLerp(WaterLevel + 0.04f, WaterLevel + 0.58f, data.GetInterpolatedHeight(u, v));
                float mottling = Noise(x, z, 0.24f, 85f);
                float gravel = Mathf.Min(1f, shore * (0.64f + mottling * 0.43f));
                float dirt = Mathf.Max(path * 0.96f, shore * (1f - mottling) * 0.64f) * (1f - gravel);
                float grass = Mathf.InverseLerp(0.42f, 0.84f, Noise(x, z, 0.071f, 19f)) * 0.33f * (1f - gravel - dirt);
                weights[row, col, 0] = 1f - gravel - dirt - grass;
                weights[row, col, 1] = dirt;
                weights[row, col, 2] = gravel;
                weights[row, col, 3] = grass;
            }

            data.SetAlphamaps(0, 0, weights);
            AssetDatabase.CreateAsset(data, folder + "/ForestTerrain.asset");
            Terrain.CreateTerrainGameObject(data).name = "Forest floor and stream banks";
            return data;
        }

        private static TerrainLayer CreateGroundLayer(string folder, string surface, float tileSize)
        {
            string prefix = GroundTextures + surface + "/" + surface;
            var layer = new TerrainLayer
            {
                diffuseTexture = Load<Texture2D>(prefix + "_diffuse_2k.jpg"),
                normalMapTexture = Load<Texture2D>(prefix + "_nor_gl_2k.jpg"),
                tileSize = new Vector2(tileSize, tileSize),
                normalScale = 0.6f,
                smoothness = 0.12f
            };
            AssetDatabase.CreateAsset(layer, folder + "/" + surface + ".terrainlayer");
            return layer;
        }

        private static void CreateStream(string folder)
        {
            const int segments = 160;
            var vertices = new Vector3[(segments + 1) * 2];
            var triangles = new int[segments * 6];
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i <= segments; i++)
            {
                float z = Size * i / segments;
                float x = StreamX(z);
                float width = StreamWidth(z) * 2.85f;
                int k = i * 2;
                vertices[k] = new Vector3(x - width, WaterLevel, z);
                vertices[k + 1] = new Vector3(x + width, WaterLevel, z);
                uv[k] = new Vector2(0, z);
                uv[k + 1] = new Vector2(1, z);
                if (i == segments) continue;
                int t = i * 6;
                triangles[t] = k;
                triangles[t + 1] = k + 2;
                triangles[t + 2] = k + 1;
                triangles[t + 3] = k + 1;
                triangles[t + 4] = k + 2;
                triangles[t + 5] = k + 3;
            }

            var mesh = new Mesh { name = "Meandering creek", vertices = vertices, triangles = triangles, uv = uv };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, folder + "/CreekMesh.asset");

            // Use the valley's depth, refraction and shoreline render path for this comparison.
            var material = new Material(Load<Material>("Assets/Echoverse/Materials/Valley/ValleyWaterMat.mat"));
            material.SetColor("_DeepColor", new Color(0.07f, 0.16f, 0.13f, 0.93f));
            material.SetColor("_ShallowColor", new Color(0.22f, 0.33f, 0.27f, 0.80f));
            material.SetColor("_FoamColor", new Color(0.65f, 0.73f, 0.70f, 0.80f));
            material.SetFloat("_FlowScale", 0.23f);
            material.SetFloat("_ShoreFeather", 0.14f);
            material.SetFloat("_ShoreFoamStrength", 0.54f);
            material.SetFloat("_ShoreFoamBreakup", 0.82f);
            AssetDatabase.CreateAsset(material, folder + "/CreekMaterial.mat");
            var stream = new GameObject("Creek surface", typeof(MeshFilter), typeof(MeshRenderer));
            stream.GetComponent<MeshFilter>().sharedMesh = mesh;
            stream.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        private static void PlaceForest(TerrainData terrain)
        {
            var random = new Random(88314);
            var canopy = new GameObject("Conifer canopy").transform;
            var understory = new GameObject("Saplings and shrubs").transform;
            var floor = new GameObject("Ferns and forest litter").transform;
            var occupied = new List<Vector2>();

            GameObject[] trees = LoadPrefabs("Nature/Tree_ConiferTall_A", "Nature/Tree_ConiferTall_B", "Nature/Tree_ConiferTall_C", "Nature/Tree_MatureFir_B");
            GameObject[] shrubs = LoadPrefabs("Nature/Tree_PineYoung_A", "Nature/Tree_PineYoung_B", "Nature/Shrub_Bank");
            GameObject[] debris = LoadPrefabs("Nature/DryBranches", "Nature/TreeStump");
            GameObject[] ferns = LoadVariants("fern_02");
            GameObject[] stones = LoadVariants("rock_moss_set_02");
            GameObject[] grass = LoadVariants("grass_medium_01");
            GameObject leadFir = LoadVariants("fir_canopy_single")[0];
            int leadFirCount = 0;

            for (int i = 0; i < 3500 && occupied.Count < 405; i++)
            {
                float x = Range(random, 2, 126);
                float z = Range(random, 2, 126);
                float density = Noise(x, z, 0.043f, 55f);
                var point = new Vector2(x, z);
                if (Mathf.Abs(x - StreamX(z)) < StreamWidth(z) + 2.2f ||
                    Mathf.Abs(x - TrailX(z)) < 2.5f ||
                    terrain.GetSteepness(x / Size, z / Size) > 31f ||
                    random.NextDouble() > density ||
                    occupied.Exists(existing => (existing - point).sqrMagnitude < 16f))
                    continue;

                occupied.Add(point);
                bool nearTrail = z > 12f && z < 61f && Mathf.Abs(x - TrailX(z)) < 11f;
                if (nearTrail && leadFirCount < 12)
                {
                    Spawn(leadFir, canopy, terrain, random, x, z, 0.85f, 1.22f, -0.04f);
                    leadFirCount++;
                }
                else
                    Spawn(trees[random.Next(trees.Length)], canopy, terrain, random, x, z, 0.78f, 1.18f, -0.18f);
            }

            for (int i = 0; i < 1900; i++)
            {
                float x = Range(random, 1, 127);
                float z = Range(random, 1, 127);
                float streamDistance = Mathf.Abs(x - StreamX(z)) - StreamWidth(z);
                float pathDistance = Mathf.Abs(x - TrailX(z));
                if (terrain.GetInterpolatedHeight(x / Size, z / Size) < WaterLevel - 0.1f || pathDistance < 1.55f ||
                    terrain.GetSteepness(x / Size, z / Size) > 34f)
                    continue;

                float moisture = Noise(x, z, 0.12f, 99f);
                if (streamDistance < 1.6f && random.NextDouble() < 0.50)
                    Spawn(stones[random.Next(stones.Length)], floor, terrain, random, x, z, 0.65f, 1.65f);
                else if (moisture > 0.47f && random.NextDouble() < 0.32)
                    Spawn(ferns[random.Next(ferns.Length)], floor, terrain, random, x, z, 0.75f, 1.35f);
                else if (moisture > 0.55f && random.NextDouble() < 0.15)
                    Spawn(shrubs[random.Next(shrubs.Length)], understory, terrain, random, x, z, 0.70f, 1.13f);
                else if (random.NextDouble() < 0.025)
                    Spawn(debris[random.Next(debris.Length)], floor, terrain, random, x, z, 0.75f, 1.3f);
                else if (moisture > 0.36f)
                    Spawn(grass[random.Next(grass.Length)], floor, terrain, random, x, z, 0.55f, 0.96f);
            }
            PlaceUnderstory(terrain, understory, occupied, shrubs, ferns, grass);
        }

        private static void PlaceUnderstory(TerrainData terrain, Transform parent, List<Vector2> trunks,
            GameObject[] shrubs, GameObject[] ferns, GameObject[] grasses)
        {
            var random = new Random(11619);
            var patchCenters = new List<Vector2>();
            for (int i = 0; i < 160; i++)
            {
                float z = Range(random, 4f, Size - 4f);
                float side = random.Next(2) == 0 ? -1f : 1f;
                bool bankPatch = random.Next(3) == 0;
                float x = bankPatch
                    ? StreamX(z) + side * StreamWidth(z) * Range(random, 1.05f, 2.3f)
                    : TrailX(z) + side * Range(random, 3.2f, 15f);
                var center = new Vector2(x, z);
                if (patchCenters.Exists(other => (other - center).sqrMagnitude < 9f) ||
                    !CanPlant(terrain, trunks, center))
                    continue;

                patchCenters.Add(center);
                GameObject[] foliage = bankPatch ? grasses : ferns;
                if (!bankPatch && random.NextDouble() < 0.4)
                    Spawn(shrubs[random.Next(shrubs.Length)], parent, terrain, random, x, z, 0.84f, 1.24f);

                for (int plant = 0; plant < 12; plant++)
                {
                    float angle = Range(random, 0f, 2f * Mathf.PI);
                    float distance = Mathf.Sqrt(Range(random, 0.04f, 1f)) * 2.5f;
                    var point = center + distance * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    if (CanPlant(terrain, trunks, point))
                        Spawn(foliage[random.Next(foliage.Length)], parent, terrain, random,
                            point.x, point.y, 0.9f, 1.55f);
                }
            }
        }

        private static bool CanPlant(TerrainData terrain, List<Vector2> trunks, Vector2 point)
        {
            float u = point.x / Size;
            float v = point.y / Size;
            return Mathf.Abs(point.x - TrailX(point.y)) >= 1.8f &&
                terrain.GetInterpolatedHeight(u, v) >= WaterLevel + 0.07f &&
                terrain.GetSteepness(u, v) < 31f &&
                !trunks.Exists(trunk => (trunk - point).sqrMagnitude < 0.56f);
        }

        private static GameObject[] LoadPrefabs(params string[] paths)
        {
            return Array.ConvertAll(paths, path => Load<GameObject>(Prefabs + path + ".prefab"));
        }

        private static GameObject[] LoadVariants(string asset)
        {
            var source = Load<GameObject>($"Assets/ThirdParty/PolyHaven/Benchmark/{asset}/{asset}.gltf");
            var variants = new List<GameObject>();
            foreach (Transform child in source.transform)
                if (child.GetComponentInChildren<MeshRenderer>() != null)
                    variants.Add(child.gameObject);
            return variants.Count == 0 ? new[] { source } : variants.ToArray();
        }

        private static float Range(Random random, float min, float max)
        {
            return Mathf.Lerp(min, max, (float)random.NextDouble());
        }

        private static GameObject Spawn(GameObject source, Transform parent, TerrainData terrain, Random random,
            float x, float z, float minScale, float maxScale, float heightOffset = 0f)
        {
            GameObject instance;
            if (PrefabUtility.IsPartOfPrefabAsset(source) && source.transform.parent == null)
                instance = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            else
                instance = UnityEngine.Object.Instantiate(source, parent);
            instance.name = source.name;
            instance.transform.SetPositionAndRotation(
                new Vector3(x, terrain.GetInterpolatedHeight(x / terrain.size.x, z / terrain.size.z) + heightOffset, z),
                Quaternion.Euler(0f, Range(random, 0f, 360f), 0f));
            instance.transform.localScale *= Range(random, minScale, maxScale);
            return instance;
        }

        private static Camera CreateLightingAndCamera(TerrainData terrain)
        {
            var sun = new GameObject("Late morning sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.84f);
            sun.intensity = 1.32f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(37f, -31f, 0);
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.54f, 0.61f);
            RenderSettings.ambientEquatorColor = new Color(0.31f, 0.35f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.17f, 0.13f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.60f, 0.67f, 0.68f);
            RenderSettings.fogDensity = 0.010f;

            var camera = new GameObject("Explorer Camera") { tag = "MainCamera" };
            camera.AddComponent<AudioListener>();
            var view = camera.AddComponent<Camera>();
            view.nearClipPlane = 0.14f;
            view.farClipPlane = 190f;
            view.fieldOfView = 57f;
            SetView(view, terrain, TrailX(19), 13f, 1.7f, TrailX(29), 32f);
            return view;
        }

        private static void ApplyOvercastLighting(string folder)
        {
            Shader panoramic = Shader.Find("Skybox/Panoramic");
            if (panoramic == null)
                throw new InvalidOperationException("The panoramic sky shader is unavailable.");
            var sky = new Material(panoramic);
            sky.SetTexture("_MainTex", Load<Texture2D>("Assets/Echoverse/Art/External/HDRI/kloofendal_overcast_puresky_2k.exr"));
            sky.SetFloat("_Exposure", 0.92f);
            AssetDatabase.CreateAsset(sky, folder + "/OvercastPanorama.mat");
            RenderSettings.skybox = sky;

            Light sun = RenderSettings.sun;
            sun.name = "Diffuse overcast daylight";
            sun.intensity = 0.43f;
            sun.shadowStrength = 0.32f;
            sun.color = new Color(0.84f, 0.89f, 0.97f);
            RenderSettings.ambientSkyColor = new Color(0.54f, 0.58f, 0.64f);
            RenderSettings.ambientEquatorColor = new Color(0.37f, 0.42f, 0.48f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.21f, 0.21f);
            RenderSettings.fogColor = new Color(0.58f, 0.63f, 0.68f);
            RenderSettings.fogDensity = 0.013f;
        }

        private static GameObject PlaceCharacterCandidate(TerrainData terrain, Camera camera, string folder)
        {
            GameObject candidate = CreateHikerVisual(folder);
            float x = TrailX(23f);
            candidate.transform.position = new Vector3(x, terrain.GetInterpolatedHeight(x / Size, 23f / Size), 23f);
            candidate.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
            AnimationClip walk = LoadHikerClip("walk");
            walk.SampleAnimation(candidate, walk.length * 0.28f);

            Vector3 subject = candidate.transform.position;
            camera.transform.position = subject + new Vector3(0.25f, 1.23f, -3.25f);
            camera.transform.LookAt(subject + Vector3.up * 0.94f);
            return candidate;
        }

        private static GameObject CreateHikerVisual(string folder)
        {
            GameObject model = Load<GameObject>(HikerModelPath);
            var candidate = (GameObject)PrefabUtility.InstantiatePrefab(model);
            candidate.name = "Hiker candidate";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
                throw new InvalidOperationException("URP Lit is required for the hiker material study.");
            var materials = new Dictionary<Material, Material>();
            foreach (Renderer renderer in candidate.GetComponentsInChildren<Renderer>())
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    Material source = slots[i];
                    if (source == null || !source.HasProperty("baseColorTexture"))
                        continue;
                    if (!materials.TryGetValue(source, out Material cloth))
                    {
                        cloth = new Material(litShader) { name = source.name + " Outdoor matte study" };
                        cloth.SetTexture("_BaseMap", source.GetTexture("baseColorTexture"));
                        cloth.SetColor("_BaseColor", source.GetColor("baseColorFactor"));
                        cloth.SetFloat("_Metallic", 0f);
                        cloth.SetFloat("_Smoothness", 0.24f);
                        if (source.HasProperty("normalTexture") && source.GetTexture("normalTexture") is Texture normalMap)
                        {
                            cloth.SetTexture("_BumpMap", normalMap);
                            cloth.SetFloat("_BumpScale", source.GetFloat("normalTexture_scale"));
                            cloth.EnableKeyword("_NORMALMAP");
                        }
                        AssetDatabase.CreateAsset(cloth, folder + $"/HikerMatte{materials.Count}.mat");
                        materials.Add(source, cloth);
                    }
                    slots[i] = cloth;
                }
                renderer.sharedMaterials = slots;
            }
            return candidate;
        }

        private static void AttachHiker(PlayerCharacterController player, string folder)
        {
            GameObject hiker = CreateHikerVisual(folder);
            hiker.transform.SetParent(player.transform, false);
            // The imported mesh faces its local -Z while exploration moves along +Z.
            hiker.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            player.visualRoot.gameObject.SetActive(false);
            player.visualRoot = hiker.transform;

            var controller = AnimatorController.CreateAnimatorControllerAtPath(folder + "/HikerTraversal.controller");
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Mounted", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            var layer = controller.layers[0].stateMachine;
            var state = layer.AddState("Locomotion");
            layer.defaultState = state;
            var tree = new BlendTree { name = "Walk and run", blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, controller);
            float walkThreshold = player.walkSpeed / player.sprintSpeed;
            tree.AddChild(CreateLoopingHikerClip("walk", folder), walkThreshold);
            tree.AddChild(CreateLoopingHikerClip("run", folder), 1f);
            ChildMotion[] motions = tree.children;
            motions[0].timeScale = 1f / walkThreshold;
            tree.children = motions;
            state.motion = tree;
            state.speedParameter = "Speed";
            state.speedParameterActive = true;
            if (hiker.TryGetComponent(out Animation legacyAnimation))
                legacyAnimation.enabled = false;
            player.animator = hiker.GetComponent<Animator>() ?? hiker.AddComponent<Animator>();
            player.animator.runtimeAnimatorController = controller;
            player.animator.applyRootMotion = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(player);
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.animator);
        }

        private static AnimationClip CreateLoopingHikerClip(string name, string folder)
        {
            AnimationClip clip = UnityEngine.Object.Instantiate(LoadHikerClip(name));
            clip.name = name;
            clip.legacy = false;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, $"{folder}/Hiker_{name}.anim");
            return clip;
        }

        private static AnimationClip LoadHikerClip(string name)
        {
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(HikerModelPath))
                if (asset is AnimationClip clip && string.Equals(clip.name, name, StringComparison.OrdinalIgnoreCase))
                    return clip;
            throw new InvalidOperationException($"Missing hiker animation clip: {name}");
        }

        private static PlayerCharacterController CreateExploration(TerrainData terrain, Camera camera, bool mountain = false)
        {
            var group = new GameObject("Legacy exploration rigs").transform;
            var random = new Random(91);
            Vector2 start = mountain ? ForestBenchmarkTraversal.CurvedMountainTrailPoint(0) : new Vector2(TrailX(18), 18);
            Vector2 horseStart = mountain ? start + new Vector2(1.5f, 0f) : new Vector2(TrailX(21) + 0.8f, 21);
            var player = SpawnTraveler("Player_Explorer", start).GetComponent<PlayerCharacterController>();
            var horse = SpawnTraveler("Horse_Rideable", horseStart).GetComponent<HorseController>();
            var surface = group.gameObject.AddComponent<ExplorationSurface>();
            surface.terrain = Terrain.activeTerrain;
            surface.waterHeight = WaterLevel;
            player.explorationSurface = surface;
            horse.explorationSurface = surface;
            horse.alignFrontHooves = mountain;
            PrefabUtility.RecordPrefabInstancePropertyModifications(horse);
            player.transform.rotation = Quaternion.identity;
            horse.transform.rotation = Quaternion.Euler(0, mountain ? 90f : 30f, 0);
            horse.GetComponent<HorseMountSystem>().player = player;
            group.gameObject.AddComponent<ExperienceModeManager>();
            var follow = camera.gameObject.AddComponent<UnifiedCameraSystem>();
            follow.player = player;
            follow.horse = horse;
            return player;

            GameObject SpawnTraveler(string prefab, Vector2 position)
            {
                if (!mountain)
                    return Spawn(Load<GameObject>(Prefabs + "Characters/" + prefab + ".prefab"), group,
                        terrain, random, position.x, position.y, 1f, 1f);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(
                    Load<GameObject>(Prefabs + "Characters/" + prefab + ".prefab"), group);
                float height = terrain.GetInterpolatedHeight(position.x / terrain.size.x, position.y / terrain.size.z);
                instance.transform.position = new Vector3(position.x, height, position.y);
                return instance;
            }
        }

        private static void SetView(Camera view, TerrainData terrain, float x, float z, float height, float targetX, float targetZ)
        {
            float y = terrain.GetInterpolatedHeight(x / Size, z / Size);
            float targetY = terrain.GetInterpolatedHeight(targetX / Size, targetZ / Size);
            view.transform.position = new Vector3(x, y + height, z);
            view.transform.LookAt(new Vector3(targetX, targetY + 1.45f, targetZ));
        }

        private static void CaptureViews(TerrainData terrain, Camera camera, bool mountain = false, GameObject character = null,
            bool lake = false, string singleViewName = "LakeLanding")
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Benchmark captures require a graphics device.");

            string output = Path.Combine("Screenshots", "ProfessionalWorld", "02_ArtBenchmark",
                DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(output);
            RenderTexture previous = RenderTexture.active;
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var capture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            try
            {
                if (lake)
                {
                    Write(singleViewName);
                    return;
                }
                if (character != null)
                {
                    Write("HikerFullBody");
                    Vector3 subject = character.transform.position;
                    camera.transform.position = subject + new Vector3(0.43f, 1.60f, -1.04f);
                    camera.transform.LookAt(subject + Vector3.up * 1.53f);
                    Write("HikerFaceAndClothing");
                    camera.transform.position = subject + character.transform.right * 3.15f + Vector3.up * 1.04f;
                    camera.transform.LookAt(subject + Vector3.up * 0.94f);
                    CaptureCycle("walk");
                    CaptureCycle("run");
                    return;
                }
                if (mountain)
                {
                    Write("RidgeFromValley");
                    SetMountainView(camera, terrain, new Vector2(0.72f, 0.17f), new Vector2(0.25f, 0.67f), 135f);
                    Write("ValleyAndRidges");
                    Vector2 trail = ForestBenchmarkTraversal.CurvedMountainTrailPoint(4) / terrain.size.x;
                    Vector2 ahead = ForestBenchmarkTraversal.CurvedMountainTrailPoint(6) / terrain.size.x;
                    SetMountainView(camera, terrain, trail, ahead, 2.3f);
                    Write("MountainTrail");
                    Vector2 verge = trail + new Vector2(-2f, 5f) / terrain.size.x;
                    SetMountainView(camera, terrain, verge, trail, 4.5f);
                    Write("MountainTrailSurface");
                    return;
                }
                SetView(camera, terrain, TrailX(14), 14, 1.67f, TrailX(29), 29);
                Write("Trailhead");
                SetView(camera, terrain, TrailX(51), 51, 1.67f, TrailX(72), 72);
                Write("WoodlandTrail");
                SetView(camera, terrain, StreamX(48) + 5.4f, 48, 1.55f, StreamX(56), 56);
                Write("CreekBank");
                SetView(camera, terrain, TrailX(93) - 3f, 93, 1.55f, StreamX(111) + 2f, 111);
                Write("ForestEdge");
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(capture);
            }

            void Write(string name)
            {
                camera.Render();
                RenderTexture.active = target;
                capture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                capture.Apply(false);
                File.WriteAllBytes(Path.Combine(output, name + ".png"), capture.EncodeToPNG());
            }

            void CaptureCycle(string name)
            {
                AnimationClip clip = LoadHikerClip(name);
                const int samplesPerSecond = 30;
                int intervals = Mathf.CeilToInt(clip.length * samplesPerSecond);
                Directory.CreateDirectory(Path.Combine(output, name));
                var missing = new SortedSet<string>();
                var joints = new Dictionary<string, Transform>();
                foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                {
                    if (binding.type != typeof(Transform))
                        continue;
                    Transform joint = string.IsNullOrEmpty(binding.path)
                        ? character.transform
                        : character.transform.Find(binding.path);
                    if (joint == null)
                        missing.Add(binding.path);
                    else
                        joints[binding.path] = joint;
                }
                var firstRotation = new Dictionary<string, Quaternion>();
                var maxRotation = new Dictionary<string, float>();
                for (int i = 0; i <= intervals; i++)
                {
                    clip.SampleAnimation(character, clip.length * i / intervals);
                    foreach (var entry in joints)
                    {
                        Quaternion rotation = entry.Value.localRotation;
                        if (i == 0)
                            firstRotation[entry.Key] = rotation;
                        float angle = Quaternion.Angle(firstRotation[entry.Key], rotation);
                        maxRotation[entry.Key] = maxRotation.TryGetValue(entry.Key, out float previousAngle)
                            ? Mathf.Max(previousAngle, angle)
                            : angle;
                    }
                    Write(Path.Combine(name, $"Frame_{i:D3}"));
                }
                var report = new List<string> { "Binding path | Max local rotation from first sample (degrees)" };
                foreach (var path in new SortedSet<string>(joints.Keys))
                    report.Add(FormattableString.Invariant($"{path} | {maxRotation[path]:F3}"));
                foreach (string path in missing)
                    report.Add($"{path} | MISSING");
                File.WriteAllLines(Path.Combine(output, name, "JointBindings.txt"), report);
            }
        }

        private static T Load<T>(string path) where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
                throw new FileNotFoundException($"Required benchmark asset is unavailable: {path}", path);
            return asset;
        }
    }
}
