using System;
using System.Collections;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using Echoverse.Exploration;
using Echoverse.Systems;
using Echoverse.UI;
using Echoverse.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Echoverse.Tests.PlayMode
{
    public sealed class PlayModeWorldTests
#if UNITY_EDITOR
        : IsolatedVillageFixture
#endif
    {
#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator GorgeWaterfall_RespondsToUpstreamGateRelease() =>
            VerifyGateRelease("Assets/Echoverse/ArtBenchmark/WaterfallStudy 7/Echoverse_WaterfallStudy.unity",
                System.Environment.GetEnvironmentVariable("ECHOVERSE_GORGE_CAPTURE"));

        [UnityTest]
        public IEnumerator PlayableValleyWaterfall_RespondsToUpstreamGateRelease() =>
            VerifyGateRelease("Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity",
                System.Environment.GetEnvironmentVariable("ECHOVERSE_VALLEY_GATE_CAPTURE"), valleyView: true);

        [UnityTest]
        public IEnumerator PlayableValley_WalksWestWoodlandTrailInSummer()
        {
            const string scene = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));

            var hub = WorldEngineHub.Instance;
            hub.Core.SetSeason(SeasonType.Summer);
            hub.Core.SetTimeOfDay(12f);
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            Assert.That(player, Is.Not.Null);
            var controller = player.GetComponent<CharacterController>();
            var start = new Vector3(-41f, WorldTopology.SampleHeight(-41f, 27f) + 0.4f, 27f);
            var destination = new Vector3(-66f, 0f, 33f);
            controller.enabled = false;
            player.transform.position = start;
            controller.enabled = true;
            yield return null;

            float deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline)
            {
                var remaining = destination - player.transform.position;
                remaining.y = 0f;
                if (remaining.sqrMagnitude < 1.5f * 1.5f) break;
                player.SetAutoWorldMove(remaining.normalized, sprint: false);
                yield return null;
            }
            player.ClearAutoMove();
            var end = player.transform.position;
            float remainingMeters = Vector2.Distance(new Vector2(end.x, end.z), new Vector2(destination.x, destination.z));
            TestContext.WriteLine($"Walk ended at {end}, {remainingMeters:F2} m from the target.");
            Assert.That(remainingMeters, Is.LessThan(1.5f));
            Assert.That(controller.isGrounded, Is.True);

            string output = System.Environment.GetEnvironmentVariable("ECHOVERSE_WOODLAND_CAPTURE");
            if (string.IsNullOrEmpty(output)) yield break;

            CaptureGroundView(output, "WestWoodlandSummer", new Vector2(start.x, start.z),
                new Vector2(destination.x, destination.z));
            CaptureGroundView(output, "EastValleyRoad", new Vector2(114f, -30f), new Vector2(108f, -3f));
            CaptureGroundView(output, "HighlandSwitchback", new Vector2(139f, 125f), new Vector2(148f, 146f));
            CaptureGroundView(output, "LakeShoreApproach", new Vector2(49f, 130f), WorldTopology.HighlandLakeTrailheadXZ);
            CaptureGroundView(output, "WindmillRoad", new Vector2(-96f, -80f), new Vector2(-111f, -101f));
        }

        private static void CaptureGroundView(string output, string name, Vector2 eye, Vector2 target)
        {
            var camera = Camera.main;
            camera.transform.position = new Vector3(eye.x, WorldTopology.SampleHeight(eye.x, eye.y) + 1.7f, eye.y);
            camera.transform.LookAt(new Vector3(target.x, WorldTopology.SampleHeight(target.x, target.y) + 1.4f, target.y));
            CaptureCameraFrame(output, name, valleyView: false);
        }

        [UnityTest]
        public IEnumerator PlayableValley_WalksFromSettlementAcrossRiverToCampsite() =>
            VerifySettlementToCampsite(onHorse: false);

        [UnityTest]
        public IEnumerator PlayableValley_RidesFromSettlementAcrossRiverToCampsite() =>
            VerifySettlementToCampsite(onHorse: true);

        private static IEnumerator VerifySettlementToCampsite(bool onHorse)
        {
            const string scene = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));

            ExperienceModeManager.Instance.SetMode(ExperienceMode.ImmersiveExploration);
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            Assert.That(player, Is.Not.Null);
            yield return null;
            var route = WorldRouteGraph.GetRoute("Settlement_To_Watermill_And_Campsite");
            Assert.That(route, Is.Not.Null);
            var waypoints = new List<Vector2> { new Vector2(90f, -57f), new Vector2(72f, -57f) };
            waypoints.AddRange(route.WaypointsXZ);
            HorseMountSystem mount = null;
            HorseController horse = null;
            if (onHorse)
            {
                mount = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
                horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
                Assert.That(mount, Is.Not.Null);
                Assert.That(horse, Is.Not.Null);
                Vector3 hitch = horse.transform.position;
                yield return FollowWaypoint(player.transform, new Vector2(hitch.x, hitch.z),
                    delta => player.SetAutoWorldMove(delta, sprint: false), player.ClearAutoMove, 2.2f);
                Assert.That(mount.Mount(player), Is.True);
                yield return null;
            }

            Transform actor = onHorse ? horse.transform : player.transform;
            Action<Vector3> move = onHorse
                ? delta => horse.SetAutoRide(delta, HorseGait.Walk)
                : delta => player.SetAutoWorldMove(delta, sprint: false);
            Action stop = onHorse ? horse.ClearAutoRide : player.ClearAutoMove;
            foreach (Vector2 waypoint in waypoints)
                yield return FollowWaypoint(actor, waypoint, move, stop, 1.8f);

            Assert.That(actor.GetComponent<CharacterController>().isGrounded, Is.True);
            if (onHorse) Assert.That(mount.Dismount(), Is.True);
        }

        [UnityTest]
        public IEnumerator PlayableValley_WalksSouthBypassDuringLowRoadFlood() =>
            VerifySouthBypass(onHorse: false);

        [UnityTest]
        public IEnumerator PlayableValley_RidesSouthBypassDuringLowRoadFlood() =>
            VerifySouthBypass(onHorse: true);

        private static IEnumerator VerifySouthBypass(bool onHorse)
        {
            const string scene = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));

            var hub = WorldEngineHub.Instance;
            yield return null;
            hub.ExecuteAction(new WorldActionRequest
                { CapabilityId = "hydrology.set_drainage_obstructed", Flag = true, Option = "Culvert debris" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain", Flag = true });
            for (int step = 0; step < 160; step++)
                hub.Core.Step(0.1f);
            yield return null;
            Assert.That(hub.Core.RoadFloodDepthMeters, Is.GreaterThan(0.08f));
            TestContext.WriteLine($"Low road flood at departure: {hub.Core.RoadFloodDepthMeters:F2} m.");

            ExperienceModeManager.Instance.SetMode(ExperienceMode.ImmersiveExploration);
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var route = WorldRouteGraph.GetRoute("Alternate_Flood_Bypass_South");
            Assert.That(player, Is.Not.Null);
            Assert.That(route, Is.Not.Null);
            var waypoints = new List<Vector2> { new Vector2(108f, -60f), new Vector2(114f, -87f), new Vector2(124f, -87f), new Vector2(124f, -105f), new Vector2(84f, -105f) };
            for (int i = route.WaypointsXZ.Length - 2; i >= 0; i--)
                waypoints.Add(route.WaypointsXZ[i]);

            if (onHorse)
            {
                var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
                var mount = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
                Assert.That(horse, Is.Not.Null);
                Assert.That(mount, Is.Not.Null);
                Vector3 hitch = horse.transform.position;
                yield return FollowWaypoint(player.transform, new Vector2(hitch.x, hitch.z),
                    delta => player.SetAutoWorldMove(delta, sprint: false), player.ClearAutoMove, 2.2f);
                Assert.That(mount.Mount(player), Is.True);
                foreach (Vector2 waypoint in waypoints)
                    yield return FollowWaypoint(horse.transform, waypoint,
                        delta => horse.SetAutoRide(delta, HorseGait.Trot), horse.ClearAutoRide, 1.8f);
                Assert.That(horse.GetComponent<CharacterController>().isGrounded, Is.True);
                Assert.That(mount.Dismount(), Is.True);
            }
            else
            {
                foreach (Vector2 waypoint in waypoints)
                    yield return FollowWaypoint(player.transform, waypoint,
                        delta => player.SetAutoWorldMove(delta, sprint: true), player.ClearAutoMove, 1.8f);
                Assert.That(player.GetComponent<CharacterController>().isGrounded, Is.True);
            }
            Assert.That(hub.Core.RoadFloodDepthMeters, Is.GreaterThan(0.08f));
            TestContext.WriteLine($"Low road flood at arrival: {hub.Core.RoadFloodDepthMeters:F2} m.");
        }

        private static IEnumerator FollowWaypoint(Transform actor, Vector2 waypoint, Action<Vector3> move,
            Action stop, float tolerance)
        {
            Vector3 origin = actor.position;
            var target = new Vector3(waypoint.x, origin.y, waypoint.y);
            float remaining = Vector2.Distance(new Vector2(origin.x, origin.z), waypoint);
            float deadline = Time.realtimeSinceStartup + 7f + remaining / 1.6f;
            while (remaining >= tolerance && Time.realtimeSinceStartup < deadline)
            {
                Vector3 delta = target - actor.position;
                delta.y = 0f;
                move(delta.normalized);
                yield return null;
                remaining = Vector2.Distance(new Vector2(actor.position.x, actor.position.z), waypoint);
            }
            stop();
            var capsule = actor.GetComponent<CharacterController>();
            TestContext.WriteLine($"Route waypoint {waypoint} from {origin} to {actor.position}, remaining {remaining:F2} m, collisions {capsule.collisionFlags}.");
            Assert.That(remaining, Is.LessThan(tolerance), $"Waypoint {waypoint} was not reached.");
        }

        [UnityTest]
        public IEnumerator PlayableValley_LakeBoatLeavesWakeWhileRowing()
        {
            const string scene = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            BoatController lake = null;
            foreach (var boat in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                if (boat.isHighlandLakeBoat) lake = boat;
            Assert.That(lake, Is.Not.Null);
            Assert.That(lake.Board(player), Is.True);

            var start = lake.transform.position;
            lake.SetAutoControl(1f, 0f);
            yield return new WaitForSeconds(2f);
            Assert.That(Vector3.Distance(start, lake.transform.position), Is.GreaterThan(2f));
            Assert.That(WaterAndWetnessFXSystem.Instance.ActiveRippleCount, Is.GreaterThan(0));

            string output = System.Environment.GetEnvironmentVariable("ECHOVERSE_WAKE_CAPTURE");
            if (string.IsNullOrEmpty(output)) yield break;
            var camera = Camera.main;
            camera.transform.position = lake.transform.position - lake.transform.forward * 8f
                + lake.transform.right * 2f + Vector3.up * 5f;
            camera.transform.LookAt(lake.transform.position - lake.transform.forward * 1.7f);
            CaptureCameraFrame(output, "HighlandLakeWake", valleyView: false);
        }

        [UnityTest]
        public IEnumerator PlayableValley_WalksLakeTrailheadToWaterfallOverlook()
        {
            const string scene = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var capsule = player.GetComponent<CharacterController>();
            var spur = WorldTopology.WaterGateSpurWaypoints;
            capsule.enabled = false;
            player.transform.position = spur[0] + Vector3.up * 0.4f;
            capsule.enabled = true;
            yield return null;

            for (int i = 1; i < spur.Length; i++)
                yield return FollowWaypoint(player.transform, new Vector2(spur[i].x, spur[i].z),
                    delta => player.SetAutoWorldMove(delta, sprint: false), player.ClearAutoMove, 1.8f);
            Assert.That(capsule.isGrounded, Is.True);
        }

        [UnityTest]
        public IEnumerator PlayableValley_WalksToLakeBoatAndReturnsToDock()
        {
            const string scene = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;

            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var capsule = player.GetComponent<CharacterController>();
            var trailhead = WorldTopology.WaterGateSpurWaypoints[0];
            capsule.enabled = false;
            player.transform.position = trailhead + Vector3.up * 0.4f;
            capsule.enabled = true;
            yield return null;

            yield return FollowWaypoint(player.transform, WorldTopology.HighlandLakeDockEntryXZ,
                delta => player.SetAutoWorldMove(delta, sprint: false), player.ClearAutoMove, 0.6f);
            // The lake boat berth moved to x=27.4 (commit 3ef4611); walk near the boat end of the
            // pier rather than the inland waypoint that left the boat outside interaction range.
            yield return FollowWaypoint(player.transform, new Vector2(31f, 122f),
                delta => player.SetAutoWorldMove(delta, sprint: false), player.ClearAutoMove, 0.6f);

            BoatController lake = null;
            foreach (var boat in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                if (boat.isHighlandLakeBoat) lake = boat;
            Assert.That(lake, Is.Not.Null);
            Assert.That(capsule.isGrounded, Is.True);
            Assert.That(Vector3.Distance(player.transform.position, lake.InteractionOrigin), Is.LessThanOrEqualTo(lake.MaxInteractDistance));
            Assert.That(lake.Board(player), Is.True);

            Vector3 departure = lake.transform.position;
            lake.SetAutoControl(0.65f, 0f);
            yield return new WaitForSeconds(3f);
            Assert.That(Vector3.Distance(lake.transform.position, departure), Is.GreaterThan(3f));
            lake.SetAutoControl(-1f, 0f);
            float deadline = Time.realtimeSinceStartup + 15f;
            while (Time.realtimeSinceStartup < deadline && Vector3.Distance(lake.transform.position, departure) > 1.4f)
                yield return null;
            lake.ClearAutoControl();
            Assert.That(Vector3.Distance(lake.transform.position, departure), Is.LessThanOrEqualTo(1.4f));
            Assert.That(lake.ExitBoat(), Is.True);
            yield return new WaitForSeconds(0.65f);
            TestContext.WriteLine($"Dock exit position {player.transform.position}, grounded {capsule.isGrounded}.");
            Assert.That(player.IsBoating, Is.False);
            Assert.That(capsule.isGrounded, Is.True);
            Assert.That(Vector3.Distance(player.transform.position, lake.preferredDockExitAnchor.position), Is.LessThan(2f));
        }

        private static IEnumerator VerifyGateRelease(string scene, string captureDirectory, bool valleyView = false)
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));

            var hub = WorldEngineHub.Instance;
            var visuals = UnityEngine.Object.FindFirstObjectByType<ValleyEnvironmentVisualController>();
            Assert.That(hub, Is.Not.Null);
            Assert.That(visuals, Is.Not.Null);

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 0f });
            hub.Core.Step(0.1f);
            yield return null;
            yield return null;
            CaptureCameraFrame(captureDirectory, "GateClosed", valleyView);
            float closedFlow = hub.Core.WaterfallFlow;
            float closedWidth = visuals.waterfallSheet.localScale.x;
            float closedMist = visuals.mistParticles.emission.rateOverTime.constant;
            var impactProperties = new MaterialPropertyBlock();
            visuals.waterfallImpactPool.GetPropertyBlock(impactProperties);
            float closedFoam = impactProperties.GetVector("_CascadeImpact").w;
            float closedSpray = visuals.waterfallSprayParticles.emission.rateOverTime.constant;
            Assert.IsFalse(visuals.waterfallSheet.gameObject.activeSelf);
            Assert.Zero(closedMist);
            Assert.Zero(closedSpray);
            Assert.Zero(closedFoam);
            Assert.IsNotNull(visuals.ImpactDrops);
            Assert.IsFalse(visuals.ImpactDrops.isPlaying);
            Assert.Zero(visuals.ImpactDrops.particleCount);
            float closedRadius=impactProperties.GetVector("_CascadeImpact").z;

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = 1f });
            hub.Core.Step(0.1f);
            yield return null;
            yield return null;
            Assert.That(hub.Core.WaterfallFlow, Is.GreaterThan(closedFlow + 0.1f));
            Assert.That(visuals.waterfallSheet.gameObject.activeSelf, Is.True);
            Assert.That(visuals.waterfallSheet.localScale.x, Is.GreaterThan(closedWidth));
            Assert.That(visuals.mistParticles.emission.rateOverTime.constant, Is.GreaterThan(closedMist));
            Assert.That(visuals.waterfallSprayParticles.emission.rateOverTime.constant, Is.GreaterThan(closedSpray));
            visuals.waterfallImpactPool.GetPropertyBlock(impactProperties);
            float openFoam = impactProperties.GetVector("_CascadeImpact").w;
            Assert.That(openFoam, Is.GreaterThan(closedFoam));
            Assert.Greater(impactProperties.GetVector("_CascadeImpact").z,closedRadius);
            Assert.IsTrue(visuals.ImpactDrops.isPlaying);
            Assert.That(visuals.ImpactDrops.transform.position.y,
                Is.EqualTo(visuals.waterfallImpactPool.bounds.center.y+.065f).Within(.01f));
            yield return new WaitForSeconds(.25f);
            Assert.Greater(visuals.ImpactDrops.particleCount,0);
            TestContext.WriteLine($"Flow {closedFlow:F3} to {hub.Core.WaterfallFlow:F3}, foam {closedFoam:F3} to {openFoam:F3}.");

            if (!string.IsNullOrEmpty(captureDirectory))
            {
                yield return new WaitForSeconds(0.8f);
                CaptureCameraFrame(captureDirectory, "GateOpen", valleyView);
                yield return new WaitForSeconds(0.5f);
                CaptureCameraFrame(captureDirectory, "GateOpenLater", valleyView);
            }
        }

        private static void CaptureCameraFrame(string directory, string name, bool valleyView)
        {
            if (string.IsNullOrEmpty(directory)) return;
            Directory.CreateDirectory(directory);
            var camera = Camera.main;
            Assert.That(camera, Is.Not.Null);
            var target = RenderTexture.GetTemporary(1920, 1080, 24);
            var capture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previousPosition = camera.transform.position;
            var previousRotation = camera.transform.rotation;
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                if (valleyView)
                {
                    camera.transform.position = new Vector3(24f, 22f, 29f);
                    camera.transform.LookAt(new Vector3(0f, 24f, 70f));
                }
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                capture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                capture.Apply(false);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), capture.EncodeToPNG());
            }
            finally
            {
                camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(capture);
            }
        }
#endif

        private IEnumerator LoadValleyScene()
        {
            if (SceneManager.GetActiveScene().name != "Echoverse_ProfessionalWorld")
            {
                var op = SceneManager.LoadSceneAsync("Echoverse_ProfessionalWorld", LoadSceneMode.Single);
                while (!op.isDone) yield return null;
            }
            yield return null;
            yield return null;
            if (WorldEngineHub.Instance != null)
                WorldEngineHub.Instance.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;
        }

        [UnityTest]
        public IEnumerator ThirdPersonCamera_RetractsForWallBehindActorAndRecovers()
        {
            yield return LoadValleyScene();
            var follow = UnityEngine.Object.FindFirstObjectByType<UnifiedCameraSystem>();
            var modes = ExperienceModeManager.Instance;
            Assert.IsNotNull(follow);
            Assert.IsNotNull(follow.player);
            Assert.IsNotNull(modes);
            modes.SetMode(ExperienceMode.ImmersiveExploration);
            modes.SetPerspective(ExplorationViewPerspective.ThirdPerson);
            modes.OverrideLockGameplayInput = true;
            follow.SetCameraAngles(0f, 0f);

            Transform previousTarget = follow.player.thirdPersonLookTarget;
            var anchor = new GameObject("Camera test anchor");
            var actorCollider = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                // Isolate the collision test above the terrain without moving the player.
                anchor.transform.position = new Vector3(40f, 250f, 40f);
                follow.player.thirdPersonLookTarget = anchor.transform;
                actorCollider.transform.SetParent(follow.player.transform, true);
                actorCollider.transform.position = anchor.transform.position - Vector3.forward;
                actorCollider.transform.localScale = Vector3.one * 0.35f;
                wall.transform.position = anchor.transform.position - Vector3.forward * 2f;
                wall.transform.localScale = new Vector3(4f, 4f, 0.30f);
                Physics.SyncTransforms();
                yield return null;

                float blocked = Vector3.Distance(anchor.transform.position, follow.transform.position);
                Assert.That(blocked, Is.LessThan(2.1f), "The player collider must not hide the wall from the camera query.");
                Assert.That(follow.transform.position.z, Is.GreaterThan(wall.transform.position.z + 0.37f),
                    "The camera sphere must remain on the player side of the wall.");

                wall.SetActive(false);
                Physics.SyncTransforms();
                yield return null;
                Assert.That(Vector3.Distance(anchor.transform.position, follow.transform.position),
                    Is.LessThan(follow.thirdPersonDistance), "Camera restoration should be gradual.");

                yield return new WaitForSecondsRealtime(0.5f);
                yield return null;
                Assert.That(Vector3.Distance(anchor.transform.position, follow.transform.position),
                    Is.EqualTo(follow.thirdPersonDistance).Within(0.10f));
            }
            finally
            {
                follow.player.thirdPersonLookTarget = previousTarget;
                modes.OverrideLockGameplayInput = false;
                UnityEngine.Object.Destroy(anchor);
                UnityEngine.Object.Destroy(actorCollider);
                UnityEngine.Object.Destroy(wall);
            }
        }

        [UnityTest]
        public IEnumerator SceneInit_All16SubsystemsAndInteractablesPresent()
        {
            yield return LoadValleyScene();

            Assert.IsNotNull(WorldEngineHub.Instance, "WorldEngineHub must initialize.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<ValleyEnvironmentVisualController>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<ValleyVegetationController>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<FireAndSmokeController>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<WildlifeSimulationController>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<PhysicalEventsController>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<StructuresAndMechanicalController>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<MusicReactiveController>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<SpecialEventsController>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>());

            Assert.GreaterOrEqual(InteractableWorldObject.All.Count, 12);
            var wl = UnityEngine.Object.FindFirstObjectByType<WildlifeSimulationController>();
            Assert.GreaterOrEqual(wl.agents.Count, 12);
        }

        [UnityTest]
        public IEnumerator All11Scenarios_RunCleanly_AndVerifyPhysicalOutcomes()
        {
            yield return LoadValleyScene();
            yield return VerifyScenarioOutcomes();
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator PlayableValley_All21Scenarios_ReachExpectedState()
        {
            const string scene = "Assets/Echoverse/Scenes/ProfessionalWorld/Echoverse_ProfessionalWorld.unity";
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                scene, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            WorldEngineHub.Instance.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;
            yield return VerifyScenarioOutcomes();
        }
#endif

        private static IEnumerator VerifyScenarioOutcomes()
        {
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            var hub = WorldEngineHub.Instance;

            foreach (WorldScenarioId id in Enum.GetValues(typeof(WorldScenarioId)))
            {
                TestContext.WriteLine($"Checking {id}");
                scen.StartScenario(id);
                // Advance cleanly ~1.2 real seconds per scenario
                float end = Time.realtimeSinceStartup + 0.9f;
                while (Time.realtimeSinceStartup < end) yield return null;

                var s = hub.Core.CaptureSnapshot();
                switch (id)
                {
                    case WorldScenarioId.S01_DynamicWeatherShowcase:
                        Assert.AreEqual(SeasonType.Spring, s.Season);
                        Assert.Greater(s.CloudCoverage, 0.25f);
                        break;
                    case WorldScenarioId.S02_UpstreamWaterRelease:
                        Assert.Greater(s.WaterGateOpening, 0.9f);
                        Assert.Greater(s.WaterfallFlow, 0.35f);
                        break;
                    case WorldScenarioId.S03_StormChainReaction:
                        Assert.GreaterOrEqual(s.FallenTreesCount, 1);
                        Assert.IsTrue(s.DrainageObstructed);
                        Assert.Greater(s.RoadFloodDepthMeters, 0.01f);
                        break;
                    case WorldScenarioId.S04_WinterAndSpring:
                        Assert.AreEqual(SeasonType.Winter, s.Season);
                        Assert.Less(s.AmbientTempC, 0f);
                        Assert.Greater(s.SnowAccumulation, 0.05f);
                        break;
                    case WorldScenarioId.S05_FireVersusRain:
                        Assert.IsTrue(hub.Core.ShelteredHearthLit);
                        Assert.Greater(s.RainIntensity, 0.7f);
                        break;
                    case WorldScenarioId.S06_LivingForest:
                        Assert.GreaterOrEqual(s.RockfallsTriggered, 1);
                        Assert.Greater(s.WildlifeFleeingCount, 0);
                        break;
                    case WorldScenarioId.S07_MechanicalWorld:
                        Assert.Greater(s.WindmillRpm, 12f);
                        Assert.Greater(s.WaterwheelRpm, 8f);
                        break;
                    case WorldScenarioId.S08_MusicDirector:
                        Assert.IsTrue(s.MusicPlaying);
                        Assert.AreEqual(0f, s.RainIntensity, 0.001f);
                        break;
                    case WorldScenarioId.S09_NightCelebration:
                        Assert.IsTrue(s.FireworksActive);
                        Assert.IsTrue(s.LanternsActive);
                        Assert.IsTrue(s.AuroraActive);
                        break;
                    case WorldScenarioId.S10_PersistentWorld:
                        Assert.GreaterOrEqual(s.FallenTreesCount, 1);
                        Assert.GreaterOrEqual(s.RockfallsTriggered, 1);
                        Assert.GreaterOrEqual(s.BurnedSpotsCount, 1);
                        break;
                    case WorldScenarioId.S11_FreeSandbox:
                        Assert.IsTrue(s.FestivalActive);
                        Assert.IsTrue(s.RainbowActive);
                        Assert.IsTrue(s.MusicPlaying);
                        Assert.Greater(s.RainIntensity, 0.2f);
                        break;
                    case WorldScenarioId.S12_A_ValleyExploration:
                        Assert.AreEqual(ExperienceMode.ImmersiveExploration, ExperienceModeManager.Instance.CurrentMode);
                        break;
                    case WorldScenarioId.S13_B_MountainSwitchbackRide:
                        Assert.IsTrue(ExperienceModeManager.Instance.IsMounted);
                        break;
                    case WorldScenarioId.S14_C_HighlandLakeBoating:
                        Assert.IsTrue(ExperienceModeManager.Instance.IsBoating);
                        break;
                    case WorldScenarioId.S15_D_StormRideAndShelter:
                        Assert.Greater(s.RainIntensity, 0.5f);
                        Assert.IsTrue(hub.Core.ShelteredHearthLit);
                        break;
                    case WorldScenarioId.S16_E_WinterFreezeBoatLock:
                        Assert.AreEqual(SeasonType.Winter, s.Season);
                        Assert.Greater(s.SurfaceIceCoverage, 0.2f);
                        break;
                    case WorldScenarioId.S17_F_LowRoadFloodBypass:
                        Assert.IsTrue(s.DrainageObstructed);
                        Assert.Greater(s.RainIntensity, 0.5f);
                        break;
                    case WorldScenarioId.S18_G_WaterGateAndRiverBoat:
                        Assert.Greater(s.WaterGateOpening, 0.9f);
                        Assert.IsTrue(ExperienceModeManager.Instance.IsBoating);
                        break;
                    case WorldScenarioId.S19_H_NightLanternTrailRide:
                        Assert.IsTrue(s.AuroraActive);
                        Assert.IsTrue(s.CelebrationLightsActive);
                        break;
                    case WorldScenarioId.S20_I_WildlifeSafari:
                        Assert.AreEqual(ExperienceMode.ImmersiveExploration, ExperienceModeManager.Instance.CurrentMode);
                        break;
                    case WorldScenarioId.S21_J_PersistentAdventure:
                        Assert.AreEqual(ExperienceMode.WorldDirectorMode, ExperienceModeManager.Instance.CurrentMode);
                        Assert.AreEqual(SeasonType.Autumn, s.Season);
                        break;
                }
            }

            // Reset cleanly after scenario sweep
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;
        }

        [UnityTest]
        public IEnumerator PersistenceAndReset_TreeFallRockfallBurnSpot_ResetCleanly()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.topple_tree" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "vegetation.snap_branch" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false });

            yield return new WaitForSeconds(0.6f);
            Assert.GreaterOrEqual(hub.Core.FallenTreesCount, 1);
            Assert.GreaterOrEqual(hub.Core.BrokenBranchesCount, 1);
            Assert.GreaterOrEqual(hub.Core.RockfallsTriggered, 1);

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;

            Assert.AreEqual(0, hub.Core.FallenTreesCount);
            Assert.AreEqual(0, hub.Core.BrokenBranchesCount);
            Assert.AreEqual(0, hub.Core.RockfallsTriggered);
        }

        [UnityTest]
        public IEnumerator WildlifeAndStructuresAndCamera_IntegrateAndRespectTerrainClamp()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var cam = Camera.main;

            // Storm shelters wildlife & night turns on lights unless outage active
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "time.set_preset", Option = "Midnight" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Thunderstorm" });
            yield return new WaitForSeconds(0.5f);

            Assert.IsTrue(hub.Core.VillageLightsOn);
            Assert.Greater(hub.Core.WildlifeShelteredCount + hub.Core.WildlifeFleeingCount, 0);

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "LightingOutage", Flag = true });
            yield return null;
            Assert.IsFalse(hub.Core.VillageLightsOn);

            // Camera terrain floor check across all 6 modes & sample regions
            foreach (CameraModeType m in Enum.GetValues(typeof(CameraModeType)))
            {
                if (m == CameraModeType.EventCinematography) continue;
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.set_mode", Option = m.ToString() });
                yield return null;
                float groundH = WorldTopology.SampleHeight(cam.transform.position.x, cam.transform.position.z);
                Assert.Greater(cam.transform.position.y, groundH + 1.0f, $"Camera clipped underground in mode {m}");
            }

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;
        }

        [UnityTest]
        public IEnumerator MusicReactive_PlaysAudioAtNormalPitch_AndFailsGracefullyOnBadInput()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var music = UnityEngine.Object.FindFirstObjectByType<MusicReactiveController>();

            var badRes = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "" });
            Assert.IsFalse(badRes.Success);

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Calm_Adding_the_Sun", Option = "Calm" });
            yield return new WaitForSeconds(0.4f);

            Assert.IsTrue(hub.Core.MusicPlaying);
            Assert.AreEqual(1.0f, music.musicAudioSource.pitch, 0.001f);

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.control", Option = "stop" });
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(hub.Core.MusicPlaying);
        }

        [UnityTest]
        public IEnumerator PlayMode_QualityPresetsAndAutoFramingToggle_ApplyWithoutErrors()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var camDir = UnityEngine.Object.FindFirstObjectByType<ValleyCameraDirector>();

            // Disable auto-event camera framing and focus a fixed region
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.set_auto_framing", Flag = false });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "J_RuralSettlement" });
            yield return null;
            Assert.IsFalse(hub.Core.AutoEventFramingEnabled);

            // Trigger competing lightning & rockfall events; auto-framing must NOT override user's focus
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false });
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(WorldRegionId.J_RuralSettlement, hub.Core.FocusedRegion);

            // Cycle all 4 quality presets cleanly without shader/pipeline errors
            foreach (QualityPresetType qp in Enum.GetValues(typeof(QualityPresetType)))
            {
                var r = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = qp.ToString() });
                Assert.IsTrue(r.Success, $"Preset {qp} failed: {r.Message}");
                Assert.AreEqual(qp, hub.Core.QualityPreset);
                yield return null;
            }

            // Reset back to High & default state
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "High" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;
            Assert.IsNotNull(camDir);
        }

        [UnityTest]
        public IEnumerator PlayMode_MissingTargetAndNullAudioGuards_DoNotThrow()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var music = UnityEngine.Object.FindFirstObjectByType<MusicReactiveController>();

            var rBadRegion = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = "NonExistentRegion" });
            Assert.IsFalse(rBadRegion.Success);

            var rBadMech = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "mechanical.set_obstruction", TargetId = "nonexistent_machine", Flag = true });
            Assert.IsFalse(rBadMech.Success);

            var rBadTrack = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "missing_audio_file_12345", Option = "Calm" });
            Assert.IsFalse(rBadTrack.Success);

            // Temporarily clear audio clip on active AudioSource and verify music control does not throw
            AudioSource savedSrc = music.musicAudioSource;
            AudioClip savedClip = savedSrc != null ? savedSrc.clip : null;
            if (savedSrc != null) savedSrc.clip = null;
            var rPlayNoClip = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.control", Option = "play", Value = 0.5f });
            Assert.IsTrue(rPlayNoClip.Success);
            yield return new WaitForSeconds(0.2f);
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.control", Option = "stop" });
            if (savedSrc != null) savedSrc.clip = savedClip;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Traversal_PhysicalHorseAndFoot_ReachesHighlandLakeDockBoardsBoatAndReturns()
        {
            yield return LoadValleyScene();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
            BoatController lakeBoat = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                if (b.isHighlandLakeBoat) lakeBoat = b;

            Assert.IsNotNull(player);
            Assert.IsNotNull(horse);
            Assert.IsNotNull(mountSys);
            Assert.IsNotNull(lakeBoat);

            ExperienceModeManager.Instance?.SetMode(ExperienceMode.ImmersiveExploration);
            Assert.IsTrue(mountSys.Mount(player), "Explorer must mount Horse cleanly.");
            Assert.IsTrue(player.IsMounted);

            List<Vector3> waypoints = WorldRouteGraph.GetSettlementToHighlandDockWaypoints();
            Vector3 prevPos = horse.transform.position;
            float maxSingleFrameJump = 0f;

            for (int i = 0; i < waypoints.Count; i++)
            {
                Vector3 wp = waypoints[i];
                float timeout = Time.realtimeSinceStartup + 35f;
                while (Time.realtimeSinceStartup < timeout)
                {
                    Vector3 cur = horse.transform.position;
                    float frameDist = Vector3.Distance(cur, prevPos);
                    if (frameDist > maxSingleFrameJump) maxSingleFrameJump = frameDist;
                    prevPos = cur;

                    Vector3 delta = wp - cur;
                    delta.y = 0f;
                    if (delta.magnitude < 4.5f) break;
                    horse.SetAutoRide(delta, HorseGait.Gallop);
                    yield return null;
                }
            }
            horse.ClearAutoRide();

            float distToDock = Vector2.Distance(
                new Vector2(horse.transform.position.x, horse.transform.position.z),
                WorldTopology.HighlandLakeDockEntryXZ);
            Assert.Less(distToDock, 6.5f, "Mounted rider must physically traverse Switchback Trail all the way to Highland Lake Dock.");
            Assert.Less(maxSingleFrameJump, 2.5f, "Real locomotion must advance smoothly frame-by-frame without teleporting.");

            Assert.IsTrue(mountSys.Dismount(), "Dismount at Highland Lake Dock must succeed cleanly.");
            Assert.IsFalse(player.IsMounted);
            Assert.IsFalse(WorldTopology.IsInRiverOrLakeWater(player.transform.position.x, player.transform.position.z, out _),
                "Dismount safety check must place Explorer on dry shore/dock, never deep in lake.");

            // Board Boat_PlayableLake, drive toward waterfall notch, and assert safety crest clamp
            Assert.IsTrue(lakeBoat.Board(player), "Explorer at Highland Dock must board Playable Lake Boat.");
            lakeBoat.SetAutoControl(1f, 0f);
            float boatStartZ = lakeBoat.transform.position.z;
            float endBoat = Time.realtimeSinceStartup + 3.5f;
            while (Time.realtimeSinceStartup < endBoat)
            {
                Assert.GreaterOrEqual(lakeBoat.transform.position.z, 98.4f, "Boat must never fall over waterfall crest (Z < 98.5).");
                yield return null;
            }
            lakeBoat.ClearAutoControl();
            Assert.Greater(Mathf.Abs(lakeBoat.transform.position.z - boatStartZ) + Mathf.Abs(lakeBoat.transform.position.x - WorldTopology.HighlandLakeBoatSpawnXZ.x), 2.5f);

            Assert.IsTrue(lakeBoat.ExitBoat(), "Explorer must exit Boat cleanly onto dock/shore.");
            Assert.IsFalse(player.IsBoating);
        }

        [UnityTest]
        public IEnumerator Horse_MountDismountSafety_StartleAndCreativeBypass_AndRecall()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();

            mgr.SetMode(ExperienceMode.ImmersiveExploration);
            mountSys.Mount(player);

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" });
            yield return new WaitForSeconds(0.15f);
            Assert.IsTrue(horse.IsStartled, "Lightning must startle horse during Exploration mode.");

            // Wait out startle cooldown & verify Creative Mode bypass
            yield return new WaitForSeconds(5.2f);
            mgr.SetMode(ExperienceMode.CreativeMode);
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" });
            yield return new WaitForSeconds(0.15f);
            Assert.IsFalse(horse.IsStartled, "Creative Mode must cleanly bypass hazard startle interruption.");

            mountSys.Dismount();
            mgr.SetMode(ExperienceMode.ImmersiveExploration);

            // Walk player away 14m, then test [H] Whistle Recall
            Vector3 awayDir = new Vector3(1f, 0f, 0.5f).normalized;
            float walkEnd = Time.realtimeSinceStartup + 2.8f;
            while (Time.realtimeSinceStartup < walkEnd)
            {
                player.SetAutoWorldMove(awayDir, sprint: true);
                yield return null;
            }
            player.ClearAutoMove();
            float distBeforeRecall = Vector3.Distance(horse.transform.position, player.transform.position);
            Assert.IsTrue(mountSys.WhistleRecall(player));
            yield return new WaitForSeconds(2.5f);
            float distAfterRecall = Vector3.Distance(horse.transform.position, player.transform.position);
            Assert.Less(distAfterRecall, distBeforeRecall - 1.5f, "Whistle recall must bring horse physically closer to player.");
        }

        [UnityTest]
        public IEnumerator Boat_WinterIceLock_AndFloodBypassPassability()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            BoatController lakeBoat = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                if (b.isHighlandLakeBoat) lakeBoat = b;

            ExperienceModeManager.Instance?.SetMode(ExperienceMode.ImmersiveExploration);
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "season.set", Option = "Winter" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = -12f });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "Snowfall" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 15f });

            yield return new WaitForSeconds(2.5f);
            Assert.Greater(hub.Core.SurfaceIceCoverage, 0.65f, "Winter freeze must ice over surface water.");

            lakeBoat.Board(player);
            lakeBoat.SetAutoControl(1f, 0f);
            yield return new WaitForSeconds(0.4f);
            Assert.IsTrue(lakeBoat.IsFrozenInIce, "Playable boat must lock safely when surface ice exceeds 65%.");
            Assert.Less(Mathf.Abs(lakeBoat.CurrentSpeed), 0.1f);
            lakeBoat.ExitBoat();

            // Check Flood Bypass route sits safely dry above floodwater
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;
            float southBridgeDeckY = WorldTopology.GetRiverBaseSurfaceY(-122f) + 0.95f;
            Assert.Greater(southBridgeDeckY, WorldTopology.LowRoadFloodBedY + 0.25f);
        }

        [UnityTest]
        public IEnumerator UI_InputIsolation_AndPersistentStateAcrossModeSwitches()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            mgr.CloseAllDrawers();
            mgr.SetMode(ExperienceMode.ImmersiveExploration);
            Assert.IsFalse(mgr.IsUiBlockingGameplayInput);

            mgr.ToggleWorldControl();
            yield return null;
            Assert.IsTrue(mgr.IsWorldControlOpen);
            Assert.IsTrue(mgr.IsUiBlockingGameplayInput, "Opening Tab World Control Panel must isolate gameplay input.");
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);

            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain" });
            yield return new WaitForSeconds(0.3f);
            float persistentRain = hub.Core.RainIntensity;

            mgr.CloseAllDrawers();
            yield return null;
            Assert.IsFalse(mgr.IsUiBlockingGameplayInput);

            // Switch all 4 modes preserving live state
            foreach (ExperienceMode mode in new[] { ExperienceMode.CreativeMode, ExperienceMode.WorldDirectorMode, ExperienceMode.CinematicMode, ExperienceMode.ImmersiveExploration })
            {
                mgr.SetMode(mode);
                yield return null;
                Assert.AreEqual(persistentRain, hub.Core.RainIntensity, 0.05f, $"Mode transition {mode} must share persistent WorldEngineHub state.");
            }
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
        }

        [UnityTest]
        public IEnumerator DevFootage_RecorderUniquePaths_AudioListener_AndNoUiConflict()
        {
            yield return LoadValleyScene();
            var mgr = ExperienceModeManager.Instance;
            var al = UnityEngine.Object.FindFirstObjectByType<AudioListener>();
            Assert.IsNotNull(al, "Main scene must retain active AudioListener for game audio capture.");

            var rec = Echoverse.Tools.DevFootageRecorder.EnsureInstance();
            rec.enableHotkeys = false;
            string unique1 = rec.BuildUniqueFilePath("01_Bloopers", "NonOverwriteProbe.png");
            string existingCsv = Path.Combine("DevelopmentFootage", "FOOTAGE_INDEX.csv");
            Assert.IsTrue(File.Exists(existingCsv));
            string nonOverwrite = rec.BuildUniqueFilePath(".", "FOOTAGE_INDEX.csv");
            Assert.AreNotEqual(Path.GetFullPath(existingCsv), Path.GetFullPath(nonOverwrite), "BuildUniqueFilePath must never return an existing file path.");
            Assert.IsFalse(mgr.IsWorldControlOpen || mgr.IsDevInspectorOpen || mgr.IsScenarioDrawerOpen);
            yield return null;
        }

        [UnityTest]
        public IEnumerator LivingWorld_RegionHudTracksPlayer_PrintsAndRipplesEmit()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            var hud = UnityEngine.Object.FindFirstObjectByType<EchoverseWorldHUDController>();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            mgr.SetMode(ExperienceMode.ImmersiveExploration);

            // Player starts at Settlement (Region J), NOT stuck on Region F!
            yield return null;
            Assert.IsNotNull(hud);
            Assert.AreEqual(WorldRegionId.J_RuralSettlement, hud.ResolveLiveExplorerRegion(), "Player at Settlement must resolve live Region J instead of static Region F.");

            // Ride horse physically north along East Valley Trail across Settlement->Meadow boundary into Region E
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
            Assert.IsTrue(mountSys.Mount(player));
            horse.SetAutoRide(new Vector3(0.22f, 0f, 0.98f).normalized, HorseGait.Gallop);
            float rideEnd = Time.realtimeSinceStartup + 5.2f;
            while (Time.realtimeSinceStartup < rideEnd && hud.ResolveLiveExplorerRegion() != WorldRegionId.E_Meadow)
                yield return new WaitForSeconds(0.15f);
            horse.ClearAutoRide();
            Assert.AreEqual(WorldRegionId.E_Meadow, hud.ResolveLiveExplorerRegion(), "HUD region tracker must follow mounted Explorer physically into Region E.");
            mountSys.Dismount();

            // Mud/Rain Footprints & Hoofprints + Water Ripples
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "HeavyRain" });
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = 20f });
            float wetDeadline = Time.realtimeSinceStartup + 3.0f;
            while (Time.realtimeSinceStartup < wetDeadline && hub.Core.SurfaceWetness < 0.16f)
                yield return new WaitForSeconds(0.15f);
            var printSys = GroundPrintTrailSystem.EnsureExists();
            printSys.EmitPrint(player.transform.position, player.transform.forward, GroundPrintKind.Footstep, false);
            printSys.EmitPrint(player.transform.position + player.transform.right * 1.2f, player.transform.forward, GroundPrintKind.Hoofstep, true);
            Assert.GreaterOrEqual(printSys.ActivePrintCount, 2, "Footprints & hoofprints must instantiate cleanly on wet soil/mud.");

            var fxSys = WaterAndWetnessFXSystem.EnsureExists();
            fxSys.EmitWaterRipple(new Vector3(WorldTopology.RiverBoatSpawnXZ.x, WorldTopology.GetRiverBaseSurfaceY(WorldTopology.RiverBoatSpawnXZ.y), WorldTopology.RiverBoatSpawnXZ.y));
            Assert.GreaterOrEqual(fxSys.ActiveRippleCount, 1, "Shallow-water & boat splash ripples must emit cleanly.");
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
        }

        [UnityTest]
        public IEnumerator LivingWorld_InteractiveMapAndWaypoint_DetectsFloodDetour()
        {
            yield return LoadValleyScene();
            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            var mapCtrl = WorldMapOverlayController.EnsureExists();
            yield return null;

            mgr.SetMode(ExperienceMode.ImmersiveExploration);
            mgr.ToggleWorldMap();
            yield return null;
            Assert.IsTrue(mgr.IsMapOpen, "Toggling map must open map drawer.");
            Assert.IsTrue(mgr.IsUiBlockingGameplayInput, "Open map must isolate gameplay movement input.");

            mapCtrl.SetWaypoint(new Vector2(-50f, -72f), "Low Road Crossing");
            Assert.IsTrue(mapCtrl.HasWaypoint);

            // Trigger Low Road Flood Bypass scenario -> map advisory must automatically warn & point to Dry South Bypass
            scen.StartScenario(WorldScenarioId.S17_F_LowRoadFloodBypass);
            float deadline = Time.realtimeSinceStartup + 3.0f;
            while (Time.realtimeSinceStartup < deadline && hub.Core.RoadFloodDepthMeters <= 0.08f)
                yield return new WaitForSeconds(0.15f);
            Assert.Greater(hub.Core.RoadFloodDepthMeters, 0.08f, "Flooding scenario must flood Low Road.");

            mapCtrl.SetWaypoint(new Vector2(-50f, -72f), "Low Road Crossing");
            Assert.IsTrue(mapCtrl.RouteAdvisory.StartsWith("DETOUR"), $"Expected flood detour warning, got: {mapCtrl.RouteAdvisory}");

            mapCtrl.ClearWaypoint();
            Assert.IsFalse(mapCtrl.HasWaypoint);
            mgr.CloseAllDrawers();
            Assert.IsFalse(mgr.IsMapOpen);
            hub.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
        }

        [UnityTest]
        public IEnumerator LivingWorld_RiverBoatRowing_MovesAndExitsAtDock()
        {
            yield return LoadValleyScene();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            BoatController riverBoat = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                if (!b.isHighlandLakeBoat) riverBoat = b;
            Assert.IsNotNull(riverBoat, "Lower River Playable Rowboat must exist.");

            Vector3 startPos = riverBoat.transform.position;
            Assert.IsTrue(riverBoat.Board(player));
            riverBoat.SetAutoControl(1f, 0.2f);
            yield return new WaitForSeconds(1.5f);
            float distMoved = Vector3.Distance(startPos, riverBoat.transform.position);
            Assert.Greater(distMoved, 2.0f, "River boat must physically row downstream/across river.");
            Assert.IsTrue(riverBoat.ExitBoat(), "Must safely disembark river boat onto shore/dock.");
            Assert.IsFalse(player.IsBoating);
        }

        [UnityTest]
        public IEnumerator ProfessionalWorld_HikerAnimator_SeparatesBoatingFromHorseMountAndDrivesOarRowing()
        {
            yield return LoadValleyScene();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var anim = player.GetComponentInChildren<Animator>(true);
            BoatController lakeBoat = null;
            foreach (var b in UnityEngine.Object.FindObjectsByType<BoatController>(FindObjectsSortMode.None))
                if (b.isHighlandLakeBoat) lakeBoat = b;
            Assert.IsNotNull(player);
            Assert.IsNotNull(anim);
            Assert.IsNotNull(lakeBoat);

            var hull=lakeBoat.GetComponentsInChildren<MeshRenderer>().First(r=>r.name=="BoatHull");
            Assert.Less(hull.bounds.max.x,29.7f,"Stern must clear the end of the pier.");
            Assert.IsTrue(lakeBoat.Board(player));
            yield return null;
            Assert.IsTrue(anim.GetBool("Boating"), "Player must enter Boating state inside rowboat.");
            Assert.IsFalse(anim.GetBool("Mounted"), "Boating must NEVER reuse Horse Mounted state.");

            lakeBoat.SetAutoControl(1f, 0.1f);
            yield return new WaitForSeconds(0.8f);
            Assert.Greater(anim.GetFloat("RowSpeed"), 0.25f, "Active rowing must drive positive RowSpeed animator effort.");
            var bones=player.GetComponentsInChildren<Transform>();
            var rower=player.GetComponentInChildren<SkinnedMeshRenderer>(true);
            int curl=rower.sharedMesh.GetBlendShapeIndex("OarGrip");
            Assert.GreaterOrEqual(curl,0);
            Assert.AreEqual(100f,rower.GetBlendShapeWeight(curl));
            var left=bones.First(b=>b.name=="LeftHand");
            var right=bones.First(b=>b.name=="RightHand");
            float until=Time.time+2.4f;
            while(Time.time<until)
            {
                yield return new WaitForEndOfFrame();
                var gripL=lakeBoat.rightOarPivot.TransformPoint(new Vector3(.36f,.126f,.035f));
                var gripR=lakeBoat.leftOarPivot.TransformPoint(new Vector3(-.36f,.126f,.035f));
                // Grip axis in bind-space centimetres: back=-4, lateral=0.
                // Left and right dorsal axes are mirrored across the wrist.
                Assert.Less(Vector3.Distance(left.TransformPoint(-2.4f,10f,-3.2f),gripL),.045f,"Left grip drift");
                Assert.Less(Vector3.Distance(right.TransformPoint(2.4f,10f,-3.2f),gripR),.045f,"Right grip drift");
                Assert.Less(Vector3.Distance(left.position,gripL),.16f,"Left wrist lost the oar.");
                Assert.Less(Vector3.Distance(right.position,gripR),.16f,"Right wrist lost the oar.");
            }
            lakeBoat.ClearAutoControl();
            Assert.IsTrue(lakeBoat.ExitBoat());
            yield return null;
            Assert.IsFalse(anim.GetBool("Boating"));
            Assert.AreEqual(0f,rower.GetBlendShapeWeight(curl),"Release the grip on dismount");
        }

        [UnityTest]
        public IEnumerator ProfessionalWorld_SpillwayRocksSupportGroundProbes()
        {
            yield return LoadValleyScene();
            yield return null;
            var bed = GameObject.Find("Spillway rock shelves");
            Assert.IsNotNull(bed);
            Assert.Greater(bed.transform.childCount, 0);
            Physics.SyncTransforms();
            foreach (Transform rock in bed.transform)
            {
                var surface = rock.GetComponent<MeshCollider>();
                Assert.IsNotNull(surface, rock.name);
                Assert.AreSame(rock.GetComponent<MeshFilter>().sharedMesh, surface.sharedMesh);
                var bounds = rock.GetComponent<Renderer>().bounds;
                Assert.Greater(bounds.min.z, 42f, "Keep the lower boat route clear.");
                Assert.Less(bounds.max.z, 98.5f, "Keep the upper boat route clear.");
                var probe = new Ray(bounds.center + Vector3.up * 12f, Vector3.down);
                Assert.IsTrue(surface.Raycast(probe, out _, 30f), rock.name);
            }
        }

        [UnityTest]
        public IEnumerator ProfessionalWorld_RiderPortraitAndMovingTack()
        {
            yield return LoadValleyScene();
            yield return null;
            var player=UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var face=player.visualRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Assert.AreEqual(0,face.sharedMesh.GetBlendShapeIndex("Blink"));
            var horse=UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var body=horse.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name=="Horse_Body");
            Assert.AreEqual("Amber cornea",body.sharedMaterials[1].name);
            Assert.Greater(body.sharedMesh.GetIndexCount(1),90u);
            var mount=UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
            Assert.IsTrue(mount.Mount(player));
            var lines=horse.GetComponentsInChildren<LineRenderer>();
            var reins=lines.Where(x=>x.name=="Bridle strap").ToArray();
            Assert.AreEqual(2,reins.Length);
            var bones=player.visualRoot.GetComponentsInChildren<Transform>(true);
            foreach(var gait in new[]{HorseGait.Walk,HorseGait.Gallop})
            {
                horse.SetAutoRide(Vector3.forward,gait);
                yield return new WaitForSeconds(.6f);
                // Sample the rendered pose after ChestnutGroom.LateUpdate has followed the new stride.
                yield return new WaitForEndOfFrame();
                Assert.IsTrue(reins.All(x=>x.enabled));
                foreach(string side in new[]{"Left","Right"})
                {
                    var toe=bones.First(b=>b.name==side+"ToeBase");
                    var iron=lines.First(x=>x.name==side+" stirrup iron");
                    var tread=(iron.GetPosition(0)+iron.GetPosition(1))*.5f;
                    Assert.That(Vector3.Distance(tread,toe.position),Is.InRange(.025f,.13f), $"{gait} {side}");
                }
            }
            horse.ClearAutoRide();
            mount.Dismount();
            yield return null;
            yield return null;
            Assert.IsTrue(reins.All(x=>!x.enabled));
        }

        [UnityTest]
        public IEnumerator ProfessionalWorld_HorseFrontAndHindHoofIK_EnabledAndAllGaitsRespond()
        {
            yield return LoadValleyScene();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            Assert.IsNotNull(horse);
            Assert.IsTrue(horse.alignFrontHooves, "Horse front hoof ground IK must be active.");
            Assert.IsTrue(horse.alignHindHooves, "Horse hind hoof ground IK must be active.");

            horse.SetAutoRide(Vector3.forward, HorseGait.Walk);
            yield return new WaitForSeconds(0.45f);
            float walkSpd = horse.CurrentSpeedMetersPerSec;
            horse.SetAutoRide(Vector3.forward, HorseGait.Gallop);
            yield return new WaitForSeconds(0.65f);
            float gallopSpd = horse.CurrentSpeedMetersPerSec;
            horse.ClearAutoRide();

            Assert.Greater(walkSpd, 1.5f);
            Assert.Greater(gallopSpd, walkSpd + 3.0f);
        }

        [UnityTest]
        public IEnumerator ProfessionalWorld_Terrain4QuadrantsUsgsReliefAndGrassInstancer_Active()
        {
            yield return LoadValleyScene();
            var terr = GameObject.Find("ValleyTerrain");
            Assert.IsNotNull(terr);
            Assert.AreEqual(4, terr.transform.childCount, "Canonical terrain must use 4 stitched 513x513 high-res quadrant tiles.");
            Assert.Greater(WorldTopology.SampleHeight(0f, 325f), 85f, "Northern Teton mountain massif height expected > 85m.");

            var grass = UnityEngine.Object.FindFirstObjectByType<ValleyGrassInstancer>();
            Assert.IsNotNull(grass);
            Assert.GreaterOrEqual(grass.targetGrassClumps, 68000);

            Physics.SyncTransforms();
            Assert.IsFalse(Physics.OverlapSphere(new Vector3(142,28,128),2.5f)
                .Any(c=>c.name=="Boulder_01"), "The second switchback is obstructed.");

            // Check both sides of the old z=165 interpolation boundary and the tile seam.
            foreach (float x in new[] {-80.25f, -30.4f, -.01f, .01f, 48.46f, 96.91f, 112.21f})
            {
                var tile = GameObject.Find(x < 0 ? "ValleyTerrain_NW" : "ValleyTerrain_NE");
                var surface = tile.GetComponent<MeshCollider>();
                foreach (float z in new[] {.02f, 41.2f, 122f, 132.14f, 133.1f, 152.39f, 164.14f, 165.01f, 185.37f, 232.5f})
                {
                    var ray = new Ray(new Vector3(x, 400, z), Vector3.down);
                    Assert.IsTrue(surface.Raycast(ray, out var hit, 500));
                    Assert.AreEqual(hit.point.y, WorldTopology.SampleHeight(x,z), .005f, $"Cliff at {x}, {z}");
                }
            }
        }

        [UnityTest]
        public IEnumerator Exploration_MouseLookCursorLock_AndGroundedBootsHooves()
        {
            yield return LoadValleyScene();
            var mgr = ExperienceModeManager.Instance;
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            Assert.IsNotNull(mgr);
            Assert.IsNotNull(player);
            Assert.IsNotNull(horse);

            mgr.CloseAllDrawers();
            mgr.SetMode(ExperienceMode.ImmersiveExploration);
            yield return null;
            Assert.IsTrue(mgr.ShouldLockGameplayCursor, "ImmersiveExploration with closed drawers must request locked mouse-look cursor.");
            if (!Application.isBatchMode)
            {
                Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState);
                Assert.IsFalse(Cursor.visible);
            }

            mgr.SetMode(ExperienceMode.CreativeMode);
            yield return null;
            Assert.IsTrue(mgr.ShouldLockGameplayCursor, "CreativeMode exploration must lock gameplay cursor for standard mouse look.");

            mgr.ToggleWorldControl();
            yield return null;
            Assert.IsFalse(mgr.ShouldLockGameplayCursor);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            mgr.CloseAllDrawers();

            mgr.SetMode(ExperienceMode.WorldDirectorMode);
            yield return null;
            Assert.IsFalse(mgr.ShouldLockGameplayCursor);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);

            mgr.SetMode(ExperienceMode.CinematicMode);
            yield return null;
            Assert.IsFalse(mgr.ShouldLockGameplayCursor);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);

            mgr.SetMode(ExperienceMode.ImmersiveExploration);
            yield return new WaitForSeconds(0.4f);

            var pCc = player.GetComponent<CharacterController>();
            var hCc = horse.GetComponent<CharacterController>();
            Assert.IsTrue(player.IsGrounded, "Player CharacterController must be grounded cleanly.");
            Assert.IsTrue(hCc != null && hCc.isGrounded, "Horse CharacterController must be grounded cleanly.");

            float playerGroundY = MeasureGroundY(player.transform);
            float playerFootY = MeasureBakedSkinnedMinY(player.gameObject);
            float playerGap = playerFootY - playerGroundY;
            Assert.LessOrEqual(Mathf.Abs(playerGap), 0.035f,
                $"Player boots must sit flush on ground (bakedMinY={playerFootY:F4}, groundY={playerGroundY:F4}, gap={playerGap:F4}).");

            float horseGroundY = MeasureGroundY(horse.transform);
            float horseHoofY = MeasureBakedSkinnedMinY(horse.gameObject);
            float horseGap = horseHoofY - horseGroundY;
            Assert.LessOrEqual(Mathf.Abs(horseGap), 0.035f,
                $"Horse hooves must sit flush on ground (bakedMinY={horseHoofY:F4}, groundY={horseGroundY:F4}, gap={horseGap:F4}).");
        }

        [UnityTest]
        public IEnumerator Horse_SingleInteractTrigger_MountsAndDismountsWithoutReMounting()
        {
            yield return LoadValleyScene();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var pis = PlayerInteractionSystem.Instance;
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
            Assert.IsNotNull(player);
            Assert.IsNotNull(horse);
            Assert.IsNotNull(pis);
            Assert.IsNotNull(mountSys);

            ExperienceModeManager.Instance?.CloseAllDrawers();
            ExperienceModeManager.Instance?.SetMode(ExperienceMode.ImmersiveExploration);
            yield return null;

            player.transform.position = horse.transform.position + horse.transform.right * 1.45f;
            player.SnapToGroundSafely();
            yield return null;

            Assert.IsFalse(player.IsMounted);
            Assert.IsTrue(pis.TriggerActiveInteraction(), "Interact trigger beside horse must mount.");
            Assert.IsTrue(player.IsMounted, "Player must be mounted after single TriggerActiveInteraction.");
            Assert.IsFalse(mountSys.Dismount(), "Same-frame Dismount after Mount must be blocked.");

            yield return null;
            Assert.IsTrue(pis.TriggerActiveInteraction(), "Interact trigger while mounted must dismount cleanly.");
            Assert.IsFalse(player.IsMounted, "Player must stay dismounted after single TriggerActiveInteraction.");
            Assert.IsFalse(mountSys.Mount(player), "Same-frame Mount after Dismount must be blocked.");
        }

        [UnityTest]
        public IEnumerator Horse_Rdr2WhistleRecall_PlaysWhistleNavigatesAndArrivesBesidePlayer()
        {
            yield return LoadValleyScene();
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerCharacterController>();
            var horse = UnityEngine.Object.FindFirstObjectByType<HorseController>();
            var mountSys = UnityEngine.Object.FindFirstObjectByType<HorseMountSystem>();
            Assert.IsNotNull(player);
            Assert.IsNotNull(horse);
            Assert.IsNotNull(mountSys);

            Assert.IsNotNull(mountSys.clipWhistleShort, "HorseMountSystem must wire SFX_Player_Whistle_Short clip.");
            Assert.IsNotNull(mountSys.clipWhistleLong, "HorseMountSystem must wire SFX_Player_Whistle_Long clip.");

            ExperienceModeManager.Instance?.CloseAllDrawers();
            ExperienceModeManager.Instance?.SetMode(ExperienceMode.ImmersiveExploration);
            yield return null;

            // Position player ~24m away along courtyard road so horse visibly approaches through valley gaits
            player.transform.position = horse.transform.position + new Vector3(-22f, 0f, -8f);
            player.SnapToGroundSafely();
            yield return null;

            Assert.IsTrue(mountSys.WhistleRecall(player), "Short [H] whistle must initiate horse recall.");
            Assert.IsTrue(mountSys.IsRecalling);
            Assert.IsTrue(player.IsWhistleGestureActive, "Player 3P hand-to-mouth whistle gesture must trigger.");
            Assert.IsFalse(string.IsNullOrEmpty(mountSys.ActiveRecallStatusText));

            float endWait = Time.realtimeSinceStartup + 6.5f;
            while (Time.realtimeSinceStartup < endWait && mountSys.IsRecalling)
                yield return null;

            float arrivalDist = Vector3.Distance(horse.transform.position, player.transform.position);
            Assert.LessOrEqual(arrivalDist, 4.5f, $"Whistled horse must arrive cleanly beside player (dist={arrivalDist:F2}m).");
            Assert.IsTrue(horse.GetComponent<CharacterController>().isGrounded, "Recalled horse must remain grounded.");

            // Walk away briefly and test Follow Mode escalation
            player.transform.position += new Vector3(12f, 0f, 0f);
            player.SnapToGroundSafely();
            yield return null;

            Assert.IsTrue(mountSys.WhistleRecall(player, followMode: true));
            Assert.IsTrue(mountSys.IsFollowingPlayer);
            Assert.IsTrue(mountSys.Mount(player));
            Assert.IsFalse(mountSys.IsFollowingPlayer, "Mounting must cleanly exit Follow Mode.");
            mountSys.Dismount();
        }

        private static float MeasureGroundY(Transform actor)
        {
            var hits = Physics.RaycastAll(actor.position + Vector3.up * 4f, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider == null || hits[i].collider.transform.IsChildOf(actor)) continue;
                if (hits[i].point.y > bestY) bestY = hits[i].point.y;
            }
            return bestY > float.NegativeInfinity ? bestY : WorldTopology.SampleHeight(actor.position.x, actor.position.z);
        }

        private static float MeasureBakedSkinnedMinY(GameObject root)
        {
            float minY = float.MaxValue;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
            {
                if (!smr.enabled) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked);
                var verts = baked.vertices;
                for (int i = 0; i < verts.Length; i++)
                {
                    float wy = smr.transform.TransformPoint(verts[i]).y;
                    if (wy < minY) minY = wy;
                }
                UnityEngine.Object.Destroy(baked);
            }
            return minY;
        }
    }
}
