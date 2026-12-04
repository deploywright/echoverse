using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    public enum SeasonType
    {
        Spring = 0,
        Summer = 1,
        Autumn = 2,
        Winter = 3
    }

    public enum WeatherPreset
    {
        Clear = 0,
        Overcast = 1,
        LightRain = 2,
        HeavyRain = 3,
        Thunderstorm = 4,
        Snowfall = 5,
        Hailstorm = 6,
        DenseFog = 7,
        Windy = 8
    }

    public enum TimeOfDayPreset
    {
        Dawn = 0,
        Sunrise = 1,
        Midday = 2,
        Evening = 3,
        Sunset = 4,
        Twilight = 5,
        Midnight = 6
    }

    public enum MusicProfileType
    {
        Calm = 0,
        Epic = 1,
        Mysterious = 2,
        Celebration = 3,
        Energetic = 4
    }

    public enum CameraModeType
    {
        WorldOverview = 0,
        FreeFly = 1,
        RegionInspection = 2,
        GroundExploration = 3,
        EventCinematography = 4,
        PresentationOrbit = 5
    }

    public enum WildlifeBehaviorState
    {
        Idle = 0,
        Roam = 1,
        Fly = 2,
        Swim = 3,
        Flee = 4,
        SeekShelter = 5,
        Return = 6,
        Rest = 7
    }

    public enum QualityPresetType
    {
        Low = 0,
        Medium = 1,
        High = 2,
        Cinematic = 3
    }

    public enum SpecialEventType
    {
        Fireworks = 0,
        LanternRelease = 1,
        CelebrationLighting = 2,
        FestivalAtmosphere = 3,
        MeteorShower = 4,
        AuroraSky = 5,
        BellEvent = 6,
        Rainbow = 7,
        LightingOutage = 8
    }

    [Serializable]
    public sealed class WaterConservationLedger
    {
        public float TotalRainAndMeltInput;
        public float LakeStorageVolume;
        public float RiverStorageVolume;
        public float FloodBasinVolume;
        public float SoilAbsorbedVolume;
        public float OutflowVolume;
        public float InitialTotalVolume;
        public float ResidualError;
    }

    [Serializable]
    public sealed class BurnSpotRecord
    {
        public string Id;
        public Vector3 Position;
        public float Radius;
        public float Intensity;
    }

    [Serializable]
    public sealed class WorldEngineSnapshot
    {
        public float SimulationTime;
        public float TimeScale;
        public bool IsPaused;

        // Time & Season & Temperature
        public float TimeOfDayHours; // 0..24
        public bool AutoProgressTimeOfDay;
        public SeasonType Season;
        public bool AutoProgressSeason;
        public float AmbientTempC;

        // Weather
        public WeatherPreset ActiveWeatherPreset;
        public float RainIntensity;
        public float SnowIntensity;
        public float HailIntensity;
        public float WindStrength;
        public float WindDirectionDeg;
        public float WindGustStrength;
        public float CloudCoverage;
        public float FogDensity;
        public float DustLevel;
        public int LightningCount;

        // Hydrology
        public float WaterGateOpening; // 0 = closed, 1 = fully open
        public float HighlandLakeLevel; // Normalized 0..1+
        public float WaterfallFlow; // 0..1.5
        public float RiverFlow; // 0..1.5
        public float TributaryFlow;
        public float RoadFloodDepthMeters;
        public float SurfaceIceCoverage; // 0..1
        public bool DrainageObstructed;
        public string DrainageObstructionReason;
        public WaterConservationLedger WaterBalance;

        // Terrain & Vegetation & Fire
        public float SurfaceWetness;
        public float SurfaceMud;
        public float PuddleCoverage;
        public float SnowAccumulation;
        public float LeafScatter;
        public float AutumnTint;
        public int ActiveFiresCount;
        public int ExposedFiresCount;
        public int ShelteredFiresCount;
        public int BurnedSpotsCount;
        public int FallenTreesCount;
        public int BrokenBranchesCount;
        public int RockfallsTriggered;

        // Mechanical & Structures
        public float WindmillRpm;
        public bool WindmillObstructed;
        public float WaterwheelRpm;
        public bool WaterwheelObstructed;
        public bool VillageLightsOn;
        public bool PowerOutageActive;
        public float ShutterSwayAngle;
        public bool DoorsOpen;
        public int ActiveChimneysCount;
        public int FloatingDebrisCount;

        // Wildlife
        public int WildlifeTotalCount;
        public int WildlifeFleeingCount;
        public int WildlifeShelteredCount;
        public bool FirefliesActive;

        // Music Reactivity
        public bool MusicPlaying;
        public string ActiveTrackName;
        public MusicProfileType MusicProfile;
        public float MusicReactionIntensity;
        public float MusicEnergy;
        public float MusicBass;
        public float MusicMid;
        public float MusicHigh;
        public bool BeatDetected;

        // Special Events & Camera
        public CameraModeType CameraMode;
        public WorldRegionId FocusedRegion;
        public string SelectedObjectId;
        public bool PresentationMode;
        public bool AutoEventFramingEnabled;
        public QualityPresetType QualityPreset;
        public bool FireworksActive;
        public bool LanternsActive;
        public bool CelebrationLightsActive;
        public bool FestivalActive;
        public bool MeteorShowerActive;
        public bool AuroraActive;
        public bool RainbowActive;
        public bool BellRinging;
    }

    [Serializable]
    public sealed class WorldCausalRecord
    {
        public int SequenceId;
        public float SimulationTime;
        public string SourceSystem;
        public string TargetSystem;
        public string Title;
        public string CausalExplanation;
        public WorldRegionId Region;
    }
}
