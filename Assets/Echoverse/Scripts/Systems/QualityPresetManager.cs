using System;
using System.IO;
using Echoverse.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Echoverse.Systems
{
    /// <summary>
    /// Applies runtime graphics quality presets (Low, Medium, High, Cinematic) across URP render scale,
    /// shadow distance, MSAA, LOD bias, and particle budgets, plus handles standalone `-smokeTest` CLI verification.
    /// </summary>
    public sealed class QualityPresetManager : MonoBehaviour
    {
        public float ActiveParticleDensityMultiplier { get; private set; } = 1.0f;

        private bool _smokeRunning;
        private float _smokeElapsed;
        private int _smokeStage;

        private bool _soakRunning;
        private float _soakDuration = 600f;
        private float _soakElapsed;
        private float _soakNextStepTime;
        private float _soakNextLogTime = 30f;
        private float _soakNextShotTime = 5f;
        private int _soakCycleIdx;
        private float _soakFpsAccum;
        private int _soakFrameCount;
        private float _soakMinFps = 9999f;
        private float _soakOverallMinFps = 9999f;

        private void Awake()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnQualityPresetChanged += ApplyPreset;
                ApplyPreset(hub.Core != null ? hub.Core.QualityPreset : QualityPresetType.High);
            }
        }

        private void Start()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-smokeTest", StringComparison.OrdinalIgnoreCase))
                {
                    _smokeRunning = true;
                    _smokeElapsed = 0f;
                    _smokeStage = 0;
                    Debug.Log("[EchoverseSmokeTest] Standalone smoke test mode activated.");
                    break;
                }
                if (string.Equals(args[i], "-soakTest", StringComparison.OrdinalIgnoreCase))
                {
                    _soakRunning = true;
                    _soakElapsed = 0f;
                    _soakNextStepTime = 2f;
                    _soakNextLogTime = 30f;
                    _soakNextShotTime = 5f;
                    _soakCycleIdx = 0;
                    if (i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedDur) && parsedDur > 5f)
                        _soakDuration = parsedDur;
                    Debug.Log($"[EchoverseSoakTest] Standalone soak test mode activated for {_soakDuration:F0}s.");
                    break;
                }
            }
        }

        private void OnDestroy()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null) hub.OnQualityPresetChanged -= ApplyPreset;
        }

        private string _smokeShotDir;

        private string GetSmokeShotPath(string filename)
        {
            if (string.IsNullOrEmpty(_smokeShotDir))
            {
                string rootGuess = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                if (!Directory.Exists(Path.Combine(rootGuess, "Assets")))
                    rootGuess = Directory.GetCurrentDirectory();
                _smokeShotDir = Path.Combine(rootGuess, "Screenshots", "Standalone");
                Directory.CreateDirectory(_smokeShotDir);
            }
            return Path.Combine(_smokeShotDir, filename);
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;

            if (_soakRunning)
            {
                UpdateSoakTest(hub);
                return;
            }

            if (!_smokeRunning) return;

            _smokeElapsed += Time.unscaledDeltaTime;

            if (_smokeStage == 0 && _smokeElapsed > 3f)
            {
                _smokeStage = 1;
                string p1 = GetSmokeShotPath("01_Startup_Day.png");
                ScreenCapture.CaptureScreenshot(p1);
                Debug.Log($"[EchoverseSmokeTest] Stage 1 Clear Day captured -> {p1}. Applying HeavyRain + CulvertBlock + Medium.");
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = true, Option = "SmokeTest blockage" });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = false });
                hub.SetQualityPreset(QualityPresetType.Medium);
            }
            else if (_smokeStage == 1 && _smokeElapsed > 12f)
            {
                _smokeStage = 2;
                var s2 = hub.Core.CaptureSnapshot();
                string p2 = GetSmokeShotPath("02_HeavyRain_Medium.png");
                ScreenCapture.CaptureScreenshot(p2);
                Debug.Log($"[EchoverseSmokeTest] Stage 2 Heavy Rain captured -> {p2} | Rain={s2.RainIntensity:F2} | Flood={s2.RoadFloodDepthMeters:F2}m. Switching to Night + Celebration + Cinematic.");
                hub.SetQualityPreset(QualityPresetType.Cinematic);
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = false });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = false });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = 22.0f });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Fireworks", Flag = true, Value = 35f });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 35f });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "L_CelebrationArea" });
            }
            else if (_smokeStage == 2 && _smokeElapsed > 19f)
            {
                _smokeStage = 3;
                hub.Core.PresentationMode = true;
                string p3 = GetSmokeShotPath("03_NightCelebration_Presentation.png");
                ScreenCapture.CaptureScreenshot(p3);
                Debug.Log($"[EchoverseSmokeTest] Stage 3 Night Celebration captured -> {p3}.");
            }
            else if (_smokeStage == 3 && _smokeElapsed > 25f)
            {
                _smokeStage = 4;
                var snap = hub.Core.CaptureSnapshot();
                Debug.Log($"[EchoverseSmokeTest] PASS complete after {_smokeElapsed:F1}s | Quality={snap.QualityPreset} | Rain={snap.RainIntensity:F2} | Flood={snap.RoadFloodDepthMeters:F2}m | Fireworks={snap.FireworksActive} | Lanterns={snap.LanternsActive} | Actions={hub.Registry.Capabilities.Count}");
                Application.Quit(0);
            }
        }

        private void UpdateSoakTest(WorldEngineHub hub)
        {
            float dt = Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            _soakElapsed += dt;
            float instFps = 1f / dt;
            if (_soakElapsed > 3f && dt < 0.5f)
            {
                _soakFpsAccum += instFps;
                _soakFrameCount++;
                if (instFps < _soakMinFps) _soakMinFps = instFps;
                if (instFps < _soakOverallMinFps) _soakOverallMinFps = instFps;
            }

            if (_soakElapsed >= _soakNextStepTime)
            {
                _soakNextStepTime = _soakElapsed + 12f;
                RunSoakCycleStep(hub, _soakCycleIdx++);
            }

            if (_soakElapsed >= _soakNextShotTime)
            {
                _soakNextShotTime = _soakElapsed + 60f;
                string soakDir = Path.Combine(Path.GetDirectoryName(GetSmokeShotPath("dummy.png")) ?? "Screenshots", "..", "RealisticOverhaul", "Standalone");
                Directory.CreateDirectory(soakDir);
                int idx = Mathf.FloorToInt(_soakElapsed / 60f);
                string shotPath = Path.GetFullPath(Path.Combine(soakDir, $"Soak_{idx:D2}m.png"));
                ScreenCapture.CaptureScreenshot(shotPath);
                Debug.Log($"[EchoverseSoakTest] Captured standalone screenshot -> {shotPath}");
            }

            if (_soakElapsed >= _soakNextLogTime)
            {
                _soakNextLogTime = _soakElapsed + 30f;
                var snap = hub.Core.CaptureSnapshot();
                float avgFps = _soakFrameCount > 0 ? _soakFpsAccum / _soakFrameCount : instFps;
                long allocMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
                Debug.Log($"[EchoverseSoakTest] t={_soakElapsed:F1}/{_soakDuration:F0}s | AvgFPS={avgFps:F1} | MinFPS={_soakMinFps:F1} | AllocMB={allocMb} | Quality={snap.QualityPreset} | Rain={snap.RainIntensity:F2} | Flood={snap.RoadFloodDepthMeters:F2}m");
                _soakFpsAccum = 0f;
                _soakFrameCount = 0;
                _soakMinFps = 9999f;
            }

            if (_soakElapsed >= _soakDuration)
            {
                _soakRunning = false;
                var snap = hub.Core.CaptureSnapshot();
                long allocMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024);
                Debug.Log($"[EchoverseSoakTest] PASS complete after {_soakElapsed:F1}s | OverallMinFPS={_soakOverallMinFps:F1} | FinalAllocMB={allocMb} | Quality={snap.QualityPreset} | Actions={hub.Registry.Capabilities.Count}");
                Application.Quit(0);
            }
        }

        private void RunSoakCycleStep(WorldEngineHub hub, int stepIdx)
        {
            string[] weathers = { "Clear", "Overcast", "HeavyRain", "Thunderstorm", "DenseFog", "Windy", "Snowfall" };
            string[] seasons = { "Spring", "Summer", "Autumn", "Winter" };
            float[] hours = { 8.0f, 13.0f, 18.5f, 22.5f };
            float[] gates = { 0.0f, 0.5f, 1.0f };
            string[] regions = { "A_MountainRange", "C_WaterfallAndStreams", "D_Forest", "E_Meadow", "J_RuralSettlement", "L_CelebrationArea" };

            int wIdx = stepIdx % weathers.Length;
            int sIdx = (stepIdx / 2) % seasons.Length;
            int hIdx = stepIdx % hours.Length;
            int gIdx = stepIdx % gates.Length;
            int rIdx = stepIdx % regions.Length;

            hub.Core.AutoProgressTimeOfDay = false;
            hub.Core.PresentationMode = (stepIdx % 5 == 0);
            hub.SetQualityPreset(QualityPresetType.High);
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = seasons[sIdx] });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = seasons[sIdx] == "Winter" ? -10f : 0f });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_hour", Value = hours[hIdx] });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = weathers[wIdx], Flag = false });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = gates[gIdx] });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = (stepIdx % 4 == 2), Option = "SoakTest" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = regions[rIdx] });

            if (wIdx == 3)
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" });
            if (stepIdx % 6 == 3)
            {
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "Fireworks", Flag = true, Value = 18f });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LanternRelease", Flag = true, Value = 18f });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Epic_Action_Strike", Option = "Epic" });
            }
            if (stepIdx % 7 == 4)
            {
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false });
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_sheltered", Flag = true });
            }
        }

        public void ApplyPreset(QualityPresetType preset)
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            switch (preset)
            {
                case QualityPresetType.Low:
                    if (urp != null)
                    {
                        urp.renderScale = 0.78f;
                        urp.shadowDistance = 95f;
                        urp.msaaSampleCount = 1;
                    }
                    QualitySettings.lodBias = 0.7f;
                    ActiveParticleDensityMultiplier = 0.45f;
                    break;

                case QualityPresetType.Medium:
                    if (urp != null)
                    {
                        urp.renderScale = 0.90f;
                        urp.shadowDistance = 155f;
                        urp.msaaSampleCount = 2;
                    }
                    QualitySettings.lodBias = 1.0f;
                    ActiveParticleDensityMultiplier = 0.75f;
                    break;

                case QualityPresetType.High:
                    if (urp != null)
                    {
                        urp.renderScale = 1.0f;
                        urp.shadowDistance = 145f;
                        urp.msaaSampleCount = 4;
                    }
                    QualitySettings.lodBias = 1.05f;
                    ActiveParticleDensityMultiplier = 1.0f;
                    break;

                case QualityPresetType.Cinematic:
                    if (urp != null)
                    {
                        urp.renderScale = 1.15f;
                        urp.shadowDistance = 280f;
                        urp.msaaSampleCount = 4;
                    }
                    QualitySettings.lodBias = 2.0f;
                    ActiveParticleDensityMultiplier = 1.30f;
                    break;
            }
        }
    }
}
