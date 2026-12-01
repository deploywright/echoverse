using System;
using System.Globalization;
using System.Text.RegularExpressions;
using Echoverse.Commands;
using Echoverse.Core;
using UnityEngine;

namespace Echoverse.AI
{
    /// <summary>
    /// Deterministic rule-based command interpreter for testing Echoverse without a live LLM.
    /// Explicitly identifies itself as a local test interpreter, never as a real LLM.
    /// </summary>
    public sealed class LocalRuleBasedInterpreter : IAIReasoningProvider
    {
        public string ProviderId => "local-rule-based-test";
        public string DisplayName => "Local Test Interpreter (Rule-Based)";
        public bool IsConfigured => true;
        public bool IsRealLanguageModel => false;
        public string IntegrationStatusMessage => "Local Test Interpreter active (not a real LLM; external LLM provider not configured).";

        public SimulationCommand InterpretCommand(
            string rawInput,
            SimulationSnapshot snapshot,
            InteractionContext context,
            string sourceLabel = "Text")
        {
            string input = (rawInput ?? string.Empty).Trim();
            string lower = input.ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(input))
            {
                return MakeUnknown(rawInput, sourceLabel, "Input is empty.");
            }

            // 1. Predictions ("will it...", "what happens if...", "forecast", "predict")
            if (IsPrediction(lower))
            {
                return BuildPredictionResponse(rawInput, lower, snapshot, sourceLabel);
            }

            // 2. Questions ("why...", "what...", "how...", "?")
            if (IsQuestion(lower))
            {
                return BuildQuestionResponse(rawInput, lower, snapshot, sourceLabel);
            }

            // 3. Environmental descriptions ("describe", "status", "summary", "report")
            if (ContainsAny(lower, "describe", "summary", "report", "overview", "conditions", "what is happening", "وضعیت", "گزارش"))
            {
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.EnvironmentalDescription,
                    Action = CommandActionType.DescribeEnvironment,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Read current multi-zone environmental state.",
                    ResponseMessage = BuildEnvironmentSummary(snapshot)
                };
            }

            // 4. Negative statements ("don't...", "do not...", "never...", "no more...")
            if (ContainsAny(lower, "don't", "dont", "do not", "should not", "never ", "avoid ", "نباید", "نکن"))
            {
                return HandleNegativeStatement(rawInput, lower, snapshot, context, sourceLabel);
            }

            // 5. Reset
            if (ContainsAny(lower, "reset", "dry baseline", "start over", "ریست", "بازنشانی"))
            {
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.Cancellation,
                    Action = CommandActionType.ResetEnvironment,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Reset simulation environment to dry baseline."
                };
            }

            // 6. Pause / Resume / Speed
            if (ContainsAny(lower, "pause", "freeze", "توقف شبیه"))
            {
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.Cancellation,
                    Action = CommandActionType.PauseSimulation,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Pause simulation clock."
                };
            }

            if (ContainsAny(lower, "resume", "unpause", "continue simulation", "ادامه"))
            {
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.NewEvent,
                    Action = CommandActionType.ResumeSimulation,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Resume simulation clock."
                };
            }

            if (ContainsAny(lower, "speed", "faster", "slower", "accelerate", "سرعت"))
            {
                float speed = TryExtractNumber(lower, out float num) ? Mathf.Clamp(num, 0.25f, 15f)
                    : ContainsAny(lower, "max", "15") ? 15f
                    : ContainsAny(lower, "fast", "accelerate", "5") ? 5f
                    : ContainsAny(lower, "slow", "0.25") ? 0.25f
                    : 1f;
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.IntensityChange,
                    Action = CommandActionType.SetSimulationSpeed,
                    Value = speed,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = $"Set simulation clock speed to {speed:0.##}x."
                };
            }

            // 7. Zone Focus
            if (TryParseZoneTarget(lower, out ZoneId targetZone) &&
                ContainsAny(lower, "inspect", "focus", "show", "zoom", "look at", "select", "برو به", "نمایش"))
            {
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.EnvironmentalDescription,
                    Action = CommandActionType.FocusZone,
                    TargetZone = targetZone,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = $"Focus camera and inspector on {ZoneMetadata.GetDisplayName(targetZone)}."
                };
            }

            // 8. Thunder
            if (ContainsAny(lower, "thunder", "lightning", "رعد", "صاعقه"))
            {
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.NewEvent,
                    Action = CommandActionType.TriggerThunder,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Trigger thunder discharge event."
                };
            }

            // 9. Channel Obstruction / Clearing
            if (ContainsAny(lower, "obstruct", "block", "clog", "debris", "culvert", "channel", "انسداد", "مسدود", "بسته"))
            {
                bool clear = ContainsAny(lower, "clear", "unblock", "remove", "open", "fix", "باز کن", "رفع");
                return new SimulationCommand
                {
                    Intent = clear ? InteractionIntentType.Cancellation : InteractionIntentType.NewEvent,
                    Action = CommandActionType.SetChannelObstruction,
                    BoolValue = !clear,
                    TargetZone = ZoneId.Z04_DrainageChannel,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = clear
                        ? "Clear obstruction from Z04 Drainage Channel."
                        : "Obstruct Z04 Drainage Channel culvert with debris."
                };
            }

            // 10. Cancellations ("stop rain", "clear sky", "stop wind", "stop it")
            bool isStop = ContainsAny(lower, "stop", "cancel", "end ", "halt", "disable", "turn off", "قطع", "متوقف");
            if (isStop)
            {
                if (ContainsAny(lower, "rain", "storm", "باران"))
                {
                    return new SimulationCommand
                    {
                        Intent = InteractionIntentType.Cancellation,
                        Action = CommandActionType.SetRain,
                        Value = 0f,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = "Stop active rainfall event."
                    };
                }

                if (ContainsAny(lower, "wind", "باد"))
                {
                    return new SimulationCommand
                    {
                        Intent = InteractionIntentType.Cancellation,
                        Action = CommandActionType.SetWind,
                        Value = 0.05f,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = "Calm wind back to baseline."
                    };
                }

                if (ContainsAny(lower, "cloud", "ابر"))
                {
                    return new SimulationCommand
                    {
                        Intent = InteractionIntentType.Cancellation,
                        Action = CommandActionType.SetClouds,
                        Value = 0.12f,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = "Clear cloud cover."
                    };
                }

                // Contextual reference: "stop it" -> stop last referenced active event
                if (context != null && context.LastReferencedEventKey == "wind")
                {
                    return new SimulationCommand
                    {
                        Intent = InteractionIntentType.Cancellation,
                        Action = CommandActionType.SetWind,
                        Value = 0.05f,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = "Calm previously referenced wind event."
                    };
                }

                return new SimulationCommand
                {
                    Intent = InteractionIntentType.Cancellation,
                    Action = CommandActionType.SetRain,
                    Value = 0f,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Stop active rainfall event (contextual reference)."
                };
            }

            // 11. Explicit or contextual rain / wind / clouds
            bool mentionsRain = ContainsAny(lower, "rain", "shower", "drizzle", "downpour", "storm", "باران", "بارش");
            bool mentionsWind = ContainsAny(lower, "wind", "breeze", "gale", "gust", "باد");
            bool mentionsClouds = ContainsAny(lower, "cloud", "overcast", "cloudy", "ابر");

            bool isIncrease = ContainsAny(lower, "increase", "heavier", "stronger", "more", "intensify", "harder", "boost", "بیشتر", "شدیدتر");
            bool isDecrease = ContainsAny(lower, "decrease", "lighter", "weaker", "less", "reduce", "lower", "ease", "کمتر", "ضعیف‌تر");

            // Contextual follow-up without repeating noun: "make it heavier", "increase it", "lighter", "set to 80%"
            if (!mentionsRain && !mentionsWind && !mentionsClouds && (isIncrease || isDecrease || TryExtractPercentage(lower, out _)))
            {
                string lastKey = context?.LastReferencedEventKey ?? "rain";
                if (lastKey == "wind") mentionsWind = true;
                else if (lastKey == "clouds") mentionsClouds = true;
                else mentionsRain = true;
            }

            if (mentionsRain)
            {
                bool activeRain = context?.GetEvent("rain")?.IsActive == true || snapshot.Weather.RainIntensity > 0.02f;
                if (TryExtractPercentage(lower, out float pct))
                {
                    return new SimulationCommand
                    {
                        Intent = activeRain ? InteractionIntentType.IntensityChange : InteractionIntentType.NewEvent,
                        Action = CommandActionType.SetRain,
                        Value = pct,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = $"Set rainfall intensity to {Mathf.RoundToInt(pct * 100f)}%."
                    };
                }

                if (ContainsAny(lower, "heavy", "torrential", "severe", "storm", "شدید"))
                {
                    return new SimulationCommand
                    {
                        Intent = activeRain ? InteractionIntentType.IntensityChange : InteractionIntentType.NewEvent,
                        Action = CommandActionType.SetRain,
                        Value = 0.88f,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = "Set heavy rainfall intensity (88%)."
                    };
                }

                if (ContainsAny(lower, "light", "drizzle", "gentle", "ملایم", "نم‌نم"))
                {
                    return new SimulationCommand
                    {
                        Intent = activeRain ? InteractionIntentType.IntensityChange : InteractionIntentType.NewEvent,
                        Action = CommandActionType.SetRain,
                        Value = 0.28f,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = "Set light rainfall intensity (28%)."
                    };
                }

                if (ContainsAny(lower, "moderate", "medium", "متوسط"))
                {
                    return new SimulationCommand
                    {
                        Intent = activeRain ? InteractionIntentType.IntensityChange : InteractionIntentType.NewEvent,
                        Action = CommandActionType.SetRain,
                        Value = 0.55f,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = "Set moderate rainfall intensity (55%)."
                    };
                }

                if (isIncrease || isDecrease)
                {
                    float delta = isIncrease ? 0.25f : -0.25f;
                    return new SimulationCommand
                    {
                        Intent = InteractionIntentType.IntensityChange,
                        Action = CommandActionType.AdjustRainDelta,
                        Value = delta,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = $"{(isIncrease ? "Increase" : "Decrease")} existing rainfall intensity by 25%."
                    };
                }

                return new SimulationCommand
                {
                    Intent = activeRain ? InteractionIntentType.IntensityChange : InteractionIntentType.NewEvent,
                    Action = CommandActionType.SetRain,
                    Value = 0.60f,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Start moderate rainfall (60%)."
                };
            }

            if (mentionsWind)
            {
                bool activeWind = context?.GetEvent("wind")?.IsActive == true;
                if (TryExtractPercentage(lower, out float pct))
                {
                    return new SimulationCommand
                    {
                        Intent = activeWind ? InteractionIntentType.IntensityChange : InteractionIntentType.NewEvent,
                        Action = CommandActionType.SetWind,
                        Value = pct,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = $"Set wind intensity to {Mathf.RoundToInt(pct * 100f)}%."
                    };
                }

                if (isIncrease || isDecrease)
                {
                    return new SimulationCommand
                    {
                        Intent = InteractionIntentType.IntensityChange,
                        Action = CommandActionType.AdjustWindDelta,
                        Value = isIncrease ? 0.25f : -0.25f,
                        RawInput = rawInput,
                        SourceLabel = sourceLabel,
                        InterpretationSummary = $"{(isIncrease ? "Increase" : "Decrease")} existing wind intensity by 25%."
                    };
                }

                float val = ContainsAny(lower, "strong", "high", "gale", "severe", "شدید") ? 0.85f
                    : ContainsAny(lower, "light", "gentle", "breeze", "ملایم") ? 0.25f
                    : 0.55f;

                return new SimulationCommand
                {
                    Intent = activeWind ? InteractionIntentType.IntensityChange : InteractionIntentType.NewEvent,
                    Action = CommandActionType.SetWind,
                    Value = val,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = $"Set wind intensity to {Mathf.RoundToInt(val * 100f)}%."
                };
            }

            if (mentionsClouds)
            {
                float val = TryExtractPercentage(lower, out float pct) ? pct
                    : ContainsAny(lower, "overcast", "heavy", "thick", "dark", "کامل") ? 0.90f
                    : ContainsAny(lower, "clear", "sunny", "none", "صاف") ? 0.10f
                    : 0.65f;

                return new SimulationCommand
                {
                    Intent = InteractionIntentType.NewEvent,
                    Action = CommandActionType.SetClouds,
                    Value = val,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = $"Set cloud coverage to {Mathf.RoundToInt(val * 100f)}%."
                };
            }

            return MakeUnknown(rawInput, sourceLabel, "Local test interpreter did not recognize a supported weather, drainage, clock, or zone command.");
        }

        private static SimulationCommand HandleNegativeStatement(
            string rawInput, string lower, SimulationSnapshot snapshot, InteractionContext context, string sourceLabel)
        {
            if (ContainsAny(lower, "rain", "باران"))
            {
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.NegativeStatement,
                    Action = CommandActionType.AcknowledgeNegation,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Acknowledged negative constraint on rain.",
                    ResponseMessage = snapshot.Weather.RainIntensity > 0.02f
                        ? "Understood (negative statement). Note: rain is currently active; say 'stop rain' to cancel it."
                        : "Understood: keeping rainfall inactive."
                };
            }

            if (ContainsAny(lower, "flood", "سیل"))
            {
                var z04 = snapshot.GetZone(ZoneId.Z04_DrainageChannel);
                string advice = z04.Obstructed
                    ? "Warning: Z04 Drainage Channel is currently obstructed, so flooding risk remains elevated unless cleared."
                    : "Understood: Z04 Drainage Channel remains clear to minimize flood buildup.";
                return new SimulationCommand
                {
                    Intent = InteractionIntentType.NegativeStatement,
                    Action = CommandActionType.AcknowledgeNegation,
                    RawInput = rawInput,
                    SourceLabel = sourceLabel,
                    InterpretationSummary = "Acknowledged negative constraint regarding flooding.",
                    ResponseMessage = advice
                };
            }

            return new SimulationCommand
            {
                Intent = InteractionIntentType.NegativeStatement,
                Action = CommandActionType.AcknowledgeNegation,
                RawInput = rawInput,
                SourceLabel = sourceLabel,
                InterpretationSummary = "Acknowledged negative statement; no simulation event was created.",
                ResponseMessage = "Negative statement noted; world state left unchanged."
            };
        }

        private static SimulationCommand BuildQuestionResponse(string rawInput, string lower, SimulationSnapshot snapshot, string sourceLabel)
        {
            var z03 = snapshot.GetZone(ZoneId.Z03_LowRoad);
            var z04 = snapshot.GetZone(ZoneId.Z04_DrainageChannel);
            var z05 = snapshot.GetZone(ZoneId.Z05_River);

            string answer;
            if (ContainsAny(lower, "why", "cause", "چرا"))
            {
                answer = snapshot.LatestCausalSummary;
            }
            else if (ContainsAny(lower, "flood", "road", "z03", "سیل", "جاده"))
            {
                answer = $"Z03 Low Road: {z03.GetSurfaceConditionLabel()} | Water Level {z03.WaterLevel:F2}m | Moisture {z03.SoilMoisture * 100f:F0}% | Mud {z03.MudIntensity * 100f:F0}%.";
            }
            else if (ContainsAny(lower, "channel", "drain", "z04", "کانال"))
            {
                answer = $"Z04 Drainage Channel: {(z04.Obstructed ? $"Obstructed ({z04.ObstructionCause})" : "Clear")} | Water Level {z04.WaterLevel:F2}m | Capacity {z04.DrainageCapacity:F3}.";
            }
            else if (ContainsAny(lower, "river", "z05", "رود"))
            {
                answer = $"Z05 River: Water Level {z05.WaterLevel:F2}m | Incoming {z05.IncomingFlow:F3} | Outflow {z05.Runoff:F3}.";
            }
            else
            {
                answer = BuildEnvironmentSummary(snapshot);
            }

            return new SimulationCommand
            {
                Intent = InteractionIntentType.Question,
                Action = CommandActionType.AnswerQuestion,
                RawInput = rawInput,
                SourceLabel = sourceLabel,
                InterpretationSummary = "Answered environmental query from live simulation snapshot.",
                ResponseMessage = answer
            };
        }

        private static SimulationCommand BuildPredictionResponse(string rawInput, string lower, SimulationSnapshot snapshot, string sourceLabel)
        {
            var z02 = snapshot.GetZone(ZoneId.Z02_ForestSlope);
            var z03 = snapshot.GetZone(ZoneId.Z03_LowRoad);
            var z04 = snapshot.GetZone(ZoneId.Z04_DrainageChannel);

            string forecast;
            if (snapshot.Weather.RainIntensity > 0.35f && z04.Obstructed)
            {
                forecast = "Prediction: With active rain and Z04 Drainage Channel obstructed, backwater will continue flooding Z03 Low Road.";
            }
            else if (snapshot.Weather.RainIntensity > 0.35f && z02.SoilSaturation > 0.7f)
            {
                forecast = snapshot.Weather.WindIntensity >= 0.7f
                    ? "Prediction: Saturated slopes plus high wind risk debris obstruction in Z04, which would trigger Low Road flooding."
                    : "Prediction: Saturated Z02 Forest Slope runoff will elevate Z04 Channel and Z05 River levels while Z03 stays muddy/wet.";
            }
            else if (snapshot.Weather.RainIntensity <= 0.02f && (z03.SurfaceWater > 0.02f || z04.SurfaceWater > 0.03f))
            {
                forecast = z04.Obstructed
                    ? "Prediction: Drainage is bottlenecked by Z04 obstruction; road water will drain slowly until the culvert is cleared."
                    : "Prediction: Surface water will gradually drain through Z04 into Z05 River, followed by slow soil drying.";
            }
            else
            {
                forecast = "Prediction: Current conditions are stable; moderate rain will soak soil first before generating runoff.";
            }

            return new SimulationCommand
            {
                Intent = InteractionIntentType.Prediction,
                Action = CommandActionType.PredictOutcome,
                RawInput = rawInput,
                SourceLabel = sourceLabel,
                InterpretationSummary = "Evaluated qualitative hydrological projection from current snapshot.",
                ResponseMessage = forecast
            };
        }

        private static string BuildEnvironmentSummary(SimulationSnapshot snapshot)
        {
            var z01 = snapshot.GetZone(ZoneId.Z01_UpstreamHill);
            var z02 = snapshot.GetZone(ZoneId.Z02_ForestSlope);
            var z03 = snapshot.GetZone(ZoneId.Z03_LowRoad);
            var z04 = snapshot.GetZone(ZoneId.Z04_DrainageChannel);
            var z05 = snapshot.GetZone(ZoneId.Z05_River);

            return $"Weather: Rain {snapshot.Weather.RainIntensity * 100f:F0}%, Wind {snapshot.Weather.WindIntensity * 100f:F0}%, Clouds {snapshot.Weather.CloudCoverage * 100f:F0}%. "
                 + $"Z01 {z01.GetSurfaceConditionLabel()}, Z02 {z02.GetSurfaceConditionLabel()}, Z03 {z03.GetSurfaceConditionLabel()} ({z03.WaterLevel:F2}m), "
                 + $"Z04 {(z04.Obstructed ? "Obstructed" : "Clear")} ({z04.WaterLevel:F2}m), Z05 River {z05.WaterLevel:F2}m.";
        }

        private static SimulationCommand MakeUnknown(string rawInput, string sourceLabel, string message)
        {
            return new SimulationCommand
            {
                Intent = InteractionIntentType.Unknown,
                Action = CommandActionType.None,
                IsValidated = false,
                RawInput = rawInput,
                SourceLabel = sourceLabel,
                InterpretationSummary = "Unrecognized input.",
                ResponseMessage = message
            };
        }

        private static bool IsQuestion(string lower)
        {
            return lower.Contains("?") ||
                   lower.StartsWith("why ") ||
                   lower.StartsWith("what ") ||
                   lower.StartsWith("how ") ||
                   lower.StartsWith("is ") ||
                   lower.Contains("چرا");
        }

        private static bool IsPrediction(string lower)
        {
            return ContainsAny(lower, "will ", "what happens", "if it keeps", "predict", "forecast", "going to flood", "پیش‌بینی");
        }

        private static bool TryParseZoneTarget(string lower, out ZoneId zone)
        {
            if (ContainsAny(lower, "z01", "upstream", "hill")) { zone = ZoneId.Z01_UpstreamHill; return true; }
            if (ContainsAny(lower, "z02", "forest", "slope")) { zone = ZoneId.Z02_ForestSlope; return true; }
            if (ContainsAny(lower, "z03", "road")) { zone = ZoneId.Z03_LowRoad; return true; }
            if (ContainsAny(lower, "z04", "channel", "drain")) { zone = ZoneId.Z04_DrainageChannel; return true; }
            if (ContainsAny(lower, "z05", "river")) { zone = ZoneId.Z05_River; return true; }
            zone = ZoneId.Z01_UpstreamHill;
            return false;
        }

        private static bool TryExtractPercentage(string lower, out float value01)
        {
            var match = Regex.Match(lower, @"(\d+(?:\.\d+)?)\s*%");
            if (match.Success && float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float pct))
            {
                value01 = Mathf.Clamp01(pct / 100f);
                return true;
            }

            if (Regex.IsMatch(lower, @"\b(to|at)\s+(\d+(?:\.\d+)?)\b"))
            {
                var numMatch = Regex.Match(lower, @"\b(?:to|at)\s+(\d+(?:\.\d+)?)\b");
                if (numMatch.Success && float.TryParse(numMatch.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
                {
                    value01 = val > 1.0f ? Mathf.Clamp01(val / 100f) : Mathf.Clamp01(val);
                    return true;
                }
            }

            value01 = 0f;
            return false;
        }

        private static bool TryExtractNumber(string lower, out float number)
        {
            var match = Regex.Match(lower, @"(\d+(?:\.\d+)?)");
            if (match.Success && float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
            {
                number = val;
                return true;
            }

            number = 0f;
            return false;
        }

        private static bool ContainsAny(string text, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
            {
                if (text.Contains(needles[i])) return true;
            }
            return false;
        }
    }
}
