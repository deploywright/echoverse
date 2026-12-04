using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Echoverse.Exploration;
using Echoverse.Systems;
using Echoverse.UI;
using Echoverse.World;
using UnityEditor;
using UnityEngine;

namespace Echoverse.EditorTools
{
    /// <summary>
    /// Gate 6 PlayMode QA runner for Immersive Realistic World:
    /// - 16 representative 1920x1080 PNG shots (with & without HUD overlays)
    /// - 3 continuous meaningful 6.0s (180 frames @ 30fps) gameplay MP4 frame sequences
    /// - 60-second 7-phase High-preset 1080p benchmark -> Temp/ImmersiveBenchmarkReport.txt
    /// </summary>
    public static class ImmersiveVisualQACapture
    {
        private const int W = 1920;
        private const int H = 1080;

        // ==================== OVERLAY-COMPATIBLE STATE PREPARATION ====================
        // Used with `unity command capture game_view --width 1920 --height 1080 --overlay true`
        public static string PrepareImmersiveShot(int idx)
        {
            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            var camDir = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var uniCam = UnityEngine.Object.FindFirstObjectByType<UnifiedCameraSystem>();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
            BoatController lakeBoat = null, riverBoat = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
            {
                if (b.isHighlandLakeBoat) lakeBoat = b;
                else riverBoat = b;
            }
            if (hub == null || mgr == null || player == null) return "ERROR_MISSING_ACTORS";

            // Reset cleanly before preparing target state
            if (player.IsMounted && mountSys != null) mountSys.Dismount();
            if (player.IsBoating)
            {
                lakeBoat?.ExitBoat();
                riverBoat?.ExitBoat();
            }
            mgr.CloseAllDrawers();
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            hub.Core.AutoProgressTimeOfDay = false;
            hub.Core.AutoEventFramingEnabled = false;
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });

            switch (idx)
            {
                case 1: // Clean default Exploration 3P overlooking Settlement & Horse
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    PlaceActor(player, WorldTopology.PlayerStartXZ, -32f);
                    PlaceActor(horse, WorldTopology.HorseStartXZ, -18f);
                    uniCam?.SetCameraAngles(-28f, 12f);
                    break;

                case 2: // Exploration 1P standing at Settlement overlooking valley
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.FirstPerson);
                    PlaceActor(player, WorldTopology.PlayerStartXZ, -32f);
                    uniCam?.SetCameraAngles(-28f, 8f);
                    break;

                case 3: // Mounted Horse at Settlement Trailhead
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    PlaceActor(horse, new Vector2(96f, -54f), -16f);
                    mountSys?.Mount(player);
                    uniCam?.SetCameraAngles(24f, 14f);
                    break;

                case 4: // Horse Riding along Mountain Lake Switchback Trail overlooking valley
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    PlaceActor(horse, new Vector2(74f, 150f), 220f);
                    mountSys?.Mount(player);
                    uniCam?.SetCameraAngles(205f, 15f);
                    break;

                case 5: // Highland Lake Dock & Playable Boat arrival
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    PlaceActor(player, WorldTopology.HighlandLakeTrailheadXZ, -95f);
                    PlaceActor(horse, new Vector2(48f, 130f), 140f);
                    uniCam?.SetCameraAngles(-95f, 16f);
                    break;

                case 6: // Steering Playable Boat in Highland Lake
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    lakeBoat?.Board(player);
                    uniCam?.SetCameraAngles(-85f, 18f);
                    break;

                case 7: // River Boat & Dock Pier
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    PlaceActor(player, WorldTopology.RiverDockEntryXZ, -100f);
                    uniCam?.SetCameraAngles(-100f, 16f);
                    break;

                case 8: // Real Poly Haven Conifer & Broadleaf Forest close-up
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    PlaceActor(player, new Vector2(-82f, 16f), 25f);
                    uniCam?.SetCameraAngles(25f, 4f);
                    break;

                case 9: // Real Poly Haven Forest Trail & Understory shrubs
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    PlaceActor(player, new Vector2(108f, 22f), -15f);
                    uniCam?.SetCameraAngles(-15f, 10f);
                    break;

                case 10: // Waterfall & Water Reflections
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1.0f });
                    PlaceActor(player, new Vector2(14f, 94f), -110f);
                    uniCam?.SetCameraAngles(-130f, 22f);
                    break;

                case 11: // Storm / Heavy Rain & Wetness while Mounted
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false });
                    for (int s = 0; s < 50; s++) hub.Core.Step(0.15f);
                    PlaceActor(horse, new Vector2(-28f, -72f), -85f);
                    mountSys?.Mount(player);
                    uniCam?.SetCameraAngles(-45f, 14f);
                    break;

                case 12: // Winter Snowfall & Frozen Highland Lake
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall", Flag = false });
                    for (int s = 0; s < 120; s++) hub.Core.Step(0.2f);
                    PlaceActor(player, WorldTopology.HighlandLakeTrailheadXZ, -90f);
                    uniCam?.SetCameraAngles(-85f, 16f);
                    break;

                case 13: // Night Celebration Lanterns & Aurora
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "CelebrationLighting", Flag = true, Value = 40f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true, Value = 40f });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 40f });
                    PlaceActor(player, new Vector2(88f, 94f), 10f);
                    uniCam?.SetCameraAngles(12f, -6f);
                    break;

                case 14: // World Control Drawer toggled open via Tab
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    PlaceActor(player, WorldTopology.PlayerStartXZ, -32f);
                    uniCam?.SetCameraAngles(-28f, 12f);
                    mgr.ToggleWorldControl();
                    break;

                case 15: // World Director Mode Full Overview
                    mgr.SetMode(ExperienceMode.WorldDirectorMode);
                    camDir?.ApplyModePreset(CameraModeType.WorldOverview);
                    camDir?.SnapImmediately();
                    break;

                case 16: // Creative Mode overlooking Mountain Range
                    mgr.SetMode(ExperienceMode.CreativeMode);
                    mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunset" });
                    PlaceActor(player, new Vector2(112f, 160f), -130f);
                    uniCam?.SetCameraAngles(-135f, 10f);
                    break;
            }
            return $"Prepared shot {idx}";
        }

        // ==================== CONTINUOUS GAMEPLAY VIDEO SEQUENCES ====================

        private static bool _vidRunning;
        private static int _vidClipIdx;
        private static int _vidFrame;
        private const int ClipTotalFrames = 180; // 6.0 seconds @ 30fps

        public static string StartImmersiveVideos()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            DevFootageEditorTools.ArchiveExistingDirectoryBeforeOverwrite("Screenshots/ImmersiveRealisticWorld/Videos", "ImmersiveVideos");
            _vidRunning = true;
            _vidClipIdx = 0;
            _vidFrame = -5; // 5 warmup frames per clip
            SetupVideoClip(0);
            EditorApplication.update -= TickVideoRecorder;
            EditorApplication.update += TickVideoRecorder;
            return "Started recording 3 immersive gameplay sequences (180 frames each @ 30fps -> Temp/VidFrames_Immersive).";
        }

        private static void SetupVideoClip(int idx)
        {
            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            var uniCam = UnityEngine.Object.FindFirstObjectByType<UnifiedCameraSystem>();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
            BoatController lakeBoat = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                if (b.isHighlandLakeBoat) lakeBoat = b;

            if (player.IsMounted) mountSys?.Dismount();
            if (player.IsBoating) lakeBoat?.ExitBoat();
            mgr?.CloseAllDrawers();
            hub?.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            if (hub != null) hub.Core.AutoProgressTimeOfDay = false;
            hub?.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });

            if (idx == 0) // 01_HorseRide_MountainLakeTrail (180 frames)
            {
                mgr?.SetMode(ExperienceMode.ImmersiveExploration);
                mgr?.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                PlaceActor(horse, new Vector2(112f, 160f), 232f);
                mountSys?.Mount(player);
                uniCam?.SetCameraAngles(232f, 14f);
            }
            else if (idx == 1) // 02_HighlandLake_Boating (180 frames)
            {
                mgr?.SetMode(ExperienceMode.ImmersiveExploration);
                mgr?.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                lakeBoat?.Board(player);
                uniCam?.SetCameraAngles(-85f, 16f);
            }
            else if (idx == 2) // 03_Storm_And_ModeSwitch (180 frames)
            {
                mgr?.SetMode(ExperienceMode.ImmersiveExploration);
                mgr?.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                PlaceActor(horse, new Vector2(44f, -75f), -85f);
                mountSys?.Mount(player);
                hub?.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm", Flag = false });
                hub?.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Twilight" });
                uniCam?.SetCameraAngles(-55f, 15f);
            }
        }

        private static void TickVideoRecorder()
        {
            if (!_vidRunning || !EditorApplication.isPlaying)
            {
                _vidRunning = false;
                EditorApplication.update -= TickVideoRecorder;
                return;
            }

            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
            var mgr = ExperienceModeManager.Instance;
            BoatController lakeBoat = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                if (b.isHighlandLakeBoat) lakeBoat = b;

            if (_vidFrame < 0)
            {
                _vidFrame++;
                return;
            }

            if (_vidClipIdx == 0 && horse != null)
            {
                Vector3 wp = _vidFrame < 90 ? new Vector3(72f, 38.8f, 164f) : new Vector3(52f, 39.8f, 144f);
                horse.SetAutoRide(wp - horse.transform.position, HorseGait.Canter);
            }
            else if (_vidClipIdx == 1 && lakeBoat != null)
            {
                lakeBoat.SetAutoControl(0.95f, Mathf.Sin(_vidFrame * 0.03f) * 0.35f);
            }
            else if (_vidClipIdx == 2)
            {
                if (horse != null) horse.SetAutoRide(new Vector3(-1f, 0f, -0.05f), HorseGait.Trot);
                if (_vidFrame == 45) WorldEngineHub.Instance?.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" });
                if (_vidFrame == 90 && mgr != null) mgr.SetMode(ExperienceMode.WorldDirectorMode);
                if (_vidFrame == 135 && mgr != null) mgr.SetMode(ExperienceMode.CinematicMode);
            }

            string[] names = { "01_HorseRide_MountainLakeTrail", "02_HighlandLake_Boating", "03_Storm_And_ModeSwitch" };
            string outPath = $"Temp/VidFrames_Immersive/{names[_vidClipIdx]}/frame_{_vidFrame:D4}.png";
            CaptureCameraToPng(Camera.main, outPath, 1280, 720);

            _vidFrame++;
            if (_vidFrame >= ClipTotalFrames)
            {
                horse?.ClearAutoRide();
                lakeBoat?.ClearAutoControl();
                _vidClipIdx++;
                if (_vidClipIdx >= 3)
                {
                    _vidRunning = false;
                    EditorApplication.update -= TickVideoRecorder;
                    File.WriteAllText("Temp/VidFrames_Immersive/DONE.txt", $"Completed 3 clips x {ClipTotalFrames} frames at {DateTime.UtcNow:O}");
                    if (player != null && player.IsMounted) mountSys?.Dismount();
                    if (player != null && player.IsBoating) lakeBoat?.ExitBoat();
                    mgr?.SetMode(ExperienceMode.ImmersiveExploration);
                }
                else
                {
                    _vidFrame = -5;
                    SetupVideoClip(_vidClipIdx);
                }
            }
        }

        // ==================== 60-SECOND IMMERSIVE 1080p HIGH BENCHMARK ====================

        private static bool _benchRunning;
        private static float _benchStart;
        private static int _lastPhase = -1;
        private static readonly List<float>[] _phaseMs = new List<float>[7];
        private static readonly List<int>[] _phaseBatches = new List<int>[7];
        private static readonly List<int>[] _phaseTris = new List<int>[7];
        private static long _peakMemMb;

        public static string StartImmersive60sBenchmark()
        {
            if (!EditorApplication.isPlaying) return "ERROR_NOT_PLAYING";
            _benchRunning = true;
            _benchStart = Time.realtimeSinceStartup;
            _lastPhase = -1;
            _peakMemMb = 0;
            for (int i = 0; i < 7; i++)
            {
                _phaseMs[i] ??= new List<float>();
                _phaseBatches[i] ??= new List<int>();
                _phaseTris[i] ??= new List<int>();
                _phaseMs[i].Clear();
                _phaseBatches[i].Clear();
                _phaseTris[i].Clear();
            }
            if (File.Exists("Temp/ImmersiveBenchmarkReport.txt")) File.Delete("Temp/ImmersiveBenchmarkReport.txt");
            EditorApplication.update -= TickBenchmark;
            EditorApplication.update += TickBenchmark;
            return "Started 60-second Immersive World benchmark (High preset).";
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
                WriteBenchmarkReport();
                return;
            }

            int phase = Mathf.Clamp((int)(elapsed / 8.5f), 0, 6);
            if (phase != _lastPhase)
            {
                _lastPhase = phase;
                PrepareImmersiveShot(phase switch
                {
                    0 => 1,  // Settlement Explore 3P
                    1 => 4,  // Mountain Switchback Horse Ride
                    2 => 8,  // Dense Poly Haven Forest
                    3 => 6,  // Highland Lake Boating
                    4 => 11, // Storm Rain & Mud
                    5 => 10, // Waterfall Release
                    _ => 13  // Night Celebration
                });
            }

            float ms = Mathf.Max(0.1f, Time.unscaledDeltaTime * 1000f);
            _phaseMs[phase].Add(ms);
            _phaseBatches[phase].Add(UnityStats.batches);
            _phaseTris[phase].Add(UnityStats.triangles);
            long mb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            if (mb > _peakMemMb) _peakMemMb = mb;
        }

        private static void WriteBenchmarkReport()
        {
            string[] names =
            {
                "1. Exploration 3P (Settlement)",
                "2. Mounted Horse (Switchback Trail)",
                "3. Dense Real Poly Haven Forest",
                "4. Highland Lake Boating",
                "5. Thunderstorm & Wet Mud",
                "6. Waterfall Cascade Release",
                "7. Night Celebration & Aurora"
            };

            var allMs = new List<float>();
            var sb = new StringBuilder();
            sb.AppendLine("=== ECHOVERSE IMMERSIVE REALISTIC WORLD 60s BENCHMARK (HIGH PRESET) ===");
            sb.AppendLine($"CPU: {SystemInfo.processorType} ({SystemInfo.processorCount} cores)");
            sb.AppendLine($"GPU: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB VRAM)");
            sb.AppendLine($"RAM: {SystemInfo.systemMemorySize} MB | Viewport: {Screen.width}x{Screen.height} | Unity: {Application.unityVersion}");
            sb.AppendLine();

            for (int i = 0; i < 7; i++)
            {
                var list = _phaseMs[i];
                if (list == null || list.Count == 0) continue;
                allMs.AddRange(list);
                var sorted = list.OrderBy(x => x).ToList();
                float avg = sorted.Average();
                float p99 = sorted[Mathf.Clamp((int)(sorted.Count * 0.99f), 0, sorted.Count - 1)];
                float max = sorted[^1];
                int avgB = _phaseBatches[i].Count > 0 ? (int)_phaseBatches[i].Average() : 0;
                int avgT = _phaseTris[i].Count > 0 ? (int)_phaseTris[i].Average() : 0;
                sb.AppendLine($"{names[i]}: samples={sorted.Count}, avgFPS={1000f / avg:F1}, 1pctLowFPS={1000f / p99:F1}, minFPS={1000f / max:F1}, avgMs={avg:F2}, avgBatches={avgB}, avgTris={avgT}");
            }

            if (allMs.Count > 0)
            {
                var sortedAll = allMs.OrderBy(x => x).ToList();
                float avgAll = sortedAll.Average();
                float p99All = sortedAll[Mathf.Clamp((int)(sortedAll.Count * 0.99f), 0, sortedAll.Count - 1)];
                float maxAll = sortedAll[^1];
                sb.AppendLine();
                sb.AppendLine($"AGGREGATE 60s BENCHMARK: samples={sortedAll.Count}, avgFPS={1000f / avgAll:F1}, 1pctLowFPS={1000f / p99All:F1}, minFPS={1000f / maxAll:F1}, avgMs={avgAll:F2}, peakAllocMB={_peakMemMb}");
            }

            Directory.CreateDirectory("Temp");
            File.WriteAllText("Temp/ImmersiveBenchmarkReport.txt", sb.ToString());
            DevFootageEditorTools.ArchiveLogFile("Temp/ImmersiveBenchmarkReport.txt", "ImmersiveBenchmarkReport");
        }

        private static void PlaceActor(Component actor, Vector2 xz, float yawDeg)
        {
            if (actor == null) return;
            var cc = actor.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            float y = WorldTopology.SampleHeight(xz.x, xz.y) + 0.08f;
            actor.transform.SetPositionAndRotation(new Vector3(xz.x, y, xz.y), Quaternion.Euler(0f, yawDeg, 0f));
            if (cc != null) cc.enabled = true;
        }

        private static void CaptureCameraToPng(Camera cam, string relativePath, int width, int height)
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
    }
}
