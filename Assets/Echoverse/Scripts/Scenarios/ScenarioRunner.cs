using System;
using System.Collections.Generic;
using Echoverse.Core;

namespace Echoverse.Scenarios
{
    public sealed class ScenarioStepDefinition
    {
        public float TriggerSimTimeSeconds;
        public string StepTitle;
        public Action<EnvironmentSimulationEngine> Execute;
    }

    /// <summary>
    /// Runs reproducible scenarios by feeding deterministic inputs at simulation timestamps
    /// into EnvironmentSimulationEngine. Never uses scripted visual-only animations.
    /// </summary>
    public sealed class ScenarioRunner
    {
        private readonly EnvironmentSimulationEngine _engine;
        private readonly List<ScenarioStepDefinition> _steps = new List<ScenarioStepDefinition>();
        private int _nextStepIndex;

        public bool IsRunning { get; private set; }
        public bool IsCompleted { get; private set; }
        public string ActiveScenarioName { get; private set; } = "From Dry Landscape to Flooding";
        public string CurrentStepTitle { get; private set; } = "Ready";
        public int CurrentStepNumber => _nextStepIndex;
        public int TotalSteps => _steps.Count;

        public event Action OnScenarioUpdated;

        public ScenarioRunner(EnvironmentSimulationEngine engine)
        {
            _engine = engine ?? throw new ArgumentNullException(nameof(engine));
            BuildDryToFloodingScenario();
        }

        private void BuildDryToFloodingScenario()
        {
            _steps.Clear();
            _steps.Add(new ScenarioStepDefinition
            {
                TriggerSimTimeSeconds = 1.0f,
                StepTitle = "1. Cloud coverage increases",
                Execute = e => e.SetCloudCoverage(0.68f, "Approaching storm front increases cloud coverage across the valley.")
            });
            _steps.Add(new ScenarioStepDefinition
            {
                TriggerSimTimeSeconds = 5.0f,
                StepTitle = "2. Rainfall begins",
                Execute = e => e.SetRainIntensity(0.32f, "Initial light rainfall begins over Upstream Hill and Forest Slope.")
            });
            _steps.Add(new ScenarioStepDefinition
            {
                TriggerSimTimeSeconds = 14.0f,
                StepTitle = "3. Rain intensifies & clouds thicken",
                Execute = e =>
                {
                    e.SetCloudCoverage(0.88f, "Dense storm clouds limit solar evaporation.");
                    e.SetRainIntensity(0.84f, "Storm intensifies to heavy rainfall (84%).");
                    e.SetWindIntensity(0.56f, "Storm gusts rise across Forest Slope.");
                }
            });
            _steps.Add(new ScenarioStepDefinition
            {
                TriggerSimTimeSeconds = 26.0f,
                StepTitle = "4. Gusting wind & thunder strike",
                Execute = e =>
                {
                    e.SetWindIntensity(0.82f, "Sustained strong wind rises to 82% over saturated forest terrain.");
                    e.TriggerThunder("Convective storm cell produces thunder discharge.");
                }
            });
            _steps.Add(new ScenarioStepDefinition
            {
                TriggerSimTimeSeconds = 40.0f,
                StepTitle = "5. Debris obstructs drainage channel",
                Execute = e =>
                {
                    if (!e.GetZone(ZoneId.Z04_DrainageChannel).Obstructed)
                    {
                        e.SetChannelObstruction(
                            true,
                            ObstructionCause.WindAndRunoff,
                            "Sustained high wind and saturated forest runoff swept debris into the Z04 Drainage Channel culvert.");
                    }
                }
            });
            _steps.Add(new ScenarioStepDefinition
            {
                TriggerSimTimeSeconds = 76.0f,
                StepTitle = "6. Rain stops — gradual drainage begins",
                Execute = e =>
                {
                    e.SetRainIntensity(0f, "Storm cell passes and rainfall stops; accumulated floodwater begins draining.");
                    e.SetWindIntensity(0.22f, "Wind subsides following storm passage.");
                    e.SetCloudCoverage(0.34f, "Clouds break after storm passage, allowing gradual drying.");
                }
            });
            _steps.Add(new ScenarioStepDefinition
            {
                TriggerSimTimeSeconds = 104.0f,
                StepTitle = "7. Culvert clears & valley dries",
                Execute = e =>
                {
                    if (e.GetZone(ZoneId.Z04_DrainageChannel).Obstructed)
                    {
                        e.SetChannelObstruction(
                            false,
                            ObstructionCause.None,
                            "Receding backwater and clearing restore Z04 Drainage Channel flow as remaining soil moisture dries.");
                    }
                }
            });
            _steps.Add(new ScenarioStepDefinition
            {
                TriggerSimTimeSeconds = 148.0f,
                StepTitle = "8. Scenario sequence complete",
                Execute = e =>
                {
                    IsCompleted = true;
                    IsRunning = false;
                    e.RecordExternalObservation(
                        SimulationEventType.ScenarioCompleted,
                        null,
                        "Scenario completed",
                        "From Dry Landscape to Flooding scenario completed full cycle through drainage and gradual drying.",
                        isMajor: true);
                }
            });
        }

        public void StartScenario(float defaultAcceleration = 5.0f)
        {
            _engine.Mode = SimulationMode.Scenario;
            _engine.ResetWorld(emitEvent: false);
            _nextStepIndex = 0;
            IsRunning = true;
            IsCompleted = false;
            CurrentStepTitle = "0. Dry baseline initialized";
            _engine.Clock.SetTimeScale(defaultAcceleration);
            _engine.RecordExternalObservation(
                SimulationEventType.ScenarioStarted,
                null,
                "Scenario started: Dry to Flooding",
                "Initialized reproducible scenario from dry baseline (0.08 moisture, clear sky, unobstructed channel).",
                isMajor: true);
            OnScenarioUpdated?.Invoke();
        }

        public void StopScenario()
        {
            IsRunning = false;
            CurrentStepTitle = IsCompleted ? CurrentStepTitle : "Stopped (Sandbox Control)";
            OnScenarioUpdated?.Invoke();
        }

        public void Evaluate()
        {
            if (!IsRunning || IsCompleted) return;

            float simTime = _engine.Clock.SimulationTimeElapsed;
            bool advanced = false;
            while (_nextStepIndex < _steps.Count && simTime >= _steps[_nextStepIndex].TriggerSimTimeSeconds)
            {
                var step = _steps[_nextStepIndex];
                CurrentStepTitle = step.StepTitle;
                _nextStepIndex++;
                step.Execute(_engine);
                advanced = true;
            }

            if (advanced)
            {
                OnScenarioUpdated?.Invoke();
            }
        }
    }
}
