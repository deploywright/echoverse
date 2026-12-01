using System;

namespace Echoverse.Core
{
    public enum SimulationMode
    {
        Sandbox = 0,
        Scenario = 1
    }

    [Serializable]
    public sealed class SimulationSnapshot
    {
        public SimulationMode Mode;
        public float SimulationTime;
        public float RealTime;
        public float TimeScale;
        public bool IsPaused;
        public WeatherState Weather;
        public ZoneState[] Zones;
        public string LatestCausalSummary;

        public ZoneState GetZone(ZoneId id) => Zones[(int)id];
    }
}
