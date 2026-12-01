using System;
using Echoverse.Core;
using UnityEngine;

namespace Echoverse.Commands
{
    /// <summary>
    /// Enforces the boundary between interpreted AI/user commands and the deterministic simulation engine.
    /// AI never writes raw physical variables directly; every change passes through validated commands here.
    /// </summary>
    public sealed class CommandExecutor
    {
        private readonly EnvironmentSimulationEngine _engine;
        private readonly InteractionContext _context;

        public event Action<ZoneId> OnZoneFocusRequested;

        public CommandExecutor(EnvironmentSimulationEngine engine, InteractionContext context)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public CommandExecutionResult Execute(SimulationCommand cmd)
        {
            if (cmd == null)
            {
                return new CommandExecutionResult
                {
                    Accepted = false,
                    MutatedSimulation = false,
                    Intent = InteractionIntentType.Unknown,
                    Action = CommandActionType.None,
                    StatusLabel = "Rejected",
                    ResultMessage = "Empty command payload."
                };
            }

            float simTime = _engine.Clock.SimulationTimeElapsed;
            string refEventId = null;
            bool mutated = false;
            string msg = cmd.ResponseMessage;

            switch (cmd.Action)
            {
                case CommandActionType.SetRain:
                {
                    float target = Mathf.Clamp01(cmd.Value);
                    var existing = _context.GetEvent("rain");
                    bool wasActive = existing != null && existing.IsActive;

                    _engine.SetRainIntensity(target, cmd.InterpretationSummary);
                    var rec = _context.UpsertEvent("rain", target, target > 0.02f, simTime);
                    refEventId = rec.EventId;
                    mutated = true;

                    if (target <= 0.02f)
                    {
                        msg = $"Cancelled active rain event ({rec.EventId}). Water continues draining gradually.";
                    }
                    else if (wasActive)
                    {
                        msg = $"Updated existing rain event ({rec.EventId}) to {Mathf.RoundToInt(target * 100f)}% intensity.";
                    }
                    else
                    {
                        msg = $"Started rain event ({rec.EventId}) at {Mathf.RoundToInt(target * 100f)}% intensity.";
                    }
                    break;
                }

                case CommandActionType.AdjustRainDelta:
                {
                    float current = _engine.Weather.RainIntensity;
                    float target = Mathf.Clamp01(current + cmd.Value);
                    _engine.SetRainIntensity(target, cmd.InterpretationSummary);
                    var rec = _context.UpsertEvent("rain", target, target > 0.02f, simTime);
                    refEventId = rec.EventId;
                    mutated = true;
                    msg = $"Adjusted existing rain event ({rec.EventId}) from {Mathf.RoundToInt(current * 100f)}% to {Mathf.RoundToInt(target * 100f)}%.";
                    break;
                }

                case CommandActionType.SetWind:
                {
                    float target = Mathf.Clamp01(cmd.Value);
                    var existing = _context.GetEvent("wind");
                    bool wasActive = existing != null && existing.IsActive;
                    _engine.SetWindIntensity(target, cmd.InterpretationSummary);
                    var rec = _context.UpsertEvent("wind", target, target > 0.05f, simTime);
                    refEventId = rec.EventId;
                    mutated = true;
                    msg = target <= 0.05f
                        ? $"Calmed wind event ({rec.EventId}) to {Mathf.RoundToInt(target * 100f)}%."
                        : wasActive
                            ? $"Updated existing wind event ({rec.EventId}) to {Mathf.RoundToInt(target * 100f)}%."
                            : $"Set wind event ({rec.EventId}) to {Mathf.RoundToInt(target * 100f)}%.";
                    break;
                }

                case CommandActionType.AdjustWindDelta:
                {
                    float current = _engine.Weather.WindIntensity;
                    float target = Mathf.Clamp01(current + cmd.Value);
                    _engine.SetWindIntensity(target, cmd.InterpretationSummary);
                    var rec = _context.UpsertEvent("wind", target, target > 0.05f, simTime);
                    refEventId = rec.EventId;
                    mutated = true;
                    msg = $"Adjusted existing wind event ({rec.EventId}) to {Mathf.RoundToInt(target * 100f)}%.";
                    break;
                }

                case CommandActionType.SetClouds:
                {
                    float target = Mathf.Clamp01(cmd.Value);
                    _engine.SetCloudCoverage(target, cmd.InterpretationSummary);
                    var rec = _context.UpsertEvent("clouds", target, target > 0.1f, simTime);
                    refEventId = rec.EventId;
                    mutated = true;
                    msg = $"Updated cloud coverage ({rec.EventId}) to {Mathf.RoundToInt(target * 100f)}%.";
                    break;
                }

                case CommandActionType.TriggerThunder:
                {
                    _engine.TriggerThunder(cmd.InterpretationSummary);
                    var rec = _context.UpsertEvent("thunder", 1f, true, simTime);
                    refEventId = rec.EventId;
                    mutated = true;
                    msg = $"Triggered thunderstorm discharge ({rec.EventId}).";
                    break;
                }

                case CommandActionType.SetChannelObstruction:
                {
                    _engine.SetChannelObstruction(
                        cmd.BoolValue,
                        cmd.BoolValue ? ObstructionCause.DebrisImpact : ObstructionCause.None,
                        cmd.InterpretationSummary);
                    var rec = _context.UpsertEvent("obstruction", cmd.BoolValue ? 1f : 0f, cmd.BoolValue, simTime);
                    refEventId = rec.EventId;
                    mutated = true;
                    msg = cmd.BoolValue
                        ? $"Introduced drainage channel obstruction ({rec.EventId}) at Z04."
                        : $"Cleared drainage channel obstruction ({rec.EventId}) at Z04.";
                    break;
                }

                case CommandActionType.SetSimulationSpeed:
                {
                    float speed = Mathf.Clamp(cmd.Value, 0.25f, 15f);
                    _engine.Clock.SetTimeScale(speed);
                    mutated = false;
                    msg = $"Simulation clock speed set to {speed:0.##}x.";
                    break;
                }

                case CommandActionType.PauseSimulation:
                    _engine.Clock.Pause();
                    msg = "Simulation clock paused.";
                    break;

                case CommandActionType.ResumeSimulation:
                    _engine.Clock.Resume();
                    msg = "Simulation clock resumed.";
                    break;

                case CommandActionType.ResetEnvironment:
                    _engine.ResetWorld(emitEvent: true);
                    _context.Reset();
                    mutated = true;
                    msg = "Environment reset to dry baseline.";
                    break;

                case CommandActionType.FocusZone:
                    if (cmd.TargetZone.HasValue)
                    {
                        OnZoneFocusRequested?.Invoke(cmd.TargetZone.Value);
                        msg = $"Inspecting {ZoneMetadata.GetDisplayName(cmd.TargetZone.Value)}.";
                    }
                    break;

                case CommandActionType.DescribeEnvironment:
                case CommandActionType.AnswerQuestion:
                case CommandActionType.PredictOutcome:
                case CommandActionType.AcknowledgeNegation:
                    // Non-mutating contextual queries & negative statements
                    mutated = false;
                    break;

                default:
                    return new CommandExecutionResult
                    {
                        Accepted = false,
                        MutatedSimulation = false,
                        Intent = InteractionIntentType.Unknown,
                        Action = CommandActionType.None,
                        StatusLabel = "Unrecognized",
                        ResultMessage = string.IsNullOrEmpty(msg)
                            ? "Could not map input to a valid simulation command. No world state was changed."
                            : msg
                    };
            }

            _context.RecordHistory(simTime, cmd.RawInput, cmd.Intent, cmd.Action, refEventId, msg);

            return new CommandExecutionResult
            {
                Accepted = true,
                MutatedSimulation = mutated,
                Intent = cmd.Intent,
                Action = cmd.Action,
                StatusLabel = $"{cmd.Intent}",
                ResultMessage = msg,
                ReferencedEventId = refEventId
            };
        }
    }
}
