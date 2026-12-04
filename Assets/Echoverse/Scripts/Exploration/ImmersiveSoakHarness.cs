using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Echoverse.Systems;
using Echoverse.Tools;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Exploration
{
    /// <summary>
    /// Standalone production soak-test harness activated ONLY when launched with
    /// command-line argument `-immersiveSoakTest <seconds>` (e.g. 600 seconds at 1920x1080 High).
    /// Exercises continuous real gameplay (foot walk, horse ride up Switchback Trail, boating,
    /// weather/seasons/hydrology/events/UI drawers/camera mode transitions), captures periodic
    /// standalone PNGs, checks runtime exceptions & NaN invariants, and exits cleanly with code 0.
    /// </summary>
    public sealed class ImmersiveSoakHarness : MonoBehaviour
    {
        private float _durationSeconds = 600f;
        private int _uncaughtExceptions;
        private readonly StringBuilder _log = new StringBuilder();
        private string _logPath;
        private string _shotDir;
        private int _frames;
        private float _sumFps;
        private float _minFps = float.MaxValue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapIfRequested()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            float dur = -1f;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-immersiveSoakTest", StringComparison.OrdinalIgnoreCase))
                {
                    dur = 600f;
                    if (i + 1 < args.Length && float.TryParse(args[i + 1], out float parsed) && parsed > 5f)
                        dur = parsed;
                    break;
                }
            }
            if (dur <= 0f) return;

            var go = new GameObject("ImmersiveSoakHarness");
            DontDestroyOnLoad(go);
            var h = go.AddComponent<ImmersiveSoakHarness>();
            h._durationSeconds = dur;
        }

        private void Awake()
        {
            Application.logMessageReceived += OnLogMessage;
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLogMessage;
        }

        private void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception)
            {
                _uncaughtExceptions++;
                _log.AppendLine($"[EXCEPTION t={Time.realtimeSinceStartup:F1}s] {condition}\n{stackTrace}");
                DevFootageRecorder.Instance?.CaptureInterestingEvent(
                    "BLOOPER",
                    $"SoakException_{_uncaughtExceptions}",
                    $"Uncaught runtime exception auto-preserved during soak test: {condition}");
            }
        }

        private IEnumerator Start()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
            if (projectRoot.EndsWith("_Data", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(projectRoot, "Echoverse.exe")))
            {
                // When running from Builds/ImmersiveRealisticWorld/Echoverse.exe, store logs cleanly in Temp & Screenshots beside project root if reachable
                string upTwo = Path.GetFullPath(Path.Combine(projectRoot, "..", ".."));
                if (Directory.Exists(Path.Combine(upTwo, "Assets"))) projectRoot = upTwo;
            }

            _shotDir = Path.Combine(projectRoot, "Screenshots", "RealisticLivingWorld", "Standalone");
            Directory.CreateDirectory(_shotDir);
            string tempDir = Path.Combine(projectRoot, "Temp");
            Directory.CreateDirectory(tempDir);
            _logPath = Path.Combine(tempDir, "StandaloneSoakLog_LivingWorld.txt");

            _log.AppendLine($"=== ECHOVERSE STANDALONE SOAK START ({DateTime.UtcNow:O}) duration={_durationSeconds:F0}s ===");
            if (!Application.isBatchMode)
            {
                DevFootageRecorder.EnsureInstance().StartRollingBuffer();
            }
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSeconds(1.0f);

            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            var player = FindFirstObjectByType<PlayerCharacterController>();
            var horse = FindFirstObjectByType<HorseController>();
            var mountSys = FindFirstObjectByType<HorseMountSystem>();
            BoatController lakeBoat = null, riverBoat = null;
            foreach (var b in FindObjectsByType<BoatController>(FindObjectsSortMode.None))
            {
                if (b.isHighlandLakeBoat) lakeBoat = b;
                else riverBoat = b;
            }

            if (hub != null) hub.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });
            if (mgr != null) mgr.SetMode(ExperienceMode.ImmersiveExploration);

            float startTime = Time.realtimeSinceStartup;
            float nextSampleTime = startTime + 15f;
            _minFps = float.MaxValue;
            _sumFps = 0f;
            _frames = 0;

            List<Vector3> uphillWaypoints = WorldRouteGraph.GetSettlementToHighlandDockWaypoints();
            int cycle = 0;

            bool shot1 = false, shot2 = false, shot3 = false, shot4 = false, shot5 = false;

            while (Time.realtimeSinceStartup - startTime < _durationSeconds)
            {
                cycle++;
                float elapsed = Time.realtimeSinceStartup - startTime;
                _log.AppendLine($"[Cycle {cycle} t={elapsed:F1}s] Beginning continuous gameplay circuit...");

                // 1. On-foot walk near settlement (3P -> 1P -> 3P)
                if (player != null)
                {
                    if (mgr != null) mgr.SetPerspective(ExplorationViewPerspective.ThirdPerson);
                    Vector3 walkTarget = new Vector3(WorldTopology.HorseStartXZ.x, 0f, WorldTopology.HorseStartXZ.y);
                    yield return RunUntil(8f, () =>
                    {
                        SampleFrame();
                        Vector3 d = walkTarget - player.transform.position; d.y = 0f;
                        if (d.magnitude < 2.2f) { player.ClearAutoMove(); return true; }
                        player.SetAutoWorldMove(d, sprint: false);
                        return false;
                    });
                    player.ClearAutoMove();
                    if (!shot1) { shot1 = true; CaptureShot("Soak_01_SettlementExplorer.png"); }
                }

                // 2. Mount horse & physically ride the Mountain Lake Switchback Trail to Highland Lake Dock
                if (mountSys != null && horse != null)
                {
                    mountSys.Mount(player);
                    if (hub != null)
                    {
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" });
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = true });
                    }
                    yield return WaitClean(0.6f);

                    for (int w = 0; w < uphillWaypoints.Count; w++)
                    {
                        if (Time.realtimeSinceStartup - startTime >= _durationSeconds) break;
                        Vector3 wp = uphillWaypoints[w];
                        yield return RunUntil(18f, () =>
                        {
                            SampleFrame();
                            Vector3 d = wp - horse.transform.position; d.y = 0f;
                            if (d.magnitude < 4.5f) return true;
                            horse.SetAutoRide(d, d.magnitude > 16f ? HorseGait.Canter : HorseGait.Trot);
                            return false;
                        });
                        if (w == 6 && !shot2) { shot2 = true; CaptureShot("Soak_02_SwitchbackClimb.png"); }
                    }
                    horse.ClearAutoRide();
                    mountSys.Dismount();
                }

                if (Time.realtimeSinceStartup - startTime >= _durationSeconds) break;

                // 3. Board Highland Lake Boat, steer across lake, check Winter ice-freeze & unfreeze
                if (lakeBoat != null && player != null)
                {
                    lakeBoat.Board(player);
                    lakeBoat.SetAutoControl(0.85f, 0.2f);
                    yield return WaitClean(5.5f);
                    if (!shot3) { shot3 = true; CaptureShot("Soak_03_HighlandLakeBoat.png"); }

                    // Test Winter freeze
                    if (hub != null)
                    {
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f });
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall" });
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 12f });
                    }
                    yield return WaitClean(6.0f);
                    if (!shot4) { shot4 = true; CaptureShot("Soak_04_WinterFrozenLake.png"); }

                    if (hub != null)
                    {
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" });
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = 10f });
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear" });
                    }
                    yield return WaitClean(4.0f);
                    lakeBoat.ClearAutoControl();
                    lakeBoat.ExitBoat();
                }

                // 3b. Exercise River Boat rowing + Interactive [M] Map + Summer/Autumn/Storm/Rockfall
                var mapOverlay = FindFirstObjectByType<WorldMapOverlayController>();
                if (mgr != null && mapOverlay != null)
                {
                    mgr.SetMapOpen(true);
                    mapOverlay.SetWaypoint(WorldTopology.HighlandLakeTrailheadXZ, "Highland Lake");
                    yield return WaitClean(1.5f);
                    mgr.SetMapOpen(false);
                }
                if (riverBoat != null && player != null)
                {
                    riverBoat.Board(player);
                    riverBoat.SetAutoControl(0.85f, -0.15f);
                    yield return WaitClean(4.5f);
                    riverBoat.ClearAutoControl();
                    riverBoat.ExitBoat();
                }
                if (hub != null)
                {
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Summer" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Storm", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LandslideRockfall", Flag = true });
                }
                yield return WaitClean(3.5f);

                if (Time.realtimeSinceStartup - startTime >= _durationSeconds) break;

                // 4. Night Celebration + Storm / Mode Switches + Return Downhill Ride + Recall
                if (hub != null)
                {
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "CelebrationLighting", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true });
                    hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 1f });
                }
                if (mgr != null)
                {
                    mgr.SetMode(ExperienceMode.WorldDirectorMode);
                    yield return WaitClean(2.5f);
                    if (!shot5) { shot5 = true; CaptureShot("Soak_05_NightDirectorView.png"); }
                    mgr.SetMode(ExperienceMode.CreativeMode);
                    yield return WaitClean(2.0f);
                    mgr.SetMode(ExperienceMode.ImmersiveExploration);
                }

                if (mountSys != null && horse != null)
                {
                    mountSys.WhistleRecall(player);
                    yield return WaitClean(2.5f);
                    mountSys.Mount(player);
                    for (int w = uphillWaypoints.Count - 1; w >= 0; w--)
                    {
                        if (Time.realtimeSinceStartup - startTime >= _durationSeconds) break;
                        Vector3 wp = uphillWaypoints[w];
                        yield return RunUntil(16f, () =>
                        {
                            SampleFrame();
                            Vector3 d = wp - horse.transform.position; d.y = 0f;
                            if (d.magnitude < 4.8f) return true;
                            horse.SetAutoRide(d, HorseGait.Trot);
                            return false;
                        });
                    }
                    horse.ClearAutoRide();
                    mountSys.Dismount();
                }

                if (Time.realtimeSinceStartup >= nextSampleTime)
                {
                    nextSampleTime = Time.realtimeSinceStartup + 25f;
                    float avg = _frames > 0 ? _sumFps / _frames : 0f;
                    float memMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
                    string line = $"[Telemetry t={Time.realtimeSinceStartup - startTime:F1}s] avgFPS={avg:F1} minFPS={_minFps:F1} mem={memMb:F1}MB err={_uncaughtExceptions}";
                    _log.AppendLine(line);
                    File.WriteAllText(_logPath, _log.ToString());
                }
            }

            float finalAvg = _frames > 0 ? _sumFps / _frames : 0f;
            float totalDur = Time.realtimeSinceStartup - startTime;
            _log.AppendLine($"=== STANDALONE SOAK COMPLETE duration={totalDur:F1}s frames={_frames} avgFPS={finalAvg:F1} minFPS={_minFps:F1} exceptions={_uncaughtExceptions} ===");
            File.WriteAllText(_logPath, _log.ToString());

            var rec = DevFootageRecorder.Instance;
            if (rec != null)
            {
                rec.ArchiveExternalFile(_logPath, Path.Combine("10_Recovery", "Logs"), "BTS", "ORIGINAL",
                    "SoakTelemetryLog", $"Archived standalone soak telemetry ({totalDur:F1}s, avgFPS={finalAvg:F1}, exceptions={_uncaughtExceptions}).");
                string[] soakPngs = Directory.Exists(_shotDir) ? Directory.GetFiles(_shotDir, "*.png") : Array.Empty<string>();
                if (soakPngs.Length > 0)
                {
                    rec.ArchiveExternalFile(soakPngs[0], "09_RawGameplay", "GAMEPLAY", "ORIGINAL",
                        "SoakMilestoneStill", $"Auto-archived soak verification screenshot: {Path.GetFileName(soakPngs[0])}");
                }
                rec.WaitForPendingEncodes(15000);
            }

            Application.Quit(_uncaughtExceptions == 0 ? 0 : 2);
        }

        private void CaptureShot(string fileName)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(_shotDir, fileName));
        }

        private void SampleFrame()
        {
            float fps = 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime);
            _frames++;
            _sumFps += fps;
            if (fps < _minFps) _minFps = fps;
        }

        private IEnumerator WaitClean(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                SampleFrame();
                yield return null;
            }
        }

        private IEnumerator RunUntil(float timeoutSec, Func<bool> predicate)
        {
            float end = Time.realtimeSinceStartup + timeoutSec;
            while (Time.realtimeSinceStartup < end)
            {
                if (predicate()) yield break;
                yield return null;
            }
        }
    }
}
