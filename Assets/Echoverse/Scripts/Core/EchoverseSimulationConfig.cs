using System;
using UnityEngine;

namespace Echoverse.Core
{
    [Serializable]
    public struct ZoneSimulationParameters
    {
        public ZoneId Id;
        public float ElevationMeters;
        public float RainCatchmentRate;
        public float InfiltrationRate;
        public float SaturationThreshold;
        public float DryingRate;
        public float DepressionStorage;
        public float RunoffRateFactor;
        public float BaseDrainageCapacity;
        public float MudSusceptibility;
        public float FullCoverageWater;
        public float WaterLevelScale;
    }

    [CreateAssetMenu(fileName = "EchoverseConfig", menuName = "Echoverse/Simulation Config")]
    public class EchoverseSimulationConfig : ScriptableObject
    {
        [Header("Clock & Stepping")]
        public float fixedSimStepSeconds = 0.05f;

        [Header("Channel & River Hydraulics")]
        [Range(0.05f, 0.5f)] public float obstructedChannelFactor = 0.16f;
        public float channelSpillThreshold = 0.24f;
        public float channelSpillBackflowRate = 0.45f;
        public float roadOverlandSpillThreshold = 0.36f;
        public float roadOverlandSpillRate = 0.28f;
        public float riverBaseSurfaceWater = 0.14f;
        public float riverBaseLevelMeters = 0.18f;
        public float riverBaseSpringInflow = 0.020f;
        public float riverOutflowCoeff = 0.32f;
        public float roadFloodThresholdMeters = 0.060f;

        [Header("Wind + Runoff Debris Obstruction Rule")]
        public float debrisWindThreshold = 0.72f;
        public float debrisSaturationThreshold = 0.75f;
        public float debrisRunoffThreshold = 0.018f;
        public float debrisSustainedSeconds = 3.5f;

        [Header("Zone Parameters (Z01..Z05)")]
        public ZoneSimulationParameters[] zones;

        public void EnsureDefaults()
        {
            if (zones != null && zones.Length == ZoneMetadata.ZoneCount) return;

            zones = new[]
            {
                new ZoneSimulationParameters
                {
                    Id = ZoneId.Z01_UpstreamHill,
                    ElevationMeters = 10.5f,
                    RainCatchmentRate = 0.046f,
                    InfiltrationRate = 0.018f,
                    SaturationThreshold = 0.62f,
                    DryingRate = 0.0050f,
                    DepressionStorage = 0.018f,
                    RunoffRateFactor = 0.34f,
                    BaseDrainageCapacity = 0.20f,
                    MudSusceptibility = 0.45f,
                    FullCoverageWater = 0.26f,
                    WaterLevelScale = 0.45f
                },
                new ZoneSimulationParameters
                {
                    Id = ZoneId.Z02_ForestSlope,
                    ElevationMeters = 5.4f,
                    RainCatchmentRate = 0.042f,
                    InfiltrationRate = 0.025f,
                    SaturationThreshold = 0.74f,
                    DryingRate = 0.0034f,
                    DepressionStorage = 0.024f,
                    RunoffRateFactor = 0.28f,
                    BaseDrainageCapacity = 0.22f,
                    MudSusceptibility = 0.85f,
                    FullCoverageWater = 0.28f,
                    WaterLevelScale = 0.50f
                },
                new ZoneSimulationParameters
                {
                    Id = ZoneId.Z03_LowRoad,
                    ElevationMeters = 1.25f,
                    RainCatchmentRate = 0.044f,
                    InfiltrationRate = 0.007f,
                    SaturationThreshold = 0.42f,
                    DryingRate = 0.0055f,
                    DepressionStorage = 0.014f,
                    RunoffRateFactor = 0.14f,
                    BaseDrainageCapacity = 0.125f,
                    MudSusceptibility = 1.00f,
                    FullCoverageWater = 0.22f,
                    WaterLevelScale = 0.78f
                },
                new ZoneSimulationParameters
                {
                    Id = ZoneId.Z04_DrainageChannel,
                    ElevationMeters = 0.75f,
                    RainCatchmentRate = 0.040f,
                    InfiltrationRate = 0.004f,
                    SaturationThreshold = 0.36f,
                    DryingRate = 0.0045f,
                    DepressionStorage = 0.008f,
                    RunoffRateFactor = 0.24f,
                    BaseDrainageCapacity = 0.165f,
                    MudSusceptibility = 0.80f,
                    FullCoverageWater = 0.22f,
                    WaterLevelScale = 1.10f
                },
                new ZoneSimulationParameters
                {
                    Id = ZoneId.Z05_River,
                    ElevationMeters = 0.25f,
                    RainCatchmentRate = 0.044f,
                    InfiltrationRate = 0.002f,
                    SaturationThreshold = 0.30f,
                    DryingRate = 0.0030f,
                    DepressionStorage = 0.020f,
                    RunoffRateFactor = 0.20f,
                    BaseDrainageCapacity = 0.40f,
                    MudSusceptibility = 0.55f,
                    FullCoverageWater = 0.20f,
                    WaterLevelScale = 0.85f
                }
            };
        }

        public static EchoverseSimulationConfig CreateRuntimeDefault()
        {
            var cfg = CreateInstance<EchoverseSimulationConfig>();
            cfg.EnsureDefaults();
            return cfg;
        }
    }
}
