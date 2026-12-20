using System;
using System.Collections.Generic;
using Echoverse.Core;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>
    /// Deterministic, frame-rate-independent core simulation model unifying all 16 Echoverse
    /// systems plus conservative valley water accounting. Can run headlessly in EditMode tests
    /// as well as inside the live Unity runtime scene.
    /// </summary>
    public sealed class WorldSimulationCore
    {
        public EnvironmentSimulationEngine LegacyEngine { get; }
        public WaterConservationLedger WaterBalance { get; } = new WaterConservationLedger();
        public List<BurnSpotRecord> BurnSpots { get; } = new List<BurnSpotRecord>();
        public List<WorldCausalRecord> CausalTimeline { get; } = new List<WorldCausalRecord>();

        public event Action<WorldCausalRecord> OnCausalEventEmitted;
        public event Action OnWorldReset;

        private int _causalSeq = 1;

        // Clock & Time / Season / Temperature
        public float TimeOfDayHours { get; private set; } = 10.5f;
        public bool AutoProgressTimeOfDay { get; set; } = true;
        public float DayDurationMinutes { get; set; } = 12f; // 12 sim-minutes per 24h cycle
        public SeasonType Season { get; private set; } = SeasonType.Spring;
        public bool AutoProgressSeason { get; set; }
        public float ManualTempOffsetC { get; private set; }
        public float AmbientTempC { get; private set; } = 14.5f;

        // Weather
        public WeatherPreset ActiveWeatherPreset { get; private set; } = WeatherPreset.Clear;
        public float RainIntensity { get; private set; }
        public float SnowIntensity { get; private set; }
        public float HailIntensity { get; private set; }
        public float WindStrength { get; private set; } = 0.22f;
        public float WindDirectionDeg { get; private set; } = 35f;
        public float WindGustStrength { get; private set; } = 0.08f;
        public float CloudCoverage { get; private set; } = 0.18f;
        public float FogDensity { get; private set; } = 0.08f;
        public float DustLevel { get; private set; } = 0.05f;
        public float LightningFlash { get; private set; }
        public int LightningCount { get; private set; }

        // Conservative Hydrology Volumes (arbitrary normalized million-liter / valley units)
        public float WaterGateOpening { get; private set; } = 0.55f;
        public float LakeVolume { get; private set; } = 120f;
        public const float LakeCapacity = 160f;
        public const float LakeSpillThreshold = 132f;
        public float RiverVolume { get; private set; } = 32f;
        public const float RiverChannelCapacity = 58f;
        public float FloodBasinVolume { get; private set; }
        public float SoilAbsorbedVolume { get; private set; }
        public float OutflowVolume { get; private set; }

        public float HighlandLakeLevel => Mathf.Clamp01(LakeVolume / 135f);
        public float WaterfallFlow { get; private set; } = 0.42f;
        public float RiverFlow { get; private set; } = 0.45f;
        public float TributaryFlow { get; private set; } = 0.25f;
        public float RoadFloodDepthMeters { get; private set; }
        public float SurfaceIceCoverage { get; private set; }
        public bool DrainageObstructed { get; private set; }
        public string DrainageObstructionReason { get; private set; } = string.Empty;

        // Surface & Terrain States
        public float SurfaceWetness { get; private set; } = 0.06f;
        public float SurfaceMud { get; private set; }
        public float PuddleCoverage { get; private set; }
        public float SnowAccumulation { get; private set; }
        public float LeafScatter { get; private set; }
        public float AutumnTint { get; private set; }

        // Fire States & Fuel
        public bool ExposedCampfireLit { get; private set; } = true;
        public float ExposedCampfireStrength { get; private set; } = 0.85f;
        public float ExposedCampfireFuel { get; private set; } = 1.0f;
        public float CampfireSteamIntensity { get; private set; }
        public bool ShelteredHearthLit { get; private set; } = true;
        public float ShelteredHearthStrength { get; private set; } = 0.90f;
        public bool VillageHearthLit { get; private set; } = true;
        public bool BlacksmithForgeLit { get; private set; } = true;
        public bool NearbyBrushFireLit { get; private set; }
        public float NearbyBrushFireStrength { get; private set; }
        public bool VegetationScorchedNearCamp { get; private set; }

        // Smooth weather preset transition targets
        private bool _weatherTransitionActive;
        private float _targetRain, _targetSnow, _targetHail, _targetWind, _targetClouds, _targetFog;

        // Physical & Vegetation Events
        public int FallenTreesCount { get; private set; }
        public int BrokenBranchesCount { get; private set; }
        public int RockfallsTriggered { get; private set; }

        // Mechanical & Structures
        public float WindmillRpm { get; private set; } = 11f;
        public bool WindmillObstructed { get; private set; }
        public float WaterwheelRpm { get; private set; } = 14f;
        public bool WaterwheelObstructed { get; private set; }
        public bool PowerOutageActive { get; private set; }
        public bool VillageLightsOn { get; private set; }
        public bool DoorsOpen { get; private set; }
        public float ShutterSwayAngle { get; private set; }
        public int FloatingDebrisCount { get; set; }

        // Wildlife Summary
        public int WildlifeTotalCount { get; set; }
        public int WildlifeFleeingCount { get; set; }
        public int WildlifeShelteredCount { get; set; }
        public bool FirefliesActive { get; private set; }

        // Music Reactivity (Strictly isolated from Weather/Water/Temperature)
        public bool MusicPlaying { get; set; }
        public string ActiveTrackName { get; set; } = "Calm_Adding_the_Sun";
        public MusicProfileType MusicProfile { get; set; } = MusicProfileType.Calm;
        public float MusicReactionIntensity { get; set; } = 0.85f;
        public float MusicEnergy { get; set; }
        public float MusicBass { get; set; }
        public float MusicMid { get; set; }
        public float MusicHigh { get; set; }
        public bool BeatDetected { get; set; }

        // Special Events & Camera State
        public CameraModeType CameraMode { get; set; } = CameraModeType.WorldOverview;
        public WorldRegionId FocusedRegion { get; set; } = WorldRegionId.F_RiverBasin;
        public string SelectedObjectId { get; set; } = string.Empty;
        public bool PresentationMode { get; set; }
        public bool AutoEventFramingEnabled { get; set; } = true;
        public QualityPresetType QualityPreset { get; set; } = QualityPresetType.High;

        public bool FireworksActive { get; private set; }
        public float FireworksTimer { get; private set; }
        public bool LanternsActive { get; private set; }
        public float LanternsTimer { get; private set; }
        public bool CelebrationLightsActive { get; private set; }
        public bool FestivalActive { get; private set; }
        public bool MeteorShowerActive { get; private set; }
        public bool AuroraActive { get; private set; }
        public bool RainbowActive { get; private set; }
        public float BellTimer { get; private set; }
        public bool BellRinging => BellTimer > 0.05f;

        private bool _wasRaining;
        private bool _wasFrozen;
        private bool _wasRoadFlooded;
        private float _gustPhase;
        private float _seasonDays;

        public WorldSimulationCore(EnvironmentSimulationEngine legacyEngine = null)
        {
            LegacyEngine = legacyEngine ?? new EnvironmentSimulationEngine();
            ResetWorld(emitEvent: false);
        }

        public void ResetWorld(bool emitEvent = true)
        {
            LegacyEngine.ResetWorld(emitEvent: false);
            BurnSpots.Clear();
            CausalTimeline.Clear();
            _causalSeq = 1;

            TimeOfDayHours = 10.5f;
            AutoProgressTimeOfDay = true;
            Season = SeasonType.Spring;
            AutoProgressSeason = false;
            ManualTempOffsetC = 0f;

            ActiveWeatherPreset = WeatherPreset.Clear;
            RainIntensity = 0f;
            SnowIntensity = 0f;
            HailIntensity = 0f;
            WindStrength = 0.22f;
            WindDirectionDeg = 35f;
            WindGustStrength = 0.08f;
            CloudCoverage = 0.18f;
            FogDensity = 0.08f;
            DustLevel = 0.06f;
            LightningFlash = 0f;
            LightningCount = 0;

            WaterGateOpening = 0.55f;
            LakeVolume = 118f;
            RiverVolume = 30f;
            FloodBasinVolume = 0f;
            SoilAbsorbedVolume = 0f;
            OutflowVolume = 0f;
            DrainageObstructed = false;
            DrainageObstructionReason = string.Empty;

            WaterBalance.InitialTotalVolume = LakeVolume + RiverVolume + FloodBasinVolume + SoilAbsorbedVolume;
            WaterBalance.TotalRainAndMeltInput = 0f;
            SyncWaterBalanceLedger();

            SurfaceWetness = 0.06f;
            SurfaceMud = 0f;
            PuddleCoverage = 0f;
            SnowAccumulation = 0f;
            LeafScatter = 0f;
            AutumnTint = 0f;
            SurfaceIceCoverage = 0f;

            ExposedCampfireLit = true;
            ExposedCampfireStrength = 0.85f;
            ExposedCampfireFuel = 1.0f;
            CampfireSteamIntensity = 0f;
            ShelteredHearthLit = true;
            ShelteredHearthStrength = 0.90f;
            VillageHearthLit = true;
            BlacksmithForgeLit = true;
            NearbyBrushFireLit = false;
            NearbyBrushFireStrength = 0f;
            VegetationScorchedNearCamp = false;
            _weatherTransitionActive = false;

            FallenTreesCount = 0;
            BrokenBranchesCount = 0;
            RockfallsTriggered = 0;

            WindmillObstructed = false;
            WaterwheelObstructed = false;
            PowerOutageActive = false;
            DoorsOpen = false;

            FireworksActive = false;
            FireworksTimer = 0f;
            LanternsActive = false;
            LanternsTimer = 0f;
            CelebrationLightsActive = false;
            FestivalActive = false;
            MeteorShowerActive = false;
            AuroraActive = false;
            RainbowActive = false;
            BellTimer = 0f;

            _wasRaining = false;
            _wasFrozen = false;
            _wasRoadFlooded = false;

            UpdateDerivedStates(0.016f);

            if (emitEvent)
            {
                EmitCausal("WorldEngine", "All Systems", "World Reset",
                    "All 16 valley systems reset to clear Spring mid-morning equilibrium.",
                    WorldRegionId.F_RiverBasin);
                OnWorldReset?.Invoke();
            }
        }

        // ==================== SIMULATION STEPPING ====================

        public void Step(float fixedDt)
        {
            if (fixedDt <= 0f || LegacyEngine.Clock.IsPaused) return;

            // Step legacy engine cleanly at matching sim step
            LegacyEngine.SetRainIntensity(Mathf.Clamp01(RainIntensity + HailIntensity * 0.6f));
            LegacyEngine.SetWindIntensity(WindStrength);
            LegacyEngine.SetCloudCoverage(CloudCoverage);
            LegacyEngine.StepSimulation(fixedDt);

            StepTimeAndSeason(fixedDt);
            StepTemperature();
            StepWeatherAndSnow(fixedDt);
            StepHydrologyConservingMass(fixedDt);
            StepSurfaceMaterials(fixedDt);
            StepFireAndSpread(fixedDt);
            StepMechanicalAndStructures(fixedDt);
            StepSpecialEvents(fixedDt);
            UpdateDerivedStates(fixedDt);
            SyncWaterBalanceLedger();
        }

        private void StepTimeAndSeason(float dt)
        {
            if (AutoProgressTimeOfDay)
            {
                float hoursPerSimSecond = 24f / Mathf.Max(60f, DayDurationMinutes * 60f);
                TimeOfDayHours = (TimeOfDayHours + dt * hoursPerSimSecond) % 24f;
            }

            if (AutoProgressSeason)
            {
                _seasonDays += dt / 180f;
                if (_seasonDays >= 1f)
                {
                    _seasonDays -= 1f;
                    Season = (SeasonType)(((int)Season + 1) % 4);
                    EmitCausal("SeasonSystem", "Vegetation & Climate", $"Season -> {Season}",
                        $"Seasonal cycle progressed into {Season}.", WorldRegionId.E_Meadow);
                }
            }
        }

        private void StepTemperature()
        {
            float baseSeasonal = Season switch
            {
                SeasonType.Spring => 13.5f,
                SeasonType.Summer => 23.5f,
                SeasonType.Autumn => 9.5f,
                SeasonType.Winter => -3.5f,
                _ => 14f
            };
            // Diurnal sine peak at 14:30, trough at 04:00
            float diurnalPhase = ((TimeOfDayHours - 4f) / 24f) * Mathf.PI * 2f;
            float diurnalSwing = Mathf.Sin(diurnalPhase - Mathf.PI * 0.5f) * 5.2f;
            float stormCool = -(RainIntensity * 2.5f + SnowIntensity * 4.5f + HailIntensity * 5.0f + WindStrength * 1.4f);

            AmbientTempC = baseSeasonal + diurnalSwing + stormCool + ManualTempOffsetC;
        }

        private void StepWeatherAndSnow(float dt)
        {
            if (_weatherTransitionActive)
            {
                float rate = dt * 0.45f;
                RainIntensity = Mathf.MoveTowards(RainIntensity, _targetRain, rate);
                SnowIntensity = Mathf.MoveTowards(SnowIntensity, _targetSnow, rate);
                HailIntensity = Mathf.MoveTowards(HailIntensity, _targetHail, rate);
                WindStrength = Mathf.MoveTowards(WindStrength, _targetWind, rate);
                CloudCoverage = Mathf.MoveTowards(CloudCoverage, _targetClouds, rate);
                FogDensity = Mathf.MoveTowards(FogDensity, _targetFog, rate);
                if (Mathf.Approximately(RainIntensity, _targetRain) && Mathf.Approximately(SnowIntensity, _targetSnow) &&
                    Mathf.Approximately(WindStrength, _targetWind) && Mathf.Approximately(FogDensity, _targetFog))
                    _weatherTransitionActive = false;
            }

            _gustPhase += dt * (1.2f + WindStrength * 2.2f);
            WindGustStrength = WindStrength * (0.35f + 0.65f * Mathf.PerlinNoise(_gustPhase, 3.17f));
            LightningFlash = Mathf.Max(0f, LightningFlash - dt * 3.8f);

            if (ActiveWeatherPreset == WeatherPreset.Thunderstorm && RainIntensity > 0.45f)
            {
                float chance = dt * 0.14f;
                if (Mathf.PerlinNoise(LegacyEngine.Clock.SimulationTimeElapsed * 1.7f, 19.3f) > 0.88f && LightningFlash < 0.05f && chance > 0f)
                {
                    // Occasional deterministic lightning
                    if (Mathf.FloorToInt(LegacyEngine.Clock.SimulationTimeElapsed * 0.25f) > LightningCount - 1)
                    {
                        TriggerLightning();
                    }
                }
            }

            // Rain turns into snow when freezing
            if (AmbientTempC <= 0.5f && RainIntensity > 0.05f && SnowIntensity < RainIntensity)
            {
                float shift = Mathf.Min(RainIntensity, dt * 0.25f);
                RainIntensity = Mathf.Max(0f, RainIntensity - shift);
                SnowIntensity = Mathf.Clamp01(SnowIntensity + shift);
            }

            if (SnowIntensity > 0.01f && AmbientTempC < 2.0f)
            {
                SnowAccumulation = Mathf.Clamp01(SnowAccumulation + SnowIntensity * dt * 0.045f);
            }
            else if (AmbientTempC > 1.5f && SnowAccumulation > 0f)
            {
                float meltRate = Mathf.Clamp((AmbientTempC - 1.5f) * 0.008f, 0f, 0.08f) * dt;
                float melted = Mathf.Min(SnowAccumulation, meltRate);
                SnowAccumulation -= melted;
                float meltWater = melted * 14f; // Snowpack equivalent water feeds Lake & Soil
                WaterBalance.TotalRainAndMeltInput += meltWater;
                LakeVolume += meltWater * 0.72f;
                RiverVolume += meltWater * 0.28f;
                SurfaceWetness = Mathf.Clamp01(SurfaceWetness + melted * 0.9f);
            }

            // Ice freezing / melting on still water surfaces
            if (AmbientTempC <= -0.5f)
            {
                float freezeRate = Mathf.Clamp((-AmbientTempC) * 0.012f, 0.005f, 0.08f) * dt;
                SurfaceIceCoverage = Mathf.Clamp01(SurfaceIceCoverage + freezeRate * (1f - RiverFlow * 0.35f));
                if (!_wasFrozen && SurfaceIceCoverage > 0.45f)
                {
                    _wasFrozen = true;
                    EmitCausal("Temperature", "Hydrology & Waterwheel", "Surface Ice Formed",
                        $"Sub-zero temperature ({AmbientTempC:0.0} C) froze lake margins and shallow water surfaces.",
                        WorldRegionId.B_HighlandLake);
                }
            }
            else if (AmbientTempC > 1.0f && SurfaceIceCoverage > 0f)
            {
                SurfaceIceCoverage = Mathf.Max(0f, SurfaceIceCoverage - (AmbientTempC - 0.5f) * 0.015f * dt);
                if (_wasFrozen && SurfaceIceCoverage < 0.15f) _wasFrozen = false;
            }
        }

        private void StepHydrologyConservingMass(float dt)
        {
            // Strict mass-conserving hydrological balance:
            // All inflow enters TotalRainAndMeltInput; every transfer moves between Lake, River, Flood, Soil, or leaves via Outflow.
            float effectivePrecip = RainIntensity + HailIntensity * 0.75f;
            float baseSpringIn = 0.55f; // Constant mountain spring inflow (balanced by valley outflow)
            float catchmentInput = (baseSpringIn + effectivePrecip * 12.5f) * dt;

            WaterBalance.TotalRainAndMeltInput += catchmentInput;

            // Split precipitation between mountain lake catchment (55%), valley soil infiltration (25%), river/basin (20%)
            float toLake = catchmentInput * 0.55f;
            float toSoil = catchmentInput * 0.25f;
            float toRiver = catchmentInput * 0.20f;

            LakeVolume += toLake;
            SoilAbsorbedVolume += toSoil;
            RiverVolume += toRiver;

            // Controllable Water Gate + natural spillway overflow
            float spillwayOverflow = Mathf.Max(0f, LakeVolume - LakeSpillThreshold) * 0.35f;
            // Taper discharge near the sill to prevent flashing on each spring refill.
            float head = Mathf.InverseLerp(20f, 34f, LakeVolume);
            float gateDischargeRate = WaterGateOpening * 6.5f * (0.4f + 0.6f * HighlandLakeLevel) * head;
            float freezeDamp = 1f - SurfaceIceCoverage * 0.65f;
            float actualLakeRelease = Mathf.Min(Mathf.Max(0f, LakeVolume - 15f), (gateDischargeRate + spillwayOverflow) * freezeDamp * dt);

            LakeVolume -= actualLakeRelease;
            RiverVolume += actualLakeRelease;

            TributaryFlow = Mathf.Clamp((0.18f + effectivePrecip * 0.85f) * (1f - SurfaceIceCoverage * 0.5f), 0.04f, 1.4f);
            WaterfallFlow = Mathf.Clamp(actualLakeRelease / Mathf.Max(0.0001f, dt) * 0.14f, 0.02f, 1.6f);

            // Channel drainage / obstruction -> FloodBasin spillover
            float obstructFactor = DrainageObstructed ? 0.25f : 1.0f;
            float floodInflowThreshold = RiverChannelCapacity * obstructFactor;
            if (RiverVolume > floodInflowThreshold)
            {
                float excess = (RiverVolume - floodInflowThreshold) * (DrainageObstructed ? 0.38f : 0.18f) * dt;
                float transfer = Mathf.Min(RiverVolume, excess);
                RiverVolume -= transfer;
                FloodBasinVolume += transfer;
            }
            else if (FloodBasinVolume > 0f && !DrainageObstructed)
            {
                // Drains back into River & Soil proportionally to flood head when clear
                float drainRate = Mathf.Max(2.2f, FloodBasinVolume * 0.16f);
                float drainBack = Mathf.Min(FloodBasinVolume, drainRate * dt);
                FloodBasinVolume -= drainBack;
                RiverVolume += drainBack * 0.72f;
                SoilAbsorbedVolume += drainBack * 0.28f;
            }

            // Downstream Valley Outflow exiting Region F south boundary
            float naturalOutRate = (0.55f + Mathf.Max(0f, RiverVolume - 20f) * 0.32f) * freezeDamp;
            float outflow = Mathf.Min(RiverVolume, naturalOutRate * dt);
            RiverVolume -= outflow;
            OutflowVolume += outflow;

            RiverFlow = Mathf.Clamp((RiverVolume / 42f) * freezeDamp, 0.05f, 1.6f);
            RoadFloodDepthMeters = Mathf.Clamp(FloodBasinVolume * 0.026f, 0f, 0.85f);

            if (!_wasRoadFlooded && RoadFloodDepthMeters >= 0.08f)
            {
                _wasRoadFlooded = true;
                EmitCausal("Hydrology", "Roads & Bridges", "Low Road Flooding",
                    DrainageObstructed
                        ? $"Obstructed culvert ({DrainageObstructionReason}) caused runoff backup ({RoadFloodDepthMeters:0.00} m) on Low Road."
                        : $"High discharge exceeded channel capacity, flooding Low Road ({RoadFloodDepthMeters:0.00} m).",
                    WorldRegionId.G_RoadsAndBridges);
            }
            else if (_wasRoadFlooded && RoadFloodDepthMeters < 0.03f)
            {
                _wasRoadFlooded = false;
                EmitCausal("Hydrology", "Roads & Bridges", "Road Flood Receded",
                    "Floodwaters drained off the low road depression.", WorldRegionId.G_RoadsAndBridges);
            }
        }

        private void StepSurfaceMaterials(float dt)
        {
            float precipWet = (RainIntensity * 0.32f + HailIntensity * 0.18f) * dt;
            float dryingRate = Mathf.Clamp(0.006f + Mathf.Max(0f, AmbientTempC) * 0.0018f + WindStrength * 0.015f, 0.003f, 0.06f) * (1f - CloudCoverage * 0.45f) * dt;

            if (precipWet > 0.0001f)
            {
                SurfaceWetness = Mathf.Clamp01(SurfaceWetness + precipWet);
                if (!_wasRaining && RainIntensity > 0.1f)
                {
                    _wasRaining = true;
                    EmitCausal("WeatherSystem", "Terrain & Fires", "Precipitation Started",
                        $"Rain ({RainIntensity:P0}) dampening valley surfaces and weakening exposed fires.",
                        WorldRegionId.F_RiverBasin);
                }
            }
            else
            {
                SurfaceWetness = Mathf.Max(0f, SurfaceWetness - dryingRate);
                if (_wasRaining && RainIntensity <= 0.02f) _wasRaining = false;
            }

            float targetMud = Mathf.Clamp01((SurfaceWetness - 0.32f) * 1.45f) * (1f - SnowAccumulation * 0.7f);
            SurfaceMud = Mathf.MoveTowards(SurfaceMud, targetMud, dt * 0.18f);

            float targetPuddles = Mathf.Clamp01((SurfaceWetness - 0.55f) * 2.1f + RoadFloodDepthMeters * 1.5f) * (1f - SurfaceIceCoverage * 0.8f);
            PuddleCoverage = Mathf.MoveTowards(PuddleCoverage, targetPuddles, dt * 0.22f);

            float targetDust = (SurfaceWetness < 0.15f && SnowAccumulation < 0.05f)
                ? Mathf.Clamp01((0.18f - SurfaceWetness) * 2.2f * (0.25f + WindStrength * 0.9f))
                : 0f;
            DustLevel = Mathf.MoveTowards(DustLevel, targetDust, dt * 0.2f);

            float targetAutumn = Season == SeasonType.Autumn ? 1f : (Season == SeasonType.Winter ? 0.25f : 0f);
            AutumnTint = Mathf.MoveTowards(AutumnTint, targetAutumn, dt * 0.35f);

            float targetLeaves = Season == SeasonType.Autumn ? Mathf.Clamp01(0.45f + WindStrength * 0.5f) : (Season == SeasonType.Spring ? 0.08f : 0f);
            LeafScatter = Mathf.MoveTowards(LeafScatter, targetLeaves, dt * 0.15f);
        }

        private void StepFireAndSpread(float dt)
        {
            CampfireSteamIntensity = Mathf.MoveTowards(CampfireSteamIntensity, 0f, dt * 0.18f);

            if (ExposedCampfireLit)
            {
                ExposedCampfireFuel = Mathf.Max(0f, ExposedCampfireFuel - dt * 0.0025f);
                if (ExposedCampfireFuel <= 0.001f)
                {
                    ExposedCampfireLit = false;
                    ExposedCampfireStrength = 0f;
                    AddBurnSpot("camp_exposed", new Vector3(WorldTopology.CampsiteCenter.x, WorldTopology.SampleHeight(WorldTopology.CampsiteCenter.x, WorldTopology.CampsiteCenter.y), WorldTopology.CampsiteCenter.y), 3.6f, 0.85f);
                    EmitCausal("FireSystem", "Campsite", "Campfire Fuel Depleted",
                        "Exposed campfire burned through all available fuel and died out.", WorldRegionId.K_Campsite);
                }
                else if (RainIntensity > 0.28f || HailIntensity > 0.25f)
                {
                    CampfireSteamIntensity = Mathf.Clamp01(RainIntensity * 1.15f);
                    ExposedCampfireStrength -= (RainIntensity * 0.45f + HailIntensity * 0.5f) * dt;
                    if (ExposedCampfireStrength <= 0.05f)
                    {
                        ExposedCampfireLit = false;
                        ExposedCampfireStrength = 0f;
                        CampfireSteamIntensity = 0.95f;
                        AddBurnSpot("camp_exposed", new Vector3(WorldTopology.CampsiteCenter.x, WorldTopology.SampleHeight(WorldTopology.CampsiteCenter.x, WorldTopology.CampsiteCenter.y), WorldTopology.CampsiteCenter.y), 3.6f, 0.85f);
                        EmitCausal("WeatherSystem", "Fire & Terrain", "Exposed Campfire Extinguished",
                            "Rainfall extinguished the exposed campsite fire, generating steam and leaving damp charred soil.",
                            WorldRegionId.K_Campsite);
                    }
                }
                else
                {
                    ExposedCampfireStrength = Mathf.MoveTowards(ExposedCampfireStrength, 0.92f, dt * 0.15f);
                }
            }

            if (ShelteredHearthLit)
            {
                // Sheltered Gazebo hearth stays protected from rain!
                ShelteredHearthStrength = Mathf.MoveTowards(ShelteredHearthStrength, 0.95f, dt * 0.12f);
            }

            if (NearbyBrushFireLit)
            {
                float suppress = RainIntensity * 0.55f + SurfaceWetness * 0.12f;
                NearbyBrushFireStrength -= (suppress - 0.04f) * dt;
                if (NearbyBrushFireStrength <= 0.05f)
                {
                    NearbyBrushFireLit = false;
                    NearbyBrushFireStrength = 0f;
                    EmitCausal("FireSystem", "Terrain", "Brush Fire Extinguished",
                        "Moisture suppressed the brush fire, leaving a persistent burned patch.",
                        WorldRegionId.K_Campsite);
                }
            }
            else if (ExposedCampfireLit && WindStrength > 0.68f && SurfaceWetness < 0.22f && RainIntensity < 0.05f)
            {
                // Strong dry wind spreads embers to adjacent dry firewood once
                // Require sustained hot dry wind
                if (ExposedCampfireStrength > 0.8f && BurnSpots.Count < 3)
                {
                    ExtinguishOrSpreadBrush(true);
                }
            }
        }

        private void StepMechanicalAndStructures(float dt)
        {
            float effectiveWind = WindStrength + WindGustStrength * 0.45f;
            float targetWindmill = WindmillObstructed ? 0f : Mathf.Clamp(effectiveWind * 36f, 0f, 44f);
            WindmillRpm = Mathf.MoveTowards(WindmillRpm, targetWindmill, dt * 14f);

            float effectiveFlow = RiverFlow * (1f - SurfaceIceCoverage * 0.72f);
            float targetWaterwheel = WaterwheelObstructed ? 0f : Mathf.Clamp(effectiveFlow * 28f, 0f, 38f);
            WaterwheelRpm = Mathf.MoveTowards(WaterwheelRpm, targetWaterwheel, dt * 12f);

            ShutterSwayAngle = Mathf.Sin(LegacyEngine.Clock.SimulationTimeElapsed * (2.5f + WindStrength * 6f)) * (WindStrength * 22f + WindGustStrength * 14f);

            bool isNightOrTwilight = TimeOfDayHours >= 18.2f || TimeOfDayHours <= 6.2f;
            VillageLightsOn = !PowerOutageActive && (isNightOrTwilight || CelebrationLightsActive || FestivalActive || FogDensity > 0.55f);
            FirefliesActive = isNightOrTwilight && RainIntensity < 0.35f && AmbientTempC > 4f;
        }

        private void StepSpecialEvents(float dt)
        {
            if (FireworksActive)
            {
                FireworksTimer -= dt;
                if (FireworksTimer <= 0f) FireworksActive = false;
            }
            if (LanternsActive)
            {
                LanternsTimer -= dt;
                if (LanternsTimer <= 0f) LanternsActive = false;
            }
            if (BellTimer > 0f)
            {
                BellTimer = Mathf.Max(0f, BellTimer - dt);
            }

            // Natural rainbow condition: sunlight + light/moderate rain + low fog
            bool sunAboveHorizon = TimeOfDayHours >= 7.0f && TimeOfDayHours <= 17.5f;
            bool naturalRainbow = sunAboveHorizon && RainIntensity >= 0.08f && RainIntensity <= 0.65f && FogDensity < 0.6f;
            if (naturalRainbow && !RainbowActive)
            {
                RainbowActive = true;
                EmitCausal("Weather & Sun", "Atmosphere", "Natural Rainbow Formed",
                    "Sunlight refracting through active valley rainfall produced a rainbow arc.",
                    WorldRegionId.C_WaterfallAndStreams);
            }
        }

        private void UpdateDerivedStates(float dt)
        {
            StepTemperature();
            StepMechanicalAndStructures(dt);
        }

        private void SyncWaterBalanceLedger()
        {
            WaterBalance.LakeStorageVolume = LakeVolume;
            WaterBalance.RiverStorageVolume = RiverVolume;
            WaterBalance.FloodBasinVolume = FloodBasinVolume;
            WaterBalance.SoilAbsorbedVolume = SoilAbsorbedVolume;
            WaterBalance.OutflowVolume = OutflowVolume;
            float totalIn = WaterBalance.InitialTotalVolume + WaterBalance.TotalRainAndMeltInput;
            float totalAccounted = LakeVolume + RiverVolume + FloodBasinVolume + SoilAbsorbedVolume + OutflowVolume;
            WaterBalance.ResidualError = totalIn - totalAccounted;
        }

        // ==================== WORLD MUTATION METHODS (CALLED VIA CAPABILITY ACTIONS) ====================

        public void ApplyWeatherPreset(WeatherPreset preset, bool gradual = false)
        {
            ActiveWeatherPreset = preset;
            float r = 0f, sn = 0f, ha = 0f, wi = 0.18f, cl = 0.14f, fg = 0.06f;
            switch (preset)
            {
                case WeatherPreset.Clear:
                    r = 0f; sn = 0f; ha = 0f; wi = 0.18f; cl = 0.14f; fg = 0.06f;
                    break;
                case WeatherPreset.Overcast:
                    r = 0f; sn = 0f; ha = 0f; wi = 0.30f; cl = 0.72f; fg = 0.18f;
                    break;
                case WeatherPreset.LightRain:
                    r = 0.35f; sn = 0f; ha = 0f; wi = 0.35f; cl = 0.68f; fg = 0.22f;
                    break;
                case WeatherPreset.HeavyRain:
                    r = 0.85f; sn = 0f; ha = 0f; wi = 0.58f; cl = 0.90f; fg = 0.36f;
                    break;
                case WeatherPreset.Thunderstorm:
                    r = 0.95f; sn = 0f; ha = 0f; wi = 0.86f; cl = 0.98f; fg = 0.44f;
                    TriggerLightning();
                    break;
                case WeatherPreset.Snowfall:
                    r = 0f; sn = 0.82f; ha = 0f; wi = 0.42f; cl = 0.85f; fg = 0.32f;
                    if (AmbientTempC > 0f) ManualTempOffsetC -= (AmbientTempC + 2.5f);
                    break;
                case WeatherPreset.Hailstorm:
                    r = 0.30f; sn = 0f; ha = 0.85f; wi = 0.74f; cl = 0.94f; fg = 0.38f;
                    break;
                case WeatherPreset.DenseFog:
                    r = 0f; sn = 0f; ha = 0f; wi = 0.10f; cl = 0.65f; fg = 0.88f;
                    break;
                case WeatherPreset.Windy:
                    r = 0f; sn = 0f; ha = 0f; wi = 0.92f; cl = 0.42f; fg = 0.12f;
                    break;
            }
            if (gradual)
            {
                _targetRain = r; _targetSnow = sn; _targetHail = ha; _targetWind = wi; _targetClouds = cl; _targetFog = fg;
                _weatherTransitionActive = true;
            }
            else
            {
                _weatherTransitionActive = false;
                RainIntensity = r; SnowIntensity = sn; HailIntensity = ha; WindStrength = wi; CloudCoverage = cl; FogDensity = fg;
            }
            StepTemperature();
            EmitCausal("WeatherSystem", "Valley Environment", $"Weather -> {preset}",
                $"Weather preset {(gradual ? "transitioning" : "changed")} to {preset} (Rain {r:P0}, Snow {sn:P0}, Wind {wi:P0}).",
                WorldRegionId.F_RiverBasin);
        }

        public void SetWeatherChannels(float rain, float snow, float hail, float wind, float windDirDeg, float fog, float clouds)
        {
            _weatherTransitionActive = false;
            RainIntensity = Mathf.Clamp01(rain);
            SnowIntensity = Mathf.Clamp01(snow);
            HailIntensity = Mathf.Clamp01(hail);
            WindStrength = Mathf.Clamp01(wind);
            WindDirectionDeg = Mathf.Repeat(windDirDeg, 360f);
            FogDensity = Mathf.Clamp01(fog);
            CloudCoverage = Mathf.Clamp01(clouds);
        }

        public void TriggerLightning()
        {
            LightningFlash = 1f;
            LightningCount++;
            LegacyEngine.TriggerThunder();
            EmitCausal("WeatherSystem", "Sky & Wildlife", "Lightning & Thunder",
                $"Lightning strike #{LightningCount} illuminated the valley and startled wildlife.",
                WorldRegionId.A_MountainRange);
        }

        public void SetTimeOfDay(float hours)
        {
            TimeOfDayHours = Mathf.Repeat(hours, 24f);
            StepTemperature();
            StepMechanicalAndStructures(0.016f);
        }

        public void SetTimeOfDayPreset(TimeOfDayPreset preset)
        {
            float h = preset switch
            {
                TimeOfDayPreset.Dawn => 5.5f,
                TimeOfDayPreset.Sunrise => 6.8f,
                TimeOfDayPreset.Midday => 12.5f,
                TimeOfDayPreset.Evening => 16.8f,
                TimeOfDayPreset.Sunset => 17.65f,
                TimeOfDayPreset.Twilight => 18.6f,
                TimeOfDayPreset.Midnight => 23.5f,
                _ => 12f
            };
            SetTimeOfDay(h);
            EmitCausal("DayNightSystem", "Lighting & Wildlife", $"Time -> {preset}",
                $"Time of day moved to {preset} ({h:00}:00).", WorldRegionId.J_RuralSettlement);
        }

        public void SetSeason(SeasonType season)
        {
            Season = season;
            ManualTempOffsetC = 0f;
            StepTemperature();
            EmitCausal("SeasonSystem", "Climate & Vegetation", $"Season -> {season}",
                $"Season changed to {season}; baseline ambient temperature is {AmbientTempC:0.0} C.",
                WorldRegionId.E_Meadow);
        }

        public void SetTemperatureOffset(float deltaC) => ManualTempOffsetC = Mathf.Clamp(deltaC, -25f, 25f);
        public void SetWaterGateOpening(float opening)
        {
            WaterGateOpening = Mathf.Clamp01(opening);
            EmitCausal("WaterControl", "Waterfall & River", $"Water Gate {WaterGateOpening:P0}",
                $"Highland Lake sluice gate set to {WaterGateOpening:P0} open.", WorldRegionId.I_WatermillAndGate);
        }

        public void SetDrainageObstruction(bool obstructed, string reason)
        {
            DrainageObstructed = obstructed;
            DrainageObstructionReason = obstructed ? (string.IsNullOrEmpty(reason) ? "Manual blockage" : reason) : string.Empty;
            LegacyEngine.SetChannelObstruction(obstructed, ObstructionCause.Manual, DrainageObstructionReason);
            EmitCausal("Hydrology", "Low Road", obstructed ? "Drainage Obstructed" : "Drainage Cleared",
                obstructed ? $"Drainage blocked ({DrainageObstructionReason}); runoff will back up on Low Road." : "Drainage culvert cleared; excess water draining.",
                WorldRegionId.G_RoadsAndBridges);
        }

        public bool SetExposedCampfire(bool lit)
        {
            if (lit && ExposedCampfireFuel <= 0.001f)
            {
                ExposedCampfireLit = false;
                ExposedCampfireStrength = 0f;
                return false;
            }
            ExposedCampfireLit = lit;
            ExposedCampfireStrength = lit ? 0.9f : 0f;
            EmitCausal("FireSystem", "Campsite", lit ? "Campfire Lit" : "Campfire Extinguished",
                lit ? "Exposed campsite stone fire pit ignited." : "Exposed campsite fire extinguished.", WorldRegionId.K_Campsite);
            return true;
        }

        public void SetExposedCampfireFuel(float fuel01)
        {
            ExposedCampfireFuel = Mathf.Clamp01(fuel01);
            if (ExposedCampfireFuel <= 0.001f)
            {
                ExposedCampfireLit = false;
                ExposedCampfireStrength = 0f;
            }
        }

        public void SetShelteredHearth(bool lit)
        {
            ShelteredHearthLit = lit;
            ShelteredHearthStrength = lit ? 0.92f : 0f;
        }

        public void ExtinguishOrSpreadBrush(bool lit)
        {
            NearbyBrushFireLit = lit;
            NearbyBrushFireStrength = lit ? 0.85f : 0f;
            if (lit)
            {
                VegetationScorchedNearCamp = true;
                AddBurnSpot("brush_fire", new Vector3(WorldTopology.CampsiteCenter.x + 8f, WorldTopology.SampleHeight(WorldTopology.CampsiteCenter.x + 8f, WorldTopology.CampsiteCenter.y - 4f), WorldTopology.CampsiteCenter.y - 4f), 4.2f, 0.9f);
                EmitCausal("FireSystem", "Campsite & Forest", "Adjacent Fire Spread",
                    "Dry wind carried embers from the campfire to adjacent firewood, scorching nearby shrubs.", WorldRegionId.K_Campsite);
            }
        }

        public void AddBurnSpot(string id, Vector3 pos, float radius, float intensity)
        {
            for (int i = 0; i < BurnSpots.Count; i++)
            {
                if (BurnSpots[i].Id == id)
                {
                    BurnSpots[i].Position = pos;
                    BurnSpots[i].Radius = radius;
                    BurnSpots[i].Intensity = intensity;
                    return;
                }
            }
            if (BurnSpots.Count >= 4) BurnSpots.RemoveAt(0);
            BurnSpots.Add(new BurnSpotRecord { Id = id, Position = pos, Radius = radius, Intensity = intensity });
        }

        public void RecordTreeFall()
        {
            FallenTreesCount++;
            EmitCausal("PhysicalEvents", "Forest & Roads", "Tree Toppled",
                $"Fallen timber #{FallenTreesCount} landed in the valley and persists as physical debris.",
                WorldRegionId.D_Forest);
        }

        public void RecordBranchBreak()
        {
            BrokenBranchesCount++;
            EmitCausal("PhysicalEvents", "Vegetation", "Branch Snapped",
                $"Storm/physics snapped branch #{BrokenBranchesCount}.", WorldRegionId.D_Forest);
        }

        public void RecordRockfall(bool blocksDrainage)
        {
            RockfallsTriggered++;
            if (blocksDrainage) SetDrainageObstruction(true, "Mountain rockfall debris");
            EmitCausal("PhysicalEvents", blocksDrainage ? "Drainage & Wildlife" : "Mountain Cliffs", "Rockfall Triggered",
                blocksDrainage
                    ? $"Rockfall #{RockfallsTriggered} tumbled down cliffs and partially obstructed drainage!"
                    : $"Rockfall #{RockfallsTriggered} cascaded down the mountain ridge, startling wildlife.",
                WorldRegionId.A_MountainRange);
        }

        public void SetMechanicalObstruction(bool windmillObstructed, bool waterwheelObstructed)
        {
            WindmillObstructed = windmillObstructed;
            WaterwheelObstructed = waterwheelObstructed;
        }

        public void SetDoorsOpen(bool open) => DoorsOpen = open;

        public void TriggerSpecialEvent(SpecialEventType evt, bool enabled, float durationSeconds = 24f)
        {
            switch (evt)
            {
                case SpecialEventType.Fireworks:
                    FireworksActive = enabled;
                    FireworksTimer = enabled ? durationSeconds : 0f;
                    break;
                case SpecialEventType.LanternRelease:
                    LanternsActive = enabled;
                    LanternsTimer = enabled ? durationSeconds : 0f;
                    break;
                case SpecialEventType.CelebrationLighting:
                    CelebrationLightsActive = enabled;
                    break;
                case SpecialEventType.FestivalAtmosphere:
                    FestivalActive = enabled;
                    if (enabled) CelebrationLightsActive = true;
                    break;
                case SpecialEventType.MeteorShower:
                    MeteorShowerActive = enabled;
                    break;
                case SpecialEventType.AuroraSky:
                    AuroraActive = enabled;
                    break;
                case SpecialEventType.BellEvent:
                    if (enabled) BellTimer = 5.5f; else BellTimer = 0f;
                    break;
                case SpecialEventType.Rainbow:
                    RainbowActive = enabled;
                    break;
                case SpecialEventType.LightingOutage:
                    PowerOutageActive = enabled;
                    break;
            }
            StepMechanicalAndStructures(0.016f);
            EmitCausal("SpecialEvents", "Celebration & Valley", $"{evt} {(enabled ? "Triggered" : "Stopped")}",
                $"Special event {evt} {(enabled ? "activated" : "deactivated")}.", WorldRegionId.L_CelebrationArea);
        }

        public void EmitCausal(string sourceSystem, string targetSystem, string title, string explanation, WorldRegionId region)
        {
            var rec = new WorldCausalRecord
            {
                SequenceId = _causalSeq++,
                SimulationTime = LegacyEngine.Clock.SimulationTimeElapsed,
                SourceSystem = sourceSystem,
                TargetSystem = targetSystem,
                Title = title,
                CausalExplanation = explanation,
                Region = region
            };
            CausalTimeline.Add(rec);
            if (CausalTimeline.Count > 120) CausalTimeline.RemoveAt(0);
            OnCausalEventEmitted?.Invoke(rec);
        }

        public WorldEngineSnapshot CaptureSnapshot()
        {
            int activeFires = (ExposedCampfireLit ? 1 : 0) + (ShelteredHearthLit ? 1 : 0) + (VillageHearthLit ? 1 : 0) + (BlacksmithForgeLit ? 1 : 0) + (NearbyBrushFireLit ? 1 : 0);
            int exposedFires = (ExposedCampfireLit ? 1 : 0) + (NearbyBrushFireLit ? 1 : 0);
            int shelteredFires = (ShelteredHearthLit ? 1 : 0) + (VillageHearthLit ? 1 : 0) + (BlacksmithForgeLit ? 1 : 0);

            return new WorldEngineSnapshot
            {
                SimulationTime = LegacyEngine.Clock.SimulationTimeElapsed,
                TimeScale = LegacyEngine.Clock.TimeScale,
                IsPaused = LegacyEngine.Clock.IsPaused,

                TimeOfDayHours = TimeOfDayHours,
                AutoProgressTimeOfDay = AutoProgressTimeOfDay,
                Season = Season,
                AutoProgressSeason = AutoProgressSeason,
                AmbientTempC = AmbientTempC,

                ActiveWeatherPreset = ActiveWeatherPreset,
                RainIntensity = RainIntensity,
                SnowIntensity = SnowIntensity,
                HailIntensity = HailIntensity,
                WindStrength = WindStrength,
                WindDirectionDeg = WindDirectionDeg,
                WindGustStrength = WindGustStrength,
                CloudCoverage = CloudCoverage,
                FogDensity = FogDensity,
                DustLevel = DustLevel,
                LightningCount = LightningCount,

                WaterGateOpening = WaterGateOpening,
                HighlandLakeLevel = HighlandLakeLevel,
                WaterfallFlow = WaterfallFlow,
                RiverFlow = RiverFlow,
                TributaryFlow = TributaryFlow,
                RoadFloodDepthMeters = RoadFloodDepthMeters,
                SurfaceIceCoverage = SurfaceIceCoverage,
                DrainageObstructed = DrainageObstructed,
                DrainageObstructionReason = DrainageObstructionReason,
                WaterBalance = WaterBalance,

                SurfaceWetness = SurfaceWetness,
                SurfaceMud = SurfaceMud,
                PuddleCoverage = PuddleCoverage,
                SnowAccumulation = SnowAccumulation,
                LeafScatter = LeafScatter,
                AutumnTint = AutumnTint,

                ActiveFiresCount = activeFires,
                ExposedFiresCount = exposedFires,
                ShelteredFiresCount = shelteredFires,
                BurnedSpotsCount = BurnSpots.Count,
                FallenTreesCount = FallenTreesCount,
                BrokenBranchesCount = BrokenBranchesCount,
                RockfallsTriggered = RockfallsTriggered,

                WindmillRpm = WindmillRpm,
                WindmillObstructed = WindmillObstructed,
                WaterwheelRpm = WaterwheelRpm,
                WaterwheelObstructed = WaterwheelObstructed,
                VillageLightsOn = VillageLightsOn,
                PowerOutageActive = PowerOutageActive,
                ShutterSwayAngle = ShutterSwayAngle,
                DoorsOpen = DoorsOpen,
                ActiveChimneysCount = (VillageHearthLit ? 1 : 0) + (BlacksmithForgeLit ? 1 : 0),
                FloatingDebrisCount = FloatingDebrisCount,

                WildlifeTotalCount = WildlifeTotalCount,
                WildlifeFleeingCount = WildlifeFleeingCount,
                WildlifeShelteredCount = WildlifeShelteredCount,
                FirefliesActive = FirefliesActive,

                MusicPlaying = MusicPlaying,
                ActiveTrackName = ActiveTrackName,
                MusicProfile = MusicProfile,
                MusicReactionIntensity = MusicReactionIntensity,
                MusicEnergy = MusicEnergy,
                MusicBass = MusicBass,
                MusicMid = MusicMid,
                MusicHigh = MusicHigh,
                BeatDetected = BeatDetected,

                CameraMode = CameraMode,
                FocusedRegion = FocusedRegion,
                SelectedObjectId = SelectedObjectId,
                PresentationMode = PresentationMode,
                AutoEventFramingEnabled = AutoEventFramingEnabled,
                QualityPreset = QualityPreset,
                FireworksActive = FireworksActive,
                LanternsActive = LanternsActive,
                CelebrationLightsActive = CelebrationLightsActive,
                FestivalActive = FestivalActive,
                MeteorShowerActive = MeteorShowerActive,
                AuroraActive = AuroraActive,
                RainbowActive = RainbowActive,
                BellRinging = BellRinging
            };
        }
    }
}
