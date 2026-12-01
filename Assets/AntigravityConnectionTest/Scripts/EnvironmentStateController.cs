using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AntigravityConnectionTest
{
    public enum EnvironmentState
    {
        Dry = 1,
        Wet = 2,
        Flooded = 3
    }

    /// <summary>
    /// Controls runtime transitions between Dry, Wet, and Flooded environment states
    /// using keyboard keys 1, 2, and 3.
    /// </summary>
    public class EnvironmentStateController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Renderer groundRenderer;
        [SerializeField] private Renderer roadRenderer;
        [SerializeField] private GameObject floodWaterObject;

        [Header("State")]
        [SerializeField] private EnvironmentState currentState = EnvironmentState.Dry;
        [SerializeField] private float transitionSpeed = 6f;

        [Header("Ground Appearance")]
        [SerializeField] private Color dryGroundColor = new Color(0.55f, 0.67f, 0.37f, 1f);
        [SerializeField] private Color wetGroundColor = new Color(0.22f, 0.31f, 0.16f, 1f);
        [SerializeField, Range(0f, 1f)] private float dryGroundSmoothness = 0.10f;
        [SerializeField, Range(0f, 1f)] private float wetGroundSmoothness = 0.80f;

        [Header("Road Appearance")]
        [SerializeField] private Color dryRoadColor = new Color(0.71f, 0.57f, 0.39f, 1f);
        [SerializeField] private Color wetRoadColor = new Color(0.30f, 0.21f, 0.14f, 1f);
        [SerializeField, Range(0f, 1f)] private float dryRoadSmoothness = 0.12f;
        [SerializeField, Range(0f, 1f)] private float wetRoadSmoothness = 0.88f;

        [Header("Flood Water")]
        [SerializeField] private float floodHiddenY = -0.15f;
        [SerializeField] private float floodVisibleY = 0.048f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");

        private Material _groundMat;
        private Material _roadMat;
        private float _currentWetness;
        private float _targetWetness;
        private float _currentFlood;
        private float _targetFlood;

        public EnvironmentState CurrentState => currentState;
        public float CurrentWetness => _currentWetness;
        public float CurrentFlood => _currentFlood;

        private void Awake()
        {
            if (groundRenderer != null)
            {
                _groundMat = groundRenderer.material;
            }

            if (roadRenderer != null)
            {
                _roadMat = roadRenderer.material;
            }

            SetStateImmediate(currentState);
        }

        private void OnDestroy()
        {
            if (_groundMat != null) Destroy(_groundMat);
            if (_roadMat != null) Destroy(_roadMat);
        }

        private void Update()
        {
            HandleKeyboardInput();
            StepTransition(Time.deltaTime);
        }

        private void HandleKeyboardInput()
        {
#if ENABLE_INPUT_SYSTEM
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame)
                {
                    SetState(EnvironmentState.Dry);
                }
                else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame)
                {
                    SetState(EnvironmentState.Wet);
                }
                else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame)
                {
                    SetState(EnvironmentState.Flooded);
                }
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            {
                SetState(EnvironmentState.Dry);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            {
                SetState(EnvironmentState.Wet);
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            {
                SetState(EnvironmentState.Flooded);
            }
#endif
        }

        public void SetState(EnvironmentState newState)
        {
            currentState = newState;
            GetTargetsForState(newState, out _targetWetness, out _targetFlood);

            if (_targetFlood > 0f && floodWaterObject != null && !floodWaterObject.activeSelf)
            {
                floodWaterObject.SetActive(true);
            }
        }

        public void SetStateImmediate(EnvironmentState newState)
        {
            currentState = newState;
            GetTargetsForState(newState, out _targetWetness, out _targetFlood);
            _currentWetness = _targetWetness;
            _currentFlood = _targetFlood;
            ApplyVisuals();
        }

        private void StepTransition(float deltaTime)
        {
            bool changed = false;

            if (!Mathf.Approximately(_currentWetness, _targetWetness))
            {
                _currentWetness = Mathf.MoveTowards(_currentWetness, _targetWetness, transitionSpeed * deltaTime);
                changed = true;
            }

            if (!Mathf.Approximately(_currentFlood, _targetFlood))
            {
                _currentFlood = Mathf.MoveTowards(_currentFlood, _targetFlood, transitionSpeed * deltaTime);
                changed = true;
            }

            if (changed)
            {
                ApplyVisuals();
            }
        }

        private void ApplyVisuals()
        {
            if (_groundMat != null)
            {
                Color groundColor = Color.Lerp(dryGroundColor, wetGroundColor, _currentWetness);
                float groundSmoothness = Mathf.Lerp(dryGroundSmoothness, wetGroundSmoothness, _currentWetness);
                ApplySurfaceProperties(_groundMat, groundColor, groundSmoothness);
            }

            if (_roadMat != null)
            {
                Color roadColor = Color.Lerp(dryRoadColor, wetRoadColor, _currentWetness);
                float roadSmoothness = Mathf.Lerp(dryRoadSmoothness, wetRoadSmoothness, _currentWetness);
                ApplySurfaceProperties(_roadMat, roadColor, roadSmoothness);
            }

            if (floodWaterObject != null)
            {
                bool shouldBeActive = _currentFlood > 0.001f || _targetFlood > 0.001f;
                if (floodWaterObject.activeSelf != shouldBeActive)
                {
                    floodWaterObject.SetActive(shouldBeActive);
                }

                Vector3 pos = floodWaterObject.transform.localPosition;
                pos.y = Mathf.Lerp(floodHiddenY, floodVisibleY, _currentFlood);
                floodWaterObject.transform.localPosition = pos;
            }
        }

        private static void GetTargetsForState(EnvironmentState state, out float wetness, out float flood)
        {
            switch (state)
            {
                case EnvironmentState.Wet:
                    wetness = 1f;
                    flood = 0f;
                    break;
                case EnvironmentState.Flooded:
                    wetness = 1f;
                    flood = 1f;
                    break;
                case EnvironmentState.Dry:
                default:
                    wetness = 0f;
                    flood = 0f;
                    break;
            }
        }

        private static void ApplySurfaceProperties(Material mat, Color color, float smoothness)
        {
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, color);
            if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, color);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            if (mat.HasProperty(GlossinessId)) mat.SetFloat(GlossinessId, smoothness);
        }
    }
}
