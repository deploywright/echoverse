using System;

namespace Echoverse.Core
{
    public enum SimulationEventType
    {
        SimulationReset,
        CloudCoverageChanged,
        RainStarted,
        RainIntensityChanged,
        RainStopped,
        WindChanged,
        ThunderTriggered,
        SoilMoistureIncreased,
        SaturationThresholdReached,
        RunoffIncreased,
        ChannelObstructionOccurred,
        ChannelObstructionCleared,
        DrainageCapacityExceeded,
        RoadFloodingStarted,
        RoadFloodingReceded,
        RiverLevelRose,
        WaterDrainageStarted,
        SoilDryingStarted,
        ScenarioStarted,
        ScenarioStepChanged,
        ScenarioCompleted,
        UnknownAudioObserved
    }

    [Serializable]
    public sealed class SimulationEvent
    {
        public int SequenceId;
        public float SimulationTime;
        public float RealTime;
        public SimulationEventType EventType;
        public ZoneId? Zone;
        public string Title;
        public string CausalExplanation;
        public bool IsMajor;

        public SimulationEvent(
            int sequenceId,
            float simulationTime,
            float realTime,
            SimulationEventType eventType,
            ZoneId? zone,
            string title,
            string causalExplanation,
            bool isMajor = false)
        {
            SequenceId = sequenceId;
            SimulationTime = simulationTime;
            RealTime = realTime;
            EventType = eventType;
            Zone = zone;
            Title = title;
            CausalExplanation = causalExplanation;
            IsMajor = isMajor;
        }

        public string FormattedSimTime
        {
            get
            {
                int totalSeconds = (int)Math.Floor(SimulationTime);
                int mins = totalSeconds / 60;
                int secs = totalSeconds % 60;
                return $"{mins:00}:{secs:00}";
            }
        }
    }
}
