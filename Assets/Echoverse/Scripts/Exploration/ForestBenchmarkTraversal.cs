using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using Echoverse.Tools;
using Echoverse.World;
using Echoverse.Systems;

namespace Echoverse.Exploration
{
    public sealed class ForestBenchmarkTraversal : MonoBehaviour
    {
        private static readonly Vector2[] Route =
        {
            new Vector2(59.05f, 18f), new Vector2(58.87f, 24f),
            new Vector2(56.73f, 32f), new Vector2(53.46f, 40f),
            new Vector2(50.41f, 48f), new Vector2(48.47f, 56f),
            new Vector2(47.79f, 64f), new Vector2(47.80f, 72f),
            new Vector2(47.66f, 80f), new Vector2(46.77f, 88f),
            new Vector2(45.19f, 96f)
        };

        private int _errors;
        public static Vector2 MountainTrailPoint(int index) =>
            new Vector2(392f + index * 4f, 266f) * (2493.798f / 512f);

        public static Vector2 CurvedMountainTrailPoint(int index) =>
            new Vector2(389f + index * 4f, 268f - 2f * Mathf.Sin(index * 2f * Mathf.PI / 13f))
            * (2493.798f / 512f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartIfRequested()
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene == "Echoverse_LakeStudy" &&
                Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkTraversal") >= 0)
                new GameObject(nameof(ForestBenchmarkTraversal)).AddComponent<ForestBenchmarkTraversal>();
            if ((scene == "Echoverse_ArtBenchmark" || scene == "Echoverse_MountainTraversal" ||
                 scene == "Echoverse_CurvedMountainTraversal") &&
                Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestBenchmarkTraversal") >= 0)
                new GameObject(nameof(ForestBenchmarkTraversal)).AddComponent<ForestBenchmarkTraversal>();
        }

        private void Awake() => Application.logMessageReceived += CountErrors;
        private void OnDestroy() => Application.logMessageReceived -= CountErrors;

        private void CountErrors(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                _errors++;
        }

        private static void CaptureHorseSide(Camera camera, Transform horse, string path)
        {
            Vector3 originalPosition = camera.transform.position;
            Quaternion originalRotation = camera.transform.rotation;
            Vector3 target = horse.position + Vector3.up * 1.12f;
            Vector3 right = Vector3.Cross(Vector3.up, horse.forward).normalized;
            camera.transform.position = target + right * 4.1f - horse.forward * 0.75f;
            camera.transform.LookAt(target);
            try
            {
                DevFootageRecorder.CaptureCamera(camera, path, 1280, 720);
            }
            finally
            {
                camera.transform.SetPositionAndRotation(originalPosition, originalRotation);
            }
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return new WaitForSecondsRealtime(2f);
            var player = FindFirstObjectByType<PlayerCharacterController>();
            if (player == null)
            {
                Debug.LogError("Forest benchmark has no exploration controller.");
                Application.Quit(1);
                yield break;
            }
            if (SceneManager.GetActiveScene().name == "Echoverse_LakeStudy")
            {
                yield return TraverseLake(player);
                yield break;
            }

            bool horseback = Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestBenchmarkHorseback") >= 0;
            Vector2[] route = Route;
            string scene = SceneManager.GetActiveScene().name;
            bool curved = scene == "Echoverse_CurvedMountainTraversal";
            bool mountain = curved || scene == "Echoverse_MountainTraversal";
            if (mountain)
            {
                route = new Vector2[14];
                for (int i = 0; i < route.Length; i++)
                    route[i] = curved ? CurvedMountainTrailPoint(i) : MountainTrailPoint(i);
            }
            bool gaitStudy = !horseback &&
                Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestBenchmarkGaitStudy") >= 0;
            bool soak = Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestBenchmarkSoak") >= 0;
            double duration = soak ? 600.0 : mountain ? 120.0 : 60.0;
            HorseController horse = horseback ? FindFirstObjectByType<HorseController>() : null;
            HorseMountSystem mount = horse != null ? horse.GetComponent<HorseMountSystem>() : null;
            if (horseback && (mount == null || Vector3.Distance(player.transform.position, mount.InteractionOrigin) >
                mount.MaxInteractDistance || !mount.Mount(player)))
            {
                Debug.LogError("The forest traversal could not mount the horse from the trailhead.");
                Application.Quit(1);
                yield break;
            }

            Transform traveler = horseback ? horse.transform : player.transform;
            CharacterController grounding = traveler.GetComponent<CharacterController>();
            var frames = new List<float>(12000);
            Camera followCamera = Camera.main;
            Terrain terrain = Terrain.activeTerrain;
            bool hoofStudy = horseback &&
                Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestBenchmarkHooves") >= 0;
            Transform[] hoofMarkers = hoofStudy && horse.horseAnimator != null ? FindHoofMarkers(horse) : null;
            if (hoofStudy && (terrain == null || hoofMarkers == null || Array.Exists(hoofMarkers, marker => marker == null)))
            {
                Debug.LogError("Hoof study requires terrain and four terminal leg joints.");
                Application.Quit(1);
                yield break;
            }
            float maximumFollowHeight = 0f;
            float lowestCameraGroundClearance = float.PositiveInfinity;
            string output = Path.Combine(System.Environment.CurrentDirectory, "Traversal_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(output);
            using var hoofSamples = hoofStudy
                ? new StreamWriter(Path.Combine(output, "HoofMarkers.csv")) { AutoFlush = true }
                : null;
            using var meshSamples = hoofStudy
                ? new StreamWriter(Path.Combine(output, "HoofMesh.csv")) { AutoFlush = true }
                : null;
            hoofSamples?.WriteLine("elapsed_seconds,front_left_m,front_right_m,back_left_m,back_right_m");
            meshSamples?.WriteLine("elapsed_seconds,front_left_m,front_right_m,back_left_m,back_right_m");
            SkinnedMeshRenderer horseSkin = hoofStudy
                ? horse.horseAnimator.GetComponentInChildren<SkinnedMeshRenderer>()
                : null;
            if (hoofStudy && horseSkin == null)
            {
                Debug.LogError("Hoof study requires a skinned horse mesh.");
                Application.Quit(1);
                yield break;
            }
            Mesh bakedHorse = horseSkin != null ? new Mesh() : null;
            var horseVertices = new List<Vector3>();
            List<int>[] hoofVertices = null;
            double nextMeshSample = 2.0;
            double nextHoofSample = 0.0;
            if (mountain && terrain != null)
                WriteMountainGrade(terrain, route, output);
            string sequence = null;
            if (Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestBenchmarkMotionFrames") >= 0)
            {
                sequence = Path.Combine(output, "MotionFrames");
                Directory.CreateDirectory(sequence);
            }

            bool sideView = horseback &&
                Array.IndexOf(System.Environment.GetCommandLineArgs(), "-forestBenchmarkSideView") >= 0;
            var captureTimes = new List<string>();
            var gaitSamples = new List<string> { "elapsed_seconds,command,horizontal_speed_mps,animator_speed,normalized_time,grounded" };
            using var soakSamples = soak
                ? new StreamWriter(Path.Combine(output, "SoakSamples.csv")) { AutoFlush = true }
                : null;
            soakSamples?.WriteLine("elapsed_seconds,waypoints,distance_m,focused,unity_allocated_bytes,unity_reserved_bytes,managed_bytes,cpu_frame_ms,gpu_frame_ms");
            var frameTiming = new FrameTiming[1];
            double nextSoakSample = 1.0;
            double nextGaitSample = 0.5;
            double nextMotionFrame = 5.0;
            int target = 1;
            int direction = 1;
            int reached = 0;
            int grounded = 0;
            float distance = 0f;
            Vector3 previous = traveler.position;
            double start = Time.realtimeSinceStartupAsDouble;
            double lastFrame = start;
            double nextCapture = 10.0;
            while (Time.realtimeSinceStartupAsDouble - start < duration)
            {
                Vector3 current = traveler.position;
                Vector2 waypoint = route[target];
                var move = new Vector3(waypoint.x - current.x, 0f, waypoint.y - current.z);
                if (move.sqrMagnitude < 0.8f)
                {
                    reached++;
                    if (target == 0 || target == route.Length - 1)
                        direction = -direction;
                    target += direction;
                }

                double elapsedBeforeMove = Time.realtimeSinceStartupAsDouble - start;
                bool sprint = gaitStudy && elapsedBeforeMove >= 8.0 && elapsedBeforeMove < 16.0;
                if (horseback)
                    horse.SetAutoRide(move.normalized, HorseGait.Walk);
                else
                    player.SetAutoWorldMove(move.normalized, sprint);
                distance += Vector2.Distance(new Vector2(current.x, current.z), new Vector2(previous.x, previous.z));
                previous = current;
                if (grounding != null && grounding.isGrounded)
                    grounded++;
                if (followCamera != null && terrain != null)
                {
                    Vector3 cameraPosition = followCamera.transform.position;
                    maximumFollowHeight = Mathf.Max(maximumFollowHeight, cameraPosition.y - current.y);
                    float groundHeight = terrain.SampleHeight(cameraPosition) + terrain.transform.position.y;
                    lowestCameraGroundClearance = Mathf.Min(lowestCameraGroundClearance, cameraPosition.y - groundHeight);
                }

                double now = Time.realtimeSinceStartupAsDouble;
                double elapsedAtFrame = now - start;
                if (horseSkin != null && elapsedAtFrame >= nextMeshSample)
                {
                    horseSkin.BakeMesh(bakedHorse);
                    bakedHorse.GetVertices(horseVertices);
                    if (hoofVertices == null)
                    {
                        hoofVertices = SelectHoofVertices(horseSkin.transform, horseVertices, hoofMarkers);
                        Debug.Log($"Hoof mesh vertices: {hoofVertices[0].Count}, {hoofVertices[1].Count}, {hoofVertices[2].Count}, {hoofVertices[3].Count}.");
                    }
                    meshSamples.WriteLine(FormattableString.Invariant(
                        $"{elapsedAtFrame:F6},{MeshClearance(0):F4},{MeshClearance(1):F4},{MeshClearance(2):F4},{MeshClearance(3):F4}"));
                    nextMeshSample = (Math.Floor(elapsedAtFrame * 10.0) + 1.0) / 10.0;
                }
                if (hoofStudy && elapsedAtFrame >= nextHoofSample)
                {
                    hoofSamples.WriteLine(FormattableString.Invariant(
                        $"{elapsedAtFrame:F6},{Clearance(hoofMarkers[0]):F4},{Clearance(hoofMarkers[1]):F4},{Clearance(hoofMarkers[2]):F4},{Clearance(hoofMarkers[3]):F4}"));
                    nextHoofSample = (Math.Floor(elapsedAtFrame * 30.0) + 1.0) / 30.0;
                }
                if (soak)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    if (elapsedAtFrame >= nextSoakSample)
                    {
                        bool hasTiming = FrameTimingManager.GetLatestTimings(1, frameTiming) == 1;
                        double cpu = hasTiming ? frameTiming[0].cpuFrameTime : double.NaN;
                        double gpu = hasTiming ? frameTiming[0].gpuFrameTime : double.NaN;
                        long allocated = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                        long reserved = UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong();
                        soakSamples.WriteLine(FormattableString.Invariant(
                            $"{elapsedAtFrame:F3},{reached},{distance:F1},{Application.isFocused},{allocated},{reserved},{GC.GetTotalMemory(false)},{cpu:F3},{gpu:F3}"));
                        nextSoakSample = Math.Floor(elapsedAtFrame) + 1.0;
                    }
                }
                if (gaitStudy && elapsedAtFrame >= nextGaitSample)
                {
                    Animator animator = player.animator;
                    float animatorSpeed = animator != null ? animator.GetFloat("Speed") : float.NaN;
                    float normalizedTime = animator != null ? animator.GetCurrentAnimatorStateInfo(0).normalizedTime : float.NaN;
                    string command = sprint ? "sprint" : "walk";
                    gaitSamples.Add(FormattableString.Invariant(
                        $"{elapsedAtFrame:F3},{command},{player.CurrentHorizontalSpeed:F3},{animatorSpeed:F3},{normalizedTime:F3},{player.IsGrounded}"));
                    nextGaitSample = (Math.Floor(elapsedAtFrame * 2.0) + 1.0) / 2.0;
                }
                if (sequence != null && followCamera != null && elapsedAtFrame >= nextMotionFrame && elapsedAtFrame < 25.0)
                {
                    string frameName = $"Frame_{captureTimes.Count:0000}.png";
                    string framePath = Path.Combine(sequence, frameName);
                    if (sideView)
                        CaptureHorseSide(followCamera, traveler, framePath);
                    else
                        DevFootageRecorder.CaptureCamera(followCamera, framePath, 960, 540);
                    captureTimes.Add(FormattableString.Invariant($"{frameName},{elapsedAtFrame:F6}"));
                    nextMotionFrame = (Math.Floor(elapsedAtFrame * 10.0) + 1.0) / 10.0;
                }

                if (elapsedAtFrame >= nextCapture)
                {
                    if (followCamera != null)
                        DevFootageRecorder.CaptureCamera(followCamera, Path.Combine(output, $"Traversal_{nextCapture:00}s.png"));
                    nextCapture += soak ? 120 : 20;
                }

                yield return null;
                double frameTime = Time.realtimeSinceStartupAsDouble;
                frames.Add((float)((frameTime - lastFrame) * 1000.0));
                lastFrame = frameTime;
            }

            player.ClearAutoMove();
            if (bakedHorse != null)
                Destroy(bakedHorse);
            bool dismounted = false;
            if (horseback)
            {
                horse.ClearAutoRide();
                dismounted = mount.Dismount();
            }
            double elapsed = lastFrame - start;
            frames.Sort();
            float p95 = frames[Mathf.Clamp(Mathf.CeilToInt(frames.Count * 0.95f) - 1, 0, frames.Count - 1)];
            string result = FormattableString.Invariant(
                $"horseback={horseback} dismounted={dismounted} motion_frames={captureTimes.Count} seconds={elapsed:F3} frames={frames.Count} fps={frames.Count / elapsed:F2} p95_ms={p95:F2} distance_m={distance:F1} waypoints={reached} final_x={previous.x:F2} final_z={previous.z:F2} grounded_frames={grounded} max_follow_height_m={maximumFollowHeight:F2} min_camera_ground_clearance_m={lowestCameraGroundClearance:F2} errors={_errors} resolution={Screen.width}x{Screen.height}");
            File.WriteAllText(Path.Combine(output, "Traversal.txt"), result);
            if (gaitStudy)
                File.WriteAllLines(Path.Combine(output, "GaitSamples.csv"), gaitSamples);
            if (sequence != null)
            {
                captureTimes.Insert(0, "frame,elapsed_seconds");
                File.WriteAllLines(Path.Combine(sequence, "FrameTimes.csv"), captureTimes);
            }
            Debug.Log(result);
            Application.Quit(reached >= route.Length - 1 && _errors == 0 && (!horseback || dismounted) ? 0 : 1);

            float Clearance(Transform marker)
            {
                Vector3 point = marker.position;
                return point.y - terrain.SampleHeight(point) - terrain.transform.position.y;
            }

            float MeshClearance(int hoof)
            {
                float lowest = float.PositiveInfinity;
                foreach (int index in hoofVertices[hoof])
                {
                    Vector3 point = horseSkin.transform.TransformPoint(horseVertices[index]);
                    lowest = Mathf.Min(lowest, point.y - terrain.SampleHeight(point) - terrain.transform.position.y);
                }
                return lowest;
            }
        }

        private IEnumerator TraverseLake(PlayerCharacterController player)
        {
            if (Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkWeather") >= 0)
            {
                yield return CaptureLakeWeather();
                yield break;
            }
            if (Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkDockWalk") >= 0)
            {
                yield return TraverseLakeDock(player);
                yield break;
            }
            bool keyboardStudy = Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkKeyboard") >= 0;
            bool rainStudy = Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkRainRowing") >= 0;
            var weather = rainStudy ? FindFirstObjectByType<ValleyEnvironmentVisualController>() : null;
            var core = rainStudy ? WorldEngineHub.Instance?.Core : null;
            if (rainStudy)
            {
                if (core == null || weather == null || weather.rainAudioSource == null)
                {
                    Debug.LogError("Rain rowing requires the lake weather and audio presenters.");
                    Application.Quit(1);
                    yield break;
                }
                core.ApplyWeatherPreset(WeatherPreset.HeavyRain);
                yield return new WaitForSecondsRealtime(3f);
            }
            Keyboard keyboard = keyboardStudy ? InputSystem.AddDevice<Keyboard>() : null;
            BoatController boat = FindFirstObjectByType<BoatController>();
            if (boat == null || boat.explorationSurface == null ||
                Vector3.Distance(player.transform.position, boat.InteractionOrigin) > boat.MaxInteractDistance)
            {
                Debug.LogError("Lake benchmark could not board from the landing.");
                Application.Quit(1);
                yield break;
            }
            if (keyboardStudy)
                yield return PressInteract();
            else
                boat.Board(player);
            if (!boat.IsOccupied || !player.IsBoating)
            {
                Debug.LogError("Lake benchmark did not enter the boarded state.");
                Application.Quit(1);
                yield break;
            }

            var surface = boat.explorationSurface;
            float startZ = boat.transform.position.z;
            float minimumDepth = float.PositiveInfinity;
            string output = Path.Combine(System.Environment.CurrentDirectory, "LakeTraversal_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(output);
            SetThrottle(1);
            double end = Time.realtimeSinceStartupAsDouble + 9.0;
            while (Time.realtimeSinceStartupAsDouble < end)
            {
                SampleDepth();
                yield return null;
            }
            float outbound = boat.transform.position.z - startZ;
            float rainIntensity = rainStudy ? core.RainIntensity : 0f;
            int particles = rainStudy && weather.rainParticles != null ? weather.rainParticles.particleCount : 0;
            float rainVolume = rainStudy ? weather.rainAudioSource.volume : 0f;
            bool rainAudio = rainStudy && weather.rainAudioSource.isPlaying;
            if (keyboardStudy)
                yield return PressInteract();
            else
                boat.ExitBoat();
            bool deniedOffshore = boat.IsOccupied && player.IsBoating;
            if (Camera.main != null)
                DevFootageRecorder.CaptureCamera(Camera.main, Path.Combine(output, "Rowing.png"));

            float openWaterTurn = 0f;
            if (keyboardStudy)
            {
                float startYaw = boat.transform.eulerAngles.y;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                double turnDeadline = Time.realtimeSinceStartupAsDouble + 2.0;
                while (Time.realtimeSinceStartupAsDouble < turnDeadline &&
                       Mathf.DeltaAngle(startYaw, boat.transform.eulerAngles.y) < 12f)
                    yield return null;
                openWaterTurn = Mathf.DeltaAngle(startYaw, boat.transform.eulerAngles.y);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.A));
                turnDeadline = Time.realtimeSinceStartupAsDouble + 2.0;
                while (Time.realtimeSinceStartupAsDouble < turnDeadline &&
                       Mathf.DeltaAngle(startYaw, boat.transform.eulerAngles.y) > 0.1f)
                    yield return null;
            }
            SetThrottle(-1);
            end = Time.realtimeSinceStartupAsDouble + 35.0;
            Vector3 previousPosition = boat.transform.position;
            double stableSince = Time.realtimeSinceStartupAsDouble;
            bool stoppedAtShallows = false;
            while (Time.realtimeSinceStartupAsDouble < end)
            {
                SampleDepth();
                double now = Time.realtimeSinceStartupAsDouble;
                Vector3 position = boat.transform.position;
                Vector2 planarDelta = new Vector2(position.x - previousPosition.x, position.z - previousPosition.z);
                if (planarDelta.sqrMagnitude > 0.025f * 0.025f)
                {
                    previousPosition = position;
                    stableSince = now;
                }
                float depth = boat.GetMinimumHullDepth(boat.transform.position, boat.transform.eulerAngles.y);
                if (Vector3.Distance(position, boat.preferredDockExitAnchor.position) <= boat.MaxInteractDistance &&
                    depth < 0.35f && now - stableSince >= 1.0)
                {
                    stoppedAtShallows = true;
                    break;
                }
                yield return null;
            }
            boat.ClearAutoControl();
            float shoreTurn = 0f;
            if (keyboardStudy && stoppedAtShallows)
            {
                float startYaw = boat.transform.eulerAngles.y;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                end = Time.realtimeSinceStartupAsDouble + 1.0;
                while (Time.realtimeSinceStartupAsDouble < end)
                {
                    SampleDepth();
                    yield return null;
                }
                shoreTurn = Mathf.DeltaAngle(startYaw, boat.transform.eulerAngles.y);
            }
            if (keyboardStudy)
            {
                yield return PressInteract();
                InputSystem.RemoveDevice(keyboard);
            }
            else
                boat.ExitBoat();
            bool ashore = !boat.IsOccupied && !player.IsBoating &&
                !ExplorationSurface.TryWaterAt(surface, player.transform.position, out _);
            bool onDeck = !boat.IsOccupied && !player.IsBoating && boat.deckExitAnchor != null &&
                Physics.Raycast(player.transform.position + Vector3.up, Vector3.down, out RaycastHit deckHit, 2f, ~0,
                    QueryTriggerInteraction.Ignore) && deckHit.collider.transform == boat.deckExitAnchor.parent;
            string result = FormattableString.Invariant(
                $"keyboard_events={keyboardStudy} outbound_m={outbound:F2} min_hull_depth_m={minimumDepth:F3} stopped_at_shallows={stoppedAtShallows} open_water_turn_degrees={openWaterTurn:F2} shore_turn_degrees={shoreTurn:F2} denied_offshore_exit={deniedOffshore} disembarked_dry={ashore} disembarked_on_deck={onDeck} errors={_errors}");
            File.WriteAllText(Path.Combine(output, "LakeTraversal.txt"), result);
            Debug.Log(result);
            if (rainStudy)
            {
                string rainReport = FormattableString.Invariant(
                    $"rain_intensity={rainIntensity:F3} particles={particles} rain_audio_playing={rainAudio} rain_volume={rainVolume:F3}");
                File.WriteAllText(Path.Combine(output, "RainRowing.txt"), rainReport);
                Debug.Log(rainReport);
            }
            Application.Quit(outbound > 15f && minimumDepth >= 0.27f && stoppedAtShallows &&
                deniedOffshore && (ashore || onDeck) && (!keyboardStudy || openWaterTurn >= 12f) &&
                (!rainStudy || (rainIntensity > 0.5f && particles > 0 && rainAudio && rainVolume > 0.2f)) && _errors == 0 ? 0 : 1);

            void SampleDepth()
            {
                minimumDepth = Mathf.Min(minimumDepth,
                    boat.GetMinimumHullDepth(boat.transform.position, boat.transform.eulerAngles.y));
            }

            void SetThrottle(int direction)
            {
                if (keyboardStudy)
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(direction > 0 ? Key.W : Key.S));
                else
                    boat.SetAutoControl(direction, 0f);
            }

            IEnumerator PressInteract()
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
        }

        private IEnumerator CaptureLakeWeather()
        {
            WorldSimulationCore core = WorldEngineHub.Instance?.Core;
            var visuals = FindFirstObjectByType<ValleyEnvironmentVisualController>();
            Camera camera = Camera.main;
            if (core == null || visuals == null || visuals.rainParticles == null || camera == null)
            {
                Debug.LogError("Lake weather benchmark requires the world engine, rain presenter and camera.");
                Application.Quit(1);
                yield break;
            }
            string output = Path.Combine(System.Environment.CurrentDirectory, "LakeWeather_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(output);
            core.AutoProgressTimeOfDay = false;
            core.SetTimeOfDay(12f);
            core.ApplyWeatherPreset(WeatherPreset.Clear);
            yield return new WaitForSecondsRealtime(1f);
            float dayLight = visuals.mainDirectionalLight.intensity;
            DevFootageRecorder.CaptureCamera(camera, Path.Combine(output, "ClearNoon.png"));
            core.ApplyWeatherPreset(WeatherPreset.HeavyRain);
            yield return new WaitForSecondsRealtime(3f);
            float rainfall = core.RainIntensity;
            int particles = visuals.rainParticles.particleCount;
            DevFootageRecorder.CaptureCamera(camera, Path.Combine(output, "HeavyRain.png"));
            core.ApplyWeatherPreset(WeatherPreset.Clear);
            core.SetTimeOfDay(23f);
            yield return new WaitForSecondsRealtime(3f);
            float nightLight = visuals.mainDirectionalLight.intensity;
            DevFootageRecorder.CaptureCamera(camera, Path.Combine(output, "ClearNight.png"));
            string report = FormattableString.Invariant(
                $"noon_sun={dayLight:F3} night_sun={nightLight:F3} rain_intensity={rainfall:F3} rain_particles={particles} errors={_errors}");
            File.WriteAllText(Path.Combine(output, "LakeWeather.txt"), report);
            Debug.Log(report);
            Application.Quit(dayLight > nightLight && rainfall > 0.5f && particles > 0 && _errors == 0 ? 0 : 1);
        }

        private IEnumerator TraverseLakeDock(PlayerCharacterController player)
        {
            bool night = Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkNightWalk") >= 0;
            bool outageStudy = night &&
                Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkLightingOutage") >= 0;
            bool lanternsLit = false;
            Light[] lanterns = null;
            if (night)
            {
                var core = WorldEngineHub.Instance?.Core;
                var visuals = FindFirstObjectByType<ValleyEnvironmentVisualController>();
                if (core == null || visuals == null)
                {
                    Debug.LogError("Night dock walk requires the world engine and environmental visuals.");
                    Application.Quit(1);
                    yield break;
                }
                core.AutoProgressTimeOfDay = false;
                core.SetTimeOfDay(23f);
                yield return new WaitForSecondsRealtime(1f);
                lanterns = visuals.localNightLights;
                lanternsLit = lanterns != null && lanterns.Length == 2 &&
                    Array.TrueForAll(lanterns, light => light != null && light.isActiveAndEnabled && light.intensity > 0f);
            }
            GameObject dock = GameObject.Find("Lakeside timber landing");
            if (dock == null)
            {
                Debug.LogError("Lake dock walk requires the timber landing.");
                Application.Quit(1);
                yield break;
            }
            Vector3 entry = dock.transform.TransformPoint(new Vector3(5.3f, 0f, 0f));
            Transform rampEntry = GameObject.Find("Lake ramp entry")?.transform;
            if (rampEntry != null)
                entry = rampEntry.position;
            Vector3 deck = dock.transform.TransformPoint(new Vector3(-2.7f, 0f, 0f));
            Vector3 start = player.transform.position;
            var points = new List<Vector3>();
            if (Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkApproach") >= 0)
            {
                Transform approach = GameObject.Find("Lake approach waypoints")?.transform;
                if (approach == null || approach.childCount == 0)
                {
                    Debug.LogError("Lake approach test requires route waypoints.");
                    Application.Quit(1);
                    yield break;
                }
                var capsule = player.GetComponent<CharacterController>();
                capsule.enabled = false;
                player.transform.position = approach.GetChild(0).position + Vector3.up * 0.05f;
                capsule.enabled = true;
                foreach (Transform point in approach)
                    if (rampEntry == null || point.position.z < entry.z)
                        points.Add(point.position);
            }
            int deckIndex = points.Count + 2;
            Vector3 approachTurn = rampEntry != null ? entry : new Vector3(start.x, 0f, entry.z);
            points.AddRange(new[] { approachTurn, entry, deck, entry, approachTurn, start });
            int reached = 0;
            bool onDeck = false;
            bool returnedToDeck = false;
            bool transfer = Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lakeBenchmarkDeckTransfer") >= 0;
            for (int index = 0; index < points.Count; index++)
            {
                Vector3 point = points[index];
                double deadline = Time.realtimeSinceStartupAsDouble + 8.0;
                while (Time.realtimeSinceStartupAsDouble < deadline)
                {
                    Vector3 direction = point - player.transform.position;
                    direction.y = 0f;
                    if (direction.sqrMagnitude < 0.14f)
                    {
                        reached++;
                        break;
                    }
                    player.SetAutoWorldMove(direction.normalized, sprint: false);
                    yield return null;
                }
                if (reached != index + 1)
                    break;
                if (index == deckIndex)
                {
                    Vector3 rayStart = player.transform.position + Vector3.up;
                    onDeck = player.IsGrounded &&
                        Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 2f, ~0,
                            QueryTriggerInteraction.Ignore) && hit.collider.gameObject == dock;
                    if (onDeck && transfer)
                    {
                        player.ClearAutoMove();
                        BoatController boat = FindFirstObjectByType<BoatController>();
                        if (boat != null && Vector3.Distance(player.transform.position, boat.InteractionOrigin) <= boat.MaxInteractDistance &&
                            boat.Board(player) && boat.ExitBoat())
                        {
                            yield return null;
                            returnedToDeck = !player.IsBoating && Physics.Raycast(player.transform.position + Vector3.up,
                                Vector3.down, out RaycastHit exitHit, 2f, ~0, QueryTriggerInteraction.Ignore) &&
                                exitHit.collider.gameObject == dock;
                        }
                    }
                }
            }
            player.ClearAutoMove();
            string output = Path.Combine(System.Environment.CurrentDirectory, "LakeDockWalk_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(output);
            if (night && Camera.main != null)
                DevFootageRecorder.CaptureCamera(Camera.main, Path.Combine(output, "NightLanding.png"));
            bool blackout = false;
            bool restored = false;
            if (outageStudy && lanternsLit)
            {
                WorldEngineHub hub = WorldEngineHub.Instance;
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LightingOutage", Flag = true, Value = 5f });
                yield return new WaitForSecondsRealtime(1f);
                blackout = hub.Core.PowerOutageActive && Array.TrueForAll(lanterns, light => !light.enabled);
                if (Camera.main != null)
                    DevFootageRecorder.CaptureCamera(Camera.main, Path.Combine(output, "LightingOutage.png"));
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LightingOutage", Flag = false });
                yield return new WaitForSecondsRealtime(1f);
                restored = !hub.Core.PowerOutageActive && Array.TrueForAll(lanterns, light => light.isActiveAndEnabled);
                if (Camera.main != null)
                    DevFootageRecorder.CaptureCamera(Camera.main, Path.Combine(output, "LightingRestored.png"));
            }
            Vector3 final = player.transform.position;
            string report = FormattableString.Invariant(
                $"waypoints={reached}/{points.Count} grounded_on_dock={onDeck} deck_transfer={returnedToDeck} night={night} lanterns_lit={lanternsLit} outage={blackout} restored={restored} final_xyz={final.x:F2},{final.y:F2},{final.z:F2} errors={_errors}");
            File.WriteAllText(Path.Combine(output, "DockWalk.txt"), report);
            Debug.Log(report);
            Application.Quit(reached == points.Count && onDeck && (!transfer || returnedToDeck) &&
                (!night || lanternsLit) && (!outageStudy || (blackout && restored)) && _errors == 0 ? 0 : 1);
        }

        private static List<int>[] SelectHoofVertices(Transform mesh, List<Vector3> vertices, Transform[] markers)
        {
            var result = new List<int>[markers.Length];
            for (int hoof = 0; hoof < markers.Length; hoof++)
            {
                result[hoof] = new List<int>();
                Vector3 marker = markers[hoof].position;
                for (int index = 0; index < vertices.Count; index++)
                {
                    Vector3 offset = mesh.TransformPoint(vertices[index]) - marker;
                    if (offset.sqrMagnitude <= 0.18f * 0.18f && offset.y <= 0.03f)
                        result[hoof].Add(index);
                }
                if (result[hoof].Count == 0)
                    Debug.LogError($"No mesh vertices found near hoof landmark {markers[hoof].name}.");
            }
            return result;
        }

        private static Transform[] FindHoofMarkers(HorseController horse)
        {
            Transform[] joints = horse.horseAnimator.GetComponentsInChildren<Transform>(true);
            return new[]
            {
                Array.Find(joints, joint => joint.name == "front_leg_leaf_l"),
                Array.Find(joints, joint => joint.name == "front_leg_leaf_r"),
                Array.Find(joints, joint => joint.name == "back_leg_leaf_l"),
                Array.Find(joints, joint => joint.name == "back_leg_leaf_r")
            };
        }

        private static void WriteMountainGrade(Terrain terrain, Vector2[] route, string output)
        {
            var rows = new List<string> { "distance_m,x,z,height_m,grade_degrees" };
            float distance = 0f;
            Vector2 previous = route[0];
            float lastHeight = terrain.SampleHeight(new Vector3(previous.x, 0f, previous.y));
            rows.Add(FormattableString.Invariant($"0,{previous.x:F3},{previous.y:F3},{lastHeight:F3},0"));
            for (int segment = 1; segment < route.Length; segment++)
            {
                Vector2 start = route[segment - 1];
                Vector2 end = route[segment];
                int steps = Mathf.CeilToInt(Vector2.Distance(start, end) / 0.25f);
                for (int step = 1; step <= steps; step++)
                {
                    Vector2 point = Vector2.Lerp(start, end, (float)step / steps);
                    float height = terrain.SampleHeight(new Vector3(point.x, 0f, point.y));
                    float length = Vector2.Distance(previous, point);
                    distance += length;
                    float grade = Mathf.Atan2(height - lastHeight, length) * Mathf.Rad2Deg;
                    rows.Add(FormattableString.Invariant(
                        $"{distance:F3},{point.x:F3},{point.y:F3},{height:F3},{grade:F3}"));
                    previous = point;
                    lastHeight = height;
                }
            }
            File.WriteAllLines(Path.Combine(output, "MountainGrade.csv"), rows);
        }
    }
}
