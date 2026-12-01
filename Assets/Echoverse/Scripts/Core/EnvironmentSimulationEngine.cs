using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.Core
{
    /// <summary>
    /// Deterministic, frame-rate-independent hydrological and environmental simulation engine.
    /// Completely decoupled from MonoBehaviour, rendering shaders, UI, and AI reasoning.
    /// </summary>
    public sealed class EnvironmentSimulationEngine
    {
        private readonly EchoverseSimulationConfig _config;
        private readonly ZoneState[] _zones = new ZoneState[ZoneMetadata.ZoneCount];
        private readonly List<SimulationEvent> _events = new List<SimulationEvent>();

        private WeatherState _weather;
        private int _nextEventSeq = 1;

        // Hysteresis flags for honest, non-spammy causal event detection
        private bool _wasRaining;
        private readonly bool[] _wasSaturated = new bool[ZoneMetadata.ZoneCount];
        private bool _wasHighRunoff;
        private bool _wasDrainageExceeded;
        private bool _wasRoadFlooded;
        private bool _wasRiverHigh;
        private bool _wasDraining;
        private bool _wasDrying;
        private bool _loggedMoistureIncrease;
        private float _sustainedDebrisTimer;
        private string _latestCausalSummary = "All five environmental zones are dry and in baseline equilibrium.";

        public SimulationClock Clock { get; }
        public SimulationMode Mode { get; set; } = SimulationMode.Sandbox;
        public WeatherState Weather => _weather;
        public IReadOnlyList<SimulationEvent> Events => _events;
        public string LatestCausalSummary => _latestCausalSummary;

        public event Action<SimulationEvent> OnEventEmitted;
        public event Action OnStateUpdated;

        public EnvironmentSimulationEngine(EchoverseSimulationConfig config = null)
        {
            _config = config != null ? config : EchoverseSimulationConfig.CreateRuntimeDefault();
            _config.EnsureDefaults();
            Clock = new SimulationClock(_config.fixedSimStepSeconds);
            ResetWorld(emitEvent: false);
        }

        public ZoneState GetZone(ZoneId id) => _zones[(int)id];

        public void CopyZones(ZoneState[] target)
        {
            Array.Copy(_zones, target, ZoneMetadata.ZoneCount);
        }

        public SimulationSnapshot CaptureSnapshot()
        {
            var zonesCopy = new ZoneState[ZoneMetadata.ZoneCount];
            Array.Copy(_zones, zonesCopy, ZoneMetadata.ZoneCount);

            return new SimulationSnapshot
            {
                Mode = Mode,
                SimulationTime = Clock.SimulationTimeElapsed,
                RealTime = Clock.RealTimeElapsed,
                TimeScale = Clock.TimeScale,
                IsPaused = Clock.IsPaused,
                Weather = _weather,
                Zones = zonesCopy,
                LatestCausalSummary = _latestCausalSummary
            };
        }

        public void ResetWorld(bool emitEvent = true)
        {
            Clock.Reset();
            _weather = new WeatherState
            {
                RainIntensity = 0f,
                WindIntensity = 0.08f,
                CloudCoverage = 0.12f,
                ThunderFlash = 0f,
                ThunderCount = 0
            };

            for (int i = 0; i < ZoneMetadata.ZoneCount; i++)
            {
                var p = _config.zones[i];
                bool isRiver = p.Id == ZoneId.Z05_River;
                _zones[i] = new ZoneState
                {
                    Id = p.Id,
                    Elevation = p.ElevationMeters,
                    SoilMoisture = isRiver ? 0.85f : 0.08f,
                    SoilSaturation = isRiver ? 1.0f : 0.08f / p.SaturationThreshold,
                    SurfaceWater = isRiver ? _config.riverBaseSurfaceWater : 0f,
                    Runoff = 0f,
                    IncomingFlow = isRiver ? _config.riverBaseSpringInflow : 0f,
                    BaseDrainageCapacity = p.BaseDrainageCapacity,
                    DrainageCapacity = p.BaseDrainageCapacity,
                    WaterLevel = isRiver ? _config.riverBaseLevelMeters : 0f,
                    Wetness = isRiver ? 0.85f : 0.03f,
                    MudIntensity = 0f,
                    WaterCoverage = isRiver ? 0.70f : 0f,
                    Obstructed = false,
                    ObstructionCause = ObstructionCause.None
                };
                _wasSaturated[i] = isRiver;
            }

            _wasRaining = false;
            _wasHighRunoff = false;
            _wasDrainageExceeded = false;
            _wasRoadFlooded = false;
            _wasRiverHigh = false;
            _wasDraining = false;
            _wasDrying = false;
            _loggedMoistureIncrease = false;
            _sustainedDebrisTimer = 0f;
            _events.Clear();
            _nextEventSeq = 1;
            _latestCausalSummary = "Environment reset to dry baseline: low soil moisture, clear drainage channel, and calm river outflow.";

            if (emitEvent)
            {
                EmitEvent(
                    SimulationEventType.SimulationReset,
                    null,
                    "Environment reset",
                    _latestCausalSummary,
                    isMajor: true);
            }

            OnStateUpdated?.Invoke();
        }

        public void SetRainIntensity(float intensity, string reason = null)
        {
            float next = Mathf.Clamp01(intensity);
            float prev = _weather.RainIntensity;
            if (Mathf.Approximately(prev, next)) return;

            _weather.RainIntensity = next;
            if (next > 0.02f && _weather.CloudCoverage < next * 0.65f)
            {
                _weather.CloudCoverage = Mathf.Clamp01(Mathf.Max(_weather.CloudCoverage, 0.35f + next * 0.55f));
            }

            if (prev <= 0.02f && next > 0.02f)
            {
                _wasRaining = true;
                _loggedMoistureIncrease = false;
                EmitEvent(
                    SimulationEventType.RainStarted,
                    null,
                    $"Rain started ({Mathf.RoundToInt(next * 100f)}%)",
                    reason ?? $"Rainfall started at {Mathf.RoundToInt(next * 100f)}% intensity, beginning soil moisture infiltration across upstream zones.",
                    isMajor: true);
            }
            else if (prev > 0.02f && next <= 0.02f)
            {
                _weather.RainIntensity = 0f;
                _wasRaining = false;
                EmitEvent(
                    SimulationEventType.RainStopped,
                    null,
                    "Rain stopped",
                    reason ?? "Rainfall ceased; surface water will continue draining downslope while soil moisture dries gradually.",
                    isMajor: true);
            }
            else if (Mathf.Abs(next - prev) >= 0.08f)
            {
                string dir = next > prev ? "increased" : "decreased";
                EmitEvent(
                    SimulationEventType.RainIntensityChanged,
                    null,
                    $"Rain {dir} to {Mathf.RoundToInt(next * 100f)}%",
                    reason ?? $"Rainfall intensity {dir} from {Mathf.RoundToInt(prev * 100f)}% to {Mathf.RoundToInt(next * 100f)}%.",
                    isMajor: false);
            }

            OnStateUpdated?.Invoke();
        }

        public void SetWindIntensity(float intensity, string reason = null)
        {
            float next = Mathf.Clamp01(intensity);
            float prev = _weather.WindIntensity;
            if (Mathf.Approximately(prev, next)) return;

            _weather.WindIntensity = next;
            if (Mathf.Abs(next - prev) >= 0.12f)
            {
                EmitEvent(
                    SimulationEventType.WindChanged,
                    null,
                    $"Wind set to {Mathf.RoundToInt(next * 100f)}%",
                    reason ?? $"Wind intensity changed to {Mathf.RoundToInt(next * 100f)}%, affecting rain slant, evaporation rate, and debris mobilization risk.",
                    isMajor: false);
            }

            OnStateUpdated?.Invoke();
        }

        public void SetCloudCoverage(float coverage, string reason = null)
        {
            float next = Mathf.Clamp01(coverage);
            float prev = _weather.CloudCoverage;
            if (Mathf.Approximately(prev, next)) return;

            _weather.CloudCoverage = next;
            if (Mathf.Abs(next - prev) >= 0.15f)
            {
                EmitEvent(
                    SimulationEventType.CloudCoverageChanged,
                    null,
                    $"Cloud cover {Mathf.RoundToInt(next * 100f)}%",
                    reason ?? $"Cloud coverage shifted from {Mathf.RoundToInt(prev * 100f)}% to {Mathf.RoundToInt(next * 100f)}%, modulating sunlight and evaporation.",
                    isMajor: false);
            }

            OnStateUpdated?.Invoke();
        }

        public void TriggerThunder(string reason = null)
        {
            _weather.ThunderFlash = 1.0f;
            _weather.ThunderCount++;
            if (_weather.CloudCoverage < 0.55f)
            {
                _weather.CloudCoverage = 0.65f;
            }

            EmitEvent(
                SimulationEventType.ThunderTriggered,
                null,
                "Thunderstorm discharge",
                reason ?? "Convective storm discharge triggered thunder and atmospheric light flash.",
                isMajor: true);

            OnStateUpdated?.Invoke();
        }

        public void SetChannelObstruction(bool obstructed, ObstructionCause cause = ObstructionCause.Manual, string reason = null)
        {
            ref var z04 = ref _zones[(int)ZoneId.Z04_DrainageChannel];
            if (z04.Obstructed == obstructed) return;

            if (obstructed && cause == ObstructionCause.None)
            {
                cause = ObstructionCause.Manual;
            }

            z04.Obstructed = obstructed;
            z04.ObstructionCause = obstructed ? cause : ObstructionCause.None;
            z04.DrainageCapacity = obstructed
                ? z04.BaseDrainageCapacity * _config.obstructedChannelFactor
                : z04.BaseDrainageCapacity;

            if (obstructed)
            {
                string causeText = cause switch
                {
                    ObstructionCause.WindAndRunoff => "Sustained strong wind and saturated hillslope runoff carried forest debris into the drainage culvert.",
                    ObstructionCause.DebrisImpact => "Debris impact blocked the drainage channel culvert.",
                    _ => "Drainage channel culvert was manually obstructed."
                };

                EmitEvent(
                    SimulationEventType.ChannelObstructionOccurred,
                    ZoneId.Z04_DrainageChannel,
                    "Drainage channel obstructed",
                    reason ?? $"{causeText} Effective drainage capacity dropped to {Mathf.RoundToInt(_config.obstructedChannelFactor * 100f)}%.",
                    isMajor: true);
            }
            else
            {
                _sustainedDebrisTimer = 0f;
                EmitEvent(
                    SimulationEventType.ChannelObstructionCleared,
                    ZoneId.Z04_DrainageChannel,
                    "Drainage channel cleared",
                    reason ?? "Culvert debris cleared; drainage channel restored to full discharge capacity.",
                    isMajor: true);
            }

            OnStateUpdated?.Invoke();
        }

        public void RecordExternalObservation(SimulationEventType eventType, ZoneId? zone, string title, string explanation, bool isMajor = false)
        {
            EmitEvent(eventType, zone, title, explanation, isMajor);
            OnStateUpdated?.Invoke();
        }

        /// <summary>
        /// Advances simulation using fixed deterministic substeps via SimulationClock.
        /// </summary>
        public int AdvanceRealTime(float realDeltaTime)
        {
            int steps = Clock.AccumulateFixedSteps(realDeltaTime);
            if (steps <= 0) return 0;

            float dt = Clock.FixedSimStepSeconds;
            for (int i = 0; i < steps; i++)
            {
                StepSimulation(dt);
            }

            OnStateUpdated?.Invoke();
            return steps;
        }

        /// <summary>
        /// Executes a single deterministic simulation step of duration simDt seconds.
        /// </summary>
        public void StepSimulation(float simDt)
        {
            if (simDt <= 0f) return;

            if (_weather.ThunderFlash > 0f)
            {
                _weather.ThunderFlash = Mathf.Max(0f, _weather.ThunderFlash - simDt * 2.4f);
            }

            float evapMultiplier = (1f - _weather.CloudCoverage * 0.65f) * (1f + _weather.WindIntensity * 0.45f);
            float rain = _weather.RainIntensity;

            // 1. Rainfall infiltration, moisture uptake, and drying per zone
            for (int i = 0; i < ZoneMetadata.ZoneCount; i++)
            {
                var cfg = _config.zones[i];
                ref var z = ref _zones[i];
                z.IncomingFlow = 0f;
                z.Runoff = 0f;

                float rainInput = rain * cfg.RainCatchmentRate * simDt;
                float satRatio = Mathf.Clamp01(z.SoilMoisture / cfg.SaturationThreshold);
                float infilFraction = Mathf.Lerp(0.90f, 0.08f, satRatio * satRatio);

                float pondInfil = 0f;
                if (z.SurfaceWater > 0f && satRatio < 0.99f && i != (int)ZoneId.Z05_River)
                {
                    pondInfil = Mathf.Min(z.SurfaceWater, cfg.InfiltrationRate * (1f - satRatio) * 0.65f * simDt);
                    z.SurfaceWater -= pondInfil;
                }

                float moistureGain = (rainInput * infilFraction) + pondInfil;
                z.SoilMoisture = Mathf.Clamp01(z.SoilMoisture + moistureGain);
                z.SurfaceWater += rainInput * (1f - infilFraction);

                // Gradual drying when rain stops and surface is not flooded
                if (i != (int)ZoneId.Z05_River)
                {
                    if (rain <= 0.02f && z.SurfaceWater < 0.045f)
                    {
                        float dryLoss = cfg.DryingRate * evapMultiplier * simDt;
                        z.SoilMoisture = Mathf.Max(0.05f, z.SoilMoisture - dryLoss);
                    }
                    else if (rain <= 0.02f)
                    {
                        // Deep percolation slowly bleeds even under cloud
                        z.SoilMoisture = Mathf.Max(0.05f, z.SoilMoisture - cfg.DryingRate * 0.18f * simDt);
                    }
                }
                else
                {
                    z.SoilMoisture = 0.90f;
                }

                z.SoilSaturation = Mathf.Clamp01(z.SoilMoisture / cfg.SaturationThreshold);
            }

            // 2. Elevation-driven inter-zone surface runoff (Z01 -> Z02 -> Z03 / Z04 -> Z05)
            ref var z01 = ref _zones[(int)ZoneId.Z01_UpstreamHill];
            ref var z02 = ref _zones[(int)ZoneId.Z02_ForestSlope];
            ref var z03 = ref _zones[(int)ZoneId.Z03_LowRoad];
            ref var z04 = ref _zones[(int)ZoneId.Z04_DrainageChannel];
            ref var z05 = ref _zones[(int)ZoneId.Z05_River];

            var c01 = _config.zones[(int)ZoneId.Z01_UpstreamHill];
            var c02 = _config.zones[(int)ZoneId.Z02_ForestSlope];
            var c03 = _config.zones[(int)ZoneId.Z03_LowRoad];
            var c04 = _config.zones[(int)ZoneId.Z04_DrainageChannel];

            // Z01 -> Z02 (82%) & Z04 (18%)
            float avail01 = Mathf.Max(0f, z01.SurfaceWater - c01.DepressionStorage);
            float head01To02 = Mathf.Clamp((z01.Elevation - z02.Elevation) / 5.0f, 0.5f, 1.5f);
            float flow01 = Mathf.Min(avail01, avail01 * c01.RunoffRateFactor * head01To02 * simDt);
            z01.SurfaceWater -= flow01;
            z01.Runoff = flow01 / simDt;

            float f01To02 = flow01 * 0.82f;
            float f01To04 = flow01 * 0.18f;
            z02.SurfaceWater += f01To02;
            z02.IncomingFlow += f01To02 / simDt;
            z04.SurfaceWater += f01To04;
            z04.IncomingFlow += f01To04 / simDt;

            // Z02 -> Z03 (48%) & Z04 (52%)
            float avail02 = Mathf.Max(0f, z02.SurfaceWater - c02.DepressionStorage);
            float head02To03 = Mathf.Clamp((z02.Elevation - z03.Elevation) / 4.0f, 0.5f, 1.5f);
            float flow02 = Mathf.Min(avail02, avail02 * c02.RunoffRateFactor * head02To03 * simDt);
            z02.SurfaceWater -= flow02;
            z02.Runoff = flow02 / simDt;

            float f02To03 = flow02 * 0.48f;
            float f02To04 = flow02 * 0.52f;
            z03.SurfaceWater += f02To03;
            z03.IncomingFlow += f02To03 / simDt;
            z04.SurfaceWater += f02To04;
            z04.IncomingFlow += f02To04 / simDt;

            // Check valid environmental obstruction cause: sustained strong wind + saturated Z02 + significant runoff
            if (!z04.Obstructed &&
                _weather.WindIntensity >= _config.debrisWindThreshold &&
                z02.SoilSaturation >= _config.debrisSaturationThreshold &&
                z02.Runoff >= _config.debrisRunoffThreshold)
            {
                _sustainedDebrisTimer += simDt;
                if (_sustainedDebrisTimer >= _config.debrisSustainedSeconds)
                {
                    SetChannelObstruction(
                        true,
                        ObstructionCause.WindAndRunoff,
                        "Sustained high wind combined with saturated forest slope runoff dislodged branches and debris into the drainage channel culvert.");
                }
            }
            else
            {
                _sustainedDebrisTimer = Mathf.Max(0f, _sustainedDebrisTimer - simDt * 0.5f);
            }

            // Z03 <-> Z04 Drainage coupling & obstruction backflow
            z04.DrainageCapacity = z04.Obstructed
                ? z04.BaseDrainageCapacity * _config.obstructedChannelFactor
                : z04.BaseDrainageCapacity;

            float avail03 = Mathf.Max(0f, z03.SurfaceWater - c03.DepressionStorage);
            float z03Head = z03.Elevation + (z03.SurfaceWater * c03.WaterLevelScale);
            float z04Head = z04.Elevation + (z04.SurfaceWater * c04.WaterLevelScale);
            float headDiff03To04 = Mathf.Clamp(z03Head - z04Head, 0.05f, 1.4f);

            float roadToChannelMaxRate = z04.Obstructed
                ? c03.BaseDrainageCapacity * _config.obstructedChannelFactor
                : c03.BaseDrainageCapacity;

            // Backpressure reduces road drainage when channel is already backed up
            float channelFillRatio = Mathf.Clamp01(z04.SurfaceWater / (_config.channelSpillThreshold * 1.1f));
            float acceptanceMultiplier = z04.Obstructed ? (1f - channelFillRatio * 0.75f) : (1f - channelFillRatio * 0.25f);

            float flow03To04 = Mathf.Min(
                avail03,
                Mathf.Min(avail03 * 1.4f, roadToChannelMaxRate * headDiff03To04 * acceptanceMultiplier) * simDt);

            z03.SurfaceWater -= flow03To04;
            z04.SurfaceWater += flow03To04;
            z04.IncomingFlow += flow03To04 / simDt;

            // Channel spillover back onto low road when obstructed & above crest
            if (z04.Obstructed && z04.SurfaceWater > _config.channelSpillThreshold)
            {
                float spillExcess = z04.SurfaceWater - _config.channelSpillThreshold;
                float backflowToRoad = Mathf.Min(spillExcess, spillExcess * _config.channelSpillBackflowRate * simDt);
                z04.SurfaceWater -= backflowToRoad;
                z03.SurfaceWater += backflowToRoad;
                z03.IncomingFlow += backflowToRoad / simDt;
            }

            // Overland overflow from severely flooded Low Road toward River
            float roadOverland = 0f;
            if (z03.SurfaceWater > _config.roadOverlandSpillThreshold)
            {
                float over = z03.SurfaceWater - _config.roadOverlandSpillThreshold;
                roadOverland = Mathf.Min(over, over * _config.roadOverlandSpillRate * simDt);
                z03.SurfaceWater -= roadOverland;
            }
            z03.Runoff = (flow03To04 + roadOverland) / simDt;

            // Z04 -> Z05 River
            float channelDrainRate = z04.DrainageCapacity * Mathf.Clamp(z04.SurfaceWater / 0.12f, 0.18f, 1.35f);
            float flow04To05 = Mathf.Min(z04.SurfaceWater, channelDrainRate * simDt);
            z04.SurfaceWater -= flow04To05;
            z04.Runoff = flow04To05 / simDt;

            // Z05 River inflow & external outflow boundary condition
            float riverIncoming = flow04To05 + roadOverland + (_config.riverBaseSpringInflow * simDt);
            z05.SurfaceWater += riverIncoming;
            z05.IncomingFlow += riverIncoming / simDt;

            float excessRiver = Mathf.Max(0f, z05.SurfaceWater - _config.riverBaseSurfaceWater);
            float riverOutflowRate = _config.riverBaseSpringInflow + (_config.riverOutflowCoeff * Mathf.Pow(excessRiver, 1.35f));
            float riverOutflow = Mathf.Min(z05.SurfaceWater, riverOutflowRate * simDt);
            z05.SurfaceWater -= riverOutflow;
            z05.Runoff = riverOutflow / simDt;

            // Evaporation of thin residual road/hill depression storage when rain stops
            if (rain <= 0.02f)
            {
                for (int i = 0; i < (int)ZoneId.Z05_River; i++)
                {
                    ref var z = ref _zones[i];
                    if (z.SurfaceWater > 0f && z.SurfaceWater < 0.04f)
                    {
                        z.SurfaceWater = Mathf.Max(0f, z.SurfaceWater - 0.0022f * evapMultiplier * simDt);
                    }
                }
            }

            // 3. Compute continuous visual/material state per zone
            for (int i = 0; i < ZoneMetadata.ZoneCount; i++)
            {
                var cfg = _config.zones[i];
                ref var z = ref _zones[i];

                if (i == (int)ZoneId.Z05_River)
                {
                    float excess = Mathf.Max(0f, z.SurfaceWater - _config.riverBaseSurfaceWater);
                    z.WaterLevel = _config.riverBaseLevelMeters + excess * cfg.WaterLevelScale;
                    z.WaterCoverage = Mathf.Clamp01(0.68f + excess * 1.4f);
                    z.Wetness = Mathf.Clamp01(0.85f + excess * 0.5f);
                    z.MudIntensity = Mathf.Clamp01(0.40f + excess * 0.8f);
                }
                else
                {
                    z.WaterLevel = z.SurfaceWater * cfg.WaterLevelScale;
                    z.WaterCoverage = Mathf.Clamp01(z.SurfaceWater / cfg.FullCoverageWater);

                    float targetWetness = Mathf.Clamp01(Mathf.Max(
                        z.SoilMoisture * 1.15f,
                        Mathf.Max(rain * 0.60f, z.WaterCoverage * 1.10f)));

                    float wetRate = targetWetness > z.Wetness ? 0.36f : 0.032f * evapMultiplier;
                    z.Wetness = Mathf.MoveTowards(z.Wetness, targetWetness, wetRate * simDt);

                    float satCurve = Mathf.Clamp01((z.SoilSaturation - 0.28f) / (0.92f - 0.28f));
                    satCurve = satCurve * satCurve * (3f - 2f * satCurve);
                    float mudCurve = satCurve * z.Wetness * cfg.MudSusceptibility;
                    z.MudIntensity = Mathf.Clamp01(mudCurve * (1.0f - z.WaterCoverage * 0.35f));
                }
            }

            // 4. Evaluate threshold transitions for causal timeline events
            EvaluateCausalEvents(rain);
        }

        private void EvaluateCausalEvents(float rain)
        {
            ref readonly var z01 = ref _zones[(int)ZoneId.Z01_UpstreamHill];
            ref readonly var z02 = ref _zones[(int)ZoneId.Z02_ForestSlope];
            ref readonly var z03 = ref _zones[(int)ZoneId.Z03_LowRoad];
            ref readonly var z04 = ref _zones[(int)ZoneId.Z04_DrainageChannel];
            ref readonly var z05 = ref _zones[(int)ZoneId.Z05_River];

            if (_wasRaining && !_loggedMoistureIncrease && (z01.SoilMoisture > 0.24f || z02.SoilMoisture > 0.24f))
            {
                _loggedMoistureIncrease = true;
                EmitEvent(
                    SimulationEventType.SoilMoistureIncreased,
                    ZoneId.Z01_UpstreamHill,
                    "Soil moisture rising",
                    "Rainfall infiltration progressively increased soil moisture on Upstream Hill and Forest Slope.",
                    isMajor: false);
            }

            for (int i = 0; i < (int)ZoneId.Z05_River; i++)
            {
                if (!_wasSaturated[i] && _zones[i].SoilSaturation >= 0.88f)
                {
                    _wasSaturated[i] = true;
                    EmitEvent(
                        SimulationEventType.SaturationThresholdReached,
                        (ZoneId)i,
                        $"{ZoneMetadata.GetCode((ZoneId)i)} reached saturation",
                        $"{ZoneMetadata.GetShortName((ZoneId)i)} soil saturation exceeded 88%, reducing infiltration and converting rainfall into surface runoff.",
                        isMajor: i <= (int)ZoneId.Z03_LowRoad);
                }
                else if (_wasSaturated[i] && _zones[i].SoilSaturation < 0.68f)
                {
                    _wasSaturated[i] = false;
                }
            }

            float totalHillRunoff = z01.Runoff + z02.Runoff;
            if (!_wasHighRunoff && totalHillRunoff >= 0.032f)
            {
                _wasHighRunoff = true;
                EmitEvent(
                    SimulationEventType.RunoffIncreased,
                    ZoneId.Z02_ForestSlope,
                    "Downslope runoff increased",
                    "Saturated upstream terrain accelerated surface runoff from Upstream Hill and Forest Slope toward the Low Road and Drainage Channel.",
                    isMajor: true);
            }
            else if (_wasHighRunoff && totalHillRunoff < 0.012f)
            {
                _wasHighRunoff = false;
            }

            bool drainageExceeded = z04.IncomingFlow > z04.DrainageCapacity * 1.05f && z04.WaterLevel > 0.14f;
            if (!_wasDrainageExceeded && drainageExceeded)
            {
                _wasDrainageExceeded = true;
                string causeDetail = z04.Obstructed
                    ? "culvert obstruction reduced channel discharge below incoming hillslope runoff."
                    : "peak storm runoff temporarily exceeded nominal channel capacity.";

                EmitEvent(
                    SimulationEventType.DrainageCapacityExceeded,
                    ZoneId.Z04_DrainageChannel,
                    "Drainage capacity exceeded",
                    $"Drainage channel capacity exceeded because {causeDetail}",
                    isMajor: true);
            }
            else if (_wasDrainageExceeded && z04.WaterLevel < 0.10f)
            {
                _wasDrainageExceeded = false;
            }

            bool roadFlooded = z03.WaterLevel >= _config.roadFloodThresholdMeters;
            if (!_wasRoadFlooded && roadFlooded)
            {
                _wasRoadFlooded = true;
                string cause = z04.Obstructed
                    ? "Road flooding occurred because upstream runoff exceeded the obstructed drainage channel capacity and backed up onto the Low Road."
                    : "Road flooding occurred because heavy upstream runoff accumulated faster than the drainage channel could clear the Low Road basin.";

                EmitEvent(
                    SimulationEventType.RoadFloodingStarted,
                    ZoneId.Z03_LowRoad,
                    "Low Road flooding started",
                    cause,
                    isMajor: true);
            }
            else if (_wasRoadFlooded && z03.WaterLevel < _config.roadFloodThresholdMeters * 0.55f)
            {
                _wasRoadFlooded = false;
                EmitEvent(
                    SimulationEventType.RoadFloodingReceded,
                    ZoneId.Z03_LowRoad,
                    "Low Road flood receded",
                    "Accumulated floodwater drained off the Low Road into the channel and downstream valley.",
                    isMajor: true);
            }

            bool riverHigh = z05.WaterLevel >= _config.riverBaseLevelMeters + 0.16f;
            if (!_wasRiverHigh && riverHigh)
            {
                _wasRiverHigh = true;
                EmitEvent(
                    SimulationEventType.RiverLevelRose,
                    ZoneId.Z05_River,
                    "River water level rose",
                    "Increased channel discharge and valley runoff elevated River water levels above baseline.",
                    isMajor: false);
            }
            else if (_wasRiverHigh && z05.WaterLevel < _config.riverBaseLevelMeters + 0.08f)
            {
                _wasRiverHigh = false;
            }

            bool activelyDrainingAfterRain = rain <= 0.02f && (z03.SurfaceWater > 0.04f || z04.SurfaceWater > 0.05f);
            if (!_wasDraining && activelyDrainingAfterRain)
            {
                _wasDraining = true;
                EmitEvent(
                    SimulationEventType.WaterDrainageStarted,
                    ZoneId.Z04_DrainageChannel,
                    "Post-rain drainage active",
                    "With rainfall stopped, residual surface water is draining from the Low Road through the channel toward the River.",
                    isMajor: false);
            }
            else if (_wasDraining && z03.SurfaceWater < 0.015f && z04.SurfaceWater < 0.02f)
            {
                _wasDraining = false;
            }

            bool activelyDrying = rain <= 0.02f && z03.SurfaceWater < 0.02f && z01.SoilMoisture > 0.18f && z01.Wetness > 0.25f;
            if (!_wasDrying && activelyDrying)
            {
                _wasDrying = true;
                EmitEvent(
                    SimulationEventType.SoilDryingStarted,
                    ZoneId.Z01_UpstreamHill,
                    "Soil drying underway",
                    "Evaporation and percolation are gradually drying surface wetness and soil moisture across the drained slopes.",
                    isMajor: false);
            }
            else if (_wasDrying && (rain > 0.02f || z01.Wetness <= 0.12f))
            {
                _wasDrying = false;
            }
        }

        private void EmitEvent(SimulationEventType type, ZoneId? zone, string title, string causalExplanation, bool isMajor)
        {
            var ev = new SimulationEvent(
                _nextEventSeq++,
                Clock.SimulationTimeElapsed,
                Clock.RealTimeElapsed,
                type,
                zone,
                title,
                causalExplanation,
                isMajor);

            _events.Add(ev);
            if (_events.Count > 150)
            {
                _events.RemoveAt(0);
            }

            _latestCausalSummary = causalExplanation;
            OnEventEmitted?.Invoke(ev);
        }
    }
}
