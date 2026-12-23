using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Echoverse.Exploration;
using Echoverse.Systems;
using Echoverse.World;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Echoverse.Tests.EditMode
{
    public sealed class EditModeWorldTests
    {
        [Test]
        public void Market_OneBatchIsNeverAddedToBothStockAndInventory()
        {
            var e = new VillageEconomyState { wheatStock=0, flourStock=0, breadStock=0 };
            var baker = new ResidentInventory { wheat=0, meals=0, coins=0 };
            var buyer = new ResidentInventory { meals=0, coins=100 };
            Assert.IsFalse(e.Mill(baker));
            Assert.IsFalse(e.Bake(baker));
            Assert.AreEqual(2,e.Harvest());
            Assert.IsTrue(e.Mill(baker));
            Assert.IsTrue(e.Bake(baker));
            Assert.AreEqual(1,e.wheatStock+baker.wheat);
            Assert.AreEqual(1,e.flourStock+baker.flour);
            Assert.AreEqual(2,e.breadStock+baker.bread+baker.meals);
            int price=e.breadPrice;
            Assert.IsTrue(e.Sell("A","farmer",baker,"visitor",buyer,out _));
            Assert.AreEqual(price,baker.coins);
            Assert.IsTrue(e.Sell("B","farmer",baker,"visitor",buyer,out _));
            Assert.AreEqual(100,e.storeCoins+buyer.coins+baker.coins);
            Assert.AreEqual(0,e.breadStock);
            Assert.IsTrue(buyer.Eat());
            Assert.IsTrue(buyer.Eat());
            Assert.IsFalse(buyer.Eat());
            var poor = new VillageEconomyState { cropHealth=.15f, wheatStock=0, flourStock=0, breadStock=0 };
            Assert.AreEqual(1,poor.Harvest());
            Assert.Greater(poor.breadPrice,price);
        }

        [Test]
        public void Market_RejectsSelfTradeAndUnpaidOrdersAndPersistsCredit()
        {
            var e = new VillageEconomyState { breadPrice=6 };
            var a = new ResidentInventory { coins=2, bread=1 };
            var b = new ResidentInventory { coins=1 };
            Assert.IsFalse(e.Sell("R","a",a,"a",a,out _));
            Assert.IsFalse(e.Sell("R","a",a,"b",b,out _));
            Assert.AreEqual(1,a.bread);
            Assert.AreEqual(0,b.debt);
            a.coins=10;
            Assert.IsTrue(e.Sell("R","a",a,"b",b,out _));
            Assert.AreEqual(5,b.debt);
            string dir = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
            try
            {
                WorldSlotFiles.Write(dir,new WorldSaveData {slotName="trade",economy=e});
                e=WorldSlotFiles.Read(dir,"trade",out _).economy;
                Assert.IsFalse(e.Sell("R","a",a,"b",b,out _));
                Assert.AreEqual(1,b.bread);
                e.PayWage("b",b,7,key=>key=="a"?a:null);
                Assert.AreEqual(0,b.debt);
                Assert.AreEqual(0,e.receivables.Count);
                Assert.AreEqual(2,b.coins);
                Assert.AreEqual(11+e.wageSource,a.coins+b.coins);
            }
            finally { if(Directory.Exists(dir)) Directory.Delete(dir,true); }
        }

        [Test]
        public void WorldSlots_RecoverInterruptedWritesAndPreserveGoodBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                var data = new WorldSaveData { slotName = "sample", timeOfDayHours = 8 };
                var path = WorldSlotFiles.Write(dir, data);
                data.timeOfDayHours = 15;
                WorldSlotFiles.Write(dir, data);
                File.Move(path, path + ".tmp");
                Assert.AreEqual(15, WorldSlotFiles.Read(dir, "sample", out var source).timeOfDayHours);
                Assert.AreEqual(path + ".tmp", source);
                File.Move(source, path);
                File.WriteAllText(path, "{");
                Assert.AreEqual(8, WorldSlotFiles.Read(dir, "sample", out source).timeOfDayHours);
                WorldSlotFiles.Write(dir, data);
                Assert.AreEqual(15, WorldSlotFiles.Read(dir, "sample", out source).timeOfDayHours);
                File.WriteAllText(path, "{}");
                Assert.AreEqual(8, WorldSlotFiles.Read(dir, "sample", out source).timeOfDayHours);
                Assert.Throws<ArgumentException>(() => WorldSlotFiles.Read(dir, "../escape", out _));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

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
        public void Hydrology_SpringFedGateSettlesWithoutFlashing()
        {
            var core = new WorldSimulationCore();
            core.ApplyWeatherPreset(WeatherPreset.Clear, false);
            core.SetWaterGateOpening(.55f);
            for (int i=0; i<1600; i++) core.Step(.1f);
            for (int i=0; i<200; i++)
            {
                core.Step(.1f);
                Assert.That(core.WaterfallFlow, Is.EqualTo(.55f*.55f*.14f).Within(.003f));
            }
            core.SetWaterGateOpening(0);
            core.Step(.1f);
            Assert.LessOrEqual(core.WaterfallFlow, .03f);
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

        [Test]
        public void Integration_RainOnDryVsSaturatedSoil_ProducesHigherRunoffAndFloodOnSaturated()
        {
            var dryStart = new WorldSimulationCore();
            dryStart.SetDrainageObstruction(true, "Test culvert");
            dryStart.ApplyWeatherPreset(WeatherPreset.HeavyRain);
            for (int i = 0; i < 60; i++) dryStart.Step(0.1f);

            var preSaturated = new WorldSimulationCore();
            preSaturated.SetDrainageObstruction(true, "Test culvert");
            preSaturated.ApplyWeatherPreset(WeatherPreset.HeavyRain);
            for (int i = 0; i < 120; i++) preSaturated.Step(0.1f);
            float preWet = preSaturated.SurfaceWetness;
            for (int i = 0; i < 60; i++) preSaturated.Step(0.1f);

            Assert.Greater(preWet, 0.5f, "Pre-saturated terrain must start much wetter.");
            Assert.Greater(preSaturated.RiverFlow, dryStart.RiverFlow,
                "Rain falling on already saturated soil must generate higher river runoff than dry soil.");
            Assert.Greater(preSaturated.RoadFloodDepthMeters, dryStart.RoadFloodDepthMeters,
                "Rain on saturated ground with blocked drainage must accumulate deeper floodwater.");
        }

        [Test]
        public void Integration_WarmingWithVsWithoutSnow_ProducesMeltInflowOnlyWithSnowpack()
        {
            var noSnow = new WorldSimulationCore();
            noSnow.SetSeason(SeasonType.Spring);
            noSnow.SetTemperatureOffset(10f);
            noSnow.ApplyWeatherPreset(WeatherPreset.Clear);
            for (int i = 0; i < 120; i++) noSnow.Step(0.1f);

            var withSnow = new WorldSimulationCore();
            withSnow.SetSeason(SeasonType.Winter);
            withSnow.SetTemperatureOffset(-8f);
            withSnow.ApplyWeatherPreset(WeatherPreset.Snowfall);
            for (int i = 0; i < 120; i++) withSnow.Step(0.1f);
            float accumulatedSnow = withSnow.SnowAccumulation;
            Assert.Greater(accumulatedSnow, 0.15f);

            withSnow.SetSeason(SeasonType.Spring);
            withSnow.SetTemperatureOffset(10f);
            withSnow.ApplyWeatherPreset(WeatherPreset.Clear);
            for (int i = 0; i < 120; i++) withSnow.Step(0.1f);

            Assert.Less(withSnow.SnowAccumulation, accumulatedSnow, "Warming must melt accumulated snow.");
            Assert.Greater(withSnow.WaterBalance.TotalRainAndMeltInput, noSnow.WaterBalance.TotalRainAndMeltInput + 0.3f,
                "Warming over snowpack must contribute meltwater inflow unlike snow-free warming.");
        }

        [Test]
        public void Integration_OpenVsObstructedCulvert_DivergesRoadFloodUnderSameStorm()
        {
            var openCulvert = new WorldSimulationCore();
            openCulvert.SetDrainageObstruction(false, string.Empty);
            openCulvert.ApplyWeatherPreset(WeatherPreset.HeavyRain);

            var blockedCulvert = new WorldSimulationCore();
            blockedCulvert.SetDrainageObstruction(true, "Storm debris");
            blockedCulvert.ApplyWeatherPreset(WeatherPreset.HeavyRain);

            for (int i = 0; i < 150; i++)
            {
                openCulvert.Step(0.1f);
                blockedCulvert.Step(0.1f);
            }

            Assert.Less(openCulvert.RoadFloodDepthMeters, 0.04f, "Open culvert should drain storm runoff cleanly.");
            Assert.Greater(blockedCulvert.RoadFloodDepthMeters, openCulvert.RoadFloodDepthMeters + 0.05f,
                "Blocked culvert must divert significantly more water onto Low Road under identical storm.");
        }

        [Test]
        public void Failure_EmptyLakeAndZeroFlow_ClampSafelyWithoutNaN()
        {
            var core = new WorldSimulationCore();
            core.SetWaterGateOpening(1f);
            core.ApplyWeatherPreset(WeatherPreset.Clear);
            core.SetSeason(SeasonType.Summer);
            core.SetTemperatureOffset(12f);

            for (int i = 0; i < 600; i++) core.Step(0.25f);

            Assert.GreaterOrEqual(core.LakeVolume, 0f);
            Assert.GreaterOrEqual(core.HighlandLakeLevel, 0f);
            Assert.GreaterOrEqual(core.RiverFlow, 0f);
            Assert.IsFalse(float.IsNaN(core.LakeVolume) || float.IsInfinity(core.LakeVolume));
            Assert.IsFalse(float.IsNaN(core.WaterBalance.ResidualError));
        }

        [Test]
        public void Failure_QualityPresetValidationAndAutoFramingToggle_HandleInvalidAndValidInputs()
        {
            var hubGo = new GameObject("TempQualityHub");
            try
            {
                var hub = hubGo.AddComponent<WorldEngineHub>();
                hub.InitializeIfNeeded();

                var rBad = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "UltraRaytrace" });
                Assert.IsFalse(rBad.Success);
                Assert.AreEqual("INVALID_OPTION", rBad.ErrorCode);

                var rCinematic = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = "Cinematic" });
                Assert.IsTrue(rCinematic.Success);
                Assert.AreEqual(QualityPresetType.Cinematic, hub.Core.QualityPreset);

                var rAutoOff = hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.set_auto_framing", Flag = false });
                Assert.IsTrue(rAutoOff.Success);
                Assert.IsFalse(hub.Core.AutoEventFramingEnabled);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hubGo);
            }
        }

        [Test]
        public void Failure_ConflictingRapidActions_KeepSimulationDeterministicAndStable()
        {
            var core = new WorldSimulationCore();
            for (int i = 0; i < 20; i++)
            {
                core.ApplyWeatherPreset(i % 2 == 0 ? WeatherPreset.Thunderstorm : WeatherPreset.Snowfall, gradual: true);
                core.SetWaterGateOpening(i % 2 == 0 ? 1f : 0f);
                core.SetExposedCampfire(i % 2 == 0);
                core.Step(0.05f);
            }

            Assert.IsFalse(float.IsNaN(core.RainIntensity) || float.IsNaN(core.SnowIntensity));
            Assert.IsFalse(float.IsNaN(core.AmbientTempC) || float.IsNaN(core.WindmillRpm));
            Assert.Less(Mathf.Abs(core.WaterBalance.ResidualError), 0.05f);
        }

        [Test]
        public void Navigation_All7Routes_HaveValidWalkableSlopesAndHighlandAccess()
        {
            Assert.AreEqual(7, WorldRouteGraph.Routes.Length);

            foreach (var r in WorldRouteGraph.Routes)
            {
                float maxSlope = WorldRouteGraph.ComputeRouteMaxSlopeDegrees(r, 2f);
                Assert.LessOrEqual(maxSlope, 16.0f, $"Route '{r.RouteId}' exceeded max slope <= 16 deg: {maxSlope:F2} deg");
            }

            var switchback = WorldRouteGraph.GetRoute("Mountain_Lake_Switchback_Trail");
            Assert.IsNotNull(switchback);
            Assert.Greater(WorldRouteGraph.ComputeRouteLengthMeters(switchback), 180f);

            Assert.IsFalse(WorldTopology.IsInRiverOrLakeWater(WorldTopology.HighlandLakeTrailheadXZ.x, WorldTopology.HighlandLakeTrailheadXZ.y, out _));
            Assert.IsFalse(WorldTopology.IsInRiverOrLakeWater(WorldTopology.HighlandLakeDockEntryXZ.x, WorldTopology.HighlandLakeDockEntryXZ.y, out _));
            Assert.IsTrue(WorldTopology.IsInRiverOrLakeWater(WorldTopology.HighlandLakeBoatSpawnXZ.x, WorldTopology.HighlandLakeBoatSpawnXZ.y, out float surfY));
            Assert.Greater(surfY, WorldTopology.SampleHeight(WorldTopology.HighlandLakeBoatSpawnXZ.x, WorldTopology.HighlandLakeBoatSpawnXZ.y) + 2f);

            Assert.IsFalse(WorldTopology.IsInRiverOrLakeWater(WorldTopology.RiverDockEntryXZ.x, WorldTopology.RiverDockEntryXZ.y, out _), "RiverDockEntryXZ must sit dry on East bank shore.");
            Assert.IsTrue(WorldTopology.IsInRiverOrLakeWater(WorldTopology.RiverBoatSpawnXZ.x, WorldTopology.RiverBoatSpawnXZ.y, out float rSurfY), "RiverBoatSpawnXZ must float inside river channel.");
            Assert.Greater(rSurfY, WorldTopology.SampleHeight(WorldTopology.RiverBoatSpawnXZ.x, WorldTopology.RiverBoatSpawnXZ.y) + 1.2f);
        }

        [Test]
        public void Exploration_WorldActions_ValidateInputsAndStates()
        {
            Assert.AreEqual(21, WorldScenarioDirector.Scenarios.Length, "Must include Scenarios 1-11 + Scenarios A-J.");
            var hubGo = new GameObject("TempExploreHub");
            try
            {
                var hub = hubGo.AddComponent<WorldEngineHub>();
                hub.InitializeIfNeeded();

                Assert.IsFalse(hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.set_mode", Option = "InvalidMode99" }).Success);
                Assert.IsFalse(hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.move_to_landmark", TargetId = "NonExistentLandmark" }).Success);
                Assert.IsFalse(hub.ExecuteAction(new WorldActionRequest { CapabilityId = "horse.set_gait", Option = "Supersonic" }).Success);
                Assert.IsTrue(hub.ExecuteAction(new WorldActionRequest { CapabilityId = "navigation.get_routes" }).Success);
                Assert.IsTrue(hub.ExecuteAction(new WorldActionRequest { CapabilityId = "player.move_to_landmark", TargetId = "HighlandLakeDock" }).Success);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hubGo);
            }
        }

        [Test]
        public void Art_RealPolyHavenPrefabsHaveLodGroupsAndNoUntexturedRanger()
        {
            string[] realLods =
            {
                "Assets/Echoverse/Prefabs/Nature/Tree_ConiferTall_A.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_Broadleaf_A.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_MatureFir_B.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_MatureFir_C.prefab",
                "Assets/Echoverse/Prefabs/Nature/Tree_MatureValley_A.prefab",
                "Assets/Echoverse/Prefabs/Nature/Shrub_Searsia.prefab",
                "Assets/Echoverse/Prefabs/Nature/Shrub.prefab",
                "Assets/Echoverse/Prefabs/Nature/DeadTrunk_A.prefab",
                "Assets/Echoverse/Prefabs/Rocks/Rock_AlpineCliff_A.prefab",
                "Assets/Echoverse/Prefabs/Rocks/Rock_WaterfallCliff_A.prefab",
                "Assets/Echoverse/Prefabs/Rocks/Rock_GorgeWall_A.prefab"
            };
            foreach (var p in realLods)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                Assert.IsNotNull(pf, $"Missing LOD prefab: {p}");
                var lg = pf.GetComponentInChildren<LODGroup>(true);
                Assert.IsNotNull(lg, $"{p} must have a real LODGroup.");
                Assert.GreaterOrEqual(lg.GetLODs().Length, 3, $"{p} must preserve LOD0/LOD1/LOD2.");
            }

            // Ensure shrubs & dead trunks were cleanly decimated below 8k tris per LOD0 (fixes 81.9M tri bottleneck)
            foreach (var thinPath in new[] { "Assets/Echoverse/Prefabs/Nature/Shrub_Searsia.prefab", "Assets/Echoverse/Prefabs/Nature/DeadTrunk_A.prefab" })
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(thinPath);
                var mf = pf.GetComponentInChildren<LODGroup>(true).GetLODs()[0].renderers[0].GetComponent<MeshFilter>();
                Assert.IsNotNull(mf?.sharedMesh);
                Assert.Less(mf.sharedMesh.triangles.Length / 3, 6000, $"{thinPath} LOD0 exceeded decimated poly budget.");
            }

            var playerPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Characters/Player_Explorer.prefab");
            Assert.IsNotNull(playerPf, "Player_Explorer.prefab must exist.");
            foreach (var r in playerPf.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.sharedMaterials)
                {
                    Assert.IsNotNull(m, $"Null material on {r.name}");
                    Assert.IsNotNull(m.GetTexture("_BaseMap"), $"Untextured material slot {m.name} on {r.name}");
                    Assert.AreEqual("Echoverse/RealisticSurfacePBR", m.shader.name, "Player material must support live rain wetness/snow frost.");
                }
            }

            var horsePf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Echoverse/Prefabs/Characters/Horse_Rideable.prefab");
            Assert.IsNotNull(horsePf, "Horse_Rideable.prefab must exist.");
            var hCtrl = horsePf.GetComponent<HorseController>();
            Assert.IsNotNull(hCtrl);
            Assert.IsNotNull(hCtrl.riderSeatAnchor, "Horse must expose RiderSeat anchor.");

            foreach (var boatPath in new[] { "Assets/Echoverse/Prefabs/Props/Boat_PlayableLake.prefab", "Assets/Echoverse/Prefabs/Props/Boat_PlayableRiver.prefab" })
            {
                var bp = AssetDatabase.LoadAssetAtPath<GameObject>(boatPath);
                var bc = bp.GetComponent<BoatController>();
                Assert.IsNotNull(bc);
                Assert.IsNotNull(bc.leftOarPivot, $"{boatPath} must include animated Left Oar.");
                Assert.IsNotNull(bc.rightOarPivot, $"{boatPath} must include animated Right Oar.");
            }
        }

        [Test]
        public void DevFootage_ArchiveIntegrity_NoHotkeyConflicts_AndUniqueNaming()
        {
            string integrity = Echoverse.EditorTools.DevFootageEditorTools.VerifyArchiveIntegrity();
            Assert.IsTrue(integrity.Contains("missing=0"), $"Archive integrity failed: {integrity}");
            Assert.IsTrue(integrity.Contains("mdSynced=True"), $"CSV/Markdown desync detected: {integrity}");
            Assert.IsTrue(integrity.Contains("originals="), integrity);
            var reproMatch = System.Text.RegularExpressions.Regex.Match(integrity, @"reproduced=(\d+)");
            Assert.IsTrue(reproMatch.Success && int.Parse(reproMatch.Groups[1].Value) >= 4, $"REPRODUCED count must stay preserved cleanly (>=4): {integrity}");

            string[] guardedScripts =
            {
                "Assets/Echoverse/Scripts/Exploration/ExperienceModeManager.cs",
                "Assets/Echoverse/Scripts/UI/EchoverseHUDController.cs",
                "Assets/Echoverse/Scripts/UI/EchoverseWorldHUDController.cs",
                "Assets/Echoverse/Scripts/UI/ValleyStudioUI.cs",
                "Assets/Echoverse/Scripts/Exploration/PlayerCharacterController.cs",
                "Assets/Echoverse/Scripts/Exploration/HorseController.cs",
                "Assets/Echoverse/Scripts/Exploration/BoatController.cs",
                "Assets/Echoverse/Scripts/Systems/ValleyCameraDirector.cs",
                "Assets/Echoverse/Scripts/Systems/SmartDirector.cs",
                "Assets/Echoverse/Scripts/World/ValleyAI.cs",
                "Assets/Echoverse/Scripts/World/ValleySocial.cs",
                "Assets/Echoverse/Scripts/World/ValleyVoiceRouter.cs"
            };
            string[] forbiddenTokens = { ".f8Key", ".f9Key", ".f10Key", "KeyCode.F8", "KeyCode.F9", "KeyCode.F10" };
            foreach (var relPath in guardedScripts)
            {
                string src = File.ReadAllText(relPath);
                foreach (var token in forbiddenTokens)
                {
                    Assert.IsFalse(src.Contains(token), $"Hotkey conflict: {relPath} must not bind reserved key token '{token}'.");
                }
            }
        }

        [Test]
        public void Activities_ExpandedCatalogMatchesPythonAndRoutesToExpectedLocations()
        {
            string[] expected =
            {
                "tend_garden", "pick_fruit", "gather_mushrooms", "tend_animals", "brew_tea",
                "weave_basket", "sweep_square", "carry_supplies", "wash_laundry", "tell_story", "skip_stones"
            };
            Assert.AreEqual(expected.Length, VillageActivityCatalog.Expanded.Count);
            Assert.AreEqual(expected.Length, VillageActivityCatalog.Expanded.Select(a => a.Id).Distinct().Count());
            var routes = new Dictionary<string, string>
            {
                {"tend_garden","garden"},{"pick_fruit","orchard"},{"gather_mushrooms","woods"},
                {"tend_animals","home"},{"brew_tea","fire"},{"weave_basket","home"},
                {"sweep_square","square"},{"carry_supplies","square"},{"wash_laundry","river"},
                {"tell_story","square"},{"skip_stones","river"},
            };
            foreach (var id in expected)
            {
                var def = VillageActivityCatalog.Find(id);
                Assert.IsNotNull(def, $"Missing expanded activity definition: {id}");
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.Label), id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.Tool), id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.WorkPose), id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.Description), id);
                Assert.IsTrue(VillageActivityCatalog.IsExpanded(id), id);
                Assert.IsTrue(VillageActivityCatalog.IsOuting(id), id);
                Assert.AreEqual(routes[id], VillageActivityCatalog.TargetLocationFor(id), id);
                Assert.AreEqual(routes[id], def.TargetLocation, id);
            }
            Assert.IsNull(VillageActivityCatalog.Find("unknown_activity"));
            Assert.IsFalse(VillageActivityCatalog.IsOuting("unknown_activity"));
            foreach (var core in VillageActivityCatalog.CoreOutingActivities)
            {
                Assert.IsFalse(VillageActivityCatalog.IsExpanded(core), core);
                Assert.IsTrue(VillageActivityCatalog.IsOuting(core), core);
            }

            string root = Directory.GetParent(Application.dataPath)!.FullName;
            string schema = File.ReadAllText(Path.Combine(root, "NPCAIService", "engine", "schemas.py"));
            string prompt = File.ReadAllText(Path.Combine(root, "NPCAIService", "engine", "prompt_builder.py"));
            int actionTypeStart = schema.IndexOf("ActionType = Literal[", StringComparison.Ordinal);
            int allActionsStart = schema.IndexOf("ALL_ACTIONS: list[str] = [", StringComparison.Ordinal);
            int traitStart = schema.IndexOf("TRAIT_KEYS", StringComparison.Ordinal);
            int schemaEnumStart = schema.IndexOf("\"enum\": [", schema.IndexOf("\"action\":", StringComparison.Ordinal), StringComparison.Ordinal);
            int targetLocStart = schema.IndexOf("\"target_location\":", StringComparison.Ordinal);
            Assert.Greater(actionTypeStart, -1);
            Assert.Greater(allActionsStart, actionTypeStart);
            Assert.Greater(traitStart, allActionsStart);
            Assert.Greater(schemaEnumStart, allActionsStart);
            Assert.Greater(targetLocStart, schemaEnumStart);
            string actionTypeBlock = schema.Substring(actionTypeStart, allActionsStart - actionTypeStart);
            string allActionsBlock = schema.Substring(allActionsStart, traitStart - allActionsStart);
            string schemaEnumBlock = schema.Substring(schemaEnumStart, targetLocStart - schemaEnumStart);
            int promptStart = prompt.IndexOf("INVARIANT_SYSTEM_PREFIX", StringComparison.Ordinal);
            Assert.Greater(promptStart, -1);
            string promptBlock = prompt.Substring(promptStart, Math.Min(1600, prompt.Length - promptStart));
            foreach (var id in expected)
            {
                string quoted = $"\"{id}\"";
                Assert.IsTrue(actionTypeBlock.Contains(quoted), $"Python ActionType missing {id}");
                Assert.IsTrue(allActionsBlock.Contains(quoted), $"Python ALL_ACTIONS missing {id}");
                Assert.IsTrue(schemaEnumBlock.Contains(quoted), $"Python NPC_TURN_JSON_SCHEMA missing {id}");
                Assert.IsTrue(promptBlock.Contains(id), $"Python invariant prompt missing {id}");
            }
        }
    }
}
