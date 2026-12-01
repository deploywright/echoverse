using System;
using Echoverse.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Echoverse.Environment
{
    /// <summary>
    /// Smooth orbit/pan/zoom camera rig supporting default cinematic framing,
    /// per-zone inspection focus, and slow cinematic presentation mode.
    /// </summary>
    public sealed class EchoverseCameraController : MonoBehaviour
    {
        [Header("Default Cinematic Framing")]
        [SerializeField] private Vector3 defaultTarget = new Vector3(1.4f, 1.55f, -3.6f);
        [SerializeField] private float defaultYaw = 12f;
        [SerializeField] private float defaultPitch = 23.5f;
        [SerializeField] private float defaultDistance = 36.5f;

        [Header("Controls & Smoothing")]
        [SerializeField] private float orbitSensitivity = 0.24f;
        [SerializeField] private float zoomSensitivity = 2.4f;
        [SerializeField] private float panSensitivity = 0.032f;
        [SerializeField] private float minDistance = 7.5f;
        [SerializeField] private float maxDistance = 56f;
        [SerializeField] private float minPitch = 11f;
        [SerializeField] private float maxPitch = 68f;
        [SerializeField] private float smoothSpeed = 6.5f;
        [SerializeField] private float presentationOrbitSpeed = 2.6f;

        [SerializeField] private UIDocument uiDocument;

        private Vector3 _targetPos;
        private Vector3 _currentPos;
        private float _targetYaw;
        private float _currentYaw;
        private float _targetPitch;
        private float _currentPitch;
        private float _targetDist;
        private float _currentDist;

        public bool IsPresentationMode { get; private set; }
        public bool IsInspectingZone { get; private set; }
        public ZoneId? InspectedZone { get; private set; }

        private float _presentationPhase;

        public event Action<ZoneId> OnZoneClickedInWorld;

        private void Awake()
        {
            ResetToDefault(immediate: true);
        }

        private void LateUpdate()
        {
            HandleInput();

            if (IsPresentationMode)
            {
                _presentationPhase += Time.unscaledDeltaTime;
                _targetYaw = defaultYaw + Mathf.Sin(_presentationPhase * 0.24f) * 18f;
                _targetPitch = defaultPitch - 1.5f;
            }

            float t = 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);
            _currentPos = Vector3.Lerp(_currentPos, _targetPos, t);
            _currentYaw = Mathf.LerpAngle(_currentYaw, _targetYaw, t);
            _currentPitch = Mathf.Lerp(_currentPitch, _targetPitch, t);
            _currentDist = Mathf.Lerp(_currentDist, _targetDist, t);

            Quaternion rot = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
            Vector3 camPos = _currentPos - (rot * Vector3.forward * _currentDist);

            // Prevent dipping under valley ground
            float minGroundY = TerrainTopology.SampleHeight(camPos.x, camPos.z) + 1.5f;
            if (camPos.y < minGroundY) camPos.y = minGroundY;

            transform.position = camPos;
            transform.LookAt(_currentPos);
        }

        public void ResetToDefault(bool immediate = false)
        {
            _targetPos = defaultTarget;
            _targetYaw = defaultYaw;
            _targetPitch = defaultPitch;
            _targetDist = defaultDistance;
            IsInspectingZone = false;
            InspectedZone = null;

            if (immediate)
            {
                _currentPos = _targetPos;
                _currentYaw = _targetYaw;
                _currentPitch = _targetPitch;
                _currentDist = _targetDist;
                Quaternion rot = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
                transform.position = _currentPos - (rot * Vector3.forward * _currentDist);
                transform.LookAt(_currentPos);
            }
        }

        public void FocusOnZone(ZoneId zone)
        {
            Vector3 center = TerrainTopology.GetZoneFocusCenter(zone);
            _targetPos = center;
            InspectedZone = zone;
            IsInspectingZone = true;

            switch (zone)
            {
                case ZoneId.Z01_UpstreamHill:
                    _targetYaw = 18f;
                    _targetPitch = 26f;
                    _targetDist = 23f;
                    break;
                case ZoneId.Z02_ForestSlope:
                    _targetYaw = 28f;
                    _targetPitch = 28f;
                    _targetDist = 21f;
                    break;
                case ZoneId.Z03_LowRoad:
                    _targetYaw = 34f;
                    _targetPitch = 26f;
                    _targetDist = 17f;
                    break;
                case ZoneId.Z04_DrainageChannel:
                    _targetYaw = -22f;
                    _targetPitch = 30f;
                    _targetDist = 15.5f;
                    break;
                case ZoneId.Z05_River:
                    _targetYaw = 14f;
                    _targetPitch = 24f;
                    _targetDist = 22f;
                    break;
            }
        }

        public void FocusOnCloseUpWaterAndSoil(bool immediate = false)
        {
            _targetPos = new Vector3(4.8f, 1.15f, -6.2f);
            _targetYaw = -16f;
            _targetPitch = 21f;
            _targetDist = 11.2f;
            IsInspectingZone = true;
            InspectedZone = ZoneId.Z04_DrainageChannel;

            if (immediate)
            {
                _currentPos = _targetPos;
                _currentYaw = _targetYaw;
                _currentPitch = _targetPitch;
                _currentDist = _targetDist;
                Quaternion rot = Quaternion.Euler(_currentPitch, _currentYaw, 0f);
                transform.position = _currentPos - (rot * Vector3.forward * _currentDist);
                transform.LookAt(_currentPos);
            }
        }

        public void SetPresentationMode(bool enabled)
        {
            IsPresentationMode = enabled;
            if (enabled)
            {
                _presentationPhase = 0f;
                ResetToDefault(immediate: false);
                _targetDist = Mathf.Max(minDistance, defaultDistance - 2.5f);
            }
        }

        private void HandleInput()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            bool pointerOverUI = IsPointerOverUI(mouse.position.ReadValue());
            if (pointerOverUI) return;

            // Orbit via right drag or left drag on open viewport
            if (mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _targetYaw += delta.x * orbitSensitivity;
                _targetPitch = Mathf.Clamp(_targetPitch - delta.y * orbitSensitivity, minPitch, maxPitch);
            }
            else if (mouse.middleButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                Vector3 right = transform.right;
                Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                _targetPos -= (right * delta.x + fwd * delta.y) * panSensitivity * (_currentDist / 20f);
                _targetPos.x = Mathf.Clamp(_targetPos.x, -26f, 26f);
                _targetPos.z = Mathf.Clamp(_targetPos.z, -26f, 26f);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float normalizedScroll = Mathf.Clamp(scroll / 120f, -3f, 3f);
                _targetDist = Mathf.Clamp(_targetDist - normalizedScroll * zoomSensitivity, minDistance, maxDistance);
            }

            // Left click on terrain selects nearest zone
            if (mouse.leftButton.wasPressedThisFrame && !IsPresentationMode)
            {
                var cam = GetComponent<Camera>();
                if (cam != null)
                {
                    Ray ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                    if (Physics.Raycast(ray, out RaycastHit hit, 140f))
                    {
                        ZoneId clicked = ResolveZoneAtPoint(hit.point);
                        OnZoneClickedInWorld?.Invoke(clicked);
                    }
                }
            }
        }

        private bool IsPointerOverUI(Vector2 screenPos)
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return true;
            }

            if (uiDocument == null || uiDocument.rootVisualElement == null) return false;
            var panel = uiDocument.rootVisualElement.panel;
            if (panel == null) return false;

            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(
                panel,
                new Vector2(screenPos.x, Screen.height - screenPos.y));
            var picked = panel.Pick(panelPos);
            if (picked == null) return false;

            // Only treat as UI blocking if element is not the transparent root overlay itself
            return picked != uiDocument.rootVisualElement && picked.pickingMode == PickingMode.Position;
        }

        private static ZoneId ResolveZoneAtPoint(Vector3 point)
        {
            TerrainTopology.GetZoneWeights(point.x, point.z, out float w0, out float w1, out float w2, out float w3, out float w4);
            float maxW = w0;
            ZoneId best = ZoneId.Z01_UpstreamHill;
            if (w1 > maxW) { maxW = w1; best = ZoneId.Z02_ForestSlope; }
            if (w2 > maxW) { maxW = w2; best = ZoneId.Z03_LowRoad; }
            if (w3 > maxW) { maxW = w3; best = ZoneId.Z04_DrainageChannel; }
            if (w4 > maxW) { best = ZoneId.Z05_River; }
            return best;
        }
    }
}
