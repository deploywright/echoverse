using System;
using System.Collections;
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
    {
        private IEnumerator LoadValleyScene()
        {
            if (SceneManager.GetActiveScene().name != "Echoverse")
            {
                var op = SceneManager.LoadSceneAsync("Echoverse", LoadSceneMode.Single);
                while (!op.isDone) yield return null;
            }
            yield return null;
            yield return null;
            if (WorldEngineHub.Instance != null)
                WorldEngineHub.Instance.ExecuteAction(new WorldActionRequest { CapabilityId = "world.reset" });
            yield return null;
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
            var scen = UnityEngine.Object.FindFirstObjectByType<WorldScenarioDirector>();
            var hub = WorldEngineHub.Instance;

            foreach (WorldScenarioId id in Enum.GetValues(typeof(WorldScenarioId)))
            {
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
    }
}
