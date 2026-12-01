using Echoverse.Commands;
using Echoverse.Core;

namespace Echoverse.AI
{
    public interface IAIReasoningProvider
    {
        string ProviderId { get; }
        string DisplayName { get; }
        bool IsConfigured { get; }
        bool IsRealLanguageModel { get; }
        string IntegrationStatusMessage { get; }

        SimulationCommand InterpretCommand(
            string inputText,
            SimulationSnapshot snapshot,
            InteractionContext context,
            string sourceLabel = "Text");
    }
}
