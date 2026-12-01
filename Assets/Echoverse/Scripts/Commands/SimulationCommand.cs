using System;
using Echoverse.Core;

namespace Echoverse.Commands
{
    [Serializable]
    public sealed class SimulationCommand
    {
        public InteractionIntentType Intent;
        public CommandActionType Action;
        public float Value;
        public bool BoolValue;
        public ZoneId? TargetZone;
        public string RawInput;
        public string SourceLabel;
        public string InterpretationSummary;
        public string ResponseMessage;
        public bool IsValidated = true;
    }

    [Serializable]
    public sealed class CommandExecutionResult
    {
        public bool Accepted;
        public bool MutatedSimulation;
        public InteractionIntentType Intent;
        public CommandActionType Action;
        public string StatusLabel;
        public string ResultMessage;
        public string ReferencedEventId;
    }
}
