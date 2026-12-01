using System.IO;
using Echoverse.Audio;
using Echoverse.Core;
using Echoverse.Environment;
using Echoverse.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Echoverse.EditorTools
{
    public static class EchoverseSceneBuilder
    {
        private const string RootPath = "Assets/Echoverse";
        private const string MeshesPath = RootPath + "/Meshes";
        private const string MaterialsPath = RootPath + "/Materials";
        private const string ConfigPath = RootPath + "/Config/EchoverseConfig.asset";
        private const string ScenePath = RootPath + "/Scenes/Echoverse.unity";

        public static string BuildEnvironmentScene()
        {
            EnsureFolders();
            ConfigureSvgIcons();

            // 1. Simulation Config Asset
            var simConfig = AssetDatabase.LoadAssetAtPath<EchoverseSimulationConfig>(ConfigPath);
            if (simConfig == null)
            {
                simConfig = EchoverseSimulationConfig.CreateRuntimeDefault();
                AssetDatabase.CreateAsset(simConfig, ConfigPath);
            }
            else
            {
                simConfig.EnsureDefaults();
                EditorUtility.SetDirty(simConfig);
            }

            // 2. Generate & save procedural textures, meshes & control textures
            var texSet = EchoverseTextureGenerator.GenerateAll(RootPath + "/Textures");

            var landscapeMesh = SaveMeshAsset(EchoverseMeshFactory.BuildLandscapeMesh(256), MeshesPath + "/LandscapeMesh.asset");
            EchoverseMeshFactory.BuildTerrainControlTextures(512, out var controlTexRaw, out var zoneTexRaw);
            var controlTex = SaveLinearPngTexture(controlTexRaw, MeshesPath + "/TerrainControlTex.png");
            var zoneTex = SaveLinearPngTexture(zoneTexRaw, MeshesPath + "/TerrainZoneTex.png");

            var riverMesh = SaveMeshAsset(EchoverseMeshFactory.BuildRiverWaterMesh(), MeshesPath + "/RiverWaterMesh.asset");
            var channelMesh = SaveMeshAsset(EchoverseMeshFactory.BuildChannelWaterMesh(), MeshesPath + "/ChannelWaterMesh.asset");
            var roadFloodMesh = SaveMeshAsset(EchoverseMeshFactory.BuildRoadFloodWaterMesh(), MeshesPath + "/RoadFloodWaterMesh.asset");

            EchoverseMeshFactory.BuildPineTreeMeshes(out var pineTrunkRaw, out var pineCanopyRaw);
            var pineTrunkMesh = SaveMeshAsset(pineTrunkRaw, MeshesPath + "/PineTrunkMesh.asset");
            var pineCanopyMesh = SaveMeshAsset(pineCanopyRaw, MeshesPath + "/PineCanopyMesh.asset");

            EchoverseMeshFactory.BuildDeciduousTreeMeshes(out var decTrunkRaw, out var decCanopyRaw);
            var decTrunkMesh = SaveMeshAsset(decTrunkRaw, MeshesPath + "/DeciduousTrunkMesh.asset");
            var decCanopyMesh = SaveMeshAsset(decCanopyRaw, MeshesPath + "/DeciduousCanopyMesh.asset");

            EchoverseMeshFactory.BuildAlderTreeMeshes(out var alderTrunkRaw, out var alderCanopyRaw);
            var alderTrunkMesh = SaveMeshAsset(alderTrunkRaw, MeshesPath + "/AlderTrunkMesh.asset");
            var alderCanopyMesh = SaveMeshAsset(alderCanopyRaw, MeshesPath + "/AlderCanopyMesh.asset");

            var bushAMesh = SaveMeshAsset(EchoverseMeshFactory.BuildBushMesh(401), MeshesPath + "/BushAMesh.asset");
            var bushBMesh = SaveMeshAsset(EchoverseMeshFactory.BuildBushMesh(509), MeshesPath + "/BushBMesh.asset");
            var beveledPlankMesh = SaveMeshAsset(EchoverseMeshFactory.BuildBeveledPlankMesh(), MeshesPath + "/BeveledPlankMesh.asset");

            var rockAMesh = SaveMeshAsset(EchoverseMeshFactory.BuildRockMesh(11, new Vector3(1.25f, 0.72f, 1.05f)), MeshesPath + "/RockA.asset");
            var rockBMesh = SaveMeshAsset(EchoverseMeshFactory.BuildRockMesh(23, new Vector3(0.95f, 0.60f, 1.15f)), MeshesPath + "/RockB.asset");
            var rockCMesh = SaveMeshAsset(EchoverseMeshFactory.BuildRockMesh(47, new Vector3(0.68f, 0.45f, 0.75f)), MeshesPath + "/RockC.asset");

            var grassMesh = SaveMeshAsset(EchoverseMeshFactory.BuildGrassClusterMesh(9, 0.48f, 0.068f), MeshesPath + "/GrassClusterMesh.asset");
            var reedMesh = SaveMeshAsset(EchoverseMeshFactory.BuildGrassClusterMesh(11, 0.96f, 0.052f), MeshesPath + "/ReedClusterMesh.asset");
            var debrisMesh = SaveMeshAsset(EchoverseMeshFactory.BuildDebrisLogMesh(), MeshesPath + "/DebrisLogMesh.asset");

            // 3. Create / update Materials
            var litShader = Shader.Find("Universal Render Pipeline/Lit");
            var terrainMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseTerrainMat.mat", Shader.Find("Echoverse/DynamicTerrain"));
            terrainMat.SetTexture("_ControlTex", controlTex);
            terrainMat.SetTexture("_ZoneTex", zoneTex);
            terrainMat.SetTexture("_SoilAlbedoTex", texSet.SoilDetailAlbedo);
            terrainMat.SetTexture("_SoilNormalTex", texSet.SoilDetailNormal);
            terrainMat.SetTexture("_RoadAlbedoTex", texSet.RoadGravelAlbedo);
            terrainMat.SetTexture("_RoadNormalTex", texSet.RoadGravelNormal);
            terrainMat.SetTexture("_RockNormalTex", texSet.RockDetailNormal);
            terrainMat.SetColor("_DryGrassColor", new Color(0.43f, 0.56f, 0.23f, 1f));
            terrainMat.SetColor("_WarmGrassColor", new Color(0.55f, 0.60f, 0.27f, 1f));
            terrainMat.SetColor("_DryRoadColor", new Color(0.78f, 0.63f, 0.43f, 1f));
            terrainMat.SetColor("_GravelColor", new Color(0.58f, 0.54f, 0.46f, 1f));
            terrainMat.SetFloat("_DetailScale", 0.28f);
            terrainMat.SetFloat("_NormalStrength", 1.10f);
            EditorUtility.SetDirty(terrainMat);

            var riverMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseRiverMat.mat", Shader.Find("Echoverse/DynamicWater"));
            riverMat.SetTexture("_WaterNormalTex", texSet.WaterRipplesNormal);
            riverMat.SetColor("_ShallowColor", new Color(0.15f, 0.48f, 0.57f, 0.56f));
            riverMat.SetColor("_DeepColor", new Color(0.05f, 0.22f, 0.34f, 0.92f));
            riverMat.SetVector("_FlowDirection", new Vector4(1.0f, 0f, -0.15f, 0f));
            riverMat.SetFloat("_FlowSpeed", 0.72f);
            riverMat.SetFloat("_DepthAbsorption", 1.55f);
            riverMat.SetFloat("_EdgeFadeDepth", 0.18f);
            riverMat.SetFloat("_FoamDepth", 0.22f);
            riverMat.SetFloat("_WaveScale", 0.16f);
            riverMat.SetFloat("_WaveAmplitude", 0.022f);
            riverMat.SetFloat("_NormalStrength", 0.62f);
            EditorUtility.SetDirty(riverMat);

            var channelMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseChannelMat.mat", Shader.Find("Echoverse/DynamicWater"));
            channelMat.SetTexture("_WaterNormalTex", texSet.WaterRipplesNormal);
            channelMat.SetColor("_ShallowColor", new Color(0.19f, 0.49f, 0.55f, 0.54f));
            channelMat.SetColor("_DeepColor", new Color(0.08f, 0.26f, 0.36f, 0.88f));
            channelMat.SetVector("_FlowDirection", new Vector4(0.32f, 0f, -0.95f, 0f));
            channelMat.SetFloat("_FlowSpeed", 0.95f);
            channelMat.SetFloat("_DepthAbsorption", 1.75f);
            channelMat.SetFloat("_EdgeFadeDepth", 0.15f);
            channelMat.SetFloat("_FoamDepth", 0.18f);
            channelMat.SetFloat("_WaveScale", 0.24f);
            channelMat.SetFloat("_WaveAmplitude", 0.012f);
            channelMat.SetFloat("_NormalStrength", 0.70f);
            EditorUtility.SetDirty(channelMat);

            var floodMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseFloodMat.mat", Shader.Find("Echoverse/DynamicWater"));
            floodMat.SetTexture("_WaterNormalTex", texSet.WaterRipplesNormal);
            floodMat.SetColor("_ShallowColor", new Color(0.24f, 0.34f, 0.34f, 0.52f));
            floodMat.SetColor("_DeepColor", new Color(0.14f, 0.23f, 0.27f, 0.86f));
            floodMat.SetColor("_SiltColor", new Color(0.27f, 0.22f, 0.15f, 0.88f));
            floodMat.SetVector("_FlowDirection", new Vector4(0.6f, 0f, -0.4f, 0f));
            floodMat.SetFloat("_FlowSpeed", 0.26f);
            floodMat.SetFloat("_DepthAbsorption", 2.4f);
            floodMat.SetFloat("_EdgeFadeDepth", 0.24f);
            floodMat.SetFloat("_FoamDepth", 0.09f);
            floodMat.SetFloat("_WaveScale", 0.28f);
            floodMat.SetFloat("_WaveAmplitude", 0.006f);
            floodMat.SetFloat("_NormalStrength", 0.45f);
            EditorUtility.SetDirty(floodMat);

            var barkMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseBarkMat.mat", litShader);
            SetLitProps(barkMat, new Color(0.32f, 0.23f, 0.16f, 1f), 0.14f);
            if (barkMat.HasProperty("_BumpMap")) { barkMat.SetTexture("_BumpMap", texSet.BarkDetailNormal); barkMat.SetFloat("_BumpScale", 1.15f); barkMat.EnableKeyword("_NORMALMAP"); }
            barkMat.enableInstancing = true;
            EditorUtility.SetDirty(barkMat);

            var pineFoliageMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoversePineFoliageMat.mat", Shader.Find("Echoverse/Foliage"));
            pineFoliageMat.SetColor("_BaseColor", new Color(0.11f, 0.26f, 0.15f, 1f));
            pineFoliageMat.SetColor("_TipColor", new Color(0.22f, 0.42f, 0.21f, 1f));
            pineFoliageMat.SetFloat("_SwayAmplitude", 0.08f);
            pineFoliageMat.SetFloat("_ZoneIndex", 0f);
            pineFoliageMat.enableInstancing = true;
            EditorUtility.SetDirty(pineFoliageMat);

            var decFoliageMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseDeciduousFoliageMat.mat", Shader.Find("Echoverse/Foliage"));
            decFoliageMat.SetColor("_BaseColor", new Color(0.17f, 0.36f, 0.16f, 1f));
            decFoliageMat.SetColor("_TipColor", new Color(0.38f, 0.57f, 0.24f, 1f));
            decFoliageMat.SetFloat("_SwayAmplitude", 0.11f);
            decFoliageMat.SetFloat("_ZoneIndex", 1f);
            decFoliageMat.enableInstancing = true;
            EditorUtility.SetDirty(decFoliageMat);

            var alderFoliageMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseAlderFoliageMat.mat", Shader.Find("Echoverse/Foliage"));
            alderFoliageMat.SetColor("_BaseColor", new Color(0.20f, 0.41f, 0.19f, 1f));
            alderFoliageMat.SetColor("_TipColor", new Color(0.46f, 0.62f, 0.27f, 1f));
            alderFoliageMat.SetFloat("_SwayAmplitude", 0.14f);
            alderFoliageMat.SetFloat("_SwayFrequency", 1.95f);
            alderFoliageMat.SetFloat("_ZoneIndex", 1f);
            alderFoliageMat.enableInstancing = true;
            EditorUtility.SetDirty(alderFoliageMat);

            var bushMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseBushMat.mat", Shader.Find("Echoverse/Foliage"));
            bushMat.SetColor("_BaseColor", new Color(0.15f, 0.31f, 0.14f, 1f));
            bushMat.SetColor("_TipColor", new Color(0.34f, 0.49f, 0.22f, 1f));
            bushMat.SetFloat("_SwayAmplitude", 0.09f);
            bushMat.SetFloat("_SwayFrequency", 2.1f);
            bushMat.SetFloat("_ZoneIndex", 1f);
            bushMat.enableInstancing = true;
            EditorUtility.SetDirty(bushMat);

            var grassMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseGrassMat.mat", Shader.Find("Echoverse/Foliage"));
            grassMat.SetColor("_BaseColor", new Color(0.22f, 0.35f, 0.15f, 1f));
            grassMat.SetColor("_TipColor", new Color(0.48f, 0.58f, 0.27f, 1f));
            grassMat.SetFloat("_SwayAmplitude", 0.16f);
            grassMat.SetFloat("_SwayFrequency", 2.2f);
            grassMat.SetFloat("_ZoneIndex", 1f);
            grassMat.enableInstancing = true;
            EditorUtility.SetDirty(grassMat);

            var reedMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseReedMat.mat", Shader.Find("Echoverse/Foliage"));
            reedMat.SetColor("_BaseColor", new Color(0.20f, 0.33f, 0.16f, 1f));
            reedMat.SetColor("_TipColor", new Color(0.54f, 0.52f, 0.28f, 1f));
            reedMat.SetFloat("_SwayAmplitude", 0.18f);
            reedMat.SetFloat("_SwayFrequency", 1.9f);
            reedMat.SetFloat("_ZoneIndex", 4f);
            reedMat.enableInstancing = true;
            EditorUtility.SetDirty(reedMat);

            var rockMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseRockMat.mat", litShader);
            SetLitProps(rockMat, new Color(0.48f, 0.46f, 0.43f, 1f), 0.18f);
            if (rockMat.HasProperty("_BumpMap")) { rockMat.SetTexture("_BumpMap", texSet.RockDetailNormal); rockMat.SetFloat("_BumpScale", 1.35f); rockMat.EnableKeyword("_NORMALMAP"); }
            rockMat.enableInstancing = true;
            EditorUtility.SetDirty(rockMat);

            var woodBridgeMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseBridgeWoodMat.mat", litShader);
            SetLitProps(woodBridgeMat, new Color(0.88f, 0.84f, 0.78f, 1f), 0.18f);
            if (woodBridgeMat.HasProperty("_BaseMap")) woodBridgeMat.SetTexture("_BaseMap", texSet.WoodPlankAlbedo);
            if (woodBridgeMat.HasProperty("_BumpMap")) { woodBridgeMat.SetTexture("_BumpMap", texSet.WoodPlankNormal); woodBridgeMat.SetFloat("_BumpScale", 1.1f); woodBridgeMat.EnableKeyword("_NORMALMAP"); }
            woodBridgeMat.enableInstancing = true;
            EditorUtility.SetDirty(woodBridgeMat);

            var skyMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseSkyMat.mat", Shader.Find("Echoverse/Sky"));
            EditorUtility.SetDirty(skyMat);

            var zoneHighlightMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseZoneHighlightMat.mat", Shader.Find("Sprites/Default"));
            zoneHighlightMat.color = new Color(0.30f, 0.85f, 0.96f, 0.65f);
            EditorUtility.SetDirty(zoneHighlightMat);

            var rainMat = CreateOrUpdateMaterial(MaterialsPath + "/EchoverseRainMat.mat", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            if (rainMat.HasProperty("_BaseColor")) rainMat.SetColor("_BaseColor", new Color(0.82f, 0.90f, 0.98f, 0.30f));
            if (rainMat.HasProperty("_Surface")) rainMat.SetFloat("_Surface", 1f);
            if (rainMat.HasProperty("_Blend")) rainMat.SetFloat("_Blend", 0f);
            if (rainMat.HasProperty("_SrcBlend")) rainMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (rainMat.HasProperty("_DstBlend")) rainMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (rainMat.HasProperty("_ZWrite")) rainMat.SetFloat("_ZWrite", 0f);
            rainMat.SetOverrideTag("RenderType", "Transparent");
            rainMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            rainMat.DisableKeyword("_ALPHATEST_ON");
            rainMat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(rainMat);

            // 4. Volume Profile (ACES Tonemapping, Bloom, Vignette, Color Adjustments)
            var volumeProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(RootPath + "/Config/EchoverseVolumeProfile.asset");
            if (volumeProfile == null)
            {
                volumeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(volumeProfile, RootPath + "/Config/EchoverseVolumeProfile.asset");
            }
            ConfigureVolumeProfile(volumeProfile);

            // 5. Configure SVG Icon viewports before building scene
            ConfigureSvgIcons();

            // 6. Build clean scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = skyMat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0032f;
            RenderSettings.fogColor = new Color(0.75f, 0.84f, 0.91f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.80f, 0.94f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.60f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.29f, 0.24f);

            // Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 46f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 240f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var camCtrl = camGo.AddComponent<EchoverseCameraController>();
            camCtrl.ResetToDefault(immediate: true);

            // Directional Light (warm key light angled across valley slopes toward camera view)
            var lightGo = new GameObject("Directional Light");
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = new Color(1.0f, 0.95f, 0.85f);
            dirLight.intensity = 1.52f;
            dirLight.shadows = LightShadows.Soft;
            lightGo.AddComponent<UniversalAdditionalLightData>();
            lightGo.transform.rotation = Quaternion.Euler(36f, 142f, 0f);

            // Global Post-Processing Volume
            var volumeGo = new GameObject("Global Volume");
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = volumeProfile;

            // Root World Controller
            var worldRoot = new GameObject("EchoverseWorld");
            var worldCtrl = worldRoot.AddComponent<EchoverseWorldController>();
            var matBinder = worldRoot.AddComponent<EnvironmentMaterialBinder>();
            var waterPresenter = worldRoot.AddComponent<WaterLevelPresenter>();
            var weatherPresenter = worldRoot.AddComponent<WeatherEffectsController>();
            var micService = worldRoot.AddComponent<MicrophoneCaptureService>();
            var soundService = worldRoot.AddComponent<SoundscapePlayerService>();
            var weatherAudio = worldRoot.AddComponent<AudioSource>();
            weatherAudio.playOnAwake = false;

            // Landscape Terrain
            var terrainGo = CreateMeshObject("LandscapeTerrain", landscapeMesh, terrainMat, worldRoot.transform, addCollider: true);

            // Water Surfaces
            var waterGroup = new GameObject("WaterSurfaces");
            waterGroup.transform.SetParent(worldRoot.transform, false);
            var riverGo = CreateMeshObject("RiverWater", riverMesh, riverMat, waterGroup.transform, castShadows: false);
            var channelGo = CreateMeshObject("ChannelWater", channelMesh, channelMat, waterGroup.transform, castShadows: false);
            var roadFloodGo = CreateMeshObject("RoadFloodWater", roadFloodMesh, floodMat, waterGroup.transform, castShadows: false);

            // Culvert Bridge & Channel Obstruction Debris
            var culvertGroup = BuildCulvertBridge(worldRoot.transform, rockMat, woodBridgeMat, beveledPlankMesh);
            var debrisGroup = CreateMeshObject("ObstructionDebris", debrisMesh, barkMat, culvertGroup.transform);
            debrisGroup.transform.localPosition = new Vector3(3.8f, 1.05f, -3.3f);

            // Vegetation, Bushes & Rocks
            var envDetails = new GameObject("NaturalDetails");
            envDetails.transform.SetParent(worldRoot.transform, false);
            PopulateTreesAndRocks(
                envDetails.transform,
                pineTrunkMesh, pineCanopyMesh, barkMat, pineFoliageMat,
                decTrunkMesh, decCanopyMesh, decFoliageMat,
                alderTrunkMesh, alderCanopyMesh, alderFoliageMat,
                bushAMesh, bushBMesh, bushMat,
                rockAMesh, rockBMesh, rockCMesh, rockMat,
                grassMesh, grassMat, reedMesh, reedMat);

            // Rain & Ground Splash Particle Systems
            var rainGo = BuildRainParticles(worldRoot.transform, rainMat);
            var rainSplashGo = BuildRainSplashParticles(worldRoot.transform, rainMat);

            // Zone Highlight Ring
            var highlightGo = new GameObject("ZoneHighlightRing");
            highlightGo.transform.SetParent(worldRoot.transform, false);
            var lr = highlightGo.AddComponent<LineRenderer>();
            lr.sharedMaterial = zoneHighlightMat;
            var highlightComp = highlightGo.AddComponent<ZoneHighlightVisual>();

            // Wire Serialized References cleanly
            var wcSo = new SerializedObject(worldCtrl);
            wcSo.FindProperty("simulationConfig").objectReferenceValue = simConfig;
            wcSo.FindProperty("microphoneService").objectReferenceValue = micService;
            wcSo.FindProperty("soundscapeService").objectReferenceValue = soundService;
            wcSo.FindProperty("materialBinder").objectReferenceValue = matBinder;
            wcSo.FindProperty("waterPresenter").objectReferenceValue = waterPresenter;
            wcSo.FindProperty("weatherPresenter").objectReferenceValue = weatherPresenter;
            wcSo.FindProperty("cameraController").objectReferenceValue = camCtrl;
            wcSo.FindProperty("zoneHighlight").objectReferenceValue = highlightComp;
            wcSo.ApplyModifiedPropertiesWithoutUndo();

            var mbSo = new SerializedObject(matBinder);
            mbSo.FindProperty("terrainRenderer").objectReferenceValue = terrainGo.GetComponent<Renderer>();
            mbSo.ApplyModifiedPropertiesWithoutUndo();

            var wpSo = new SerializedObject(waterPresenter);
            wpSo.FindProperty("riverTransform").objectReferenceValue = riverGo.transform;
            wpSo.FindProperty("riverRenderer").objectReferenceValue = riverGo.GetComponent<Renderer>();
            wpSo.FindProperty("channelTransform").objectReferenceValue = channelGo.transform;
            wpSo.FindProperty("channelRenderer").objectReferenceValue = channelGo.GetComponent<Renderer>();
            wpSo.FindProperty("roadFloodTransform").objectReferenceValue = roadFloodGo.transform;
            wpSo.FindProperty("roadFloodRenderer").objectReferenceValue = roadFloodGo.GetComponent<Renderer>();
            wpSo.FindProperty("obstructionDebrisGroup").objectReferenceValue = debrisGroup.transform;
            wpSo.FindProperty("debrisClearedOffset").vector3Value = new Vector3(-3.8f, 0.65f, 2.5f);
            wpSo.FindProperty("debrisBlockedLocalPos").vector3Value = new Vector3(6.2f, 0.72f, -3.3f);
            wpSo.ApplyModifiedPropertiesWithoutUndo();

            var wxSo = new SerializedObject(weatherPresenter);
            wxSo.FindProperty("directionalLight").objectReferenceValue = dirLight;
            wxSo.FindProperty("rainParticles").objectReferenceValue = rainGo.GetComponent<ParticleSystem>();
            wxSo.FindProperty("rainSplashParticles").objectReferenceValue = rainSplashGo.GetComponent<ParticleSystem>();
            wxSo.FindProperty("weatherAudioSource").objectReferenceValue = weatherAudio;
            wxSo.ApplyModifiedPropertiesWithoutUndo();

            // EventSystem (InputSystemUIInputModule)
            var eventSysGo = new GameObject("EventSystem");
            eventSysGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSysGo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            // UI Toolkit HUD Document & Controller (loaded after NewScene so UnloadUnusedAssets doesn't drop UXML)
            AssetDatabase.ImportAsset(RootPath + "/UI/EchoverseHUD.uss", ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(RootPath + "/UI/EchoverseTheme.tss", ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(RootPath + "/UI/EchoverseHUD.uxml", ImportAssetOptions.ForceSynchronousImport);
            var themeSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(RootPath + "/UI/EchoverseTheme.tss");
            var uxmlAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(RootPath + "/UI/EchoverseHUD.uxml");
            if (uxmlAsset == null)
            {
                throw new System.Exception("Failed to load VisualTreeAsset at Assets/Echoverse/UI/EchoverseHUD.uxml");
            }
            var panelSettings = CreateOrUpdatePanelSettings(RootPath + "/UI/EchoversePanelSettings.asset", themeSheet);

            var hudGo = new GameObject("EchoverseHUD");
            var uiDoc = hudGo.AddComponent<UIDocument>();
            uiDoc.panelSettings = panelSettings;
            uiDoc.visualTreeAsset = uxmlAsset;
            var uiDocSo = new SerializedObject(uiDoc);
            uiDocSo.FindProperty("m_PanelSettings").objectReferenceValue = panelSettings;
            uiDocSo.FindProperty("sourceAsset").objectReferenceValue = uxmlAsset;
            uiDocSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(uiDoc);
            if (uiDoc.visualTreeAsset == null)
            {
                throw new System.Exception("UIDocument.visualTreeAsset remained null after assignment!");
            }

            var hudCtrl = hudGo.AddComponent<EchoverseHUDController>();
            var hudSo = new SerializedObject(hudCtrl);
            hudSo.FindProperty("worldController").objectReferenceValue = worldCtrl;
            hudSo.FindProperty("materialBinder").objectReferenceValue = matBinder;
            hudSo.FindProperty("zoneHighlight").objectReferenceValue = highlightComp;
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            var camSo = new SerializedObject(camCtrl);
            camSo.FindProperty("uiDocument").objectReferenceValue = uiDoc;
            camSo.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            return ScenePath;
        }

        private static GameObject BuildCulvertBridge(Transform parent, Material stoneMat, Material woodMat, Mesh plankMesh)
        {
            var bridge = new GameObject("CulvertBridge");
            bridge.transform.SetParent(parent, false);

            float cx = 6.5f;
            float cz = TerrainTopology.RoadCenterZ(cx);
            float roadY = TerrainTopology.SampleHeight(cx, cz);
            var rng = new System.Random(8841);

            // 3 longitudinal heavy timber support stringers under the deck
            float spanWidth = 5.0f;
            for (int s = -1; s <= 1; s++)
            {
                var stringer = CreateMeshObject($"CulvertStringer_{s + 1}", plankMesh, woodMat, bridge.transform);
                stringer.transform.position = new Vector3(cx, roadY - 0.04f, cz + s * 1.65f);
                stringer.transform.localScale = new Vector3(spanWidth + 0.45f, 0.20f, 0.24f);
            }

            // 12 beveled timber deck planks with subtle organic height/yaw jitter
            const int plankCount = 12;
            float plankW = (spanWidth - 0.16f) / plankCount;
            for (int i = 0; i < plankCount; i++)
            {
                float px = cx - spanWidth * 0.5f + plankW * (i + 0.5f) + 0.08f;
                float jitterY = (float)(rng.NextDouble() - 0.5) * 0.016f;
                float jitterYaw = (float)(rng.NextDouble() - 0.5) * 1.2f;
                var plank = CreateMeshObject($"CulvertPlank_{i + 1:00}", plankMesh, woodMat, bridge.transform);
                plank.transform.position = new Vector3(px, roadY + 0.11f + jitterY, cz);
                plank.transform.rotation = Quaternion.Euler(0f, jitterYaw, 0f);
                plank.transform.localScale = new Vector3(plankW * 0.90f, 0.11f, 4.85f);
            }

            // Side wheel curbs, 3 posts per side, top handrail & lower rail
            for (int side = -1; side <= 1; side += 2)
            {
                float zSide = cz + side * 2.34f;
                var curb = CreateMeshObject(side < 0 ? "CulvertCurb_South" : "CulvertCurb_North", plankMesh, woodMat, bridge.transform);
                curb.transform.position = new Vector3(cx, roadY + 0.23f, zSide);
                curb.transform.localScale = new Vector3(spanWidth + 0.25f, 0.14f, 0.20f);

                var topRail = CreateMeshObject(side < 0 ? "BridgeTopRail_South" : "BridgeTopRail_North", plankMesh, woodMat, bridge.transform);
                topRail.transform.position = new Vector3(cx, roadY + 0.96f, zSide);
                topRail.transform.localScale = new Vector3(spanWidth + 0.18f, 0.10f, 0.12f);

                var midRail = CreateMeshObject(side < 0 ? "BridgeMidRail_South" : "BridgeMidRail_North", plankMesh, woodMat, bridge.transform);
                midRail.transform.position = new Vector3(cx, roadY + 0.62f, zSide);
                midRail.transform.localScale = new Vector3(spanWidth + 0.05f, 0.08f, 0.09f);

                for (int p = -1; p <= 1; p++)
                {
                    var post = CreateMeshObject($"BridgePost_{side}_{p}", plankMesh, woodMat, bridge.transform);
                    post.transform.position = new Vector3(cx + p * 2.32f, roadY + 0.56f, zSide);
                    post.transform.localScale = new Vector3(0.18f, 0.98f, 0.18f);
                }
            }

            // Stepped stone masonry abutments & angled wing walls seating into the banks
            for (int side = -1; side <= 1; side += 2)
            {
                var wall = CreateMeshObject(side < 0 ? "CulvertAbutment_West" : "CulvertAbutment_East", plankMesh, stoneMat, bridge.transform);
                wall.transform.position = new Vector3(cx + side * 2.42f, roadY - 0.36f, cz);
                wall.transform.localScale = new Vector3(0.55f, 1.05f, 5.15f);

                for (int w = -1; w <= 1; w += 2)
                {
                    var wing = CreateMeshObject($"CulvertWing_{side}_{w}", plankMesh, stoneMat, bridge.transform);
                    wing.transform.position = new Vector3(cx + side * 2.88f, roadY - 0.34f, cz + w * 2.68f);
                    wing.transform.rotation = Quaternion.Euler(0f, side * w * 28f, 0f);
                    wing.transform.localScale = new Vector3(1.15f, 0.82f, 0.42f);
                }
            }

            return bridge;
        }

        private static void PopulateTreesAndRocks(
            Transform parent,
            Mesh pineTrunk, Mesh pineCanopy, Material barkMat, Material pineFoliageMat,
            Mesh decTrunk, Mesh decCanopy, Material decFoliageMat,
            Mesh alderTrunk, Mesh alderCanopy, Material alderFoliageMat,
            Mesh bushA, Mesh bushB, Material bushMat,
            Mesh rockA, Mesh rockB, Mesh rockC, Material rockMat,
            Mesh grassMesh, Material grassMat,
            Mesh reedMesh, Material reedMat)
        {
            var rng = new System.Random(2026);
            var treesRoot = new GameObject("Trees");
            treesRoot.transform.SetParent(parent, false);
            Vector2 bridgeCenter = new Vector2(6.5f, TerrainTopology.RoadCenterZ(6.5f));
            var placedTrees = new System.Collections.Generic.List<Vector2>();

            // 1. Multi-species woodland groves (Pine on highland ridge, Oak on slope, Alder near moist banks)
            int treeCount = 0;
            for (int attempt = 0; attempt < 620 && treeCount < 108; attempt++)
            {
                float wx = Mathf.Lerp(-46f, 46f, (float)rng.NextDouble());
                float wz = Mathf.Lerp(-26f, 42f, (float)rng.NextDouble());

                if (Vector2.Distance(new Vector2(wx, wz), bridgeCenter) < 5.4f) continue;
                if (TerrainTopology.GetRoadMask(wx, wz) > 0.03f) continue;
                if (TerrainTopology.GetRoadShoulderMask(wx, wz) > 0.20f) continue;
                if (TerrainTopology.GetChannelMask(wx, wz) > 0.05f) continue;
                if (TerrainTopology.GetRiverMask(wx, wz) > 0.06f) continue;
                if (wz < -7f && Mathf.Abs(wx - (-10f)) < 15f) continue; // Keep foreground vista unobstructed

                // Organic grove clumping via Perlin density pockets
                float groveDensity = Mathf.PerlinNoise(wx * 0.09f + 4.2f, wz * 0.09f + 13.7f);
                if (groveDensity < 0.28f && rng.NextDouble() > 0.25) continue;

                // Prevent trunks overlapping tightly
                bool tooClose = false;
                var candidate = new Vector2(wx, wz);
                for (int i = 0; i < placedTrees.Count; i++)
                {
                    if (Vector2.SqrMagnitude(placedTrees[i] - candidate) < 6.8f) { tooClose = true; break; }
                }
                if (tooClose) continue;

                bool onHill = wz > 12f;
                bool onSlope = wz >= -1.0f && wz <= 14f;
                float chDist = TerrainTopology.DistanceToChannel(wx, wz);
                float rivDist = Mathf.Abs(wz - TerrainTopology.RiverCenterZ(wx));
                bool nearWater = chDist < 6.5f || rivDist < 8.5f;

                if (!onHill && !onSlope && rng.NextDouble() > 0.28) continue;

                float wy = TerrainTopology.SampleHeight(wx, wz) - 0.10f;
                int species; // 0 = Pine, 1 = Oak/Deciduous, 2 = Slender Alder
                if (onHill)
                    species = rng.NextDouble() < 0.72 ? 0 : (rng.NextDouble() < 0.55 ? 1 : 2);
                else if (nearWater)
                    species = rng.NextDouble() < 0.55 ? 2 : (rng.NextDouble() < 0.65 ? 1 : 0);
                else
                    species = rng.NextDouble() < 0.45 ? 1 : (rng.NextDouble() < 0.55 ? 0 : 2);

                placedTrees.Add(candidate);
                var tree = new GameObject($"Tree_{++treeCount:000}");
                tree.transform.SetParent(treesRoot.transform, false);
                float baseScale = species == 0 ? 0.88f : (species == 1 ? 0.86f : 0.82f);
                float scale = baseScale + (float)rng.NextDouble() * 0.64f;
                tree.transform.position = new Vector3(wx, wy, wz);
                tree.transform.rotation = Quaternion.Euler(
                    (float)(rng.NextDouble() - 0.5) * 5.5f,
                    (float)rng.NextDouble() * 360f,
                    (float)(rng.NextDouble() - 0.5) * 5.5f);
                tree.transform.localScale = new Vector3(
                    scale * (0.92f + (float)rng.NextDouble() * 0.16f),
                    scale * (0.90f + (float)rng.NextDouble() * 0.24f),
                    scale * (0.92f + (float)rng.NextDouble() * 0.16f));

                Mesh trunk = species == 0 ? pineTrunk : (species == 1 ? decTrunk : alderTrunk);
                Mesh canopy = species == 0 ? pineCanopy : (species == 1 ? decCanopy : alderCanopy);
                Material canopyMat = species == 0 ? pineFoliageMat : (species == 1 ? decFoliageMat : alderFoliageMat);
                CreateMeshObject("Trunk", trunk, barkMat, tree.transform);
                CreateMeshObject("Canopy", canopy, canopyMat, tree.transform);
            }

            // 2. Woodland Bushes & Understory Shrubs
            var bushesRoot = new GameObject("Bushes");
            bushesRoot.transform.SetParent(parent, false);
            int bushCount = 0;
            for (int attempt = 0; attempt < 360 && bushCount < 72; attempt++)
            {
                float wx = Mathf.Lerp(-38f, 38f, (float)rng.NextDouble());
                float wz = Mathf.Lerp(-22f, 32f, (float)rng.NextDouble());
                if (Vector2.Distance(new Vector2(wx, wz), bridgeCenter) < 4.5f) continue;
                if (TerrainTopology.GetRoadMask(wx, wz) > 0.02f) continue;
                if (TerrainTopology.GetChannelMask(wx, wz) > 0.12f) continue;
                if (TerrainTopology.GetRiverMask(wx, wz) > 0.12f) continue;

                float wy = TerrainTopology.SampleHeight(wx, wz) - 0.08f;
                var bush = CreateMeshObject(
                    $"Bush_{++bushCount:00}",
                    (bushCount % 2 == 0) ? bushA : bushB,
                    bushMat,
                    bushesRoot.transform);
                float s = 0.65f + (float)rng.NextDouble() * 0.85f;
                bush.transform.position = new Vector3(wx, wy, wz);
                bush.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                bush.transform.localScale = new Vector3(s * 1.1f, s * 0.85f, s);
            }

            // 3. Sculpted rocks & cobblestones along channel banks, riverbanks, road verges & hill outcrops
            var rocksRoot = new GameObject("Rocks");
            rocksRoot.transform.SetParent(parent, false);
            Mesh[] rockMeshes = { rockA, rockB, rockC };
            int rockCount = 0;
            for (int attempt = 0; attempt < 460 && rockCount < 96; attempt++)
            {
                float wx = Mathf.Lerp(-40f, 40f, (float)rng.NextDouble());
                float wz = Mathf.Lerp(-24f, 34f, (float)rng.NextDouble());
                if (Vector2.Distance(new Vector2(wx, wz), bridgeCenter) < 4.4f) continue;
                if (TerrainTopology.GetRoadMask(wx, wz) > 0.02f) continue;

                float chDist = TerrainTopology.DistanceToChannel(wx, wz);
                float rivDist = Mathf.Abs(wz - TerrainTopology.RiverCenterZ(wx));
                bool nearWaterEdge = (chDist > 1.2f && chDist < 3.6f) || (rivDist > 3.2f && rivDist < 6.4f);
                bool onShoulder = TerrainTopology.GetRoadShoulderMask(wx, wz) > 0.35f;
                bool onRidge = wz > 14f && rng.NextDouble() < 0.45;
                if (!nearWaterEdge && !onRidge && !onShoulder && rng.NextDouble() > 0.12) continue;

                float wy = TerrainTopology.SampleHeight(wx, wz) - 0.14f;
                var rock = CreateMeshObject($"Rock_{++rockCount:00}", rockMeshes[rockCount % 3], rockMat, rocksRoot.transform);
                float s = onShoulder ? (0.18f + (float)rng.NextDouble() * 0.26f) : (0.35f + (float)rng.NextDouble() * 0.92f);
                rock.transform.position = new Vector3(wx, wy, wz);
                rock.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 25f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 25f);
                rock.transform.localScale = Vector3.one * s;
            }

            // 4. Grass clusters & riverside reeds
            var grassRoot = new GameObject("GrassAndReeds");
            grassRoot.transform.SetParent(parent, false);
            int grassCount = 0;
            for (int attempt = 0; attempt < 780 && grassCount < 320; attempt++)
            {
                float wx = Mathf.Lerp(-38f, 38f, (float)rng.NextDouble());
                float wz = Mathf.Lerp(-24f, 30f, (float)rng.NextDouble());
                if (Vector2.Distance(new Vector2(wx, wz), bridgeCenter) < 4.0f) continue;
                if (TerrainTopology.GetRoadMask(wx, wz) > 0.03f) continue;

                float rivDist = Mathf.Abs(wz - TerrainTopology.RiverCenterZ(wx));
                float chDist = TerrainTopology.DistanceToChannel(wx, wz);
                if (rivDist < 2.6f || chDist < 1.1f) continue;

                bool isReed = (rivDist < 5.6f || chDist < 2.6f);
                float wy = TerrainTopology.SampleHeight(wx, wz) - 0.03f;
                var tuft = CreateMeshObject(
                    isReed ? $"Reed_{++grassCount:000}" : $"Grass_{++grassCount:000}",
                    isReed ? reedMesh : grassMesh,
                    isReed ? reedMat : grassMat,
                    grassRoot.transform,
                    castShadows: false);
                float s = (isReed ? 0.90f : 0.80f) + (float)rng.NextDouble() * 0.65f;
                tuft.transform.position = new Vector3(wx, wy, wz);
                tuft.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                tuft.transform.localScale = Vector3.one * s;
            }
        }

        private static GameObject BuildRainParticles(Transform parent, Material rainMat)
        {
            var go = new GameObject("RainParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 22f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 1.25f;
            main.startSpeed = 26f;
            main.startSize = 0.024f;
            main.maxParticles = 3000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.25f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(64f, 2f, 64f);
            shape.rotation = new Vector3(90f, 0f, 0f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 5.5f;
            psr.velocityScale = 0.06f;
            psr.sharedMaterial = rainMat;
            return go;
        }

        private static GameObject BuildRainSplashParticles(Transform parent, Material rainMat)
        {
            var go = new GameObject("RainSplashParticles");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 1.35f, -5.5f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = new Color(0.84f, 0.91f, 0.98f, 0.35f);
            main.maxParticles = 600;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.45f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 0.4f, 24f);
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var curve = new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.45f, 1.0f),
                new Keyframe(1f, 0.0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = rainMat;
            return go;
        }

        private static void ConfigureVolumeProfile(VolumeProfile profile)
        {
            if (!profile.TryGet<Tonemapping>(out var tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet<Bloom>(out var bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.18f);
            bloom.scatter.Override(0.50f);

            if (!profile.TryGet<Vignette>(out var vignette)) vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.14f);
            vignette.smoothness.Override(0.35f);

            if (!profile.TryGet<ColorAdjustments>(out var colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.08f);
            colorAdj.saturation.Override(9f);
            colorAdj.contrast.Override(7f);

            EditorUtility.SetDirty(profile);
        }

        private static GameObject CreateMeshObject(string name, Mesh mesh, Material mat, Transform parent, bool addCollider = false, bool castShadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (addCollider)
            {
                var col = go.AddComponent<MeshCollider>();
                col.sharedMesh = mesh;
            }
            return go;
        }

        private static Mesh SaveMeshAsset(Mesh mesh, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static void ConfigureSvgIcons()
        {
            string iconsFolder = RootPath + "/UI/Icons";
            if (!AssetDatabase.IsValidFolder(iconsFolder)) return;

            string[] guids = AssetDatabase.FindAssets("t:Object", new[] { iconsFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".svg")) continue;
                var importer = AssetImporter.GetAtPath(path);
                if (importer == null) continue;
                var so = new SerializedObject(importer);
                var vpProp = so.FindProperty("m_ViewportOptions");
                if (vpProp != null && vpProp.intValue != 1)
                {
                    vpProp.intValue = 1; // PreserveViewport
                    so.ApplyModifiedPropertiesWithoutUndo();
                    importer.SaveAndReimport();
                }
            }
        }

        private static PanelSettings CreateOrUpdatePanelSettings(string path, ThemeStyleSheet theme)
        {
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(ps, path);
            }
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1600, 900);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.themeStyleSheet = theme;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        private static Texture2D SaveLinearPngTexture(Texture2D tex, string assetPath)
        {
            string fullPath = Path.GetFullPath(assetPath);
            byte[] png = tex.EncodeToPNG();
            File.WriteAllBytes(fullPath, png);
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static T SaveObjectAsset<T>(T obj, string path) where T : Object
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
            {
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(obj, path);
            return obj;
        }

        private static Material CreateOrUpdateMaterial(string path, Shader shader)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static void SetLitProps(Material mat, Color color, float smoothness)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        private static PanelSettings EnsurePanelSettings()
        {
            string psPath = RootPath + "/UI/EchoversePanelSettings.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(psPath);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(ps, psPath);
            }

            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(RootPath + "/UI/EchoverseTheme.tss");
            ps.themeStyleSheet = theme;
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1600, 900);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "Echoverse");
            EnsureFolder(RootPath, "Config");
            EnsureFolder(RootPath, "Meshes");
            EnsureFolder(RootPath, "Materials");
            EnsureFolder(RootPath, "Scenes");
            EnsureFolder(RootPath, "UI");
        }

        private static void EnsureFolder(string parent, string name)
        {
            string full = parent + "/" + name;
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
