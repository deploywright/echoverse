using System;
using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.Exploration
{
    public enum ExperienceMode
    {
        ImmersiveExploration = 0,
        CreativeMode = 1,
        WorldDirectorMode = 2,
        CinematicMode = 3
    }

    public enum ExplorationViewPerspective
    {
        ThirdPerson = 0,
        FirstPerson = 1
    }

    /// <summary>
    /// Shared mode & input-isolation arbiter across Immersive Exploration (default),
    /// Creative Mode, World Director Mode, and Cinematic Mode.
    /// Guarantees single persistent WorldSimulationCore state across all mode transitions.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    public sealed class ExperienceModeManager : MonoBehaviour
    {
        public static ExperienceModeManager Instance { get; private set; }

        [Header("Runtime Mode State")]
        [SerializeField] private ExperienceMode _currentMode = ExperienceMode.ImmersiveExploration;
        [SerializeField] private ExplorationViewPerspective _perspective = ExplorationViewPerspective.ThirdPerson;

        public ExperienceMode CurrentMode => _currentMode;
        public ExplorationViewPerspective Perspective => _perspective;

        public bool IsWorldControlOpen { get; private set; }
        public bool IsDevInspectorOpen { get; private set; }
        public bool IsScenarioDrawerOpen { get; private set; }
        public bool IsSettingsOpen { get; private set; }
        public bool IsMapOpen { get; private set; }
        public bool CursorOverInteractiveUi { get; set; }
        public bool OverrideLockGameplayInput { get; set; }

        /// <summary>
        /// True whenever any UI drawer/modal is open or World Director mode wants free pointer interaction.
        /// Prevents camera/movement drift when clicking UI buttons or dragging sliders.
        /// </summary>
        public bool IsUiBlockingGameplayInput =>
            IsWorldControlOpen ||
            IsDevInspectorOpen ||
            IsScenarioDrawerOpen ||
            IsSettingsOpen ||
            IsMapOpen ||
            OverrideLockGameplayInput ||
            _currentMode == ExperienceMode.WorldDirectorMode;

        public bool AllowsFreeCameraOrCreativeBypass => _currentMode == ExperienceMode.CreativeMode;

        public bool IsMounted { get; set; }
        public bool IsBoating { get; set; }

        public event Action<ExperienceMode> OnModeChanged;
        public event Action<ExplorationViewPerspective> OnPerspectiveChanged;
        public event Action OnPanelsStateChanged;

        private UnityEngine.UIElements.UIDocument _cachedHudDoc;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            ApplyMode(_currentMode, notify: true);
            SyncCursorState();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) SyncCursorState();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.tabKey.wasPressedThisFrame || kb.f1Key.wasPressedThisFrame)
                    ToggleWorldControl();

                if (kb.f2Key.wasPressedThisFrame)
                    ToggleDevInspector();

                if (kb.f3Key.wasPressedThisFrame)
                    ToggleScenarioDrawer();

                if (kb.f4Key.wasPressedThisFrame)
                    CycleExperienceMode();

                if (kb.mKey.wasPressedThisFrame && !IsWorldControlOpen && !IsDevInspectorOpen && !IsScenarioDrawerOpen && !IsSettingsOpen)
                    ToggleWorldMap();

                if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (IsWorldControlOpen || IsDevInspectorOpen || IsScenarioDrawerOpen || IsMapOpen)
                        CloseAllDrawers();
                    else
                        ToggleSettings();
                }

                if (kb.vKey.wasPressedThisFrame && !IsUiBlockingGameplayInput && _currentMode != ExperienceMode.WorldDirectorMode)
                    TogglePerspective();
            }

            if (ShouldLockGameplayCursor && Cursor.lockState != CursorLockMode.Locked &&
                !CursorOverInteractiveUi && !IsPointerOverInteractiveUi())
            {
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                    SyncCursorState();
            }
        }

        private bool _applyingMode;

        public void SetMode(ExperienceMode mode)
        {
            if (_currentMode == mode) return;
            ApplyMode(mode, notify: true);
        }

        public void SyncFromLegacyCameraMode(CameraModeType camMode)
        {
            if (_applyingMode) return;
            if (camMode == CameraModeType.GroundExploration && _currentMode == ExperienceMode.CreativeMode) return;
            ExperienceMode target = camMode switch
            {
                CameraModeType.GroundExploration => ExperienceMode.ImmersiveExploration,
                CameraModeType.PresentationOrbit => ExperienceMode.CinematicMode,
                _ => ExperienceMode.WorldDirectorMode
            };
            if (_currentMode == target) return;
            _currentMode = target;
            SyncCursorState();
            OnModeChanged?.Invoke(_currentMode);
        }

        public void CycleExperienceMode()
        {
            int next = ((int)_currentMode + 1) % 4;
            SetMode((ExperienceMode)next);
        }

        public void SetPerspective(ExplorationViewPerspective perspective)
        {
            if (_perspective == perspective) return;
            _perspective = perspective;
            OnPerspectiveChanged?.Invoke(_perspective);
        }

        public void TogglePerspective()
        {
            SetPerspective(_perspective == ExplorationViewPerspective.ThirdPerson
                ? ExplorationViewPerspective.FirstPerson
                : ExplorationViewPerspective.ThirdPerson);
        }

        public void ToggleWorldControl()
        {
            bool next = !IsWorldControlOpen;
            IsWorldControlOpen = next;
            if (next)
            {
                IsDevInspectorOpen = false;
                IsScenarioDrawerOpen = false;
                IsSettingsOpen = false;
            }
            SyncCursorState();
            OnPanelsStateChanged?.Invoke();
        }

        public void ToggleDevInspector()
        {
            bool next = !IsDevInspectorOpen;
            IsDevInspectorOpen = next;
            if (next)
            {
                IsWorldControlOpen = false;
                IsScenarioDrawerOpen = false;
                IsSettingsOpen = false;
            }
            SyncCursorState();
            OnPanelsStateChanged?.Invoke();
        }

        public void ToggleScenarioDrawer()
        {
            bool next = !IsScenarioDrawerOpen;
            IsScenarioDrawerOpen = next;
            if (next)
            {
                IsWorldControlOpen = false;
                IsDevInspectorOpen = false;
                IsSettingsOpen = false;
            }
            SyncCursorState();
            OnPanelsStateChanged?.Invoke();
        }

        public void ToggleSettings()
        {
            bool next = !IsSettingsOpen;
            IsSettingsOpen = next;
            if (next)
            {
                IsWorldControlOpen = false;
                IsDevInspectorOpen = false;
                IsScenarioDrawerOpen = false;
            }
            SyncCursorState();
            OnPanelsStateChanged?.Invoke();
        }

        public void ToggleWorldMap()
        {
            SetMapOpen(!IsMapOpen);
        }

        public void SetMapOpen(bool open)
        {
            IsMapOpen = open;
            if (open)
            {
                IsWorldControlOpen = false;
                IsDevInspectorOpen = false;
                IsScenarioDrawerOpen = false;
                IsSettingsOpen = false;
            }
            SyncCursorState();
            OnPanelsStateChanged?.Invoke();
        }

        public void CloseAllDrawers()
        {
            IsWorldControlOpen = false;
            IsDevInspectorOpen = false;
            IsScenarioDrawerOpen = false;
            IsSettingsOpen = false;
            IsMapOpen = false;
            SyncCursorState();
            OnPanelsStateChanged?.Invoke();
        }

        private void ApplyMode(ExperienceMode mode, bool notify)
        {
            _applyingMode = true;
            try
            {
                _currentMode = mode;
                var hub = WorldEngineHub.Instance;
                if (hub != null && hub.Core != null)
                {
                    if (mode == ExperienceMode.WorldDirectorMode)
                    {
                        hub.Core.PresentationMode = false;
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.set_mode", Option = "WorldOverview" });
                    }
                    else if (mode == ExperienceMode.CinematicMode)
                    {
                        hub.Core.PresentationMode = true;
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.set_mode", Option = "PresentationOrbit" });
                    }
                    else
                    {
                        hub.Core.PresentationMode = false;
                        hub.ExecuteAction(new WorldActionRequest { CapabilityId = "camera.set_mode", Option = "GroundExploration" });
                    }
                }

                SyncCursorState();
                if (notify) OnModeChanged?.Invoke(_currentMode);
            }
            finally
            {
                _applyingMode = false;
            }
        }

        public bool ShouldShowFreeCursor() =>
            IsWorldControlOpen ||
            IsDevInspectorOpen ||
            IsScenarioDrawerOpen ||
            IsSettingsOpen ||
            IsMapOpen ||
            OverrideLockGameplayInput ||
            _currentMode == ExperienceMode.WorldDirectorMode ||
            _currentMode == ExperienceMode.CinematicMode ||
            Application.isBatchMode;

        public bool ShouldLockGameplayCursor => !ShouldShowFreeCursor();

        public void SyncCursorState()
        {
            bool showFreeCursor = ShouldShowFreeCursor();

            Cursor.visible = showFreeCursor;
            Cursor.lockState = showFreeCursor ? CursorLockMode.None : CursorLockMode.Locked;
        }

        private bool IsPointerOverInteractiveUi()
        {
            if (_cachedHudDoc == null)
                _cachedHudDoc = FindFirstObjectByType<UnityEngine.UIElements.UIDocument>();
            if (_cachedHudDoc == null || _cachedHudDoc.rootVisualElement == null || Mouse.current == null)
                return false;

            var panel = _cachedHudDoc.rootVisualElement.panel;
            if (panel == null) return false;

            Vector2 screenPos = Mouse.current.position.ReadValue();
            screenPos.y = Screen.height - screenPos.y;
            Vector2 panelPos = UnityEngine.UIElements.RuntimePanelUtils.ScreenToPanel(panel, screenPos);
            var picked = panel.Pick(panelPos);
            return picked != null && picked.pickingMode == UnityEngine.UIElements.PickingMode.Position && !picked.ClassListContains("passthrough-layer");
        }
    }
}
