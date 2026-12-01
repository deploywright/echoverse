namespace Echoverse.Commands
{
    public enum InteractionIntentType
    {
        NewEvent,
        IntensityChange,
        Cancellation,
        EnvironmentalDescription,
        Question,
        Prediction,
        NegativeStatement,
        Unknown
    }

    public enum CommandActionType
    {
        None,
        SetRain,
        AdjustRainDelta,
        SetWind,
        AdjustWindDelta,
        SetClouds,
        TriggerThunder,
        SetChannelObstruction,
        SetSimulationSpeed,
        PauseSimulation,
        ResumeSimulation,
        ResetEnvironment,
        FocusZone,
        DescribeEnvironment,
        AnswerQuestion,
        PredictOutcome,
        AcknowledgeNegation
    }
}
