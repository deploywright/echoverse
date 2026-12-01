using System;
using Echoverse.AI;
using Echoverse.Audio;
using Echoverse.Commands;
using Echoverse.Core;
using Echoverse.Scenarios;
using UnityEngine;

namespace Echoverse.Environment
{
    /// <summary>
    /// Root MonoBehaviour coordinator that owns the pure simulation engine, command executor,
    /// scenario runner, and drives fixed-timestep updates without coupling simulation to frame rate.
    /// </summary>
    public sealed class EchoverseWorldController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private EchoverseSimulationConfig simulationConfig;

        [Header("Audio Services")]
        [SerializeField] private MicrophoneCaptureService microphoneService;
        [SerializeField] private SoundscapePlayerService soundscapeService;

        [Header("Presenters")]
        [SerializeField] private EnvironmentMaterialBinder materialBinder;
        [SerializeField] private WaterLevelPresenter waterPresenter;
        [SerializeField] private WeatherEffectsController weatherPresenter;
        [SerializeField] private EchoverseCameraController cameraController;
        [SerializeField] private ZoneHighlightVisual zoneHighlight;

        public EnvironmentSimulationEngine Engine { get; private set; }
        public InteractionContext Context { get; private set; }
        public CommandExecutor Executor { get; private set; }
        public ScenarioRunner Scenario { get; private set; }
        public IAIReasoningProvider ReasoningProvider { get; private set; }
        public ISpeechToTextProvider SpeechProvider { get; private set; }
        public MicrophoneCaptureService MicrophoneService => microphoneService;
        public SoundscapePlayerService SoundscapeService => soundscapeService;
        public EchoverseCameraController CameraController => cameraController;
        public ZoneId SelectedZone { get; private set; } = ZoneId.Z03_LowRoad;

        public event Action<ZoneId> OnSelectedZoneChanged;
        public event Action<CommandExecutionResult> OnCommandExecuted;

        private void Awake()
        {
            if (simulationConfig == null)
            {
                simulationConfig = EchoverseSimulationConfig.CreateRuntimeDefault();
            }

            Engine = new EnvironmentSimulationEngine(simulationConfig);
            Context = new InteractionContext();
            Executor = new CommandExecutor(Engine, Context);
            Scenario = new ScenarioRunner(Engine);
            ReasoningProvider = new LocalRuleBasedInterpreter();
            SpeechProvider = new UnconfiguredSpeechProvider();

            if (microphoneService == null) microphoneService = GetComponentInChildren<MicrophoneCaptureService>();
            if (soundscapeService == null) soundscapeService = GetComponentInChildren<SoundscapePlayerService>();
            if (materialBinder == null) materialBinder = GetComponentInChildren<EnvironmentMaterialBinder>();
            if (waterPresenter == null) waterPresenter = GetComponentInChildren<WaterLevelPresenter>();
            if (weatherPresenter == null) weatherPresenter = GetComponentInChildren<WeatherEffectsController>();
            if (cameraController == null) cameraController = FindAnyObjectByType<EchoverseCameraController>();
            if (zoneHighlight == null) zoneHighlight = GetComponentInChildren<ZoneHighlightVisual>();

            Executor.OnZoneFocusRequested += HandleZoneFocusRequested;
            Engine.OnEventEmitted += HandleSimulationEvent;
            if (soundscapeService != null)
            {
                soundscapeService.OnAnalysisCompleted += HandleSoundAnalysis;
            }
        }

        private void Start()
        {
            SelectZone(SelectedZone, focusCamera: false);
            PushVisualState();
        }

        private void OnDestroy()
        {
            if (Executor != null) Executor.OnZoneFocusRequested -= HandleZoneFocusRequested;
            if (Engine != null) Engine.OnEventEmitted -= HandleSimulationEvent;
            if (soundscapeService != null) soundscapeService.OnAnalysisCompleted -= HandleSoundAnalysis;
        }

        private void FixedUpdate()
        {
            if (Engine == null) return;
            int steps = Engine.AdvanceRealTime(Time.fixedDeltaTime);
            if (steps > 0)
            {
                Scenario.Evaluate();
            }
        }

        private void LateUpdate()
        {
            PushVisualState();
        }

        private void PushVisualState()
        {
            if (Engine == null) return;
            var snapshot = Engine.CaptureSnapshot();
            if (materialBinder != null) materialBinder.ApplySnapshot(snapshot, SelectedZone);
            if (waterPresenter != null) waterPresenter.ApplySnapshot(snapshot);
            if (weatherPresenter != null) weatherPresenter.ApplySnapshot(snapshot);
        }

        public CommandExecutionResult ProcessNaturalLanguageInput(string text, string sourceLabel = "Text")
        {
            var snapshot = Engine.CaptureSnapshot();
            var cmd = ReasoningProvider.InterpretCommand(text, snapshot, Context, sourceLabel);
            var result = Executor.Execute(cmd);
            OnCommandExecuted?.Invoke(result);
            return result;
        }

        public SpeechRecognitionResult StopMicAndEvaluateSpeech(string preferredLanguage = "en-US")
        {
            if (microphoneService == null)
            {
                return new SpeechRecognitionResult
                {
                    Status = SpeechRecognitionStatus.Failed,
                    LanguageCode = preferredLanguage,
                    StatusMessage = "Microphone service is not attached."
                };
            }

            var clip = microphoneService.StopRecording();
            var stt = SpeechProvider.Transcribe(clip, preferredLanguage);
            if (stt.Status == SpeechRecognitionStatus.Ready && !string.IsNullOrWhiteSpace(stt.RecognizedText))
            {
                ProcessNaturalLanguageInput(stt.RecognizedText, "Voice");
            }
            return stt;
        }

        public void SelectZone(ZoneId zone, bool focusCamera = false)
        {
            SelectedZone = zone;
            if (zoneHighlight != null)
            {
                zoneHighlight.HighlightZone(zone);
            }
            if (focusCamera && cameraController != null)
            {
                cameraController.FocusOnZone(zone);
            }
            OnSelectedZoneChanged?.Invoke(zone);
        }

        public void SwitchMode(Echoverse.Core.SimulationMode mode)
        {
            if (mode == Echoverse.Core.SimulationMode.Scenario)
            {
                Scenario.StartScenario(5.0f);
            }
            else
            {
                Scenario.StopScenario();
                Engine.Mode = Echoverse.Core.SimulationMode.Sandbox;
            }
        }

        public void ResetEnvironment()
        {
            Scenario.StopScenario();
            Engine.Mode = Echoverse.Core.SimulationMode.Sandbox;
            Engine.ResetWorld(emitEvent: true);
            Context.Reset();
            PushVisualState();
        }

        private void HandleZoneFocusRequested(ZoneId zone)
        {
            SelectZone(zone, focusCamera: true);
        }

        private void HandleSimulationEvent(SimulationEvent ev)
        {
            if (ev.EventType == SimulationEventType.ThunderTriggered && weatherPresenter != null)
            {
                weatherPresenter.PlayThunderAudio();
            }
        }

        private void HandleSoundAnalysis(SoundUnderstandingResult result)
        {
            if (result == null) return;
            if (!result.ShouldAffectEnvironment)
            {
                Engine.RecordExternalObservation(
                    SimulationEventType.UnknownAudioObserved,
                    null,
                    "Soundscape analyzed (unclassified)",
                    result.Explanation,
                    isMajor: false);
            }
        }
    }
}
