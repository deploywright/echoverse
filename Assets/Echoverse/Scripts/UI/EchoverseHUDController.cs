using System;
using System.Collections.Generic;
using Echoverse.AI;
using Echoverse.Commands;
using Echoverse.Core;
using Echoverse.Environment;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Echoverse.UI
{
    public enum InteractionTab
    {
        Voice = 0,
        Soundscape = 1,
        Manual = 2
    }

    /// <summary>
    /// Controls the Echoverse desktop UI Toolkit interface across Top Nav, Left Interaction Tabs,
    /// Right Environment Inspector, Bottom Causal Event Timeline, Settings, and Presentation Mode.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class EchoverseHUDController : MonoBehaviour
    {
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private EchoverseWorldController worldController;
        [SerializeField] private EnvironmentMaterialBinder materialBinder;
        [SerializeField] private ZoneHighlightVisual zoneHighlight;

        public VisualElement Root { get; private set; }
        public InteractionTab ActiveTab { get; private set; } = InteractionTab.Manual;
        public bool IsPresentationMode { get; private set; }
        public bool IsSettingsOpen { get; private set; }

        private VisualElement _topNav;
        private VisualElement _leftPanel;
        private VisualElement _rightPanel;
        private VisualElement _bottomTimeline;
        private VisualElement _settingsPopover;
        private VisualElement _presentationOverlay;

        private Button _btnModeSandbox;
        private Button _btnModeScenario;
        private VisualElement _statusPill;
        private Label _lblSimStatus;
        private Label _lblSimClock;
        private Label _lblRealClock;
        private Label _lblSpeedBadge;
        private Button _btnPauseResume;
        private Button _btnResetTop;
        private Button _btnSpeed025;
        private Button _btnSpeed1;
        private Button _btnSpeed5;
        private Button _btnSpeed15;
        private Button _btnDefaultCamera;
        private Button _btnPresentation;
        private Button _btnSettings;

        // Left Tabs
        private Button _tabBtnVoice;
        private Button _tabBtnSound;
        private Button _tabBtnManual;
        private VisualElement _tabVoice;
        private VisualElement _tabSound;
        private VisualElement _tabManual;

        // Voice & NL
        private Label _lblSttStatus;
        private DropdownField _ddMicrophone;
        private Button _btnMicRecord;
        private Button _btnRefreshMics;
        private Label _lblMicState;
        private VisualElement _micLevelFill;
        private Label _lblRecognizedText;
        private TextField _txtCommandInput;
        private Button _btnSendCommand;
        private Label _lblCmdStatus;
        private Label _lblCmdResult;
        private VisualElement _cmdHistoryList;

        // Soundscape
        private Label _lblSoundProviderStatus;
        private TextField _txtAudioPath;
        private Button _btnBrowseAudio;
        private Button _btnLoadAudio;
        private Button _btnLoadSampleAudio;
        private Label _lblClipTitle;
        private Label _lblClipTime;
        private WaveformVisualElement _waveform;
        private VisualElement _audioLevelFill;
        private Button _btnAudioPlayPause;
        private Button _btnAudioStop;
        private Label _lblSoundAnalysis;

        // Manual
        private Label _lblScenarioStep;
        private Slider _sldRain;
        private Slider _sldWind;
        private Slider _sldClouds;
        private Slider _sldSpeed;
        private Label _lblRainVal;
        private Label _lblWindVal;
        private Label _lblCloudsVal;
        private Label _lblSpeedVal;
        private Button _btnThunder;
        private Button _btnObstruction;
        private Button _btnResetManual;

        // Right Zone Inspector
        private readonly Button[] _zoneRowBtns = new Button[ZoneMetadata.ZoneCount];
        private readonly Label[] _zoneRowBadges = new Label[ZoneMetadata.ZoneCount];
        private Button _btnFocusZone;
        private Label _lblZoneTitle;
        private Label _lblZoneElev;
        private Label _lblZonePurpose;
        private Label _lblZoneCondition;
        private Label _valMoisture;
        private VisualElement _barMoisture;
        private Label _valSaturation;
        private VisualElement _barSaturation;
        private Label _valWaterLevel;
        private VisualElement _barWaterLevel;
        private Label _valRunoff;
        private VisualElement _barRunoff;
        private Label _valWetness;
        private VisualElement _barWetness;
        private Label _valMud;
        private VisualElement _barMud;
        private Label _lblDrainageState;

        // Bottom Causal & Timeline
        private Label _lblCausalExplanation;
        private ScrollView _timelineScroll;
        private int _lastEventSeqRendered = -1;
        private int _lastEventCountRendered = -1;

        // Settings
        private Button _btnCloseSettings;
        private Toggle _tglZoneHighlight;
        private Label _lblProviderSummary;

        // Presentation Overlay
        private Label _lblPresClock;
        private Button _btnExitPresentation;
        private Label _lblPresToastTitle;
        private Label _lblPresToastCausal;

        private bool _suppressCallbacks;
        private float _nextUiRefreshTime;
        private const float UiRefreshInterval = 0.055f; // ~18 Hz throttled label updates to minimize GC

        private void OnEnable()
        {
            if (uiDocument == null) uiDocument = GetComponent<UIDocument>();
            if (worldController == null) worldController = FindAnyObjectByType<EchoverseWorldController>();
            if (materialBinder == null) materialBinder = FindAnyObjectByType<EnvironmentMaterialBinder>();
            if (zoneHighlight == null) zoneHighlight = FindAnyObjectByType<ZoneHighlightVisual>();

            BindVisualTree();
        }

        private void Start()
        {
            if (worldController != null)
            {
                if (worldController.CameraController != null)
                {
                    worldController.CameraController.OnZoneClickedInWorld += OnWorldZoneClicked;
                }
                if (worldController.SoundscapeService != null)
                {
                    worldController.SoundscapeService.OnClipLoaded += RefreshSoundscapeInfo;
                    worldController.SoundscapeService.OnAnalysisCompleted += OnSoundAnalysisUpdated;
                    worldController.SoundscapeService.OnLoadError += OnSoundLoadError;
                }
                if (worldController.MicrophoneService != null)
                {
                    worldController.MicrophoneService.OnDevicesRefreshed += RefreshMicrophones;
                }
            }

            RefreshMicrophones();
            RefreshProviderBadges();
            SetActiveTab(InteractionTab.Manual);
            RefreshAll();
        }

        private void OnDestroy()
        {
            if (worldController != null)
            {
                if (worldController.CameraController != null)
                {
                    worldController.CameraController.OnZoneClickedInWorld -= OnWorldZoneClicked;
                }
                if (worldController.SoundscapeService != null)
                {
                    worldController.SoundscapeService.OnClipLoaded -= RefreshSoundscapeInfo;
                    worldController.SoundscapeService.OnAnalysisCompleted -= OnSoundAnalysisUpdated;
                    worldController.SoundscapeService.OnLoadError -= OnSoundLoadError;
                }
                if (worldController.MicrophoneService != null)
                {
                    worldController.MicrophoneService.OnDevicesRefreshed -= RefreshMicrophones;
                }
            }
        }

        private void Update()
        {
            var kb = Keyboard.current;
            // Use F6 for legacy Presentation toggle so F8/F9/F10 stay conflict-free for DevFootageRecorder.
            if (kb != null && kb.f6Key.wasPressedThisFrame)
            {
                SetPresentationMode(!IsPresentationMode);
            }

            if (Time.unscaledTime >= _nextUiRefreshTime)
            {
                _nextUiRefreshTime = Time.unscaledTime + UiRefreshInterval;
                RefreshAll();
            }
        }

        private void BindVisualTree()
        {
            if (uiDocument == null) return;
            Root = uiDocument.rootVisualElement;
            if (Root == null) return;

            _topNav = Root.Q("top-nav");
            _leftPanel = Root.Q("left-panel");
            _rightPanel = Root.Q("right-panel");
            _bottomTimeline = Root.Q("bottom-timeline");
            _settingsPopover = Root.Q("settings-popover");
            _presentationOverlay = Root.Q("presentation-overlay");

            _btnModeSandbox = Root.Q<Button>("btn-mode-sandbox");
            _btnModeScenario = Root.Q<Button>("btn-mode-scenario");
            _statusPill = Root.Q("status-pill");
            _lblSimStatus = Root.Q<Label>("lbl-sim-status");
            _lblSimClock = Root.Q<Label>("lbl-sim-clock");
            _lblRealClock = Root.Q<Label>("lbl-real-clock");
            _lblSpeedBadge = Root.Q<Label>("lbl-speed-badge");
            _btnPauseResume = Root.Q<Button>("btn-pause-resume");
            _btnResetTop = Root.Q<Button>("btn-reset-top");
            _btnSpeed025 = Root.Q<Button>("btn-speed-025");
            _btnSpeed1 = Root.Q<Button>("btn-speed-1");
            _btnSpeed5 = Root.Q<Button>("btn-speed-5");
            _btnSpeed15 = Root.Q<Button>("btn-speed-15");
            _btnDefaultCamera = Root.Q<Button>("btn-default-camera");
            _btnPresentation = Root.Q<Button>("btn-presentation");
            _btnSettings = Root.Q<Button>("btn-settings");

            _tabBtnVoice = Root.Q<Button>("tab-btn-voice");
            _tabBtnSound = Root.Q<Button>("tab-btn-sound");
            _tabBtnManual = Root.Q<Button>("tab-btn-manual");
            _tabVoice = Root.Q("tab-voice");
            _tabSound = Root.Q("tab-sound");
            _tabManual = Root.Q("tab-manual");

            _lblSttStatus = Root.Q<Label>("lbl-stt-status");
            _ddMicrophone = Root.Q<DropdownField>("dd-microphone");
            _btnMicRecord = Root.Q<Button>("btn-mic-record");
            _btnRefreshMics = Root.Q<Button>("btn-refresh-mics");
            _lblMicState = Root.Q<Label>("lbl-mic-state");
            _micLevelFill = Root.Q("mic-level-fill");
            _lblRecognizedText = Root.Q<Label>("lbl-recognized-text");
            _txtCommandInput = Root.Q<TextField>("txt-command-input");
            _btnSendCommand = Root.Q<Button>("btn-send-command");
            _lblCmdStatus = Root.Q<Label>("lbl-cmd-status");
            _lblCmdResult = Root.Q<Label>("lbl-cmd-result");
            _cmdHistoryList = Root.Q("cmd-history-list");

            _lblSoundProviderStatus = Root.Q<Label>("lbl-sound-provider-status");
            _txtAudioPath = Root.Q<TextField>("txt-audio-path");
            _btnBrowseAudio = Root.Q<Button>("btn-browse-audio");
            _btnLoadAudio = Root.Q<Button>("btn-load-audio");
            _btnLoadSampleAudio = Root.Q<Button>("btn-load-sample-audio");
            _lblClipTitle = Root.Q<Label>("lbl-clip-title");
            _lblClipTime = Root.Q<Label>("lbl-clip-time");
            _waveform = Root.Q<WaveformVisualElement>("soundscape-waveform");
            _audioLevelFill = Root.Q("audio-level-fill");
            _btnAudioPlayPause = Root.Q<Button>("btn-audio-play-pause");
            _btnAudioStop = Root.Q<Button>("btn-audio-stop");
            _lblSoundAnalysis = Root.Q<Label>("lbl-sound-analysis");

            _lblScenarioStep = Root.Q<Label>("lbl-scenario-step");
            _sldRain = Root.Q<Slider>("sld-rain");
            _sldWind = Root.Q<Slider>("sld-wind");
            _sldClouds = Root.Q<Slider>("sld-clouds");
            _sldSpeed = Root.Q<Slider>("sld-speed");
            _lblRainVal = Root.Q<Label>("lbl-rain-val");
            _lblWindVal = Root.Q<Label>("lbl-wind-val");
            _lblCloudsVal = Root.Q<Label>("lbl-clouds-val");
            _lblSpeedVal = Root.Q<Label>("lbl-speed-val");
            _btnThunder = Root.Q<Button>("btn-thunder");
            _btnObstruction = Root.Q<Button>("btn-obstruction");
            _btnResetManual = Root.Q<Button>("btn-reset-manual");

            for (int i = 0; i < ZoneMetadata.ZoneCount; i++)
            {
                int idx = i;
                _zoneRowBtns[i] = Root.Q<Button>($"btn-zone-{i + 1}");
                _zoneRowBadges[i] = Root.Q<Label>($"badge-zone-{i + 1}");
                if (_zoneRowBtns[i] != null)
                {
                    _zoneRowBtns[i].clicked += () => SelectZone((ZoneId)idx, focusCamera: false);
                }
            }

            _btnFocusZone = Root.Q<Button>("btn-focus-zone");
            _lblZoneTitle = Root.Q<Label>("lbl-zone-title");
            _lblZoneElev = Root.Q<Label>("lbl-zone-elev");
            _lblZonePurpose = Root.Q<Label>("lbl-zone-purpose");
            _lblZoneCondition = Root.Q<Label>("lbl-zone-condition");
            _valMoisture = Root.Q<Label>("val-moisture");
            _barMoisture = Root.Q("bar-moisture");
            _valSaturation = Root.Q<Label>("val-saturation");
            _barSaturation = Root.Q("bar-saturation");
            _valWaterLevel = Root.Q<Label>("val-waterlevel");
            _barWaterLevel = Root.Q("bar-waterlevel");
            _valRunoff = Root.Q<Label>("val-runoff");
            _barRunoff = Root.Q("bar-runoff");
            _valWetness = Root.Q<Label>("val-wetness");
            _barWetness = Root.Q("bar-wetness");
            _valMud = Root.Q<Label>("val-mud");
            _barMud = Root.Q("bar-mud");
            _lblDrainageState = Root.Q<Label>("lbl-drainage-state");

            _lblCausalExplanation = Root.Q<Label>("lbl-causal-explanation");
            _timelineScroll = Root.Q<ScrollView>("timeline-scroll");

            _btnCloseSettings = Root.Q<Button>("btn-close-settings");
            _tglZoneHighlight = Root.Q<Toggle>("tgl-zone-highlight");
            _lblProviderSummary = Root.Q<Label>("lbl-provider-summary");

            _lblPresClock = Root.Q<Label>("lbl-pres-clock");
            _btnExitPresentation = Root.Q<Button>("btn-exit-presentation");
            _lblPresToastTitle = Root.Q<Label>("lbl-pres-toast-title");
            _lblPresToastCausal = Root.Q<Label>("lbl-pres-toast-causal");

            WireEvents();
        }

        private void WireEvents()
        {
            if (_btnModeSandbox != null) _btnModeSandbox.clicked += () => worldController?.SwitchMode(Echoverse.Core.SimulationMode.Sandbox);
            if (_btnModeScenario != null) _btnModeScenario.clicked += () => worldController?.SwitchMode(Echoverse.Core.SimulationMode.Scenario);

            if (_btnPauseResume != null) _btnPauseResume.clicked += () => worldController?.Engine?.Clock.TogglePause();
            if (_btnResetTop != null) _btnResetTop.clicked += HandleReset;
            if (_btnResetManual != null) _btnResetManual.clicked += HandleReset;

            if (_btnSpeed025 != null) _btnSpeed025.clicked += () => SetSpeed(0.25f);
            if (_btnSpeed1 != null) _btnSpeed1.clicked += () => SetSpeed(1f);
            if (_btnSpeed5 != null) _btnSpeed5.clicked += () => SetSpeed(5f);
            if (_btnSpeed15 != null) _btnSpeed15.clicked += () => SetSpeed(15f);

            if (_btnDefaultCamera != null) _btnDefaultCamera.clicked += () => worldController?.CameraController?.ResetToDefault();
            if (_btnFocusZone != null) _btnFocusZone.clicked += () =>
            {
                if (worldController != null) worldController.SelectZone(worldController.SelectedZone, focusCamera: true);
            };
            if (_btnPresentation != null) _btnPresentation.clicked += () => SetPresentationMode(true);
            if (_btnExitPresentation != null) _btnExitPresentation.clicked += () => SetPresentationMode(false);
            if (_btnSettings != null) _btnSettings.clicked += () => ToggleSettings(!IsSettingsOpen);
            if (_btnCloseSettings != null) _btnCloseSettings.clicked += () => ToggleSettings(false);

            if (_tglZoneHighlight != null)
            {
                _tglZoneHighlight.RegisterValueChangedCallback(evt =>
                {
                    if (zoneHighlight != null) zoneHighlight.SetVisible(evt.newValue && !IsPresentationMode);
                    if (materialBinder != null) materialBinder.SetHighlightEnabled(evt.newValue && !IsPresentationMode);
                });
            }

            if (_tabBtnVoice != null) _tabBtnVoice.clicked += () => SetActiveTab(InteractionTab.Voice);
            if (_tabBtnSound != null) _tabBtnSound.clicked += () => SetActiveTab(InteractionTab.Soundscape);
            if (_tabBtnManual != null) _tabBtnManual.clicked += () => SetActiveTab(InteractionTab.Manual);

            // Voice & NL
            if (_btnRefreshMics != null) _btnRefreshMics.clicked += () => worldController?.MicrophoneService?.RefreshDevices();
            if (_ddMicrophone != null)
            {
                _ddMicrophone.RegisterValueChangedCallback(evt => worldController?.MicrophoneService?.SelectDevice(evt.newValue));
            }
            if (_btnMicRecord != null) _btnMicRecord.clicked += ToggleMicRecording;
            if (_btnSendCommand != null) _btnSendCommand.clicked += SubmitTextCommand;
            if (_txtCommandInput != null)
            {
                _txtCommandInput.RegisterCallback<KeyDownEvent>(evt =>
                {
                    if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
                    {
                        SubmitTextCommand();
                    }
                });
            }

            BindPresetButton("btn-preset-rain", "Start heavy rain 85%");
            BindPresetButton("btn-preset-heavier", "Make it lighter");
            BindPresetButton("btn-preset-obstruct", "Block the drainage channel");
            BindPresetButton("btn-preset-why", "Why is the road flooding?");
            BindPresetButton("btn-preset-stop", "Stop the rain");

            // Soundscape
            if (_btnBrowseAudio != null) _btnBrowseAudio.clicked += BrowseAudioFile;
            if (_btnLoadAudio != null) _btnLoadAudio.clicked += () =>
            {
                if (_txtAudioPath != null) worldController?.SoundscapeService?.LoadAudioFile(_txtAudioPath.value);
            };
            if (_btnLoadSampleAudio != null) _btnLoadSampleAudio.clicked += () =>
            {
                worldController?.SoundscapeService?.LoadBuiltInNeutralTestClip();
            };
            if (_btnAudioPlayPause != null) _btnAudioPlayPause.clicked += ToggleSoundscapePlayback;
            if (_btnAudioStop != null) _btnAudioStop.clicked += () => worldController?.SoundscapeService?.Stop();

            // Manual sliders & buttons
            if (_sldRain != null)
            {
                _sldRain.RegisterValueChangedCallback(evt =>
                {
                    if (_suppressCallbacks) return;
                    worldController?.Engine?.SetRainIntensity(evt.newValue / 100f);
                });
            }
            if (_sldWind != null)
            {
                _sldWind.RegisterValueChangedCallback(evt =>
                {
                    if (_suppressCallbacks) return;
                    worldController?.Engine?.SetWindIntensity(evt.newValue / 100f);
                });
            }
            if (_sldClouds != null)
            {
                _sldClouds.RegisterValueChangedCallback(evt =>
                {
                    if (_suppressCallbacks) return;
                    worldController?.Engine?.SetCloudCoverage(evt.newValue / 100f);
                });
            }
            if (_sldSpeed != null)
            {
                _sldSpeed.RegisterValueChangedCallback(evt =>
                {
                    if (_suppressCallbacks) return;
                    worldController?.Engine?.Clock.SetTimeScale(evt.newValue);
                });
            }
            if (_btnThunder != null) _btnThunder.clicked += () => worldController?.Engine?.TriggerThunder();
            if (_btnObstruction != null)
            {
                _btnObstruction.clicked += () =>
                {
                    if (worldController == null) return;
                    bool current = worldController.Engine.GetZone(ZoneId.Z04_DrainageChannel).Obstructed;
                    worldController.Engine.SetChannelObstruction(!current, !current ? ObstructionCause.Manual : ObstructionCause.None);
                };
            }
        }

        private void BindPresetButton(string buttonName, string commandText)
        {
            var btn = Root.Q<Button>(buttonName);
            if (btn == null) return;
            btn.clicked += () =>
            {
                if (_txtCommandInput != null) _txtCommandInput.value = commandText;
                SubmitTextCommand();
            };
        }

        public void SetActiveTab(InteractionTab tab)
        {
            ActiveTab = tab;
            if (_tabVoice != null) _tabVoice.style.display = tab == InteractionTab.Voice ? DisplayStyle.Flex : DisplayStyle.None;
            if (_tabSound != null) _tabSound.style.display = tab == InteractionTab.Soundscape ? DisplayStyle.Flex : DisplayStyle.None;
            if (_tabManual != null) _tabManual.style.display = tab == InteractionTab.Manual ? DisplayStyle.Flex : DisplayStyle.None;

            _tabBtnVoice?.EnableInClassList("tab-btn--active", tab == InteractionTab.Voice);
            _tabBtnSound?.EnableInClassList("tab-btn--active", tab == InteractionTab.Soundscape);
            _tabBtnManual?.EnableInClassList("tab-btn--active", tab == InteractionTab.Manual);
        }

        public void SetPresentationMode(bool enabled)
        {
            IsPresentationMode = enabled;
            if (enabled) ToggleSettings(false);

            var devDisplay = enabled ? DisplayStyle.None : DisplayStyle.Flex;
            if (_topNav != null) _topNav.style.display = devDisplay;
            if (_leftPanel != null) _leftPanel.style.display = devDisplay;
            if (_rightPanel != null) _rightPanel.style.display = devDisplay;
            if (_bottomTimeline != null) _bottomTimeline.style.display = devDisplay;
            if (_presentationOverlay != null) _presentationOverlay.style.display = enabled ? DisplayStyle.Flex : DisplayStyle.None;

            bool highlightOn = (_tglZoneHighlight == null || _tglZoneHighlight.value) && !enabled;
            if (zoneHighlight != null) zoneHighlight.SetVisible(highlightOn);
            if (materialBinder != null) materialBinder.SetHighlightEnabled(highlightOn);
            worldController?.CameraController?.SetPresentationMode(enabled);
        }

        public void ToggleSettings(bool open)
        {
            IsSettingsOpen = open;
            if (_settingsPopover != null)
            {
                _settingsPopover.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        public void SelectZone(ZoneId zone, bool focusCamera = false)
        {
            worldController?.SelectZone(zone, focusCamera);
            RefreshAll();
        }

        public void SubmitTextCommand()
        {
            if (worldController == null || _txtCommandInput == null) return;
            SubmitNaturalLanguage(_txtCommandInput.value, "Text");
        }

        public CommandExecutionResult SubmitNaturalLanguage(string commandText, string sourceLabel = "Text")
        {
            if (worldController == null) return null;
            if (_txtCommandInput != null) _txtCommandInput.SetValueWithoutNotify(commandText);

            var res = worldController.ProcessNaturalLanguageInput(commandText, sourceLabel);
            if (res != null)
            {
                if (_lblCmdStatus != null)
                {
                    _lblCmdStatus.text = string.IsNullOrEmpty(res.ReferencedEventId)
                        ? res.StatusLabel
                        : $"{res.StatusLabel} · {res.ReferencedEventId}";
                }
                if (_lblCmdResult != null)
                {
                    _lblCmdResult.text = res.ResultMessage;
                }
            }
            RebuildCommandHistory();
            RefreshAll();
            return res;
        }

        private void ToggleMicRecording()
        {
            var mic = worldController?.MicrophoneService;
            if (mic == null) return;

            if (!mic.IsRecording)
            {
                bool started = mic.StartRecording();
                if (!started && _lblRecognizedText != null)
                {
                    _lblRecognizedText.text = "No active microphone device found or capture failed.";
                }
            }
            else
            {
                var stt = worldController.StopMicAndEvaluateSpeech("en-US");
                if (_lblRecognizedText != null)
                {
                    _lblRecognizedText.text = stt.StatusMessage;
                }
            }
        }

        private void ToggleSoundscapePlayback()
        {
            var snd = worldController?.SoundscapeService;
            if (snd == null) return;
            if (!snd.HasClip)
            {
                snd.LoadBuiltInNeutralTestClip();
            }

            if (snd.IsPlaying) snd.Pause();
            else snd.Play();
        }

        private void BrowseAudioFile()
        {
#if UNITY_EDITOR
            string selected = UnityEditor.EditorUtility.OpenFilePanel("Import Environmental Audio", "", "wav,ogg,mp3,aiff");
            if (!string.IsNullOrEmpty(selected))
            {
                if (_txtAudioPath != null) _txtAudioPath.value = selected;
                worldController?.SoundscapeService?.LoadAudioFile(selected);
            }
#else
            if (_lblSoundAnalysis != null)
            {
                _lblSoundAnalysis.text = "Enter a local .wav / .ogg / .mp3 path in the File Path field and click Import.";
            }
#endif
        }

        private void HandleReset()
        {
            worldController?.ResetEnvironment();
            _lastEventSeqRendered = -1;
            _lastEventCountRendered = -1;
            RebuildCommandHistory();
            RefreshAll();
        }

        private void SetSpeed(float speed)
        {
            worldController?.Engine?.Clock.SetTimeScale(speed);
            RefreshAll();
        }

        private void OnWorldZoneClicked(ZoneId zone)
        {
            SelectZone(zone, focusCamera: false);
        }

        private void RefreshMicrophones()
        {
            var mic = worldController?.MicrophoneService;
            if (mic == null || _ddMicrophone == null) return;

            var devs = new List<string>(mic.GetAvailableDevices());
            if (devs.Count == 0)
            {
                devs.Add("No Microphone Detected");
            }

            _ddMicrophone.choices = devs;
            _ddMicrophone.SetValueWithoutNotify(string.IsNullOrEmpty(mic.SelectedDevice) ? devs[0] : mic.SelectedDevice);
        }

        private void RefreshProviderBadges()
        {
            if (worldController == null) return;
            if (_lblSttStatus != null)
            {
                _lblSttStatus.text = $"STT: {worldController.SpeechProvider.ProviderName} · Interpreter: {worldController.ReasoningProvider.DisplayName}";
            }
            if (_lblSoundProviderStatus != null && worldController.SoundscapeService != null)
            {
                _lblSoundProviderStatus.text = $"Model: {worldController.SoundscapeService.Provider.ProviderName}";
            }
            if (_lblProviderSummary != null && worldController.SoundscapeService != null)
            {
                _lblProviderSummary.text =
                    $"• Reasoning: {worldController.ReasoningProvider.IntegrationStatusMessage}\n" +
                    $"• Speech-to-Text: {worldController.SpeechProvider.StatusMessage}\n" +
                    $"• Sound Classifier: {worldController.SoundscapeService.Provider.IntegrationStatusMessage}";
            }
        }

        private void RefreshSoundscapeInfo()
        {
            var snd = worldController?.SoundscapeService;
            if (snd == null) return;
            if (_lblClipTitle != null) _lblClipTitle.text = snd.LoadedClipName;
        }

        private void OnSoundAnalysisUpdated(SoundUnderstandingResult res)
        {
            if (res == null || _lblSoundAnalysis == null) return;
            _lblSoundAnalysis.text = $"{res.DetectedLabel}\n{res.Explanation}";
        }

        private void OnSoundLoadError(string err)
        {
            if (_lblSoundAnalysis != null) _lblSoundAnalysis.text = err;
        }

        private void RebuildCommandHistory()
        {
            if (_cmdHistoryList == null || worldController?.Context == null) return;
            _cmdHistoryList.Clear();
            var hist = worldController.Context.History;
            int start = Mathf.Max(0, hist.Count - 5);
            for (int i = hist.Count - 1; i >= start; i--)
            {
                var h = hist[i];
                var lbl = new Label($"[{SimulationClock.FormatDuration(h.SimTime)}] {h.Intent}: \"{h.InputText}\" → {h.ResultSummary}");
                lbl.AddToClassList("history-item");
                _cmdHistoryList.Add(lbl);
            }
        }

        private void RefreshAll()
        {
            if (worldController == null || worldController.Engine == null || Root == null) return;
            var engine = worldController.Engine;
            var clock = engine.Clock;
            var weather = engine.Weather;

            // Top Nav & Clock
            bool isScenario = engine.Mode == Echoverse.Core.SimulationMode.Scenario;
            _btnModeSandbox?.EnableInClassList("is-active", !isScenario);
            _btnModeScenario?.EnableInClassList("is-active", isScenario);

            _statusPill?.EnableInClassList("status-pill--paused", clock.IsPaused);
            if (_lblSimStatus != null)
            {
                _lblSimStatus.text = clock.IsPaused ? "PAUSED" : (isScenario && worldController.Scenario.IsRunning ? "SCENARIO" : "RUNNING");
            }
            if (_btnPauseResume != null) _btnPauseResume.text = clock.IsPaused ? "Resume" : "Pause";
            if (_lblSimClock != null) _lblSimClock.text = $"SIM {SimulationClock.FormatDuration(clock.SimulationTimeElapsed)}";
            if (_lblRealClock != null) _lblRealClock.text = $"REAL {SimulationClock.FormatDuration(clock.RealTimeElapsed)}";
            if (_lblSpeedBadge != null) _lblSpeedBadge.text = $"{clock.TimeScale:0.##}x";

            _btnSpeed025?.EnableInClassList("is-active", Mathf.Abs(clock.TimeScale - 0.25f) < 0.05f);
            _btnSpeed1?.EnableInClassList("is-active", Mathf.Abs(clock.TimeScale - 1f) < 0.05f);
            _btnSpeed5?.EnableInClassList("is-active", Mathf.Abs(clock.TimeScale - 5f) < 0.1f);
            _btnSpeed15?.EnableInClassList("is-active", Mathf.Abs(clock.TimeScale - 15f) < 0.2f);

            // Manual sliders sync
            _suppressCallbacks = true;
            _sldRain?.SetValueWithoutNotify(weather.RainIntensity * 100f);
            _sldWind?.SetValueWithoutNotify(weather.WindIntensity * 100f);
            _sldClouds?.SetValueWithoutNotify(weather.CloudCoverage * 100f);
            _sldSpeed?.SetValueWithoutNotify(clock.TimeScale);
            _suppressCallbacks = false;

            if (_lblRainVal != null) _lblRainVal.text = $"{Mathf.RoundToInt(weather.RainIntensity * 100f)}%";
            if (_lblWindVal != null) _lblWindVal.text = $"{Mathf.RoundToInt(weather.WindIntensity * 100f)}%";
            if (_lblCloudsVal != null) _lblCloudsVal.text = $"{Mathf.RoundToInt(weather.CloudCoverage * 100f)}%";
            if (_lblSpeedVal != null) _lblSpeedVal.text = $"{clock.TimeScale:0.##}x";

            if (_lblScenarioStep != null)
            {
                _lblScenarioStep.text = isScenario
                    ? $"Scenario: {worldController.Scenario.CurrentStepTitle}"
                    : "Mode: Free Sandbox (all controls active)";
            }

            var z04 = engine.GetZone(ZoneId.Z04_DrainageChannel);
            if (_btnObstruction != null)
            {
                _btnObstruction.text = z04.Obstructed ? "Clear Channel Obstruction (Z04)" : "Obstruct Channel (Z04)";
                _btnObstruction.EnableInClassList("is-active", z04.Obstructed);
            }

            // Mic meter
            var mic = worldController.MicrophoneService;
            if (mic != null)
            {
                if (_btnMicRecord != null) _btnMicRecord.text = mic.IsRecording ? "Stop Recording" : "Start Recording";
                if (_lblMicState != null) _lblMicState.text = mic.IsRecording ? $"Recording ({mic.RecordingDuration:F1}s)" : "Idle";
                if (_micLevelFill != null) _micLevelFill.style.width = Length.Percent(mic.CurrentInputLevel * 100f);
            }

            // Soundscape
            var snd = worldController.SoundscapeService;
            if (snd != null)
            {
                if (_btnAudioPlayPause != null) _btnAudioPlayPause.text = snd.IsPlaying ? "Pause" : "Play";
                if (_lblClipTime != null)
                {
                    _lblClipTime.text = $"{SimulationClock.FormatDuration(snd.PlaybackPosition)} / {SimulationClock.FormatDuration(snd.Duration)} (1.0x Natural Audio)";
                }
                if (_audioLevelFill != null) _audioLevelFill.style.width = Length.Percent(snd.CurrentOutputLevel * 100f);
                if (_waveform != null)
                {
                    float prog = snd.Duration > 0.01f ? snd.PlaybackPosition / snd.Duration : 0f;
                    _waveform.UpdateWaveform(snd.WaveformBars, prog, snd.CurrentOutputLevel, snd.NeutralWaveReaction);
                }
            }

            // Zone selector rows & selected inspector
            var selected = worldController.SelectedZone;
            for (int i = 0; i < ZoneMetadata.ZoneCount; i++)
            {
                var zs = engine.GetZone((ZoneId)i);
                string cond = zs.GetSurfaceConditionLabel();
                bool isCrit = cond.Contains("Flood") || cond.Contains("Blocked");
                _zoneRowBtns[i]?.EnableInClassList("is-active", i == (int)selected);
                _zoneRowBtns[i]?.EnableInClassList("zone-item--critical", isCrit && i != (int)selected);
                var badge = _zoneRowBadges[i];
                if (badge != null)
                {
                    badge.text = cond;
                    badge.EnableInClassList("zone-badge--flood", isCrit);
                    badge.EnableInClassList("zone-badge--warn", cond.Contains("Muddy") || cond.Contains("Obstruct") || cond.Contains("Surge"));
                    badge.EnableInClassList("zone-badge--wet", cond.Contains("Wet") || cond.Contains("Puddle") || cond.Contains("Drain"));
                }
            }

            var selState = engine.GetZone(selected);
            if (_lblZoneTitle != null) _lblZoneTitle.text = ZoneMetadata.GetDisplayName(selected);
            if (_lblZoneElev != null) _lblZoneElev.text = $"Elev {selState.Elevation:F2}m";
            if (_lblZonePurpose != null) _lblZonePurpose.text = ZoneMetadata.GetPurpose(selected);
            if (_lblZoneCondition != null) _lblZoneCondition.text = selState.GetSurfaceConditionLabel();

            SetMeter(_valMoisture, _barMoisture, $"{selState.SoilMoisture * 100f:F0}%", selState.SoilMoisture);
            SetMeter(_valSaturation, _barSaturation, $"{selState.SoilSaturation * 100f:F0}%", selState.SoilSaturation);
            SetMeter(_valWaterLevel, _barWaterLevel, $"{selState.WaterLevel:F2} m", Mathf.Clamp01(selState.WaterLevel / 0.85f));
            SetMeter(_valRunoff, _barRunoff, $"{selState.Runoff:F3} /s", Mathf.Clamp01(selState.Runoff / 0.16f));
            SetMeter(_valWetness, _barWetness, $"{selState.Wetness * 100f:F0}%", selState.Wetness);
            SetMeter(_valMud, _barMud, $"{selState.MudIntensity * 100f:F0}%", selState.MudIntensity);

            if (_lblDrainageState != null)
            {
                string obText = selState.Id == ZoneId.Z04_DrainageChannel
                    ? (selState.Obstructed ? $"OBSTRUCTED ({selState.ObstructionCause})" : "Clear")
                    : $"Drains via Z04 ({(z04.Obstructed ? "Z04 Obstructed" : "Normal")})";
                _lblDrainageState.text = $"Drainage: {obText} · Cap {selState.DrainageCapacity:F3}";
            }

            // Causal explanation & Timeline
            if (_lblCausalExplanation != null) _lblCausalExplanation.text = engine.LatestCausalSummary;
            RebuildTimelineIfNeeded(engine.Events);

            // Presentation Mode overlay
            if (IsPresentationMode)
            {
                if (_lblPresClock != null)
                {
                    _lblPresClock.text = $"ECHOVERSE · SIM {SimulationClock.FormatDuration(clock.SimulationTimeElapsed)} · {clock.TimeScale:0.##}x";
                }
                if (engine.Events.Count > 0)
                {
                    var latest = engine.Events[engine.Events.Count - 1];
                    if (_lblPresToastTitle != null) _lblPresToastTitle.text = $"[{latest.FormattedSimTime}] {latest.Title}";
                    if (_lblPresToastCausal != null) _lblPresToastCausal.text = latest.CausalExplanation;
                }
            }
        }

        private void RebuildTimelineIfNeeded(IReadOnlyList<SimulationEvent> events)
        {
            if (_timelineScroll == null) return;
            int count = events.Count;
            int lastSeq = count > 0 ? events[count - 1].SequenceId : -1;
            if (count == _lastEventCountRendered && lastSeq == _lastEventSeqRendered) return;

            _lastEventCountRendered = count;
            _lastEventSeqRendered = lastSeq;
            _timelineScroll.Clear();

            for (int i = count - 1; i >= 0; i--)
            {
                var ev = events[i];
                var card = new VisualElement();
                card.AddToClassList("timeline-item");
                if (ev.IsMajor) card.AddToClassList("timeline-item--major");
                switch (ev.EventType)
                {
                    case SimulationEventType.RoadFloodingStarted:
                    case SimulationEventType.ChannelObstructionOccurred:
                    case SimulationEventType.DrainageCapacityExceeded:
                        card.AddToClassList("timeline-item--critical");
                        break;
                    case SimulationEventType.WaterDrainageStarted:
                    case SimulationEventType.RoadFloodingReceded:
                    case SimulationEventType.SoilDryingStarted:
                    case SimulationEventType.ChannelObstructionCleared:
                        card.AddToClassList("timeline-item--recovery");
                        break;
                    case SimulationEventType.SaturationThresholdReached:
                    case SimulationEventType.RunoffIncreased:
                    case SimulationEventType.RiverLevelRose:
                    case SimulationEventType.SoilMoistureIncreased:
                        card.AddToClassList("timeline-item--hydro");
                        break;
                    default:
                        card.AddToClassList("timeline-item--weather");
                        break;
                }

                var header = new VisualElement();
                header.AddToClassList("timeline-item-header");

                var timeLbl = new Label(ev.FormattedSimTime);
                timeLbl.AddToClassList("timeline-time");
                header.Add(timeLbl);

                var titleLbl = new Label(ev.Title);
                titleLbl.AddToClassList("timeline-title");
                header.Add(titleLbl);

                if (ev.Zone.HasValue)
                {
                    var zoneChip = new Label(ZoneMetadata.GetCode(ev.Zone.Value));
                    zoneChip.AddToClassList("timeline-zone-chip");
                    header.Add(zoneChip);

                    var zTarget = ev.Zone.Value;
                    card.RegisterCallback<ClickEvent>(_ => SelectZone(zTarget, focusCamera: false));
                }

                var descLbl = new Label(ev.CausalExplanation);
                descLbl.AddToClassList("timeline-desc");

                card.Add(header);
                card.Add(descLbl);
                _timelineScroll.Add(card);
            }
        }

        private static void SetMeter(Label valueLabel, VisualElement fill, string text, float norm01)
        {
            if (valueLabel != null) valueLabel.text = text;
            if (fill != null) fill.style.width = Length.Percent(Mathf.Clamp01(norm01) * 100f);
        }
    }
}
