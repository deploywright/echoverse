using System;
using UnityEngine;

namespace Echoverse.Core
{
    [Serializable]
    public struct ZoneState
    {
        public ZoneId Id;
        public float Elevation;
        public float SoilMoisture;      // 0..1
        public float SoilSaturation;    // 0..1
        public float SurfaceWater;      // normalized depth / volume units
        public float Runoff;            // outflow rate (m^3/s equivalent)
        public float IncomingFlow;      // inflow rate from upstream zones
        public float DrainageCapacity;  // current effective drainage capacity
        public float BaseDrainageCapacity;
        public float WaterLevel;        // visual water elevation / depth (m)
        public float Wetness;           // 0..1 material wetness
        public float MudIntensity;      // 0..1 material mud factor
        public float WaterCoverage;     // 0..1 puddle/flood ground coverage
        public bool Obstructed;
        public ObstructionCause ObstructionCause;

        public string GetSurfaceConditionLabel()
        {
            if (Id == ZoneId.Z05_River)
            {
                if (WaterLevel > 0.55f) return "High River Surge";
                if (WaterLevel > 0.34f) return "Elevated Flow";
                return "Normal Flow";
            }

            if (Id == ZoneId.Z04_DrainageChannel)
            {
                if (Obstructed && WaterLevel > 0.24f) return "Blocked & Backing Up";
                if (Obstructed) return "Obstructed";
                if (WaterLevel > 0.16f) return "High Discharge";
                if (WaterLevel > 0.04f) return "Draining";
                return "Clear";
            }

            if (WaterLevel >= 0.065f || WaterCoverage >= 0.72f) return "Flooded";
            if (WaterCoverage >= 0.28f) return "Water-Affected / Puddles";
            if (MudIntensity >= 0.45f) return "Muddy Soil";
            if (Wetness >= 0.48f) return "Wet Soil";
            if (Wetness >= 0.16f) return "Slightly Wet";
            return "Dry Soil";
        }

        public Vector4 ToShaderZoneVector()
        {
            return new Vector4(
                Mathf.Clamp01(Wetness),
                Mathf.Clamp01(MudIntensity),
                Mathf.Clamp01(WaterCoverage),
                Mathf.Clamp01(SoilMoisture)
            );
        }
    }

    [Serializable]
    public struct WeatherState
    {
        public float RainIntensity;     // 0..1
        public float WindIntensity;     // 0..1
        public float CloudCoverage;     // 0..1
        public float ThunderFlash;      // 0..1 transient visual flash
        public int ThunderCount;
    }
}
