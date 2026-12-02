using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Echoverse.Systems;
using Echoverse.UI;
using Echoverse.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Echoverse.EditorTools
{
    public static class EchoverseQARunner
    {
        public static string PrepareShot(int shotIndex)
        {
            var hub = WorldEngineHub.Instance;
            var cam = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            var hud = UnityEngine.Object.FindFirstObjectByType<EchoverseWorldHUDController>();
            if (hub == null || cam == null) return "MISSING_HUB_OR_CAM";

            // Reset clean baseline unless chaining physical aftermath
            if (shotIndex != 20)
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });

            hub.Core.AutoProgressTimeOfDay = false;
            SetDevOverlay(hud, false);

            switch (shotIndex)
            {
                case 1: // Overview HUD
                    hub.Core.PresentationMode = false;
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
                case 2: // Overview Clean
                    hub.Core.PresentationMode = true;
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
                case 3: // Region A Mountain Range
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(-10f, 52f, 200f), 12f, 16f, 125f);
                    break;
                case 4: // Region B Highland Lake & Piers
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(12f, 40f, 122f), -42f, 22f, 55f);
                    break;
                case 5: // Region C Waterfall & Streams
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(0f, 24f, 68f), -18f, 18f, 46f);
                    break;
                case 6: // Region D Forest
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(-92f, 22f, 12f), 32f, 20f, 42f);
                    break;
                case 7: // Region E Meadow & Deer
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(114f, 18f, 24f), -35f, 18f, 34f);
                    break;
                case 8: // Region F River Basin & Boats
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(-12f, 12f, -24f), 24f, 22f, 38f);
                    break;
                case 9: // Region G Roads & Bridges Dry
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(-28f, 10f, -72f), 28f, 22f, 46f);
                    break;
                case 10: // Region H Windmill Hill
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = 0.85f, SecondaryValue = 45f });
                    cam.SetDirectShot(new Vector3(-125f, 31f, -135f), 148f, 14f, 26f);
                    break;
                case 11: // Region I Watermill & Water Gate
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(16f, 17f, 46f), -36f, 18f, 32f);
                    break;
                case 12: // Region J Rural Settlement
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(96f, 17f, -74f), -26f, 22f, 52f);
                    break;
                case 13: // Region K Campsite
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Evening" });
                    cam.SetDirectShot(new Vector3(-70f, 19f, 38f), 36f, 22f, 24f);
                    break;
                case 14: // Region L Celebration Plaza
                    hub.Core.PresentationMode = true;
                    cam.SetDirectShot(new Vector3(88f, 23f, 102f), -48f, 18f, 36f);
                    break;
                case 15: // Heavy Rain & Flooded Road (with HUD)
                    hub.Core.PresentationMode = false;
                    scen.StartScenario(WorldScenarioId.S03_StormChainReaction);
                    hub.Core.AutoProgressTimeOfDay = false;
                    for (int i = 0; i < 150; i++) hub.Core.Step(0.1f);
                    cam.SetDirectShot(new Vector3(-42f, 9.5f, -72f), 35f, 24f, 42f);
                    break;
                case 16: // Sunset Golden Hour Valley (Section 33 #22)
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Sunset" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Overcast" });
                    cam.SetDirectShot(new Vector3(10f, 24f, 15f), 22f, 16f, 155f);
                    break;
                case 17: // Winter Snowfall
                    hub.Core.PresentationMode = true;
                    scen.StartScenario(WorldScenarioId.S04_WinterAndSpring);
                    hub.Core.AutoProgressTimeOfDay = false;
                    for (int i = 0; i < 160; i++) hub.Core.Step(0.1f);
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
                case 18: // Wet & Muddy Terrain Close-Up (Section 33 #17)
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain" });
                    for (int i = 0; i < 90; i++) hub.Core.Step(0.1f);
                    cam.SetDirectShot(new Vector3(-56f, 9.2f, -66f), 42f, 26f, 22f);
                    break;
                case 19: // Frozen Highland Lake Ice
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -14f });
                    for (int i = 0; i < 200; i++) hub.Core.Step(0.1f);
                    cam.SetDirectShot(new Vector3(-12f, 40f, 125f), 25f, 24f, 64f);
                    break;
                case 20: // Exposed Campfire Extinguished + Steam + Burn Spot vs Sheltered Hearth Lit
                    hub.Core.PresentationMode = true;
                    scen.StartScenario(WorldScenarioId.S05_FireVersusRain);
                    hub.Core.AutoProgressTimeOfDay = false;
                    for (int i = 0; i < 100; i++) hub.Core.Step(0.1f);
                    cam.SetDirectShot(new Vector3(-70f, 19f, 38f), 32f, 24f, 24f);
                    break;
                case 21: // Mountain Rockfall
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false });
                    cam.SetDirectShot(new Vector3(-68f, 36f, 150f), 15f, 20f, 52f);
                    break;
                case 22: // Wildlife Close-Up (Deer & Stag Herd in Sunlit Meadow - Section 33 #20)
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 10.5f });
                    cam.SetDirectShot(new Vector3(114f, 16.8f, 22f), -35f, 14f, 20f);
                    break;
                case 23: // Night Settlement Glowing Lanterns & Chimneys
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" });
                    cam.SetDirectShot(new Vector3(96f, 17f, -74f), -32f, 20f, 48f);
                    break;
                case 24: // Presentation Mode with Caption Overlay (Section 33 #28)
                    hub.Core.PresentationMode = true;
                    scen.StartScenario(WorldScenarioId.S02_UpstreamWaterRelease);
                    hub.Core.AutoProgressTimeOfDay = false;
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
                case 25: // Fireworks + Sky Lanterns + Aurora
                    hub.Core.PresentationMode = true;
                    scen.StartScenario(WorldScenarioId.S09_NightCelebration);
                    hub.Core.AutoProgressTimeOfDay = false;
                    cam.SetDirectShot(new Vector3(72f, 36f, 108f), -42f, 10f, 75f);
                    break;
                case 26: // Rainbow over Waterfall
                    hub.Core.PresentationMode = true;
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "LightRain" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Rainbow", Flag = true });
                    cam.SetDirectShot(new Vector3(0f, 24f, 42f), -12f, 10f, 88f);
                    break;
                case 27: // Music Reactive Festival UI (with FFT Bars & Progress Bar)
                    hub.Core.PresentationMode = false;
                    if (hud != null) hud.SelectTab("music");
                    scen.StartScenario(WorldScenarioId.S08_MusicDirector);
                    hub.Core.AutoProgressTimeOfDay = false;
                    cam.SetDirectShot(new Vector3(88f, 24f, 102f), -44f, 18f, 42f);
                    break;
                case 28: // Developer Telemetry UI
                    hub.Core.PresentationMode = false;
                    SetDevOverlay(hud, true);
                    cam.ApplyModePreset(CameraModeType.WorldOverview);
                    cam.SnapImmediately();
                    break;
            }
            return $"Prepared shot {shotIndex}";
        }

        private static void SetDevOverlay(EchoverseWorldHUDController hud, bool open)
        {
            if (hud != null) hud.SetDeveloperMode(open);
        }

        private static bool _benchRunning;
        private static float _benchStart;
        private static int _lastPhase = -1;
        private static readonly List<float>[] _phaseFrameMs = { new List<float>(), new List<float>(), new List<float>(), new List<float>() };
        private static readonly List<int>[] _phaseBatches = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        private static readonly List<int>[] _phaseTris = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        private static long _peakMemMb;

        public static string Start60sBenchmark()
        {
            _benchRunning = true;
            _benchStart = Time.realtimeSinceStartup;
            _lastPhase = -1;
            _peakMemMb = 0;
            for (int i = 0; i < 4; i++) { _phaseFrameMs[i].Clear(); _phaseBatches[i].Clear(); _phaseTris[i].Clear(); }
            EditorApplication.update -= TickBenchmark;
            EditorApplication.update += TickBenchmark;
            return "Started 60s continuous 4-phase benchmark.";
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

            int phase = Mathf.Clamp((int)(elapsed / 15.0f), 0, 3);
            if (phase != _lastPhase)
            {
                _lastPhase = phase;
                var hub = WorldEngineHub.Instance;
                var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
                if (hub != null && scen != null)
                {
                    if (phase == 0) scen.StartScenario(WorldScenarioId.S01_DynamicWeatherShowcase);
                    else if (phase == 1) scen.StartScenario(WorldScenarioId.S03_StormChainReaction);
                    else if (phase == 2)
                    {
                        scen.StartScenario(WorldScenarioId.S06_LivingForest);
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.topple_tree" });
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.snap_branch" });
                    }
                    else if (phase == 3)
                    {
                        scen.StartScenario(WorldScenarioId.S09_NightCelebration);
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Epic_Action_Strike", Option = "Epic" });
                    }
                }
            }

            float ms = Time.unscaledDeltaTime * 1000f;
            _phaseFrameMs[phase].Add(ms);
            _phaseBatches[phase].Add(UnityStats.batches);
            _phaseTris[phase].Add(UnityStats.triangles);
            long mb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            if (mb > _peakMemMb) _peakMemMb = mb;
        }

        private static void WriteBenchmarkReport()
        {
            string[] names = { "Normal (0-15s)", "Weather-Heavy (15-30s)", "Physics-Heavy (30-45s)", "Night & Special Events (45-60s)" };
            var allMs = new List<float>();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== ECHOVERSE 60-SECOND CONTINUOUS PERFORMANCE BENCHMARK ===");
            for (int i = 0; i < 4; i++)
            {
                var msList = _phaseFrameMs[i];
                if (msList.Count == 0) continue;
                allMs.AddRange(msList);
                var sorted = msList.OrderBy(x => x).ToList();
                float avgMs = sorted.Average();
                float p95Ms = sorted[(int)(sorted.Count * 0.95f)];
                float maxMs = sorted[^1];
                int avgBatches = _phaseBatches[i].Count > 0 ? (int)_phaseBatches[i].Average() : 0;
                int avgTris = _phaseTris[i].Count > 0 ? (int)_phaseTris[i].Average() : 0;
                sb.AppendLine($"{names[i]}: samples={sorted.Count}, avgFPS={1000f/avgMs:F1}, minFPS={1000f/maxMs:F1}, p95Ms={p95Ms:F2}, avgBatches={avgBatches}, avgTris={avgTris}");
            }
            if (allMs.Count > 0)
            {
                var sortedAll = allMs.OrderBy(x => x).ToList();
                float avgAll = sortedAll.Average();
                float p95All = sortedAll[(int)(sortedAll.Count * 0.95f)];
                float maxAll = sortedAll[^1];
                sb.AppendLine($"TOTAL 60s AGGREGATE: samples={sortedAll.Count}, avgFPS={1000f/avgAll:F1}, minFPS={1000f/maxAll:F1}, p95Ms={p95All:F2}, peakMemMB={_peakMemMb}");
            }
            File.WriteAllText("Temp/PerfBenchmarkReport.txt", sb.ToString());
        }

        public static string CaptureSampleMetrics(string label)
        {
            float fps = 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            long memMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
            int batches = UnityStats.batches;
            int tris = UnityStats.triangles;
            return $"{label}: fps={fps:F1}, frameMs={(1000f/Mathf.Max(1f,fps)):F2}, batches={batches}, tris={tris}, memMB={memMb}";
        }
    }
}
