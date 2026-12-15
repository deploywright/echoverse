using System;
using System.Collections.Generic;
using System.Text;
using Echoverse.Exploration;
using Echoverse.Systems;
using Echoverse.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Echoverse.UI
{
    /// <summary>
    /// Full UI Toolkit controller for the 16-system Echoverse World Engine.
    /// Every control dispatches validated WorldActionRequest calls through WorldEngineHub.
    /// </summary>
    public sealed class EchoverseWorldHUDController : MonoBehaviour
    {
        public UIDocument document;
        public WorldScenarioDirector scenarioDirector;
        public MusicReactiveController musicController;

        private VisualElement _root;
        private VisualElement _topBar, _mainRow, _bottomBar, _devOverlay, _presOverlayGroup, _presCaptionBar;
        private VisualElement _leftPanel, _timelineDrawer, _barScenarioFill;
        private VisualElement _barBass, _barMid, _barHigh;
        private Button _btnExitPresentation, _btnPause, _btnQualityPreset, _btnToggleLeft, _btnRestoreLeft, _btnToggleTimeline;
        private Label _lblSummaryPill, _lblFpsPill, _lblHydroReadout, _lblTerrainReadout, _lblMechReadout, _lblWildlifeReadout, _lblFftReadout;
        private Label _lblScenarioName, _lblScenarioStage;
        private Label _lblInspectTitle, _lblInspectDesc, _lblInspectState;
        private Label _lblCausalLatest, _lblCausalHistory;
        private Label _lblDevMetrics, _lblDevLastAction;
        private Label _lblPresScenario, _lblPresCaption;
        private TextField _txtHudSearch;
        private VisualElement _exploreHudLayer, _explorePromptBox, _settingsModal;
        private Label _lblExploreMode, _lblExploreStatus, _lblExplorePrompt;
        private Button _btnSettingsQuality;

        private Slider _sldRain, _sldSnow, _sldHail, _sldWind, _sldWindDir, _sldFog, _sldTimeHour, _sldTempOffset, _sldWaterGate, _sldMusicIntensity, _sldMusicProgress, _sldFireFuel;
        private Toggle _tglAutoTime, _tglAutoSeason, _tglAutoCamCue, _tglDrainBlock, _tglFireExposed, _tglFireSheltered, _tglFireBrush;
        private Toggle _tglJamWindmill, _tglJamWaterwheel, _tglVillageDoors;
        private bool _presShowCaptions = true;
        private bool _presHideAllUi;
        private bool _timelineExpanded;
        private bool _leftCollapsed;
        private readonly List<Button> _filterableWorldButtons = new List<Button>();

        private readonly Dictionary<string, VisualElement> _tabPages = new Dictionary<string, VisualElement>();
        private readonly Dictionary<string, Button> _tabButtons = new Dictionary<string, Button>();
        private readonly Dictionary<SpecialEventType, Toggle> _eventToggles = new Dictionary<SpecialEventType, Toggle>();

        private Button _btnModeSandbox, _btnModeScenarios, _btnModeDeveloper;
        private bool _devOpen;
        private bool _suppressUiCallbacks;
        private float _fpsSmoothed = 60f;
        private float _uiRefreshTimer;
        private PlayerCharacterController _cachedPlayer;
        private HorseMountSystem _cachedHorseMount;

        public WorldRegionId ResolveLiveExplorerRegion()
        {
            var hub = WorldEngineHub.Instance;
            var mgr = ExperienceModeManager.Instance;
            if (mgr != null && mgr.CurrentMode == ExperienceMode.WorldDirectorMode && hub?.Core != null)
                return hub.Core.FocusedRegion;

            if (_cachedPlayer == null)
                _cachedPlayer = FindFirstObjectByType<PlayerCharacterController>();

            Vector3 refPos = Vector3.zero;
            if (_cachedPlayer != null && (mgr == null || !mgr.AllowsFreeCameraOrCreativeBypass))
            {
                refPos = _cachedPlayer.transform.position;
            }
            else if (Camera.main != null)
            {
                refPos = Camera.main.transform.position;
            }
            else if (_cachedPlayer != null)
            {
                refPos = _cachedPlayer.transform.position;
            }
            else if (hub?.Core != null)
            {
                return hub.Core.FocusedRegion;
            }

            return WorldRegionCatalog.FindNearest(refPos);
        }

        private void OnEnable()
        {
            if (document == null) document = GetComponent<UIDocument>();
            if (document == null || document.rootVisualElement == null) return;
            _root = document.rootVisualElement;
            BindElements();
        }

        private void BindElements()
        {
            _topBar = _root.Q<VisualElement>("top-bar");
            _mainRow = _root.Q<VisualElement>("main-row");
            _bottomBar = _root.Q<VisualElement>("bottom-bar");
            _devOverlay = _root.Q<VisualElement>("dev-overlay");
            _presOverlayGroup = _root.Q<VisualElement>("pres-overlay-group");
            _presCaptionBar = _root.Q<VisualElement>("pres-caption-bar");
            _barBass = _root.Q<VisualElement>("bar-bass");
            _barMid = _root.Q<VisualElement>("bar-mid");
            _barHigh = _root.Q<VisualElement>("bar-high");
            _lblPresScenario = _root.Q<Label>("lbl-pres-scenario");
            _lblPresCaption = _root.Q<Label>("lbl-pres-caption");
            _btnExitPresentation = _root.Q<Button>("btn-exit-presentation");

            _exploreHudLayer = _root.Q<VisualElement>("explore-hud-layer");
            if (_exploreHudLayer != null) _exploreHudLayer.pickingMode = PickingMode.Ignore;
            var expTop = _root.Q<VisualElement>("explore-top-row");
            if (expTop != null) expTop.pickingMode = PickingMode.Ignore;
            _explorePromptBox = _root.Q<VisualElement>("explore-prompt-box");
            _settingsModal = _root.Q<VisualElement>("settings-modal");
            _lblExploreMode = _root.Q<Label>("lbl-explore-mode");
            _lblExploreStatus = _root.Q<Label>("lbl-explore-status");
            _lblExplorePrompt = _root.Q<Label>("lbl-explore-prompt");

            BindClick("btn-explore-controls", () => ExperienceModeManager.Instance?.ToggleWorldControl());
            BindClick("btn-explore-mode", () => ExperienceModeManager.Instance?.CycleExperienceMode());
            _btnSettingsQuality = _root.Q<Button>("btn-settings-quality");
            if (_btnSettingsQuality != null)
            {
                _btnSettingsQuality.clicked += () =>
                {
                    if (WorldEngineHub.Instance == null) return;
                    int next = ((int)WorldEngineHub.Instance.Core.QualityPreset + 1) % 4;
                    Dispatch(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = ((QualityPresetType)next).ToString() });
                };
            }
            BindSlider("sld-settings-fov", v => { if (Camera.main != null) Camera.main.fieldOfView = v; });
            BindSlider("sld-settings-volume", v => AudioListener.volume = v);
            BindClick("btn-settings-reset", () =>
            {
                Dispatch(new WorldActionRequest { CapabilityId = "world.reset" });
                ExperienceModeManager.Instance?.CloseAllDrawers();
            });
            BindClick("btn-settings-close", () => ExperienceModeManager.Instance?.CloseAllDrawers());

            var btnPresCap = _root.Q<Button>("btn-pres-captions");
            if (btnPresCap != null) btnPresCap.clicked += () => { _presShowCaptions = !_presShowCaptions; _presCaptionBar?.EnableInClassList("hidden", !_presShowCaptions); };
            var btnPresHideAll = _root.Q<Button>("btn-pres-hide-all");
            if (btnPresHideAll != null) btnPresHideAll.clicked += () => { _presHideAllUi = true; SyncPresentationVisibility(true); };

            _lblSummaryPill = _root.Q<Label>("pill-env-summary");
            _lblFpsPill = _root.Q<Label>("lbl-fps-pill");
            _leftPanel = _root.Q<VisualElement>("left-panel");
            _timelineDrawer = _root.Q<VisualElement>("timeline-drawer");
            _barScenarioFill = _root.Q<VisualElement>("bar-scenario-fill");
            _lblScenarioName = _root.Q<Label>("lbl-scenario-name");
            _lblScenarioStage = _root.Q<Label>("lbl-scenario-stage");

            _btnQualityPreset = _root.Q<Button>("btn-quality-preset");
            if (_btnQualityPreset != null)
            {
                _btnQualityPreset.clicked += () =>
                {
                    var hub = WorldEngineHub.Instance;
                    if (hub == null) return;
                    int next = ((int)hub.Core.QualityPreset + 1) % 4;
                    var preset = (QualityPresetType)next;
                    Dispatch(new WorldActionRequest { CapabilityId = "graphics.set_quality", Option = preset.ToString() });
                };
            }

            _tglAutoCamCue = BindToggle("tgl-auto-cam-cue", b => Dispatch(new WorldActionRequest { CapabilityId = "camera.set_auto_framing", Flag = b }));

            _btnToggleLeft = _root.Q<Button>("btn-toggle-left");
            _btnRestoreLeft = _root.Q<Button>("btn-restore-left");
            if (_btnToggleLeft != null) _btnToggleLeft.clicked += () => SetLeftCollapsed(true);
            if (_btnRestoreLeft != null) _btnRestoreLeft.clicked += () => SetLeftCollapsed(false);

            _btnToggleTimeline = _root.Q<Button>("btn-toggle-timeline");
            if (_btnToggleTimeline != null)
            {
                _btnToggleTimeline.clicked += () =>
                {
                    _timelineExpanded = !_timelineExpanded;
                    _timelineDrawer?.EnableInClassList("hidden", !_timelineExpanded);
                    _btnToggleTimeline.text = _timelineExpanded ? "Timeline ▴" : "Timeline ▾";
                };
            }

            _txtHudSearch = _root.Q<TextField>("txt-hud-search");
            if (_txtHudSearch != null)
            {
                try { _txtHudSearch.textEdition.placeholder = "Filter regions & scenarios..."; } catch { }
                _txtHudSearch.RegisterValueChangedCallback(evt => ApplyHudSearchFilter(evt.newValue));
            }

            _lblHydroReadout = _root.Q<Label>("lbl-hydro-readout");
            _lblTerrainReadout = _root.Q<Label>("lbl-terrain-readout");
            _lblMechReadout = _root.Q<Label>("lbl-mech-readout");
            _lblWildlifeReadout = _root.Q<Label>("lbl-wildlife-readout");
            _lblFftReadout = _root.Q<Label>("lbl-fft-readout");

            _lblInspectTitle = _root.Q<Label>("lbl-inspect-title");
            _lblInspectDesc = _root.Q<Label>("lbl-inspect-desc");
            _lblInspectState = _root.Q<Label>("lbl-inspect-state");

            _lblCausalLatest = _root.Q<Label>("lbl-causal-latest");
            _lblCausalHistory = _root.Q<Label>("lbl-causal-history");
            _lblDevMetrics = _root.Q<Label>("lbl-dev-metrics");
            _lblDevLastAction = _root.Q<Label>("lbl-dev-last-action");

            // Modes & Top Controls
            _btnModeSandbox = _root.Q<Button>("btn-mode-sandbox");
            _btnModeScenarios = _root.Q<Button>("btn-mode-scenarios");
            _btnModeDeveloper = _root.Q<Button>("btn-mode-developer");

            if (_btnModeSandbox != null) _btnModeSandbox.clicked += () => { SetTopMode("sandbox"); SelectTab("weather"); };
            if (_btnModeScenarios != null) _btnModeScenarios.clicked += () => { SetTopMode("scenarios"); SelectTab("world"); };
            if (_btnModeDeveloper != null) _btnModeDeveloper.clicked += () => { SetTopMode(_devOpen ? "sandbox" : "developer"); };

            var btnPres = _root.Q<Button>("btn-presentation");
            if (btnPres != null) btnPres.clicked += () => SetPresentationMode(true);
            if (_btnExitPresentation != null) _btnExitPresentation.clicked += () => SetPresentationMode(false);

            BindSpeedButton("btn-speed-025", 0.25f);
            BindSpeedButton("btn-speed-1", 1f);
            BindSpeedButton("btn-speed-3", 3f);
            BindSpeedButton("btn-speed-8", 8f);
            BindSpeedButton("btn-speed-15", 15f);

            _btnPause = _root.Q<Button>("btn-pause");
            if (_btnPause != null) _btnPause.clicked += () =>
            {
                var hub = WorldEngineHub.Instance;
                if (hub == null) return;
                bool pause = !hub.Core.LegacyEngine.Clock.IsPaused;
                Dispatch(new WorldActionRequest { CapabilityId = "clock.set_paused", Flag = pause });
            };

            var btnReset = _root.Q<Button>("btn-reset");
            if (btnReset != null) btnReset.clicked += () => Dispatch(new WorldActionRequest { CapabilityId = "world.reset" });

            // Tabs
            string[] tabKeys = { "weather", "hydro", "fire", "living", "music", "world" };
            foreach (var k in tabKeys)
            {
                var b = _root.Q<Button>($"tab-{k}");
                var p = _root.Q<VisualElement>($"page-{k}");
                if (b != null && p != null)
                {
                    _tabButtons[k] = b;
                    _tabPages[k] = p;
                    string keyCopy = k;
                    b.clicked += () => SelectTab(keyCopy);
                }
            }

            // Weather presets
            foreach (WeatherPreset wp in Enum.GetValues(typeof(WeatherPreset)))
            {
                var btn = _root.Q<Button>($"w-{wp}");
                if (btn != null)
                {
                    string opt = wp.ToString();
                    btn.clicked += () => Dispatch(new WorldActionRequest { CapabilityId = "weather.set_preset", Option = opt });
                }
            }
            var btnLight = _root.Q<Button>("btn-lightning");
            if (btnLight != null) btnLight.clicked += () => Dispatch(new WorldActionRequest { CapabilityId = "weather.trigger_lightning" });

            // Time presets
            foreach (TimeOfDayPreset tp in Enum.GetValues(typeof(TimeOfDayPreset)))
            {
                var btn = _root.Q<Button>($"t-{tp}");
                if (btn != null)
                {
                    string opt = tp.ToString();
                    btn.clicked += () => Dispatch(new WorldActionRequest { CapabilityId = "time.set_preset", Option = opt });
                }
            }

            // Season buttons
            foreach (SeasonType st in Enum.GetValues(typeof(SeasonType)))
            {
                var btn = _root.Q<Button>($"s-{st}");
                if (btn != null)
                {
                    string opt = st.ToString();
                    btn.clicked += () => Dispatch(new WorldActionRequest { CapabilityId = "season.set", Option = opt });
                }
            }

            // Sliders & Toggles
            _sldRain = BindSlider("sld-rain", v => Dispatch(new WorldActionRequest { CapabilityId = "weather.set_rain", Value = v }));
            _sldSnow = BindSlider("sld-snow", v => Dispatch(new WorldActionRequest { CapabilityId = "weather.set_snow", Value = v }));
            _sldHail = BindSlider("sld-hail", v => Dispatch(new WorldActionRequest { CapabilityId = "weather.set_hail", Value = v }));
            _sldWind = BindSlider("sld-wind", v => Dispatch(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = v }));
            _sldWindDir = BindSlider("sld-wind-dir", v =>
            {
                if (WorldEngineHub.Instance == null) return;
                Dispatch(new WorldActionRequest { CapabilityId = "weather.set_wind", Value = WorldEngineHub.Instance.Core.WindStrength, SecondaryValue = Mathf.Max(0.1f, v) });
            });
            _sldFog = BindSlider("sld-fog", v => Dispatch(new WorldActionRequest { CapabilityId = "weather.set_fog", Value = v }));
            _sldTimeHour = BindSlider("sld-time-hour", v => Dispatch(new WorldActionRequest { CapabilityId = "time.set_hour", Value = v }));
            _sldTempOffset = BindSlider("sld-temp-offset", v => Dispatch(new WorldActionRequest { CapabilityId = "temperature.set_offset", Value = v }));
            _sldWaterGate = BindSlider("sld-water-gate", v => Dispatch(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = v }));
            _sldFireFuel = BindSlider("sld-fire-fuel", v => Dispatch(new WorldActionRequest { CapabilityId = "fire.refuel", Value = v }));
            _sldMusicProgress = BindSlider("sld-music-progress", v => WorldEngineHub.Instance?.SeekMusic(v));
            _sldMusicIntensity = BindSlider("sld-music-intensity", v =>
            {
                if (WorldEngineHub.Instance == null) return;
                Dispatch(new WorldActionRequest { CapabilityId = "music.control", Option = WorldEngineHub.Instance.Core.MusicPlaying ? "play" : "pause", Value = v });
            });

            _tglAutoTime = BindToggle("tgl-auto-time", b => { if (WorldEngineHub.Instance != null) WorldEngineHub.Instance.Core.AutoProgressTimeOfDay = b; });
            _tglAutoSeason = BindToggle("tgl-auto-season", b => { if (WorldEngineHub.Instance != null) WorldEngineHub.Instance.Core.AutoProgressSeason = b; });
            _tglDrainBlock = BindToggle("tgl-drain-block", b => Dispatch(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = b, Option = "Manual culvert block" }));
            _tglFireExposed = BindToggle("tgl-fire-exposed", b => Dispatch(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_exposed", Flag = b }));
            _tglFireSheltered = BindToggle("tgl-fire-sheltered", b => Dispatch(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_sheltered", Flag = b }));
            _tglFireBrush = BindToggle("tgl-fire-brush", b => Dispatch(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "brush_fire", Flag = b }));

            _tglJamWindmill = BindToggle("tgl-jam-windmill", b => Dispatch(new WorldActionRequest { CapabilityId = "mechanical.set_obstruction", TargetId = "windmill", Flag = b }));
            _tglJamWaterwheel = BindToggle("tgl-jam-waterwheel", b => Dispatch(new WorldActionRequest { CapabilityId = "mechanical.set_obstruction", TargetId = "waterwheel", Flag = b }));
            _tglVillageDoors = BindToggle("tgl-village-doors", b => Dispatch(new WorldActionRequest { CapabilityId = "structures.set_doors", Flag = b }));

            // Physics Actions
            BindClick("btn-rockfall-cliff", () => Dispatch(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = false }));
            BindClick("btn-rockfall-drain", () => Dispatch(new WorldActionRequest { CapabilityId = "physics.trigger_rockfall", Flag = true }));
            BindClick("btn-topple-tree", () => Dispatch(new WorldActionRequest { CapabilityId = "vegetation.topple_tree" }));
            BindClick("btn-snap-branch", () => Dispatch(new WorldActionRequest { CapabilityId = "vegetation.snap_branch" }));
            BindClick("btn-clear-debris", () => Dispatch(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = false }));

            // Wildlife Actions
            BindClick("wl-roam", () => Dispatch(new WorldActionRequest { CapabilityId = "wildlife.trigger_behavior", Option = "roam" }));
            BindClick("wl-flee", () => Dispatch(new WorldActionRequest { CapabilityId = "wildlife.trigger_behavior", Option = "flee" }));
            BindClick("wl-shelter", () => Dispatch(new WorldActionRequest { CapabilityId = "wildlife.trigger_behavior", Option = "seek_shelter" }));
            BindClick("wl-return", () => Dispatch(new WorldActionRequest { CapabilityId = "wildlife.trigger_behavior", Option = "return" }));

            // Music Controls
            BindClick("trk-calm", () => Dispatch(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Calm_Adding_the_Sun", Option = "Calm" }));
            BindClick("trk-epic", () => Dispatch(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Epic_Action_Strike", Option = "Epic" }));
            BindClick("trk-myst", () => Dispatch(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Mysterious_Aquarium", Option = "Mysterious" }));
            BindClick("trk-celeb", () => Dispatch(new WorldActionRequest { CapabilityId = "music.set_track", TargetId = "Celebration_Bavarian_Seascape", Option = "Celebration" }));
            BindClick("btn-music-play", () => Dispatch(new WorldActionRequest { CapabilityId = "music.control", Option = "play" }));
            BindClick("btn-music-pause", () => Dispatch(new WorldActionRequest { CapabilityId = "music.control", Option = "pause" }));
            BindClick("btn-music-stop", () => Dispatch(new WorldActionRequest { CapabilityId = "music.control", Option = "stop" }));

            foreach (MusicProfileType mp in Enum.GetValues(typeof(MusicProfileType)))
            {
                string opt = mp.ToString();
                BindClick($"mp-{opt}", () => Dispatch(new WorldActionRequest { CapabilityId = "music.control", Option = WorldEngineHub.Instance != null && WorldEngineHub.Instance.Core.MusicPlaying ? "play" : "pause", TargetId = opt }));
            }

            // Special Event Toggles
            foreach (SpecialEventType ev in Enum.GetValues(typeof(SpecialEventType)))
            {
                var tgl = _root.Q<Toggle>($"ev-{ev}");
                if (tgl != null)
                {
                    _eventToggles[ev] = tgl;
                    SpecialEventType evCopy = ev;
                    tgl.RegisterValueChangedCallback(evt =>
                    {
                        if (_suppressUiCallbacks) return;
                        Dispatch(new WorldActionRequest { CapabilityId = "events.trigger", Option = evCopy.ToString(), Flag = evt.newValue, Value = 35f });
                    });
                }
            }
            BindClick("btn-bell-toll", () => Dispatch(new WorldActionRequest { CapabilityId = "events.trigger", Option = "BellEvent", Flag = true }));

            // Camera Modes
            foreach (CameraModeType cm in Enum.GetValues(typeof(CameraModeType)))
            {
                string opt = cm.ToString();
                BindClick($"cam-{opt}", () => Dispatch(new WorldActionRequest { CapabilityId = "camera.set_mode", Option = opt }));
            }

            // Populate 12 Region Buttons dynamically
            _filterableWorldButtons.Clear();
            var regContainer = _root.Q<VisualElement>("region-btn-container");
            if (regContainer != null)
            {
                regContainer.Clear();
                foreach (var info in WorldRegionCatalog.All)
                {
                    var b = new Button(() => Dispatch(new WorldActionRequest { CapabilityId = "camera.focus_region", Option = info.Id.ToString() }))
                    {
                        text = $"{info.Code.Replace("Region ", "")}: {info.Name}"
                    };
                    b.AddToClassList("grid-btn");
                    regContainer.Add(b);
                    _filterableWorldButtons.Add(b);
                }
            }

            // Populate 11 Scenario Buttons dynamically
            var scenContainer = _root.Q<VisualElement>("scenario-btn-container");
            if (scenContainer != null)
            {
                scenContainer.Clear();
                foreach (var s in WorldScenarioDirector.Scenarios)
                {
                    var sc = s;
                    var b = new Button(() =>
                    {
                        if (scenarioDirector != null) scenarioDirector.StartScenario(sc.Id);
                    })
                    {
                        text = sc.Title,
                        tooltip = sc.Description
                    };
                    b.AddToClassList("grid-btn");
                    scenContainer.Add(b);
                    _filterableWorldButtons.Add(b);
                }
            }

            PopulateDeveloperCapabilities();
        }

        private void PopulateDeveloperCapabilities()
        {
            var devScroll = _root.Q<ScrollView>("dev-cap-scroll");
            var hub = WorldEngineHub.Instance;
            if (devScroll == null || hub == null || hub.Registry == null) return;
            devScroll.Clear();
            foreach (var cap in hub.Registry.Capabilities)
            {
                var lbl = new Label($"[{cap.SystemCategory}] {cap.CapabilityId} — {cap.Description}");
                lbl.AddToClassList("mono-text");
                lbl.style.marginBottom = 3;
                lbl.style.whiteSpace = WhiteSpace.Normal;
                devScroll.Add(lbl);
            }
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null || _root == null) return;

            _fpsSmoothed = Mathf.Lerp(_fpsSmoothed, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.1f);
            SyncPresentationVisibility(hub.Core.PresentationMode);

            _uiRefreshTimer += Time.unscaledDeltaTime;
            if (_uiRefreshTimer < 0.12f) return;
            _uiRefreshTimer = 0f;

            var snap = hub.Core.CaptureSnapshot();
            RefreshLabelsAndSyncControls(snap, hub);
        }

        private void RefreshLabelsAndSyncControls(WorldEngineSnapshot s, WorldEngineHub hub)
        {
            int hh = Mathf.FloorToInt(s.TimeOfDayHours) % 24;
            int mm = Mathf.FloorToInt((s.TimeOfDayHours - hh) * 60f);
            if (_lblSummaryPill != null)
                _lblSummaryPill.text = $"{hh:00}:{mm:00} • {s.Season} • {s.AmbientTempC:0.0} C • {s.ActiveWeatherPreset}";

            if (_lblFpsPill != null)
                _lblFpsPill.text = $"{_fpsSmoothed:0} FPS";

            if (_btnQualityPreset != null)
                _btnQualityPreset.text = $"Q: {s.QualityPreset}";
            if (_btnSettingsQuality != null)
                _btnSettingsQuality.text = $"Graphics Quality: {s.QualityPreset}";

            // Exploration-first pill & contextual prompt
            var mgr = ExperienceModeManager.Instance;
            if (_lblExploreMode != null && mgr != null)
            {
                _lblExploreMode.text = mgr.CurrentMode switch
                {
                    ExperienceMode.ImmersiveExploration => mgr.Perspective == ExplorationViewPerspective.FirstPerson ? "EXPLORE 1P" : "EXPLORE 3P",
                    ExperienceMode.CreativeMode => "CREATIVE",
                    ExperienceMode.WorldDirectorMode => "DIRECTOR",
                    _ => "CINEMATIC"
                };
            }
            if (_lblExploreStatus != null)
            {
                var liveRegionId = ResolveLiveExplorerRegion();
                var rInfo = WorldRegionCatalog.Get(liveRegionId);
                string travelState = mgr != null && mgr.IsBoating ? "Boating"
                    : (mgr != null && mgr.IsMounted ? "Mounted" : "On Foot");
                _lblExploreStatus.text = $"{rInfo.Code} • {hh:00}:{mm:00} • {s.Season} • {s.AmbientTempC:0.0} C • {s.ActiveWeatherPreset} • {travelState} • {_fpsSmoothed:0} FPS";
            }
            var interactSys = PlayerInteractionSystem.Instance;
            string activePrompt = interactSys != null ? interactSys.ActivePrompt : string.Empty;
            if (string.IsNullOrEmpty(activePrompt))
            {
                if (_cachedHorseMount == null)
                    _cachedHorseMount = FindFirstObjectByType<HorseMountSystem>();
                if (_cachedHorseMount != null && !string.IsNullOrEmpty(_cachedHorseMount.ActiveRecallStatusText))
                    activePrompt = _cachedHorseMount.ActiveRecallStatusText;
            }
            _explorePromptBox?.EnableInClassList("hidden", string.IsNullOrEmpty(activePrompt));
            if (_lblExplorePrompt != null && !string.IsNullOrEmpty(activePrompt))
                _lblExplorePrompt.text = activePrompt;

            if (_lblScenarioName != null)
                _lblScenarioName.text = scenarioDirector != null ? scenarioDirector.ActiveScenarioTitle : "Free Sandbox";
            if (_lblScenarioStage != null)
                _lblScenarioStage.text = scenarioDirector != null ? scenarioDirector.ActiveStageSummary : "Free Sandbox — Direct Environmental Control";
            if (_barScenarioFill != null && scenarioDirector != null)
                _barScenarioFill.style.width = Length.Percent(scenarioDirector.Progress01 * 100f);

            if (_btnPause != null)
                _btnPause.text = s.IsPaused ? "Resume" : "Pause";

            if (_lblHydroReadout != null)
                _lblHydroReadout.text = $"Lake: {s.HighlandLakeLevel:P0} | River: {s.RiverFlow:0.00} | Flood: {s.RoadFloodDepthMeters:0.00}m | Ice: {s.SurfaceIceCoverage:P0}";

            if (_lblTerrainReadout != null)
                _lblTerrainReadout.text = $"Wet: {s.SurfaceWetness:P0} | Mud: {s.SurfaceMud:P0} | Snow: {s.SnowAccumulation:P0} | Burn Spots: {s.BurnedSpotsCount}";

            if (_lblMechReadout != null)
                _lblMechReadout.text = $"Windmill: {s.WindmillRpm:0.0} RPM | Waterwheel: {s.WaterwheelRpm:0.0} RPM | Lights: {(s.VillageLightsOn ? "On" : s.PowerOutageActive ? "Outage" : "Off")}";

            if (_lblWildlifeReadout != null)
                _lblWildlifeReadout.text = $"Animals: {s.WildlifeTotalCount} | Fleeing: {s.WildlifeFleeingCount} | Sheltered: {s.WildlifeShelteredCount} | Fireflies: {(s.FirefliesActive ? "Yes" : "No")}";

            if (_lblFftReadout != null)
                _lblFftReadout.text = s.MusicPlaying
                    ? $"{s.MusicProfile} | Bass {s.MusicBass:0.00} | Mid {s.MusicMid:0.00} | High {s.MusicHigh:0.00} {(s.BeatDetected ? "[BEAT]" : "")}"
                    : "Music Stopped (FFT Reactive Idle)";
            if (_barBass != null) _barBass.style.width = Length.Percent(Mathf.Clamp01(s.MusicBass) * 100f);
            if (_barMid != null) _barMid.style.width = Length.Percent(Mathf.Clamp01(s.MusicMid) * 100f);
            if (_barHigh != null) _barHigh.style.width = Length.Percent(Mathf.Clamp01(s.MusicHigh) * 100f);

            if (_lblPresScenario != null)
                _lblPresScenario.text = $"ECHOVERSE • {(scenarioDirector != null ? scenarioDirector.ActiveScenarioTitle : "Free Sandbox")} • {s.Season} {s.AmbientTempC:0.0} C";
            if (_lblPresCaption != null && hub.Core.CausalTimeline.Count > 0)
                _lblPresCaption.text = hub.Core.CausalTimeline[^1].CausalExplanation;

            // Inspector panel (selected object or focused region)
            var selectedObj = InteractableWorldObject.FindById(s.SelectedObjectId);
            if (selectedObj != null && _lblInspectTitle != null)
            {
                _lblInspectTitle.text = selectedObj.DisplayName;
                if (_lblInspectDesc != null) _lblInspectDesc.text = selectedObj.Summary;
                if (_lblInspectState != null)
                {
                    var sb = new StringBuilder();
                    foreach (var kv in selectedObj.ReadLiveState())
                        sb.AppendLine($"{kv.Key}: {kv.Value}");
                    _lblInspectState.text = sb.ToString().TrimEnd();
                }
            }
            else if (_lblInspectTitle != null)
            {
                var rInfo = WorldRegionCatalog.Get(s.FocusedRegion);
                _lblInspectTitle.text = $"{rInfo.Code} — {rInfo.Name}";
                if (_lblInspectDesc != null) _lblInspectDesc.text = rInfo.Description;
                if (_lblInspectState != null)
                    _lblInspectState.text = $"Temp: {s.AmbientTempC:0.0} C\nWetness: {s.SurfaceWetness:P0}\nSnow: {s.SnowAccumulation:P0}\nWind: {s.WindStrength:P0}\nGate: {s.WaterGateOpening:P0}";
            }

            // Bottom timeline
            var timeline = hub.Core.CausalTimeline;
            if (timeline.Count > 0 && _lblCausalLatest != null)
            {
                var last = timeline[^1];
                _lblCausalLatest.text = $"[{last.SimulationTime:0.0}s] {last.SourceSystem} -> {last.TargetSystem} | {last.Title}: {last.CausalExplanation}";
                if (_lblCausalHistory != null)
                {
                    int start = Mathf.Max(0, timeline.Count - 7);
                    var hsb = new StringBuilder();
                    for (int i = timeline.Count - 2; i >= start; i--)
                    {
                        var ev = timeline[i];
                        hsb.AppendLine($"{ev.SimulationTime:0.0}s | {ev.SourceSystem} -> {ev.TargetSystem} | {s.FocusedRegion} | {ev.Title}: {ev.CausalExplanation}");
                    }
                    _lblCausalHistory.text = hsb.ToString().TrimEnd();
                }
            }

            // Developer telemetry
            if (_devOpen && _lblDevMetrics != null)
            {
                var wb = s.WaterBalance;
                _lblDevMetrics.text = $"FPS: {_fpsSmoothed:0.0} ({1000f / Mathf.Max(1f, _fpsSmoothed):0.0}ms) | SimT: {s.SimulationTime:0.0}s ({s.TimeScale:0.##}x)\n" +
                                      $"Water Conservation Err: {wb.ResidualError:E2} | Lake:{wb.LakeStorageVolume:0.0} River:{wb.RiverStorageVolume:0.0} Flood:{wb.FloodBasinVolume:0.0} Out:{wb.OutflowVolume:0.0}\n" +
                                      $"Fires:{s.ActiveFiresCount} TreesFallen:{s.FallenTreesCount} Branches:{s.BrokenBranchesCount} Rockfalls:{s.RockfallsTriggered}";
                if (_lblDevLastAction != null && hub.LastActionResult != null)
                    _lblDevLastAction.text = $"Last Action: ok={hub.LastActionResult.Success} err={hub.LastActionResult.ErrorCode} msg=\"{hub.LastActionResult.Message}\"";
            }

            // Sync sliders & toggles cleanly without firing events back
            _suppressUiCallbacks = true;
            _tglAutoTime?.SetValueWithoutNotify(hub.Core.AutoProgressTimeOfDay);
            _tglAutoSeason?.SetValueWithoutNotify(hub.Core.AutoProgressSeason);
            _tglAutoCamCue?.SetValueWithoutNotify(s.AutoEventFramingEnabled);
            _sldRain?.SetValueWithoutNotify(s.RainIntensity);
            _sldSnow?.SetValueWithoutNotify(s.SnowIntensity);
            _sldHail?.SetValueWithoutNotify(s.HailIntensity);
            _sldWind?.SetValueWithoutNotify(s.WindStrength);
            _sldWindDir?.SetValueWithoutNotify(s.WindDirectionDeg);
            _sldFog?.SetValueWithoutNotify(s.FogDensity);
            _sldTimeHour?.SetValueWithoutNotify(s.TimeOfDayHours);
            _sldWaterGate?.SetValueWithoutNotify(s.WaterGateOpening);
            _sldFireFuel?.SetValueWithoutNotify(hub.Core.ExposedCampfireFuel);
            if (musicController != null) _sldMusicProgress?.SetValueWithoutNotify(musicController.NormalizedProgress);
            _tglDrainBlock?.SetValueWithoutNotify(s.DrainageObstructed);
            _tglJamWindmill?.SetValueWithoutNotify(s.WindmillObstructed);
            _tglJamWaterwheel?.SetValueWithoutNotify(s.WaterwheelObstructed);
            _tglVillageDoors?.SetValueWithoutNotify(s.DoorsOpen);
            _tglFireExposed?.SetValueWithoutNotify(hub.Core.ExposedCampfireLit);
            _tglFireSheltered?.SetValueWithoutNotify(hub.Core.ShelteredHearthLit);
            _tglFireBrush?.SetValueWithoutNotify(hub.Core.NearbyBrushFireLit);
            SyncEventToggle(SpecialEventType.Fireworks, s.FireworksActive);
            SyncEventToggle(SpecialEventType.LanternRelease, s.LanternsActive);
            SyncEventToggle(SpecialEventType.CelebrationLighting, s.CelebrationLightsActive);
            SyncEventToggle(SpecialEventType.FestivalAtmosphere, s.FestivalActive);
            SyncEventToggle(SpecialEventType.MeteorShower, s.MeteorShowerActive);
            SyncEventToggle(SpecialEventType.AuroraSky, s.AuroraActive);
            SyncEventToggle(SpecialEventType.Rainbow, s.RainbowActive);
            SyncEventToggle(SpecialEventType.LightingOutage, s.PowerOutageActive);
            _suppressUiCallbacks = false;
        }

        private void SyncEventToggle(SpecialEventType ev, bool val)
        {
            if (_eventToggles.TryGetValue(ev, out var t)) t.SetValueWithoutNotify(val);
        }

        public void SetPresentationMode(bool enabled)
        {
            if (!enabled) _presHideAllUi = false;
            if (WorldEngineHub.Instance != null)
                WorldEngineHub.Instance.Core.PresentationMode = enabled;
            SyncPresentationVisibility(enabled);
        }

        private void SyncPresentationVisibility(bool pres)
        {
            if (!pres) _presHideAllUi = false;
            var mgr = ExperienceModeManager.Instance;
            bool isDirectorMode = mgr == null || mgr.CurrentMode == ExperienceMode.WorldDirectorMode;
            bool anyDrawerOpen = mgr != null && (mgr.IsWorldControlOpen || mgr.IsDevInspectorOpen || mgr.IsScenarioDrawerOpen);
            bool showFullWorkbench = !pres && (isDirectorMode || anyDrawerOpen);
            bool showExploreMinimal = !pres && !showFullWorkbench && (mgr == null || !mgr.IsSettingsOpen);

            _topBar?.EnableInClassList("hidden", !showFullWorkbench);
            _mainRow?.EnableInClassList("hidden", !showFullWorkbench);
            _bottomBar?.EnableInClassList("hidden", !showFullWorkbench);
            _exploreHudLayer?.EnableInClassList("hidden", !showExploreMinimal);
            _settingsModal?.EnableInClassList("hidden", pres || mgr == null || !mgr.IsSettingsOpen);

            if (mgr != null && !pres)
            {
                if (mgr.IsDevInspectorOpen && !_devOpen) SetTopMode("developer");
                else if (!mgr.IsDevInspectorOpen && _devOpen && mgr.CurrentMode != ExperienceMode.WorldDirectorMode) SetTopMode("sandbox");
                if (mgr.IsScenarioDrawerOpen) SelectTab("world");
            }

            _presOverlayGroup?.EnableInClassList("hidden", !pres || _presHideAllUi);
            _presCaptionBar?.EnableInClassList("hidden", !_presShowCaptions);
        }

        public void SetDeveloperMode(bool open)
        {
            SetTopMode(open ? "developer" : "sandbox");
        }

        private void SetTopMode(string mode)
        {
            _devOpen = mode == "developer";
            _devOverlay?.EnableInClassList("hidden", !_devOpen);
            _btnModeSandbox?.EnableInClassList("nav-pill-active", mode == "sandbox");
            _btnModeScenarios?.EnableInClassList("nav-pill-active", mode == "scenarios");
            _btnModeDeveloper?.EnableInClassList("nav-pill-active", _devOpen);
            if (_devOpen) PopulateDeveloperCapabilities();
        }

        public void SelectTab(string key)
        {
            foreach (var kv in _tabPages)
                kv.Value.EnableInClassList("hidden", kv.Key != key);
            foreach (var kv in _tabButtons)
                kv.Value.EnableInClassList("tab-btn-active", kv.Key == key);
        }

        private void SetLeftCollapsed(bool collapsed)
        {
            _leftCollapsed = collapsed;
            _leftPanel?.EnableInClassList("hidden", collapsed);
            _btnRestoreLeft?.EnableInClassList("hidden", !collapsed);
        }

        private void ApplyHudSearchFilter(string query)
        {
            string q = string.IsNullOrWhiteSpace(query) ? string.Empty : query.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(q))
                SelectTab("world");

            foreach (var b in _filterableWorldButtons)
            {
                if (b == null) continue;
                bool match = string.IsNullOrEmpty(q)
                    || (b.text != null && b.text.ToLowerInvariant().Contains(q))
                    || (b.tooltip != null && b.tooltip.ToLowerInvariant().Contains(q));
                b.EnableInClassList("hidden", !match);
            }
        }

        private void BindSpeedButton(string id, float speed)
        {
            var b = _root.Q<Button>(id);
            if (b != null) b.clicked += () => Dispatch(new WorldActionRequest { CapabilityId = "clock.set_speed", Value = speed });
        }

        private void BindClick(string id, Action act)
        {
            var b = _root.Q<Button>(id);
            if (b != null) b.clicked += act;
        }

        private Slider BindSlider(string id, Action<float> onChanged)
        {
            var s = _root.Q<Slider>(id);
            if (s != null)
            {
                s.RegisterValueChangedCallback(evt =>
                {
                    if (!_suppressUiCallbacks) onChanged(evt.newValue);
                });
            }
            return s;
        }

        private Toggle BindToggle(string id, Action<bool> onChanged)
        {
            var t = _root.Q<Toggle>(id);
            if (t != null)
            {
                t.RegisterValueChangedCallback(evt =>
                {
                    if (!_suppressUiCallbacks) onChanged(evt.newValue);
                });
            }
            return t;
        }

        private void Dispatch(WorldActionRequest req)
        {
            WorldEngineHub.Instance?.ExecuteAction(req);
        }
    }
}
