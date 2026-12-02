using System;
using Echoverse.World;
using NUnit.Framework;
using UnityEngine;

namespace Echoverse.Tests.EditMode
{
    public sealed class EditModeWorldTests
    {
        [Test]
        public void Hydrology_WaterMassConservation_HoldsAcrossRainGateAndMelt()
        {
            var core = new WorldSimulationCore();
            core.ApplyWeatherPreset(WeatherPreset.HeavyRain);
            core.SetDrainageObstruction(true, "Test blockage");

            for (int i = 0; i < 120; i++) core.Step(0.1f);

            core.SetWaterGateOpening(1.0f);
            core.SetSeason(SeasonType.Winter);
            core.ApplyWeatherPreset(WeatherPreset.Snowfall);
            for (int i = 0; i < 80; i++) core.Step(0.1f);

            core.SetSeason(SeasonType.Summer);
            core.ApplyWeatherPreset(WeatherPreset.Clear);
            core.SetDrainageObstruction(false, string.Empty);
            for (int i = 0; i < 120; i++) core.Step(0.1f);

            Assert.Less(Mathf.Abs(core.WaterBalance.ResidualError), 0.02f,
                "Conservative hydrology water mass ledger should stay balanced within floating rounding.");
            Assert.Greater(core.WaterBalance.OutflowVolume, 5f);
        }

        [Test]
        public void Hydrology_WaterGate_ControlsWaterfallAndRiverFlow()
        {
            var closed = new WorldSimulationCore();
            closed.SetWaterGateOpening(0.0f);
            for (int i = 0; i < 60; i++) closed.Step(0.1f);

            var open = new WorldSimulationCore();
            open.SetWaterGateOpening(1.0f);
            for (int i = 0; i < 60; i++) open.Step(0.1f);

            Assert.Greater(open.WaterfallFlow, closed.WaterfallFlow + 0.1f);
            Assert.Greater(open.RiverFlow, closed.RiverFlow);
            Assert.Less(open.LakeVolume, closed.LakeVolume);
        }

        [Test]
        public void Hydrology_BlockedDrainageCausesRoadFlooding_AndClearDrains()
        {
            var core = new WorldSimulationCore();
            core.SetDrainageObstruction(true, "Rockfall debris");
            core.ApplyWeatherPreset(WeatherPreset.HeavyRain);
            for (int i = 0; i < 160; i++) core.Step(0.1f);

            float floodedDepth = core.RoadFloodDepthMeters;
            Assert.Greater(floodedDepth, 0.08f, "Obstructed culvert during heavy rain must flood Low Road.");

            core.ApplyWeatherPreset(WeatherPreset.Clear);
            core.SetDrainageObstruction(false, string.Empty);
            for (int i = 0; i < 240; i++) core.Step(0.1f);

            Assert.Less(core.RoadFloodDepthMeters, floodedDepth * 0.5f, "Clearing drainage must allow road flood to recede.");
        }

        [Test]
        public void TemperatureAndSeason_FreezesAndMelts_AndDriesProportionally()
        {
            var core = new WorldSimulationCore();
            core.SetSeason(SeasonType.Winter);
            core.SetTemperatureOffset(-6f);
            core.ApplyWeatherPreset(WeatherPreset.Snowfall);
            for (int i = 0; i < 120; i++) core.Step(0.1f);

            Assert.Less(core.AmbientTempC, 0f);
            Assert.Greater(core.SnowAccumulation, 0.15f);
            Assert.Greater(core.SurfaceIceCoverage, 0.10f);

            float lakeBeforeMelt = core.LakeVolume;
            core.SetSeason(SeasonType.Summer);
            core.SetTemperatureOffset(8f);
            core.ApplyWeatherPreset(WeatherPreset.Clear);
            for (int i = 0; i < 220; i++) core.Step(0.1f);

            Assert.Greater(core.AmbientTempC, 18f);
            Assert.Less(core.SnowAccumulation, 0.05f, "Warm summer should melt accumulated snow.");
            Assert.Less(core.SurfaceIceCoverage, 0.05f, "Warm summer should thaw ice.");
            Assert.Greater(core.WaterBalance.TotalRainAndMeltInput, 0.5f);
            Assert.NotZero(lakeBeforeMelt);
        }

        [Test]
        public void Fire_ExposedExtinguishesInHeavyRain_WhileShelteredRemainsLit()
        {
            var core = new WorldSimulationCore();
            core.SetExposedCampfire(true);
            core.SetShelteredHearth(true);
            core.ApplyWeatherPreset(WeatherPreset.HeavyRain);

            for (int i = 0; i < 80; i++) core.Step(0.1f);

            Assert.IsFalse(core.ExposedCampfireLit, "Heavy rain should extinguish exposed campfire.");
            Assert.IsTrue(core.ShelteredHearthLit, "Sheltered gazebo hearth must survive heavy rain.");
            Assert.GreaterOrEqual(core.BurnSpots.Count, 1, "Extinguished fire should leave persistent charred burn spot.");
        }

        [Test]
        public void Mechanical_WindmillAndWaterwheel_RespondToWindFlowIceAndObstruction()
        {
            var core = new WorldSimulationCore();
            core.SetWeatherChannels(0f, 0f, 0f, 0.90f, 45f, 0f, 0.2f);
            core.SetWaterGateOpening(1.0f);
            for (int i = 0; i < 60; i++) core.Step(0.1f);

            float highWindRpm = core.WindmillRpm;
            float highFlowWheelRpm = core.WaterwheelRpm;
            Assert.Greater(highWindRpm, 15f);
            Assert.Greater(highFlowWheelRpm, 8f);

            core.SetMechanicalObstruction(true, true);
            for (int i = 0; i < 60; i++) core.Step(0.1f);

            Assert.Less(core.WindmillRpm, 0.5f, "Obstructed windmill must stop.");
            Assert.Less(core.WaterwheelRpm, 0.5f, "Obstructed waterwheel must stop.");
        }

        [Test]
        public void CapabilityRegistry_RejectsInvalidRequests_AndPreservesMusicWeatherIsolation()
        {
            var registry = new WorldCapabilityRegistry();
            var hubGo = new GameObject("TempHub");
            try
            {
                var hub = hubGo.AddComponent<WorldEngineHub>();
                hub.InitializeIfNeeded();

                var rUnknown = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "nonexistent.action" });
                Assert.IsFalse(rUnknown.Success);
                Assert.AreEqual("UNKNOWN_CAPABILITY", rUnknown.ErrorCode);

                var rBadOpt = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = "LavaStorm" });
                Assert.IsFalse(rBadOpt.Success);
                Assert.AreEqual("INVALID_OPTION", rBadOpt.ErrorCode);

                var rBadTarget = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "invalid_pit", Flag = true });
                Assert.IsFalse(rBadTarget.Success);
                Assert.AreEqual("INVALID_FIRE_TARGET", rBadTarget.ErrorCode);

                // Music reactivity must NEVER alter physical rain/snow/lake/temp (compare against identical silent twin)
                var silentTwin = new WorldSimulationCore();
                silentTwin.AutoProgressTimeOfDay = false;
                hub.Core.AutoProgressTimeOfDay = false;

                var rMusic = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Epic_Action_Strike", Option = "Epic" });
                Assert.IsTrue(rMusic.Success);
                for (int i = 0; i < 40; i++)
                {
                    hub.Core.Step(0.1f);
                    silentTwin.Step(0.1f);
                }

                Assert.AreEqual(silentTwin.RainIntensity, hub.Core.RainIntensity, 0.0001f);
                Assert.AreEqual(silentTwin.SnowIntensity, hub.Core.SnowIntensity, 0.0001f);
                Assert.AreEqual(silentTwin.AmbientTempC, hub.Core.AmbientTempC, 0.0001f);
                Assert.AreEqual(silentTwin.LakeVolume, hub.Core.LakeVolume, 0.0001f);
                Assert.AreEqual(silentTwin.RiverFlow, hub.Core.RiverFlow, 0.0001f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hubGo);
            }
        }

        [Test]
        public void Topology_12RegionsAndRiverContinuity_AreValid()
        {
            Assert.AreEqual(12, WorldRegionCatalog.All.Length);
            float lakeBed = WorldTopology.SampleHeight(WorldTopology.HighlandLakeCenter.x, WorldTopology.HighlandLakeCenter.y);
            Assert.Less(lakeBed, WorldTopology.HighlandLakeBaseSurfaceY - 2f, "Lake bed must sit well below resting surface.");

            float riverUp = WorldTopology.GetRiverBaseSurfaceY(45f);
            float riverDown = WorldTopology.GetRiverBaseSurfaceY(-200f);
            Assert.Greater(riverUp, riverDown, "River must slope smoothly downhill from waterfall plunge pool to valley exit.");
        }

        [Test]
        public void Failure_FireWithNoFuel_RejectsIgnitionUntilRefueled()
        {
            var hubGo = new GameObject("TempFuelHub");
            try
            {
                var hub = hubGo.AddComponent<WorldEngineHub>();
                hub.InitializeIfNeeded();

                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.refuel", Value = 0f });
                Assert.IsFalse(hub.Core.ExposedCampfireLit);

                var resNoFuel = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_exposed", Flag = true });
                Assert.IsFalse(resNoFuel.Success);
                Assert.AreEqual("NO_FUEL", resNoFuel.ErrorCode);

                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.refuel", Value = 0.8f });
                var resLit = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_exposed", Flag = true });
                Assert.IsTrue(resLit.Success);
                Assert.IsTrue(hub.Core.ExposedCampfireLit);
            }
            finally { UnityEngine.Object.DestroyImmediate(hubGo); }
        }

        [Test]
        public void Failure_ZeroWindZeroFlowAndFullyFrozenWater_StopMechanicalsSafely()
        {
            var core = new WorldSimulationCore();
            core.SetWeatherChannels(0f, 0f, 0f, 0f, 0f, 0f, 0.1f);
            core.SetWaterGateOpening(0f);
            core.SetSeason(SeasonType.Winter);
            core.SetTemperatureOffset(-18f);

            for (int i = 0; i < 200; i++) core.Step(0.1f);

            Assert.Less(core.WindmillRpm, 0.1f, "Zero wind must bring windmill cleanly to a stop.");
            Assert.Greater(core.SurfaceIceCoverage, 0.7f, "Extreme freezing must cover water surface in ice.");
            Assert.Less(core.WaterwheelRpm, 4f, "Closed gate + heavy ice must severely drop waterwheel RPM.");
            Assert.IsFalse(float.IsNaN(core.WaterBalance.ResidualError));
        }

        [Test]
        public void Failure_PauseRepeatedTriggersAndMidEventReset_DoNotCorruptState()
        {
            var core = new WorldSimulationCore();
            for (int i = 0; i < 8; i++)
            {
                core.TriggerSpecialEvent(SpecialEventType.Fireworks, true, 20f);
                core.TriggerLightning();
                core.RecordRockfall(i % 2 == 0);
            }

            core.LegacyEngine.Clock.Pause();
            float tBefore = core.LegacyEngine.Clock.SimulationTimeElapsed;
            float lakeBefore = core.LakeVolume;
            for (int i = 0; i < 20; i++) core.Step(0.1f);
            Assert.AreEqual(tBefore, core.LegacyEngine.Clock.SimulationTimeElapsed, 0.0001f, "Paused simulation must not advance.");
            Assert.AreEqual(lakeBefore, core.LakeVolume, 0.0001f);

            core.LegacyEngine.Clock.Resume();
            core.ResetWorld(emitEvent: true);
            Assert.IsFalse(core.FireworksActive);
            Assert.AreEqual(0, core.RockfallsTriggered);
            Assert.AreEqual(0, core.LightningCount);
            Assert.IsFalse(core.DrainageObstructed);
        }

        [Test]
        public void Weather_GradualTransition_InterpolatesSmoothlyOverTime()
        {
            var core = new WorldSimulationCore();
            Assert.AreEqual(0f, core.RainIntensity, 0.001f);

            core.ApplyWeatherPreset(WeatherPreset.HeavyRain, gradual: true);
            core.Step(0.2f);
            float midRain = core.RainIntensity;
            Assert.Greater(midRain, 0.01f);
            Assert.Less(midRain, 0.80f, "Gradual weather transition must ramp smoothly rather than jump instantly.");

            for (int i = 0; i < 30; i++) core.Step(0.1f);
            Assert.Greater(core.RainIntensity, 0.80f);
        }

        [Test]
        public void Regression_LegacyFiveZoneHydrologyEngine_StillFunctionsIntact()
        {
            var legacy = new Echoverse.Core.EnvironmentSimulationEngine();
            legacy.SetChannelObstruction(true, Echoverse.Core.ObstructionCause.Manual);
            legacy.SetRainIntensity(0.9f);
            for (int i = 0; i < 200; i++) legacy.StepSimulation(0.1f);

            var lowRoad = legacy.GetZone(Echoverse.Core.ZoneId.Z03_LowRoad);
            Assert.Greater(lowRoad.Wetness, 0.5f, "Legacy Z03 Low Road wetness must still respond.");
            Assert.Greater(lowRoad.WaterLevel, 0.04f, "Legacy obstructed drainage must still accumulate water on Z03 Low Road.");
        }
    }
}
