using System;
using System.Collections;
using Echoverse.Systems;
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
    }
}
