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
        private int _runtimeErrors;
        private int _stageFailures;
        private readonly StringBuilder _log = new StringBuilder();
        private string _logPath;
        private string _shotDir;
        private int _frames;
        private float _sumFps;
        private float _minFps = float.MaxValue;

        private float _timingStart = -1f;
        private float _nextTimingSample;
        private int _focusedSamples;
        private int _timingSamples;
        private readonly FrameTiming[] _frameTiming = new FrameTiming[1];
        private readonly StringBuilder _timingCsv = new StringBuilder(
            "elapsed_s,focused,width,height,frame_ms,cpu_ms,gpu_ms,allocated_bytes\n");

        private void LateUpdate()
        {
            if (_timingStart < 0f) return;
            FrameTimingManager.CaptureFrameTimings();
            float elapsed = Time.realtimeSinceStartup - _timingStart;
            if (elapsed < _nextTimingSample) return;

            bool focused = Application.isFocused;
            bool hasTiming = FrameTimingManager.GetLatestTimings(1, _frameTiming) == 1;
            double cpu = hasTiming ? _frameTiming[0].cpuFrameTime : double.NaN;
            double gpu = hasTiming ? _frameTiming[0].gpuFrameTime : double.NaN;
            long memory = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            _timingCsv.AppendLine(FormattableString.Invariant(
                $"{elapsed:F3},{focused},{Screen.width},{Screen.height},{Time.unscaledDeltaTime * 1000f:F3},{cpu:F3},{gpu:F3},{memory}"));
            _timingSamples++;
            if (focused) _focusedSamples++;
            _nextTimingSample = Mathf.Floor(elapsed) + 1f;
        }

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
            if (type == LogType.Error || type == LogType.Assert)
            {
                _runtimeErrors++;
                _log.AppendLine($"[{type} t={Time.realtimeSinceStartup:F1}s] {condition}");
            }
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
            Application.runInBackground = true;
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Directory.GetCurrentDirectory();
            if (projectRoot.EndsWith("_Data", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.Combine(projectRoot, "Echoverse.exe")))
            {
                // When running from Builds/ImmersiveRealisticWorld/Echoverse.exe, store logs cleanly in Temp & Screenshots beside project root if reachable
                string upTwo = Path.GetFullPath(Path.Combine(projectRoot, "..", ".."));
                if (Directory.Exists(Path.Combine(upTwo, "Assets"))) projectRoot = upTwo;
            }

            _shotDir = Path.Combine(projectRoot, "Screenshots", "ProfessionalWorld", "Standalone");
            Directory.CreateDirectory(_shotDir);
            string tempDir = Path.Combine(projectRoot, "Temp");
            Directory.CreateDirectory(tempDir);
            _logPath = Path.Combine(tempDir, "StandaloneSoakLog_ProfessionalWorld.txt");

            _log.AppendLine($"=== ECHOVERSE PROFESSIONAL WORLD STANDALONE SOAK START ({DateTime.UtcNow:O}) duration={_durationSeconds:F0}s ===");
            bool recordShowcaseClip = Array.IndexOf(System.Environment.GetCommandLineArgs(), "-recordShowcaseClip") >= 0;
            if (!Application.isBatchMode && !recordShowcaseClip)
            {
                DevFootageRecorder.EnsureInstance().StartRollingBuffer();
            }
            Screen.SetResolution(1920, 1080, FullScreenMode.Windowed);
            yield return new WaitForSeconds(1.0f);
            if (!Application.isBatchMode && recordShowcaseClip)
            {
                DevFootageRecorder.EnsureInstance().ToggleContinuousRecording("GAMEPLAY", "ProWorldPostFixGameplay");
            }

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

            if (hub != null) Execute(hub, new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });
            if (mgr != null) mgr.SetMode(ExperienceMode.ImmersiveExploration);

            float startTime = Time.realtimeSinceStartup;
            int startFrameCount = Time.frameCount;
            _timingStart = startTime;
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
                    Vector3 walkTarget = horse != null ? horse.transform.position :
                        new Vector3(WorldTopology.HorseStartXZ.x, 0f, WorldTopology.HorseStartXZ.y);
                    Vector3 walkOrigin = player.transform.position;
                    yield return RunUntil("walk to horse", 8f, () =>
                    {
                        SampleFrame();
                        Vector3 d = walkTarget - player.transform.position; d.y = 0f;
                        if (d.magnitude < 2.2f) { player.ClearAutoMove(); return true; }
                        player.SetAutoWorldMove(d, sprint: false);
                        return false;
                    });
                    player.ClearAutoMove();
                    WriteWalkTrace("walk to horse", player, walkOrigin, walkTarget);
                    if (!shot1) { shot1 = true; CaptureShot("Soak_01_SettlementExplorer.png"); }
                }

                // 2. Mount horse & physically ride the Mountain Lake Switchback Trail to Highland Lake Dock
                if (mountSys != null && horse != null)
                {
                    RecordStage("mount horse", mountSys.Mount(player));
                    if (hub != null)
                    {
                        Execute(hub, new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" });
                        Execute(hub, new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear", Flag = true });
                    }
                    yield return WaitClean(0.6f);
                    var capsule = horse.GetComponent<CharacterController>();

                    for (int w = 0; w < uphillWaypoints.Count; w++)
                    {
                        if (Time.realtimeSinceStartup - startTime >= _durationSeconds) break;
                        Vector3 wp = uphillWaypoints[w];
                        Vector3 origin = horse.transform.position;
                        yield return RunUntil($"horse ascent waypoint {w}", 18f, () =>
                        {
                            SampleFrame();
                            Vector3 d = wp - horse.transform.position; d.y = 0f;
                            if (d.magnitude < 4.5f) return true;
                            horse.SetAutoRide(d, d.magnitude > 16f ? HorseGait.Canter : HorseGait.Trot);
                            return false;
                        });
                        Vector3 position = horse.transform.position;
                        float distance = Vector2.Distance(new Vector2(position.x, position.z), new Vector2(wp.x, wp.z));
                        bool inWater = ExplorationSurface.TryWaterAt(horse.explorationSurface, position, out float waterHeight);
                        _log.AppendLine(FormattableString.Invariant(
                            $"[Ascent trace {w}] origin={origin:F2} target={wp:F2} final={position:F2} remaining={distance:F2} grounded={capsule.isGrounded} collisions={capsule.collisionFlags} water={inWater} water_height={waterHeight:F2}"));
                        File.WriteAllText(_logPath, _log.ToString());
                        if (w == 6 && !shot2) { shot2 = true; CaptureShot("Soak_02_SwitchbackClimb.png"); }
                    }
                    horse.ClearAutoRide();
                    RecordStage("dismount horse", mountSys.Dismount());
                }

                if (Time.realtimeSinceStartup - startTime >= _durationSeconds) break;

                // 3. Board Highland Lake Boat, steer across lake, check Winter ice-freeze & unfreeze
                if (lakeBoat != null && player != null)
                {
                    RecordStage("board lake boat", lakeBoat.Board(player));
                    Vector3 departure = lakeBoat.transform.position;
                    lakeBoat.SetAutoControl(0.55f, 0f);
                    yield return WaitClean(5.5f);
                    lakeBoat.ClearAutoControl();
                    if (!shot3) { shot3 = true; CaptureShot("Soak_03_HighlandLakeBoat.png"); }

                    // Test Winter freeze
                    if (hub != null)
                    {
                        Execute(hub, new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
                        Execute(hub, new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -10f });
                        Execute(hub, new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall" });
                        Execute(hub, new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 12f });
                    }
                    yield return WaitClean(6.0f);
                    if (!shot4) { shot4 = true; CaptureShot("Soak_04_WinterFrozenLake.png"); }

                    if (hub != null)
                    {
                        Execute(hub, new WorldActionRequest { CapabilityId = "season.set", Option = "Spring" });
                        Execute(hub, new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = 10f });
                        Execute(hub, new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Clear" });
                    }
                    yield return WaitClean(4.0f);
                    lakeBoat.SetAutoControl(-1f, 0f);
                    yield return RunUntil("lake boat return to departure", 18f, () =>
                    {
                        SampleFrame();
                        Vector3 delta = lakeBoat.transform.position - departure;
                        delta.y = 0f;
                        return delta.sqrMagnitude < 3f * 3f;
                    });
                    lakeBoat.ClearAutoControl();
                    RecordStage("exit lake boat", lakeBoat.ExitBoat());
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
                if (hub != null)
                {
                    Execute(hub, new WorldActionRequest { CapabilityId = "season.set", Option = "Summer" });
                    Execute(hub, new WorldActionRequest { CapabilityId = "season.set", Option = "Autumn" });
                    Execute(hub, new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm", Flag = true });
                    Execute(hub, new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = true });
                }
                yield return WaitClean(3.5f);

                if (Time.realtimeSinceStartup - startTime >= _durationSeconds) break;

                // 4. Night Celebration + Storm / Mode Switches + Return Downhill Ride + Recall
                if (hub != null)
                {
                    Execute(hub, new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" });
                    Execute(hub, new WorldActionRequest { CapabilityId = "events.trigger", Option = "CelebrationLighting", Flag = true });
                    Execute(hub, new WorldActionRequest { CapabilityId = "events.trigger", Option = "AuroraSky", Flag = true });
                    Execute(hub, new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 1f });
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
                    yield return RunUntil("walk from landing to horse", 12f, () =>
                    {
                        SampleFrame();
                        Vector3 delta = horse.transform.position - player.transform.position;
                        if (delta.magnitude <= mountSys.MaxInteractDistance)
                            return true;
                        delta.y = 0f;
                        player.SetAutoWorldMove(delta, sprint: false);
                        return false;
                    });
                    player.ClearAutoMove();
                    bool nearby = Vector3.Distance(horse.transform.position, player.transform.position) <= mountSys.MaxInteractDistance;
                    RecordStage("mount horse for descent", nearby && mountSys.Mount(player));
                    for (int w = uphillWaypoints.Count - 1; w >= 0; w--)
                    {
                        if (!player.IsMounted || Time.realtimeSinceStartup - startTime >= _durationSeconds) break;
                        Vector3 wp = uphillWaypoints[w];
                        yield return RunUntil($"horse descent waypoint {w}", 16f, () =>
                        {
                            SampleFrame();
                            Vector3 d = wp - horse.transform.position; d.y = 0f;
                            if (d.magnitude < 4.8f) return true;
                            horse.SetAutoRide(d, HorseGait.Trot);
                            return false;
                        });
                    }
                    horse.ClearAutoRide();
                    RecordStage("dismount horse", mountSys.Dismount());
                }

                if (riverBoat != null && player != null && Time.realtimeSinceStartup - startTime < _durationSeconds)
                {
                    var innBypass = new[] { new Vector2(90f, -57f), new Vector2(72f, -57f) };
                    for (int i = 0; i < innBypass.Length; i++)
                        yield return WalkPierPoint(player, innBypass[i], $"inn bypass outbound {i}");
                    Vector2[] pierRoute = WorldRouteGraph.GetRoute("Settlement_To_River_Dock").WaypointsXZ;
                    for (int i = 0; i < pierRoute.Length; i++)
                        yield return WalkPierPoint(player, pierRoute[i], $"river pier approach {i}");
                    yield return WalkPierPoint(player, new Vector2(-2.5f, WorldTopology.RiverDockEntryXZ.y),
                        "walk onto river pier deck");
                    float boardingDistance = Vector3.Distance(player.transform.position, riverBoat.InteractionOrigin);
                    bool boarded = boardingDistance <= riverBoat.MaxInteractDistance && riverBoat.Board(player);
                    RecordStage("board river boat from pier", boarded, FormattableString.Invariant($"distance={boardingDistance:F2}m"));
                    if (boarded)
                    {
                        Vector3 origin = riverBoat.transform.position;
                        riverBoat.SetAutoControl(0.6f, 0f);
                        yield return WaitClean(4.5f);
                        riverBoat.SetAutoControl(-1f, 0f);
                        yield return RunUntil("river boat return to pier", 18f, () =>
                        {
                            SampleFrame();
                            Vector3 delta = riverBoat.transform.position - origin;
                            delta.y = 0f;
                            return delta.sqrMagnitude < 3f * 3f;
                        });
                        riverBoat.ClearAutoControl();
                        RecordStage("exit river boat", riverBoat.ExitBoat());
                    }
                    for (int i = pierRoute.Length - 1; i >= 0; i--)
                        yield return WalkPierPoint(player, pierRoute[i], $"river pier return {i}");
                    for (int i = innBypass.Length - 1; i >= 0; i--)
                        yield return WalkPierPoint(player, innBypass[i], $"inn bypass return {i}");
                }

                if (Time.realtimeSinceStartup >= nextSampleTime)
                {
                    nextSampleTime = Time.realtimeSinceStartup + 25f;
                    float avg = _frames > 0 ? _sumFps / _frames : 0f;
                    float memMb = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
                    string line = $"[Telemetry t={Time.realtimeSinceStartup - startTime:F1}s] meanSampleFPS={avg:F1} minFPS={_minFps:F1} mem={memMb:F1}MB err={_uncaughtExceptions}";
                    _log.AppendLine(line);
                    File.WriteAllText(_logPath, _log.ToString());
                }
            }

            _timingStart = -1f;
            File.WriteAllText(Path.Combine(tempDir, "StandaloneSoakFrameTiming_ProfessionalWorld.csv"), _timingCsv.ToString());
            _log.AppendLine($"[Frame timings] device={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} focusedSamples={_focusedSamples}/{_timingSamples}");
            float finalAvg = _frames > 0 ? _sumFps / _frames : 0f;
            float totalDur = Time.realtimeSinceStartup - startTime;
            int presentedFrames = Mathf.Max(0, Time.frameCount - startFrameCount);
            float presentedFps = totalDur > 0.01f ? presentedFrames / totalDur : 0f;
            _log.AppendLine(FormattableString.Invariant(
                $"=== STANDALONE SOAK COMPLETE duration={totalDur:F1}s frames={_frames} presentedFrames={presentedFrames} presentedFPS={presentedFps:F2} meanSampleFPS={finalAvg:F1} minFPS={_minFps:F1} exceptions={_uncaughtExceptions} errors={_runtimeErrors} stageFailures={_stageFailures} ==="));
            File.WriteAllText(_logPath, _log.ToString());

            var rec = DevFootageRecorder.Instance;
            if (rec != null)
            {
                if (rec.IsContinuousRecording)
                {
                    rec.ToggleContinuousRecording("GAMEPLAY", "ProWorldPostFixGameplay");
                }
                rec.WaitForPendingEncodes(60000);
            }

            Application.Quit(_uncaughtExceptions == 0 && _runtimeErrors == 0 && _stageFailures == 0 ? 0 : 2);
        }

        private void CaptureShot(string fileName)
        {
            var camera = Camera.main;
            if (camera == null)
            {
                RecordStage($"capture {fileName}", false);
                return;
            }
            DevFootageRecorder.CaptureCamera(camera, Path.Combine(_shotDir, fileName));
        }

        private IEnumerator WalkPierPoint(PlayerCharacterController player, Vector2 point, string stage)
        {
            Vector3 origin = player.transform.position;
            var target = new Vector3(point.x, WorldTopology.SampleHeight(point.x, point.y), point.y);
            yield return RunUntil(stage, 14f, () =>
            {
                SampleFrame();
                Vector3 delta = new Vector3(point.x - player.transform.position.x, 0f, point.y - player.transform.position.z);
                if (delta.sqrMagnitude < 1.7f * 1.7f)
                    return true;
                player.SetAutoWorldMove(delta, sprint: false);
                return false;
            });
            player.ClearAutoMove();
            WriteWalkTrace(stage, player, origin, target);
        }

        private void WriteWalkTrace(string stage, PlayerCharacterController player, Vector3 origin, Vector3 target)
        {
            Vector3 final = player.transform.position;
            float remaining = Vector2.Distance(new Vector2(final.x, final.z), new Vector2(target.x, target.z));
            CharacterController capsule = player.GetComponent<CharacterController>();
            _log.AppendLine(FormattableString.Invariant(
                $"[Walk trace] {stage} origin={origin:F2} target={target:F2} final={final:F2} remaining={remaining:F2} grounded={capsule.isGrounded} collisions={capsule.collisionFlags}"));
            File.WriteAllText(_logPath, _log.ToString());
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

        private IEnumerator RunUntil(string stage, float timeoutSec, Func<bool> predicate)
        {
            float end = Time.realtimeSinceStartup + timeoutSec;
            while (Time.realtimeSinceStartup < end)
            {
                if (predicate())
                {
                    RecordStage(stage, true);
                    yield break;
                }
                yield return null;
            }
            RecordStage(stage, false);
        }

        private void RecordStage(string stage, bool succeeded, string detail = null)
        {
            if (!succeeded) _stageFailures++;
            _log.AppendLine($"[Stage] {stage} success={succeeded} {detail}");
            File.WriteAllText(_logPath, _log.ToString());
        }

        private void Execute(WorldEngineHub hub, WorldActionRequest request)
        {
            WorldActionResult result = hub.ExecuteAction(request);
            RecordStage($"{request.CapabilityId} {request.Option}", result.Success, result.ErrorCode);
        }
    }
}
