using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Echoverse.Systems;
using Echoverse.UI;
using Echoverse.World;
using UnityEditor;
using UnityEngine;

namespace Echoverse.EditorTools
{
    public static class EchoverseQARunner
    {
        private const int Width = 1280;
        private const int Height = 720;

        private struct ShotJob
        {
            public string RelativePath;
            public Action<WorldEngineHub, ValleyCameraDirector, WorldScenarioDirector, EchoverseWorldHUDController> Setup;
            public int WarmupFrames;
            public float StepSimSeconds;
        }

        private struct VideoJob
        {
            public string ClipName;
            public int TotalFrames;
            public Action<WorldEngineHub, ValleyCameraDirector, WorldScenarioDirector, EchoverseWorldHUDController> StartSetup;
            public Action<WorldEngineHub, ValleyCameraDirector, WorldScenarioDirector, int> PerFrame;
        }

        // ==================== COMPATIBLE SINGLE SHOT PREP ====================
        public static string PrepareShot(int shotIndex)
        {
            var hub = WorldEngineHub.Instance;
            var cam = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            var hud = UnityEngine.Object.FindFirstObjectByType<EchoverseWorldHUDController>();
            if (hub == null || cam == null) return "MISSING_HUB_OR_CAM";

            if (shotIndex != 20)
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });

            hub.Core.AutoProgressTimeOfDay = false;
            SetDevOverlay(hud, false);

            switch (shotIndex)
            {
                case 1:
                    hub.Core.PresentationMode = false;
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
                case 2:
                    hub.Core.PresentationMode = true;
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
                case 27:
                    hub.Core.PresentationMode = false;
                    if (hud != null) hud.SelectTab("music");
                    scen.StartScenario(WorldScenarioId.S08_MusicDirector);
                    hub.Core.AutoProgressTimeOfDay = false;
                    cam.SetDirectShot(new Vector3(88f, 24f, 102f), -44f, 18f, 42f);
                    break;
                case 28:
                    hub.Core.PresentationMode = false;
                    SetDevOverlay(hud, true);
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
            }
            return $"Prepared shot {shotIndex}";
        }

        public static string PrepareUIModeShot(string mode)
        {
            var hub = WorldEngineHub.Instance;
            var cam = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            var hud = UnityEngine.Object.FindFirstObjectByType<EchoverseWorldHUDController>();
            if (hub == null || cam == null || hud == null) return "MISSING_COMPONENTS";

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            hub.Core.AutoProgressTimeOfDay = false;
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 10.5f });

            switch ((mode ?? "sandbox").ToLowerInvariant())
            {
                case "sandbox":
                    hud.SetPresentationMode(false);
                    hud.SetDeveloperMode(false);
                    hud.SelectTab("weather");
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
                case "scenarios":
                    hud.SetPresentationMode(false);
                    hud.SetDeveloperMode(false);
                    hud.SelectTab("world");
                    if (scen != null) scen.StartScenario(WorldScenarioId.S02_UpstreamWaterRelease);
                    hub.Core.AutoProgressTimeOfDay = false;
                    cam.SetDirectShot(new Vector3(0f, 22f, 68f), -12f, 16f, 48f);
                    break;
                case "developer":
                    hud.SetPresentationMode(false);
                    hud.SetDeveloperMode(true);
                    cam.SetDirectShot(new Vector3(96f, 17f, -74f), -26f, 22f, 52f);
                    break;
                case "presentation":
                    if (scen != null) scen.StartScenario(WorldScenarioId.S09_NightCelebration);
                    hub.Core.AutoProgressTimeOfDay = false;
                    hud.SetDeveloperMode(false);
                    hud.SetPresentationMode(true);
                    cam.SetDirectShot(new Vector3(88f, 24f, 102f), 20f, -6f, 38f);
                    break;
            }
            return $"UI mode prepared: {mode}";
        }

        private static void SetDevOverlay(EchoverseWorldHUDController hud, bool open)
        {
            if (hud != null) hud.SetDeveloperMode(open);
        }

        // ==================== FULL SECTION 35 SCREENSHOT BATCH ====================

        private static readonly List<ShotJob> _shotQueue = new List<ShotJob>();
        private static int _shotCursor;
        private static int _shotWaitFrames;
        private static bool _shotsRunning;
        private static int _captureWidth = Width;
        private static int _captureHeight = Height;
        private static string _shotDoneFile = "Temp/OverhaulShotsDone.txt";

        public static string StartOverhaulScreenshotBatch()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            DevFootageEditorTools.ArchiveExistingDirectoryBeforeOverwrite("Screenshots/Overhaul", "OverhaulShots");
            Directory.CreateDirectory("Screenshots/Overhaul");
            Directory.CreateDirectory("Screenshots/BeforeAfter");
            Directory.CreateDirectory("Temp");
            _captureWidth = Width;
            _captureHeight = Height;
            _shotDoneFile = "Temp/OverhaulShotsDone.txt";
            if (File.Exists(_shotDoneFile)) File.Delete(_shotDoneFile);

            BuildShotQueue();
            _shotCursor = 0;
            _shotWaitFrames = -1;
            _shotsRunning = true;

            EditorApplication.update -= TickShotQueue;
            EditorApplication.update += TickShotQueue;
            return $"Queued {_shotQueue.Count} overhaul screenshots.";
        }

        public static string StartRealisticOverhaulBatch()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            DevFootageEditorTools.ArchiveExistingDirectoryBeforeOverwrite("Screenshots/RealisticOverhaul", "RealisticOverhaulShots");
            Directory.CreateDirectory("Screenshots/RealisticOverhaul");
            Directory.CreateDirectory("Screenshots/RealisticOverhaul/BeforeAfter");
            Directory.CreateDirectory("Temp");
            _captureWidth = 1920;
            _captureHeight = 1080;
            _shotDoneFile = "Temp/RealisticShotsDone.txt";
            if (File.Exists(_shotDoneFile)) File.Delete(_shotDoneFile);

            BuildRealisticShotQueue();
            _shotCursor = 0;
            _shotWaitFrames = -1;
            _shotsRunning = true;

            EditorApplication.update -= TickShotQueue;
            EditorApplication.update += TickShotQueue;
            return $"Queued {_shotQueue.Count} 1080p RealisticOverhaul screenshots.";
        }

        public static string PrepRealisticPresentationShot()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            var hub = WorldEngineHub.Instance;
            var cam = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            var hud = UnityEngine.Object.FindFirstObjectByType<EchoverseWorldHUDController>();
            if (hub == null || cam == null || hud == null) return "MISSING_COMPONENTS";

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            hub.Core.AutoProgressTimeOfDay = false;
            hub.Core.AutoEventFramingEnabled = false;
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 15.2f });
            hud.SetDeveloperMode(false);
            hud.SetPresentationMode(true);
            hud.SelectTab("world");
            if (scen != null) scen.StartScenario(WorldScenarioId.S02_UpstreamWaterRelease);
            cam.SetDirectShot(new Vector3(0f, 22f, 68f), -12f, 16f, 48f);
            cam.SnapImmediately();
            return "Prepared 38_PresentationMode shot.";
        }

        private static void TickShotQueue()
        {
            if (!_shotsRunning || !EditorApplication.isPlaying)
            {
                _shotsRunning = false;
                EditorApplication.update -= TickShotQueue;
                return;
            }

            if (_shotCursor >= _shotQueue.Count)
            {
                _shotsRunning = false;
                EditorApplication.update -= TickShotQueue;
                File.WriteAllText(_shotDoneFile, $"Completed {_shotQueue.Count} shots at {DateTime.UtcNow:O}");
                return;
            }

            var job = _shotQueue[_shotCursor];
            if (_shotWaitFrames < 0)
            {
                var hub = WorldEngineHub.Instance;
                var cam = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
                var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
                var hud = UnityEngine.Object.FindFirstObjectByType<EchoverseWorldHUDController>();
                if (hub == null || cam == null) return;

                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
                hub.Core.AutoProgressTimeOfDay = false;
                hub.Core.AutoEventFramingEnabled = false;
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 10.5f });
                if (hud != null) hud.SetPresentationMode(true);
                else hub.Core.PresentationMode = true;

                job.Setup(hub, cam, scen, hud);
                if (job.StepSimSeconds > 0f)
                {
                    int steps = Mathf.Max(1, Mathf.RoundToInt(job.StepSimSeconds / 0.1f));
                    for (int i = 0; i < steps; i++) hub.Core.Step(0.1f);
                }
                cam.SnapImmediately();
                _shotWaitFrames = Mathf.Max(4, job.WarmupFrames);
                return;
            }

            if (_shotWaitFrames > 0)
            {
                _shotWaitFrames--;
                return;
            }

            CaptureCameraToPng(Camera.main, job.RelativePath, _captureWidth, _captureHeight);
            _shotCursor++;
            _shotWaitFrames = -1;
        }

        private static void BuildShotQueue()
        {
            _shotQueue.Clear();

            // --- 12 REGION OVERVIEWS ---
            AddShot("Screenshots/Overhaul/RegA_MountainRange.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-10f, 52f, 200f), 12f, 16f, 125f));
            AddShot("Screenshots/Overhaul/RegB_HighlandLake.png", (h, c, s, u) => c.SetDirectShot(new Vector3(12f, 40f, 122f), -42f, 22f, 55f));
            AddShot("Screenshots/Overhaul/RegC_Waterfall.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0.85f }); c.SetDirectShot(new Vector3(0f, 22f, 68f), -10f, 15f, 44f); }, 6, 1.5f);
            AddShot("Screenshots/Overhaul/RegD_Forest.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-92f, 22f, 12f), 32f, 20f, 42f));
            AddShot("Screenshots/Overhaul/RegE_Meadow.png", (h, c, s, u) => c.SetDirectShot(new Vector3(114f, 18f, 24f), -35f, 18f, 34f));
            AddShot("Screenshots/Overhaul/RegF_RiverBasin.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-12f, 12f, -24f), 24f, 22f, 38f));
            AddShot("Screenshots/Overhaul/RegG_RoadsBridges.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-28f, 10f, -72f), 28f, 22f, 46f));
            AddShot("Screenshots/Overhaul/RegH_WindmillHill.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.85f, SecondaryValue = 45f }); c.SetDirectShot(new Vector3(-125f, 31f, -135f), 148f, 14f, 26f); }, 6, 1.0f);
            AddShot("Screenshots/Overhaul/RegI_WatermillWaterGate.png", (h, c, s, u) => c.SetDirectShot(new Vector3(14f, 18f, 56f), -32f, 18f, 36f));
            AddShot("Screenshots/Overhaul/RegJ_RuralSettlement.png", (h, c, s, u) => c.SetDirectShot(new Vector3(94f, 17f, -72f), -26f, 20f, 48f));
            AddShot("Screenshots/Overhaul/RegK_Campsite.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Evening" }); c.SetDirectShot(new Vector3(-70f, 19f, 38f), 36f, 22f, 24f); }, 6);
            AddShot("Screenshots/Overhaul/RegL_CelebrationPlaza.png", (h, c, s, u) => c.SetDirectShot(new Vector3(88f, 23f, 102f), -48f, 18f, 36f));

            // --- 14 ENVIRONMENTAL CONDITIONS ---
            AddShot("Screenshots/Overhaul/Cond01_ClearDay.png", (h, c, s, u) => c.SetDirectShot(new Vector3(0f, 18f, 12f), 14f, 22f, 185f));
            AddShot("Screenshots/Overhaul/Cond02_Overcast.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Overcast", Flag = false }); c.SetDirectShot(new Vector3(0f, 18f, 12f), 14f, 22f, 175f); }, 6, 1.0f);
            AddShot("Screenshots/Overhaul/Cond03_LightRain.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "LightRain", Flag = false }); c.SetDirectShot(new Vector3(92f, 16f, -72f), -25f, 18f, 44f); }, 10, 4.0f);
            AddShot("Screenshots/Overhaul/Cond04_HeavyRain.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); c.SetDirectShot(new Vector3(-36f, 10f, -70f), 35f, 22f, 44f); }, 12, 8.0f);
            AddShot("Screenshots/Overhaul/Cond05_Thunderstorm.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Twilight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm", Flag = false }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" }); c.SetDirectShot(new Vector3(0f, 22f, 30f), 8f, 12f, 140f); }, 4, 3.0f);
            AddShot("Screenshots/Overhaul/Cond06_DenseFog.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "DenseFog", Flag = false }); c.SetDirectShot(new Vector3(-40f, 14f, 10f), 20f, 12f, 82f); }, 8, 2.0f);
            AddShot("Screenshots/Overhaul/Cond07_HighWind.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Windy", Flag = false }); c.SetDirectShot(new Vector3(-84f, 22f, 12f), 28f, 14f, 44f); }, 10, 2.0f);
            AddShot("Screenshots/Overhaul/Cond08_Sunrise.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunrise" }); c.SetDirectShot(new Vector3(8f, 22f, 25f), -18f, 10f, 130f); }, 6);
            AddShot("Screenshots/Overhaul/Cond09_SunsetGoldenHour.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunset" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Overcast", Flag = false }); c.SetDirectShot(new Vector3(10f, 24f, 15f), 22f, 14f, 150f); }, 6);
            AddShot("Screenshots/Overhaul/Cond10_Midnight.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); c.SetDirectShot(new Vector3(94f, 17f, -72f), -30f, 18f, 48f); }, 6);
            AddShot("Screenshots/Overhaul/Cond11_AutumnFoliage.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 15.5f }); c.SetDirectShot(new Vector3(-86f, 22f, 12f), 32f, 18f, 52f); }, 6, 1.0f);
            AddShot("Screenshots/Overhaul/Cond12_WinterSnowfall.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false }); c.SetDirectShot(new Vector3(0f, 20f, 20f), 14f, 20f, 165f); }, 10, 16.0f);
            AddShot("Screenshots/Overhaul/Cond13_FrozenLake.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -16f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0f }); c.SetDirectShot(new Vector3(-8f, 40f, 125f), 24f, 24f, 64f); }, 6, 20.0f);
            AddShot("Screenshots/Overhaul/Cond14_SpringThaw.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false }); for (int i = 0; i < 120; i++) h.Core.Step(0.1f); h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = 11f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = false }); c.SetDirectShot(new Vector3(0f, 22f, 68f), -12f, 16f, 52f); }, 6, 8.0f);

            // --- 14 INTERACTIVE DETAILS ---
            AddShot("Screenshots/Overhaul/Int01_WaterGateClosed.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0f }); c.SetDirectShot(new Vector3(0f, 26f, 76f), 0f, 16f, 36f); }, 6, 4.0f);
            AddShot("Screenshots/Overhaul/Int02_WaterGateFullOpen.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1f }); c.SetDirectShot(new Vector3(0f, 24f, 70f), -6f, 15f, 42f); }, 8, 4.0f);
            AddShot("Screenshots/Overhaul/Int03_CulvertBlockedFlood.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = true, Option = "Test debris" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); c.SetDirectShot(new Vector3(-36f, 9.5f, -72f), 34f, 24f, 42f); }, 10, 18.0f);
            AddShot("Screenshots/Overhaul/Int04_CulvertClearedDraining.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = true }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); for (int i = 0; i < 150; i++) h.Core.Step(0.1f); h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = false }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = false }); c.SetDirectShot(new Vector3(-36f, 9.5f, -72f), 34f, 24f, 42f); }, 8, 12.0f);
            AddShot("Screenshots/Overhaul/Int05_ExposedFireLitNight.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_exposed", Flag = true }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_sheltered", Flag = true }); c.SetDirectShot(new Vector3(-70f, 19f, 38f), 32f, 22f, 20f); }, 8);
            AddShot("Screenshots/Overhaul/Int06_FireVsRainContrast.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Evening" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); c.SetDirectShot(new Vector3(-70f, 19f, 38f), 32f, 24f, 22f); }, 10, 10.0f);
            AddShot("Screenshots/Overhaul/Int07_RockfallActive.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false }); c.SetDirectShot(new Vector3(-68f, 34f, 150f), 14f, 20f, 48f); }, 14);
            AddShot("Screenshots/Overhaul/Int08_FallenTreeAndBranch.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.topple_tree" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.snap_branch" }); c.SetDirectShot(new Vector3(-78f, 20f, 12f), 34f, 22f, 36f); }, 16);
            AddShot("Screenshots/Overhaul/Int09_WindmillSpinning.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.95f, SecondaryValue = 30f }); c.SetDirectShot(new Vector3(-124f, 33f, -135f), 145f, 14f, 24f); }, 10, 4.0f);
            AddShot("Screenshots/Overhaul/Int10_WaterwheelSpinning.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1f }); c.SetDirectShot(new Vector3(16f, 13f, 42f), -42f, 16f, 20f); }, 10, 4.0f);
            AddShot("Screenshots/Overhaul/Int11_VillageNightLanterns.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); c.SetDirectShot(new Vector3(96f, 17f, -74f), -32f, 18f, 46f); }, 8);
            AddShot("Screenshots/Overhaul/Int12_VillagePowerOutage.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LightingOutage", Flag = true }); c.SetDirectShot(new Vector3(96f, 17f, -74f), -32f, 18f, 46f); }, 8);
            AddShot("Screenshots/Overhaul/Int13_RainbowOverWaterfall.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "LightRain", Flag = false }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Rainbow", Flag = true }); c.SetDirectShot(new Vector3(0f, 24f, 42f), -12f, 10f, 88f); }, 8);
            AddShot("Screenshots/Overhaul/Int14_CelebrationFireworksAurora.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Fireworks", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true, Value = 40f }); c.SetDirectShot(new Vector3(88f, 24f, 102f), 20f, -6f, 38f); }, 18);

            // --- 12 CLOSE-UP QUALITY SHOTS (Section 35 Category D) ---
            AddShot("Screenshots/Overhaul/Close01_TreeFoliage.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-82f, 12f); c.SetDirectShot(new Vector3(-82f, y + 4.8f, 12f), 28f, 8f, 9.5f); });
            AddShot("Screenshots/Overhaul/Close02_TreeBark.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-82f, 12f); c.SetDirectShot(new Vector3(-82f, y + 2.1f, 12f), 18f, 6f, 5.5f); });
            AddShot("Screenshots/Overhaul/Close03_ForestFloor.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-78f, 16f); c.SetDirectShot(new Vector3(-78f, y + 1.1f, 16f), -30f, 24f, 7.5f); });
            AddShot("Screenshots/Overhaul/Close04_DrySoil.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-28f, -72f); c.SetDirectShot(new Vector3(-28f, y + 1.0f, -72f), 26f, 28f, 7.5f); });
            AddShot("Screenshots/Overhaul/Close05_WetMud.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); float y = WorldTopology.SampleHeight(-50f, -70f); c.SetDirectShot(new Vector3(-50f, y + 1.0f, -70f), 40f, 26f, 9f); }, 10, 9.0f);
            AddShot("Screenshots/Overhaul/Close06_CliffRocks.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-70f, 142f); c.SetDirectShot(new Vector3(-70f, y + 2.4f, 142f), 10f, 16f, 12f); });
            AddShot("Screenshots/Overhaul/Close07_WaterSurface.png", (h, c, s, u) => { float wy = WorldTopology.GetRiverBaseSurfaceY(-18f); c.SetDirectShot(new Vector3(-2f, wy + 1.0f, -18f), 22f, 24f, 11f); });
            AddShot("Screenshots/Overhaul/Close08_WaterfallGorge.png", (h, c, s, u) => c.SetDirectShot(new Vector3(0f, 19f, 70f), -6f, 14f, 24f));
            AddShot("Screenshots/Overhaul/Close09_Shoreline.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-14f, WorldTopology.HighlandLakeBaseSurfaceY + 1.2f, 118f), 42f, 22f, 12f));
            AddShot("Screenshots/Overhaul/Close10_SnowObjects.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false }); float y = WorldTopology.SampleHeight(94f, -72f); c.SetDirectShot(new Vector3(94f, y + 2.5f, -72f), -32f, 18f, 16f); }, 8, 16.0f);
            AddShot("Screenshots/Overhaul/Close11_BuildingMaterials.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(96f, -64f); c.SetDirectShot(new Vector3(96f, y + 2.8f, -64f), -25f, 12f, 13f); });
            AddShot("Screenshots/Overhaul/Close12_WildlifeAnimals.png", (h, c, s, u) =>
            {
                var wl = UnityEngine.Object.FindFirstObjectByType<WildlifeSimulationController>();
                Vector3 target = new Vector3(114f, WorldTopology.SampleHeight(114f, 24f) + 1.1f, 24f);
                if (wl != null && wl.agents.Count > 0)
                {
                    var picked = wl.agents.FirstOrDefault(a => (a.Kind == WildlifeKind.Deer || a.Kind == WildlifeKind.Stag) && a.Transform != null) ?? wl.agents[0];
                    if (picked != null && picked.Transform != null)
                        target = picked.Transform.position + new Vector3(0f, 0.9f, 0f);
                }
                c.SetDirectShot(target, -35f, 12f, 8.5f);
            });

            // --- 7 CAMERA-MATCHED BEFORE/AFTER SHOTS ---
            AddShot("Screenshots/BeforeAfter/After_02_Overview.png", (h, c, s, u) => c.ApplyModePreset(CameraModeType.WorldOverview));
            AddShot("Screenshots/BeforeAfter/After_05_Waterfall.png", (h, c, s, u) => c.SetDirectShot(new Vector3(0f, 24f, 68f), -18f, 18f, 46f));
            AddShot("Screenshots/BeforeAfter/After_06_Forest.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-92f, 22f, 12f), 32f, 20f, 42f));
            AddShot("Screenshots/BeforeAfter/After_12_Settlement.png", (h, c, s, u) => c.SetDirectShot(new Vector3(96f, 17f, -74f), -26f, 22f, 52f));
            AddShot("Screenshots/BeforeAfter/After_13_Campsite.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Evening" }); c.SetDirectShot(new Vector3(-70f, 19f, 38f), 36f, 22f, 24f); }, 6);
            AddShot("Screenshots/BeforeAfter/After_17_Winter.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false }); c.ApplyModePreset(CameraModeType.WorldOverview); }, 10, 16.0f);
            AddShot("Screenshots/BeforeAfter/After_25_NightCelebration.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Fireworks", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true, Value = 40f }); c.SetDirectShot(new Vector3(88f, 24f, 102f), 20f, -6f, 38f); }, 18);
        }

        private static void AddShot(string path, Action<WorldEngineHub, ValleyCameraDirector, WorldScenarioDirector, EchoverseWorldHUDController> setup, int warmupFrames = 5, float stepSimSeconds = 0f)
        {
            _shotQueue.Add(new ShotJob { RelativePath = path, Setup = setup, WarmupFrames = warmupFrames, StepSimSeconds = stepSimSeconds });
        }

        // ==================== ALL 16 SECTION 36 VIDEO FRAME SEQUENCES ====================

        private static readonly List<VideoJob> _videoQueue = new List<VideoJob>();
        private static int _vidCursor;
        private static int _vidFrame;
        private static int _vidWarmup;
        private static bool _videosRunning;
        private static string _videoFramesRoot = "Temp/VidFrames";
        private static string _videoDoneFile = "Temp/All16VideosDone.txt";

        public static string StartAll16VideoCapture()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            _captureWidth = Width;
            _captureHeight = Height;
            _videoFramesRoot = "Temp/VidFrames";
            _videoDoneFile = "Temp/All16VideosDone.txt";
            Directory.CreateDirectory(_videoFramesRoot);
            Directory.CreateDirectory("Screenshots/Videos");
            if (File.Exists(_videoDoneFile)) File.Delete(_videoDoneFile);

            BuildVideoQueue();
            _vidCursor = 0;
            _vidFrame = -1;
            _vidWarmup = 0;
            _videosRunning = true;

            EditorApplication.update -= TickVideoQueue;
            EditorApplication.update += TickVideoQueue;
            return $"Queued {_videoQueue.Count} video capture jobs (Clip 15 captured with HUD overlay separately).";
        }

        public static string Start9Section23Videos()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            _captureWidth = Width;
            _captureHeight = Height;
            _videoFramesRoot = "Temp/VidFramesReal";
            _videoDoneFile = "Temp/Realistic9VideosDone.txt";
            Directory.CreateDirectory(_videoFramesRoot);
            Directory.CreateDirectory("Screenshots/RealisticOverhaul/Videos");
            if (File.Exists(_videoDoneFile)) File.Delete(_videoDoneFile);

            BuildRealistic9VideoQueue();
            _vidCursor = 0;
            _vidFrame = -1;
            _vidWarmup = 0;
            _videosRunning = true;

            EditorApplication.update -= TickVideoQueue;
            EditorApplication.update += TickVideoQueue;
            return $"Queued {_videoQueue.Count} Section 23 video capture jobs.";
        }

        private static void TickVideoQueue()
        {
            if (!_videosRunning || !EditorApplication.isPlaying)
            {
                _videosRunning = false;
                EditorApplication.update -= TickVideoQueue;
                return;
            }

            if (_vidCursor >= _videoQueue.Count)
            {
                _videosRunning = false;
                EditorApplication.update -= TickVideoQueue;
                File.WriteAllText(_videoDoneFile, $"Completed {_videoQueue.Count} clip sequences at {DateTime.UtcNow:O}");
                return;
            }

            var job = _videoQueue[_vidCursor];
            var hub = WorldEngineHub.Instance;
            var cam = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            var hud = UnityEngine.Object.FindFirstObjectByType<EchoverseWorldHUDController>();
            if (hub == null || cam == null) return;

            if (_vidFrame < 0)
            {
                Directory.CreateDirectory($"{_videoFramesRoot}/{job.ClipName}");
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
                hub.Core.AutoProgressTimeOfDay = false;
                hub.Core.AutoEventFramingEnabled = false;
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 10.5f });
                if (hud != null) hud.SetPresentationMode(true);
                else hub.Core.PresentationMode = true;

                job.StartSetup(hub, cam, scen, hud);
                cam.SnapImmediately();
                _vidFrame = 0;
                _vidWarmup = 4;
                return;
            }

            if (_vidWarmup > 0)
            {
                _vidWarmup--;
                return;
            }

            if (_vidFrame >= job.TotalFrames)
            {
                _vidCursor++;
                _vidFrame = -1;
                return;
            }

            job.PerFrame?.Invoke(hub, cam, scen, _vidFrame);
            hub.Core.Step(0.08f);
            cam.SnapImmediately();

            string framePath = $"{_videoFramesRoot}/{job.ClipName}/frame_{(_vidFrame + 1):D4}.png";
            CaptureCameraToPng(Camera.main, framePath, _captureWidth, _captureHeight);
            _vidFrame++;
        }

        private static void BuildVideoQueue()
        {
            _videoQueue.Clear();
            const int F = 45; // 45 frames @ 15fps = 3.0s crisp continuous motion per clip

            // 01: Cinematic Overview
            _videoQueue.Add(new VideoJob
            {
                ClipName = "01_CinematicOverview", TotalFrames = F,
                StartSetup = (h, c, s, u) => c.SetDirectShot(new Vector3(0f, 20f, 15f), -10f, 20f, 180f),
                PerFrame = (h, c, s, f) => c.SetDirectShot(new Vector3(0f, 20f, 15f), -10f + f * 0.7f, 20f, 180f - f * 0.5f)
            });
            // 02: Weather Transition (Clear -> Rain -> Fog -> Clear)
            _videoQueue.Add(new VideoJob
            {
                ClipName = "02_WeatherTransition", TotalFrames = F,
                StartSetup = (h, c, s, u) => c.SetDirectShot(new Vector3(0f, 18f, 10f), 14f, 18f, 130f),
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 8) h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = true });
                    else if (f == 25) h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm", Flag = true });
                    else if (f == 30) h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" });
                    c.SetDirectShot(new Vector3(0f, 18f, 10f), 14f + f * 0.3f, 18f, 130f);
                }
            });
            // 03: Water Gate & Waterfall
            _videoQueue.Add(new VideoJob
            {
                ClipName = "03_WaterGateAndWaterfall", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0.05f }); c.SetDirectShot(new Vector3(0f, 23f, 70f), -8f, 16f, 44f); },
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 8) h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1.0f });
                    c.SetDirectShot(new Vector3(0f, 23f, 70f), -8f + f * 0.25f, 16f, 44f);
                }
            });
            // 04: Drainage Block & Road Flood
            _videoQueue.Add(new VideoJob
            {
                ClipName = "04_DrainageBlockAndFlood", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = true }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); c.SetDirectShot(new Vector3(-38f, 9.5f, -72f), 34f, 24f, 42f); },
                PerFrame = (h, c, s, f) => { h.Core.Step(0.35f); c.SetDirectShot(new Vector3(-38f, 9.5f, -72f), 34f - f * 0.2f, 24f, 42f); }
            });
            // 05: Rain & Fire Contrast
            _videoQueue.Add(new VideoJob
            {
                ClipName = "05_RainAndFireContrast", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Evening" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_exposed", Flag = true }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_sheltered", Flag = true }); c.SetDirectShot(new Vector3(-70f, 19f, 38f), 30f, 22f, 22f); },
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 10) h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false });
                    h.Core.Step(0.22f);
                    c.SetDirectShot(new Vector3(-70f, 19f, 38f), 30f + f * 0.2f, 22f, 22f);
                }
            });
            // 06: Rockfall & Tree Fall
            _videoQueue.Add(new VideoJob
            {
                ClipName = "06_RockfallAndTreeFall", TotalFrames = F,
                StartSetup = (h, c, s, u) => c.SetDirectShot(new Vector3(-74f, 22f, 18f), 28f, 20f, 46f),
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 6) h.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.topple_tree" });
                    if (f == 16) h.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.snap_branch" });
                    if (f == 22) h.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false });
                    c.SetDirectShot(new Vector3(-74f, 22f, 18f), 28f + f * 0.25f, 20f, 46f);
                }
            });
            // 07: Winter Freeze & Spring Thaw
            _videoQueue.Add(new VideoJob
            {
                ClipName = "07_WinterFreezeAndThaw", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -14f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false }); for (int i = 0; i < 150; i++) h.Core.Step(0.1f); c.SetDirectShot(new Vector3(0f, 24f, 68f), -12f, 18f, 56f); },
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 20) { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = 12f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = false }); }
                    h.Core.Step(0.4f);
                    c.SetDirectShot(new Vector3(0f, 24f, 68f), -12f + f * 0.3f, 18f, 56f);
                }
            });
            // 08: Wildlife Behavior (Meadow Herd + Shelter Response)
            _videoQueue.Add(new VideoJob
            {
                ClipName = "08_WildlifeBehavior", TotalFrames = F,
                StartSetup = (h, c, s, u) => c.SetDirectShot(new Vector3(114f, 16f, 24f), -35f, 15f, 26f),
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 18) h.ExecuteAction(new WorldActionRequest { CapabilityId = "wildlife.trigger_behavior", Option = "flee" });
                    c.SetDirectShot(new Vector3(114f, 16f, 24f), -35f + f * 0.3f, 15f, 26f);
                }
            });
            // 09: Windmill & Waterwheel
            _videoQueue.Add(new VideoJob
            {
                ClipName = "09_WindmillAndWaterwheel", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.9f, SecondaryValue = 35f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0.95f }); for (int i = 0; i < 40; i++) h.Core.Step(0.1f); c.SetDirectShot(new Vector3(-124f, 33f, -135f), 145f, 14f, 26f); },
                PerFrame = (h, c, s, f) =>
                {
                    if (f < 22) c.SetDirectShot(new Vector3(-124f, 33f, -135f), 145f + f * 0.4f, 14f, 26f);
                    else c.SetDirectShot(new Vector3(16f, 13f, 42f), -42f + (f - 22) * 0.4f, 16f, 22f);
                }
            });
            // 10: Village Day to Night
            _videoQueue.Add(new VideoJob
            {
                ClipName = "10_VillageDayToNight", TotalFrames = F,
                StartSetup = (h, c, s, u) => c.SetDirectShot(new Vector3(94f, 17f, -72f), -28f, 18f, 46f),
                PerFrame = (h, c, s, f) =>
                {
                    float hr = Mathf.Lerp(15.5f, 22.8f, f / (float)(F - 1));
                    h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = hr });
                    c.SetDirectShot(new Vector3(94f, 17f, -72f), -28f + f * 0.25f, 18f, 46f);
                }
            });
            // 11: Music Reactive Festival
            _videoQueue.Add(new VideoJob
            {
                ClipName = "11_MusicReactiveFestival", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Epic_Action_Strike", Option = "Epic" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "CelebrationLighting", Flag = true, Value = 40f }); c.SetDirectShot(new Vector3(88f, 23f, 102f), -46f, 18f, 36f); },
                PerFrame = (h, c, s, f) => c.SetDirectShot(new Vector3(88f, 23f, 102f), -46f + f * 0.4f, 18f, 36f)
            });
            // 12: Fireworks, Lanterns & Aurora
            _videoQueue.Add(new VideoJob
            {
                ClipName = "12_FireworksLanternsAurora", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Fireworks", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true, Value = 40f }); c.SetDirectShot(new Vector3(88f, 24f, 102f), 18f, -6f, 38f); },
                PerFrame = (h, c, s, f) => c.SetDirectShot(new Vector3(88f, 24f, 102f), 18f + f * 0.35f, -6f, 38f)
            });
            // 13: Camera Modes Exploration
            _videoQueue.Add(new VideoJob
            {
                ClipName = "13_CameraModesExploration", TotalFrames = F,
                StartSetup = (h, c, s, u) => c.ApplyModePreset(CameraModeType.WorldOverview),
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 15) h.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "C_WaterfallAndStreams" });
                    else if (f == 30) c.ApplyModePreset(CameraModeType.GroundExploration);
                }
            });
            // 14: Quality Presets Comparison
            _videoQueue.Add(new VideoJob
            {
                ClipName = "14_QualityPresetsComparison", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "Low" }); c.SetDirectShot(new Vector3(0f, 18f, 12f), 14f, 22f, 145f); },
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 11) h.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "Medium" });
                    else if (f == 22) h.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });
                    else if (f == 33) h.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "Cinematic" });
                    if (f == 44) h.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });
                    c.SetDirectShot(new Vector3(0f, 18f, 12f), 14f + f * 0.2f, 22f, 145f);
                }
            });
            // 16: Full Chain Reaction
            _videoQueue.Add(new VideoJob
            {
                ClipName = "16_FullChainReaction", TotalFrames = F,
                StartSetup = (h, c, s, u) => { if (s != null) s.StartScenario(WorldScenarioId.S03_StormChainReaction); c.SetDirectShot(new Vector3(-36f, 11f, -68f), 32f, 22f, 52f); },
                PerFrame = (h, c, s, f) => { h.Core.Step(0.35f); c.SetDirectShot(new Vector3(-36f, 11f, -68f), 32f + f * 0.25f, 22f, 52f); }
            });
        }

        private static void CaptureCameraToPng(Camera cam, string relativePath, int width = Width, int height = Height)
        {
            if (cam == null) return;
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply(false, false);
                byte[] bytes = tex.EncodeToPNG();
                string dir = Path.GetDirectoryName(relativePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(relativePath, bytes);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        // ==================== 8-CONDITION 60-SECOND PERFORMANCE BENCHMARK ====================

        private static bool _benchRunning;
        private static float _benchStart;
        private static int _lastPhase = -1;
        private static readonly List<float>[] _phaseFrameMs = new List<float>[8];
        private static readonly List<int>[] _phaseBatches = new List<int>[8];
        private static readonly List<int>[] _phaseTris = new List<int>[8];
        private static long _peakMemMb;

        static EchoverseQARunner()
        {
            for (int i = 0; i < 8; i++)
            {
                _phaseFrameMs[i] = new List<float>();
                _phaseBatches[i] = new List<int>();
                _phaseTris[i] = new List<int>();
            }
        }

        public static string Start60sBenchmark()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            _benchRunning = true;
            _benchStart = Time.realtimeSinceStartup;
            _lastPhase = -1;
            _peakMemMb = 0;
            for (int i = 0; i < 8; i++)
            {
                _phaseFrameMs[i].Clear();
                _phaseBatches[i].Clear();
                _phaseTris[i].Clear();
            }
            if (File.Exists("Temp/PerfBenchmarkReport.txt")) File.Delete("Temp/PerfBenchmarkReport.txt");
            EditorApplication.update -= TickBenchmark;
            EditorApplication.update += TickBenchmark;
            return "Started 60s continuous 8-condition benchmark.";
        }

        private static void TickBenchmark()
        {
            if (!_benchRunning || !EditorApplication.isPlaying)
            {
                _benchRunning = false;
                EditorApplication.update -= TickBenchmark;
                return;
            }

            float elapsed = Time.realtimeSinceStartup - _benchStart;
            if (elapsed >= 60.0f)
            {
                _benchRunning = false;
                EditorApplication.update -= TickBenchmark;
                WorldEngineHub.Instance?.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });
                WriteBenchmarkReport();
                return;
            }

            int phase = Mathf.Clamp((int)(elapsed / 7.5f), 0, 7);
            if (phase != _lastPhase)
            {
                _lastPhase = phase;
                ApplyBenchmarkPhase(phase);
            }

            float ms = Mathf.Max(0.1f, Time.unscaledDeltaTime * 1000f);
            _phaseFrameMs[phase].Add(ms);
            _phaseBatches[phase].Add(UnityStats.batches);
            _phaseTris[phase].Add(UnityStats.triangles);
            long mb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            if (mb > _peakMemMb) _peakMemMb = mb;
        }

        private static void ApplyBenchmarkPhase(int phase)
        {
            var hub = WorldEngineHub.Instance;
            var cam = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            if (hub == null || cam == null) return;

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            hub.Core.AutoEventFramingEnabled = false;
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = phase == 7 ? "Cinematic" : "High" });

            switch (phase)
            {
                case 0: // Clear daytime
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 10.5f });
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    break;
                case 1: // Dense forest
                    cam.SetDirectShot(new Vector3(-86f, 22f, 12f), 32f, 18f, 44f);
                    break;
                case 2: // Waterfall
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1.0f });
                    cam.SetDirectShot(new Vector3(0f, 23f, 70f), -10f, 16f, 44f);
                    break;
                case 3: // Heavy storm
                    if (scen != null) scen.StartScenario(WorldScenarioId.S03_StormChainReaction);
                    cam.SetDirectShot(new Vector3(-36f, 11f, -68f), 34f, 22f, 52f);
                    break;
                case 4: // Winter
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false });
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    break;
                case 5: // Physics-heavy
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.topple_tree" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.snap_branch" });
                    cam.SetDirectShot(new Vector3(-72f, 28f, 145f), 14f, 20f, 58f);
                    break;
                case 6: // Night celebration
                    if (scen != null) scen.StartScenario(WorldScenarioId.S09_NightCelebration);
                    cam.SetDirectShot(new Vector3(72f, 35f, 106f), -42f, 10f, 74f);
                    break;
                case 7: // Cinematic preset
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunset" });
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    break;
            }
            cam.SnapImmediately();
        }

        private static void WriteBenchmarkReport()
        {
            string[] names =
            {
                "1. Clear Daytime (0-7.5s, High)",
                "2. Dense Forest (7.5-15s, High)",
                "3. Waterfall (15-22.5s, High)",
                "4. Heavy Storm (22.5-30s, High)",
                "5. Winter Snow (30-37.5s, High)",
                "6. Physics-Heavy (37.5-45s, High)",
                "7. Night Celebration (45-52.5s, High)",
                "8. Cinematic Preset (52.5-60s, Cinematic)"
            };

            var allMs = new List<float>();
            var sb = new StringBuilder();
            sb.AppendLine("=== ECHOVERSE 60-SECOND 8-CONDITION PERFORMANCE BENCHMARK ===");
            sb.AppendLine($"CPU: {SystemInfo.processorType} ({SystemInfo.processorCount} cores)");
            sb.AppendLine($"GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB VRAM)");
            sb.AppendLine($"RAM: {SystemInfo.systemMemorySize} MB | Viewport: {Screen.width}x{Screen.height} | Unity: {Application.unityVersion}");
            sb.AppendLine();

            for (int i = 0; i < 8; i++)
            {
                var msList = _phaseFrameMs[i];
                if (msList.Count == 0) continue;
                allMs.AddRange(msList);
                var sorted = msList.OrderBy(x => x).ToList();
                float avgMs = sorted.Average();
                float p95Ms = sorted[Mathf.Clamp((int)(sorted.Count * 0.95f), 0, sorted.Count - 1)];
                float maxMs = sorted[^1];
                int avgBatches = _phaseBatches[i].Count > 0 ? (int)_phaseBatches[i].Average() : 0;
                int avgTris = _phaseTris[i].Count > 0 ? (int)_phaseTris[i].Average() : 0;
                sb.AppendLine($"{names[i]}: samples={sorted.Count}, avgFPS={1000f / avgMs:F1}, minFPS={1000f / maxMs:F1}, p95Ms={p95Ms:F2}, avgBatches={avgBatches}, avgTris={avgTris}");
            }

            if (allMs.Count > 0)
            {
                var sortedAll = allMs.OrderBy(x => x).ToList();
                float avgAll = sortedAll.Average();
                float p95All = sortedAll[Mathf.Clamp((int)(sortedAll.Count * 0.95f), 0, sortedAll.Count - 1)];
                float maxAll = sortedAll[^1];
                sb.AppendLine();
                sb.AppendLine($"TOTAL 60s AGGREGATE: samples={sortedAll.Count}, avgFPS={1000f / avgAll:F1}, minFPS={1000f / maxAll:F1}, p95Ms={p95All:F2}, peakAllocMB={_peakMemMb}");
            }

            Directory.CreateDirectory("Temp");
            File.WriteAllText("Temp/PerfBenchmarkReport.txt", sb.ToString());
            DevFootageEditorTools.ArchiveLogFile("Temp/PerfBenchmarkReport.txt", "PerfBenchmarkReport");
        }

        public static string CaptureSampleMetrics(string label)
        {
            float fps = 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            long memMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            int batches = UnityStats.batches;
            int tris = UnityStats.triangles;
            return $"{label}: fps={fps:F1}, frameMs={(1000f / Mathf.Max(1f, fps)):F2}, batches={batches}, tris={tris}, memMB={memMb}";
        }

        // ==================== REALISTIC OVERHAUL SECTION 21-23 RUNNERS ====================

        private static void BuildRealisticShotQueue()
        {
            _shotQueue.Clear();

            // 37 clean 1920x1080 shots covering all regions, close-ups, conditions, and special events (38_PresentationMode captured via overlay capture)
            AddShot("Screenshots/RealisticOverhaul/01_Overview.png", (h, c, s, u) => c.SetDirectShot(new Vector3(0f, 18f, 12f), 14f, 22f, 185f));
            AddShot("Screenshots/RealisticOverhaul/02_MountainRange.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-10f, 52f, 200f), 12f, 16f, 125f));
            AddShot("Screenshots/RealisticOverhaul/03_DenseForest.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-92f, 22f, 12f), 32f, 20f, 42f));
            AddShot("Screenshots/RealisticOverhaul/04_ForestFloor.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-78f, 16f); c.SetDirectShot(new Vector3(-78f, y + 1.1f, 16f), -30f, 24f, 7.5f); });
            AddShot("Screenshots/RealisticOverhaul/05_FoliageCloseUp.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-82f, 12f); c.SetDirectShot(new Vector3(-82f, y + 4.8f, 12f), 28f, 8f, 9.5f); });
            AddShot("Screenshots/RealisticOverhaul/06_BarkCloseUp.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-82f, 12f); c.SetDirectShot(new Vector3(-82f, y + 2.1f, 12f), 18f, 6f, 5.5f); });
            AddShot("Screenshots/RealisticOverhaul/07_MeadowGrass3D.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(112f, 26f); c.SetDirectShot(new Vector3(112f, y + 0.9f, 26f), -32f, 16f, 6.5f); });
            AddShot("Screenshots/RealisticOverhaul/08_DrySoilRoad.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-28f, -72f); c.SetDirectShot(new Vector3(-28f, y + 1.0f, -72f), 26f, 28f, 7.5f); });
            AddShot("Screenshots/RealisticOverhaul/09_WetMudRain.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); float y = WorldTopology.SampleHeight(-50f, -70f); c.SetDirectShot(new Vector3(-50f, y + 1.0f, -70f), 40f, 26f, 9f); }, 10, 9.0f);
            AddShot("Screenshots/RealisticOverhaul/10_CliffRocks.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(-52f, 152f); c.SetDirectShot(new Vector3(-52f, y + 4.0f, 152f), 16f, 14f, 26f); });
            AddShot("Screenshots/RealisticOverhaul/11_HighlandLake.png", (h, c, s, u) => c.SetDirectShot(new Vector3(12f, 40f, 122f), -42f, 22f, 55f));
            AddShot("Screenshots/RealisticOverhaul/12_WaterfallMultiTier.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0.90f }); c.SetDirectShot(new Vector3(0f, 22f, 68f), -10f, 15f, 44f); }, 6, 2.0f);
            AddShot("Screenshots/RealisticOverhaul/13_RiverPierShip.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-6f, 11f, -20f), 28f, 18f, 34f));
            AddShot("Screenshots/RealisticOverhaul/14_RuralSettlement.png", (h, c, s, u) => c.SetDirectShot(new Vector3(94f, 17f, -72f), -26f, 20f, 48f));
            AddShot("Screenshots/RealisticOverhaul/15_BuildingMaterials.png", (h, c, s, u) => { float y = WorldTopology.SampleHeight(96f, -64f); c.SetDirectShot(new Vector3(96f, y + 2.8f, -64f), -25f, 12f, 13f); });
            AddShot("Screenshots/RealisticOverhaul/16_WindmillWaterwheel.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.85f, SecondaryValue = 45f }); c.SetDirectShot(new Vector3(-125f, 31f, -135f), 148f, 14f, 26f); }, 6, 1.5f);
            AddShot("Screenshots/RealisticOverhaul/17_CampsiteEvening.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Evening" }); c.SetDirectShot(new Vector3(-70f, 19f, 38f), 36f, 22f, 24f); }, 6);
            AddShot("Screenshots/RealisticOverhaul/18_MeadowWildlife.png", (h, c, s, u) => c.SetDirectShot(new Vector3(114f, 18f, 24f), -35f, 18f, 34f));
            AddShot("Screenshots/RealisticOverhaul/19_WildlifeCloseUp.png", (h, c, s, u) =>
            {
                var wl = UnityEngine.Object.FindFirstObjectByType<WildlifeSimulationController>();
                Vector3 target = new Vector3(114f, WorldTopology.SampleHeight(114f, 24f) + 1.0f, 24f);
                if (wl != null && wl.agents.Count > 0)
                {
                    var picked = wl.agents.FirstOrDefault(a => (a.Kind == WildlifeKind.Deer || a.Kind == WildlifeKind.Stag) && a.Transform != null) ?? wl.agents[0];
                    if (picked != null && picked.Transform != null)
                        target = picked.Transform.position + new Vector3(0f, 0.9f, 0f);
                }
                c.SetDirectShot(target, -35f, 12f, 7.5f);
            });
            AddShot("Screenshots/RealisticOverhaul/20_CelebrationPlaza.png", (h, c, s, u) => c.SetDirectShot(new Vector3(88f, 23f, 102f), -48f, 18f, 36f));

            AddShot("Screenshots/RealisticOverhaul/21_OvercastValley.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Overcast", Flag = false }); c.SetDirectShot(new Vector3(0f, 18f, 12f), 14f, 22f, 175f); }, 6, 1.0f);
            AddShot("Screenshots/RealisticOverhaul/22_LightRainVillage.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "LightRain", Flag = false }); c.SetDirectShot(new Vector3(92f, 16f, -72f), -25f, 18f, 44f); }, 10, 4.0f);
            AddShot("Screenshots/RealisticOverhaul/23_HeavyRainFlood.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = true, Option = "Debris" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); c.SetDirectShot(new Vector3(-36f, 9.5f, -72f), 34f, 24f, 42f); }, 10, 18.0f);
            AddShot("Screenshots/RealisticOverhaul/24_ThunderstormLightning.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Twilight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm", Flag = false }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" }); c.SetDirectShot(new Vector3(0f, 22f, 30f), 8f, 12f, 140f); }, 4, 3.0f);
            AddShot("Screenshots/RealisticOverhaul/25_DenseFogValley.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "DenseFog", Flag = false }); c.SetDirectShot(new Vector3(-40f, 14f, 10f), 20f, 12f, 82f); }, 8, 2.0f);
            AddShot("Screenshots/RealisticOverhaul/26_HighWindAutumn.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Windy", Flag = false }); c.SetDirectShot(new Vector3(-84f, 22f, 12f), 28f, 14f, 44f); }, 10, 2.0f);
            AddShot("Screenshots/RealisticOverhaul/27_SunriseValley.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunrise" }); c.SetDirectShot(new Vector3(8f, 22f, 25f), -18f, 10f, 130f); }, 6);
            AddShot("Screenshots/RealisticOverhaul/28_GoldenHourSunset.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunset" }); c.SetDirectShot(new Vector3(10f, 24f, 15f), 22f, 14f, 150f); }, 6);
            AddShot("Screenshots/RealisticOverhaul/29_MidnightVillage.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); c.SetDirectShot(new Vector3(96f, 17f, -74f), -32f, 18f, 46f); }, 8);
            AddShot("Screenshots/RealisticOverhaul/30_MidnightOutage.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LightingOutage", Flag = true }); c.SetDirectShot(new Vector3(96f, 17f, -74f), -32f, 18f, 46f); }, 8);
            AddShot("Screenshots/RealisticOverhaul/31_AutumnForest.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 15.5f }); c.SetDirectShot(new Vector3(-86f, 22f, 12f), 32f, 18f, 52f); }, 6, 1.0f);
            AddShot("Screenshots/RealisticOverhaul/32_WinterSnowfall.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false }); c.SetDirectShot(new Vector3(0f, 20f, 20f), 14f, 20f, 165f); }, 10, 16.0f);
            AddShot("Screenshots/RealisticOverhaul/33_WinterSnowRoofs.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false }); float y = WorldTopology.SampleHeight(94f, -72f); c.SetDirectShot(new Vector3(94f, y + 2.5f, -72f), -32f, 18f, 16f); }, 8, 16.0f);
            AddShot("Screenshots/RealisticOverhaul/34_FrozenLake.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -16f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0f }); c.SetDirectShot(new Vector3(-8f, 40f, 125f), 24f, 24f, 64f); }, 6, 20.0f);
            AddShot("Screenshots/RealisticOverhaul/35_FireVsRainContrast.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Evening" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_exposed", Flag = true }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_sheltered", Flag = true }); c.SetDirectShot(new Vector3(-70f, 19f, 38f), 32f, 24f, 22f); }, 10, 10.0f);
            AddShot("Screenshots/RealisticOverhaul/36_RockfallAndToppledTree.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.topple_tree" }); c.SetDirectShot(new Vector3(-68f, 34f, 150f), 14f, 20f, 48f); }, 16);
            AddShot("Screenshots/RealisticOverhaul/37_NightCelebration.png", (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "CelebrationLighting", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Fireworks", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true, Value = 40f }); c.SetDirectShot(new Vector3(78f, 38f, 108f), -18f, -18f, 54f); }, 28, 4.5f);

            // 6 camera-matched comparison shots
            AddShot("Screenshots/RealisticOverhaul/BeforeAfter/After_01_Overview.png", (h, c, s, u) => c.ApplyModePreset(CameraModeType.WorldOverview));
            AddShot("Screenshots/RealisticOverhaul/BeforeAfter/After_03_Forest.png", (h, c, s, u) => c.SetDirectShot(new Vector3(-92f, 22f, 12f), 32f, 20f, 42f));
            AddShot("Screenshots/RealisticOverhaul/BeforeAfter/After_12_Waterfall.png", (h, c, s, u) => c.SetDirectShot(new Vector3(0f, 24f, 68f), -18f, 18f, 46f));
            AddShot("Screenshots/RealisticOverhaul/BeforeAfter/After_14_Settlement.png", (h, c, s, u) => c.SetDirectShot(new Vector3(96f, 17f, -74f), -26f, 22f, 52f));
            AddShot("Screenshots/RealisticOverhaul/BeforeAfter/After_18_Meadow.png", (h, c, s, u) => c.SetDirectShot(new Vector3(114f, 18f, 24f), -35f, 18f, 34f));
            AddShot("Screenshots/RealisticOverhaul/BeforeAfter/After_18_Wildlife.png", (h, c, s, u) => c.SetDirectShot(new Vector3(112f, 18f, 22f), -35f, 16f, 22f));
        }

        private static void BuildRealistic9VideoQueue()
        {
            _videoQueue.Clear();
            const int F = 45;

            _videoQueue.Add(new VideoJob
            {
                ClipName = "01_FullExploration", TotalFrames = F,
                StartSetup = (h, c, s, u) => c.SetDirectShot(new Vector3(0f, 20f, 15f), -12f, 20f, 175f),
                PerFrame = (h, c, s, f) => c.SetDirectShot(new Vector3(0f, 20f, 15f), -12f + f * 0.7f, 20f, 175f - f * 0.6f)
            });
            _videoQueue.Add(new VideoJob
            {
                ClipName = "02_ForestAndFoliageWind", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Windy", Flag = false }); c.SetDirectShot(new Vector3(-86f, 22f, 12f), 28f, 14f, 40f); },
                PerFrame = (h, c, s, f) => c.SetDirectShot(new Vector3(-86f, 22f, 12f), 28f + f * 0.35f, 14f, 40f - f * 0.1f)
            });
            _videoQueue.Add(new VideoJob
            {
                ClipName = "03_WaterAndWaterfall", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0.25f }); c.SetDirectShot(new Vector3(0f, 22f, 68f), -10f, 15f, 44f); },
                PerFrame = (h, c, s, f) => { if (f == 12) h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1.0f }); c.SetDirectShot(new Vector3(0f, 22f, 68f), -10f + f * 0.2f, 15f, 44f); }
            });
            _videoQueue.Add(new VideoJob
            {
                ClipName = "04_WeatherAndFlooding", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = true, Option = "VideoStorm" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false }); c.SetDirectShot(new Vector3(-36f, 9.5f, -72f), 34f, 24f, 42f); },
                PerFrame = (h, c, s, f) => { h.Core.Step(0.32f); c.SetDirectShot(new Vector3(-36f, 9.5f, -72f), 34f + f * 0.2f, 24f, 42f); }
            });
            _videoQueue.Add(new VideoJob
            {
                ClipName = "05_DayToNightCycle", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 16.5f }); c.SetDirectShot(new Vector3(12f, 22f, 10f), 14f, 14f, 150f); },
                PerFrame = (h, c, s, f) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 16.5f + f * 0.14f }); c.SetDirectShot(new Vector3(12f, 22f, 10f), 14f + f * 0.25f, 14f, 150f); }
            });
            _videoQueue.Add(new VideoJob
            {
                ClipName = "06_SeasonalTransition", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" }); c.SetDirectShot(new Vector3(0f, 20f, 20f), 14f, 20f, 160f); },
                PerFrame = (h, c, s, f) =>
                {
                    if (f == 12) h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" });
                    else if (f == 24)
                    {
                        h.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
                        h.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f });
                        h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false });
                    }
                    h.Core.Step(0.28f);
                }
            });
            _videoQueue.Add(new VideoJob
            {
                ClipName = "07_WildlifeBehavior", TotalFrames = F,
                StartSetup = (h, c, s, u) => { c.SetDirectShot(new Vector3(114f, 18f, 24f), -35f, 18f, 26f); },
                PerFrame = (h, c, s, f) => { if (f == 18) h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm", Flag = false }); c.SetDirectShot(new Vector3(114f, 18f, 24f), -35f + f * 0.3f, 18f, 26f); }
            });
            _videoQueue.Add(new VideoJob
            {
                ClipName = "08_SettlementAndMechanics", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Evening" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.85f, SecondaryValue = 35f }); c.SetDirectShot(new Vector3(94f, 17f, -72f), -26f, 20f, 48f); },
                PerFrame = (h, c, s, f) => c.SetDirectShot(new Vector3(94f, 17f, -72f), -26f + f * 0.35f, 20f, 48f)
            });
            _videoQueue.Add(new VideoJob
            {
                ClipName = "09_SpecialEvents", TotalFrames = F,
                StartSetup = (h, c, s, u) => { h.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "CelebrationLighting", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Fireworks", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 40f }); h.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true, Value = 40f }); c.SetDirectShot(new Vector3(78f, 38f, 108f), -18f, -18f, 54f); },
                PerFrame = (h, c, s, f) => c.SetDirectShot(new Vector3(78f, 38f, 108f), -18f + f * 0.3f, -18f, 54f)
            });
        }

        private static bool _bench7Running;
        private static float _bench7Start;
        private static int _last7Phase = -1;
        private static readonly List<float>[] _bench7Ms = new List<float>[7];
        private static readonly List<int>[] _bench7Batches = new List<int>[7];
        private static readonly List<int>[] _bench7Tris = new List<int>[7];
        private static long _bench7PeakMemMb;

        public static string Start7Condition1080pBenchmark()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            _bench7Running = true;
            _bench7Start = Time.realtimeSinceStartup;
            _last7Phase = -1;
            _bench7PeakMemMb = 0;
            for (int i = 0; i < 7; i++)
            {
                _bench7Ms[i] ??= new List<float>();
                _bench7Batches[i] ??= new List<int>();
                _bench7Tris[i] ??= new List<int>();
                _bench7Ms[i].Clear();
                _bench7Batches[i].Clear();
                _bench7Tris[i].Clear();
            }
            if (File.Exists("Temp/RealisticBenchmarkReport.txt")) File.Delete("Temp/RealisticBenchmarkReport.txt");
            EditorApplication.update -= TickBenchmark7;
            EditorApplication.update += TickBenchmark7;
            return "Started 7-condition 1080p High preset benchmark.";
        }

        private static void TickBenchmark7()
        {
            if (!_bench7Running || !EditorApplication.isPlaying)
            {
                _bench7Running = false;
                EditorApplication.update -= TickBenchmark7;
                return;
            }

            float elapsed = Time.realtimeSinceStartup - _bench7Start;
            if (elapsed >= 59.5f)
            {
                _bench7Running = false;
                EditorApplication.update -= TickBenchmark7;
                WriteBenchmark7Report();
                return;
            }

            int phase = Mathf.Clamp((int)(elapsed / 8.5f), 0, 6);
            if (phase != _last7Phase)
            {
                _last7Phase = phase;
                ApplyBenchmark7Phase(phase);
            }

            float ms = Mathf.Max(0.1f, Time.unscaledDeltaTime * 1000f);
            _bench7Ms[phase].Add(ms);
            _bench7Batches[phase].Add(UnityStats.batches);
            _bench7Tris[phase].Add(UnityStats.triangles);
            long mb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            if (mb > _bench7PeakMemMb) _bench7PeakMemMb = mb;
        }

        private static void ApplyBenchmark7Phase(int phase)
        {
            var hub = WorldEngineHub.Instance;
            var cam = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            if (hub == null || cam == null) return;

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            hub.Core.AutoEventFramingEnabled = false;
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });

            switch (phase)
            {
                case 0: // Normal daytime
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 10.5f });
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    break;
                case 1: // Dense forest
                    cam.SetDirectShot(new Vector3(-86f, 22f, 12f), 32f, 18f, 44f);
                    break;
                case 2: // Heavy rain
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false });
                    cam.SetDirectShot(new Vector3(-36f, 10f, -70f), 34f, 22f, 48f);
                    break;
                case 3: // Thunderstorm
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Twilight" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm", Flag = false });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" });
                    cam.SetDirectShot(new Vector3(0f, 22f, 30f), 8f, 14f, 130f);
                    break;
                case 4: // Night
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" });
                    cam.SetDirectShot(new Vector3(96f, 17f, -74f), -32f, 18f, 46f);
                    break;
                case 5: // Waterfall
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1.0f });
                    cam.SetDirectShot(new Vector3(0f, 22f, 68f), -10f, 15f, 44f);
                    break;
                case 6: // Special events
                    if (scen != null) scen.StartScenario(WorldScenarioId.S09_NightCelebration);
                    cam.SetDirectShot(new Vector3(78f, 38f, 108f), -18f, -18f, 54f);
                    break;
            }
            cam.SnapImmediately();
        }

        private static void WriteBenchmark7Report()
        {
            string[] names =
            {
                "1. Normal Daytime (High)",
                "2. Dense Forest (High)",
                "3. Heavy Rain (High)",
                "4. Thunderstorm (High)",
                "5. Night (High)",
                "6. Waterfall (High)",
                "7. Special Events (High)"
            };

            var allMs = new List<float>();
            var sb = new StringBuilder();
            sb.AppendLine("=== ECHOVERSE REALISTIC OVERHAUL 7-CONDITION BENCHMARK (1920x1080 TARGET / HIGH PRESET) ===");
            sb.AppendLine($"CPU: {SystemInfo.processorType} ({SystemInfo.processorCount} cores)");
            sb.AppendLine($"GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB VRAM)");
            sb.AppendLine($"RAM: {SystemInfo.systemMemorySize} MB | GameView: {Screen.width}x{Screen.height} | Unity: {Application.unityVersion}");
            sb.AppendLine();

            for (int i = 0; i < 7; i++)
            {
                var msList = _bench7Ms[i];
                if (msList == null || msList.Count == 0) continue;
                allMs.AddRange(msList);
                var sorted = msList.OrderBy(x => x).ToList();
                float avgMs = sorted.Average();
                float p95Ms = sorted[Mathf.Clamp((int)(sorted.Count * 0.95f), 0, sorted.Count - 1)];
                float p99Ms = sorted[Mathf.Clamp((int)(sorted.Count * 0.99f), 0, sorted.Count - 1)];
                float maxMs = sorted[^1];
                int avgBatches = _bench7Batches[i].Count > 0 ? (int)_bench7Batches[i].Average() : 0;
                int avgTris = _bench7Tris[i].Count > 0 ? (int)_bench7Tris[i].Average() : 0;
                sb.AppendLine($"{names[i]}: samples={sorted.Count}, avgFPS={1000f / avgMs:F1}, 1pctLowFPS={1000f / p99Ms:F1}, minFPS={1000f / maxMs:F1}, avgMs={avgMs:F2}, p95Ms={p95Ms:F2}, avgBatches={avgBatches}, avgTris={avgTris}");
            }

            if (allMs.Count > 0)
            {
                var sortedAll = allMs.OrderBy(x => x).ToList();
                float avgAll = sortedAll.Average();
                float p95All = sortedAll[Mathf.Clamp((int)(sortedAll.Count * 0.95f), 0, sortedAll.Count - 1)];
                float p99All = sortedAll[Mathf.Clamp((int)(sortedAll.Count * 0.99f), 0, sortedAll.Count - 1)];
                float maxAll = sortedAll[^1];
                sb.AppendLine();
                sb.AppendLine($"TOTAL 7-CONDITION AGGREGATE: samples={sortedAll.Count}, avgFPS={1000f / avgAll:F1}, 1pctLowFPS={1000f / p99All:F1}, minFPS={1000f / maxAll:F1}, avgMs={avgAll:F2}, p95Ms={p95All:F2}, peakAllocMB={_bench7PeakMemMb}");
            }

            Directory.CreateDirectory("Temp");
            File.WriteAllText("Temp/RealisticBenchmarkReport.txt", sb.ToString());
        }
    }
}
