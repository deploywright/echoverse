using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Echoverse.Systems
{
    /// <summary>
    /// Multi-mode Valley Camera Director with World Overview, Free Fly, Region Inspection,
    /// Ground-Level Exploration, Priority-Queued Event Cinematography (with cooldown & manual override),
    /// Presentation Orbit, terrain floor collision clamping, and 3D InteractableObject picking.
    /// </summary>
    public sealed class ValleyCameraDirector : MonoBehaviour
    {
        public UIDocument hudDocument;

        private Vector3 _pivotPos = new Vector3(0f, 16f, -15f);
        private float _yaw = 18f;
        private float _pitch = 28f;
        private float _distance = 175f;

        private Vector3 _targetPivot = new Vector3(0f, 16f, -15f);
        private float _targetYaw = 18f;
        private float _targetPitch = 28f;
        private float _targetDistance = 175f;

        private Vector3 _freeFlyPos = new Vector3(-25f, 48f, -140f);
        private float _eventCueTimer;
        private float _impactShakeAmp;
        private readonly Dictionary<string, float> _eventCooldowns = new Dictionary<string, float>();

        private Camera _cam;

        private void Awake()
        {
            _cam = GetComponent<Camera>() ?? Camera.main;
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnCameraModeRequested += ApplyModePreset;
                hub.OnCameraFocusRegionRequested += FrameRegion;
                hub.OnCameraEventCueRequested += HandleEventCue;
                hub.OnImpactShakeRequested += amp => _impactShakeAmp = Mathf.Max(_impactShakeAmp, amp);
                hub.OnResetVisualsRequested += _ => ApplyModePreset(CameraModeType.WorldOverview);
            }
        }

        private void OnDestroy()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnCameraModeRequested -= ApplyModePreset;
                hub.OnCameraFocusRegionRequested -= FrameRegion;
                hub.OnCameraEventCueRequested -= HandleEventCue;
            }
        }

        private void Start()
        {
            ApplyModePreset(CameraModeType.WorldOverview);
            SnapImmediately();
        }

        private void LateUpdate()
        {
            if (Echoverse.Exploration.UnifiedCameraSystem.IsDirectFollowActive) return;

            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null || _cam == null) return;
            var core = hub.Core;

            bool uiBlockingPointer = IsPointerOverInteractiveUI();
            HandleMouseAndKeyboardInput(core, uiBlockingPointer);

            if (core.CameraMode == CameraModeType.FreeFly || core.CameraMode == CameraModeType.GroundExploration)
            {
                UpdateFreeOrGroundTransform(core);
                return;
            }

            if (core.CameraMode == CameraModeType.EventCinematography)
            {
                _eventCueTimer -= Time.deltaTime;
                if (_eventCueTimer <= 0f)
                {
                    core.CameraMode = CameraModeType.WorldOverview;
                    ApplyModePreset(CameraModeType.WorldOverview);
                }
            }
            else if (core.CameraMode == CameraModeType.PresentationOrbit || core.PresentationMode)
            {
                _targetYaw = Mathf.Repeat(_targetYaw + Time.deltaTime * 4.5f, 360f);
            }

            float lerpRate = 1f - Mathf.Exp(-Time.deltaTime * 5.2f);
            _pivotPos = Vector3.Lerp(_pivotPos, _targetPivot, lerpRate);
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, lerpRate);
            _pitch = Mathf.Lerp(_pitch, _targetPitch, lerpRate);
            _distance = Mathf.Lerp(_distance, _targetDistance, lerpRate);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desiredPos = _pivotPos - rot * Vector3.forward * _distance;
            desiredPos = ClampAboveTerrain(desiredPos, 2.2f);
            if (_impactShakeAmp > 0.005f)
            {
                desiredPos += new Vector3(
                    Mathf.Sin(Time.time * 47f) * _impactShakeAmp,
                    Mathf.Cos(Time.time * 53f) * _impactShakeAmp * 0.65f,
                    0f);
                _impactShakeAmp = Mathf.MoveTowards(_impactShakeAmp, 0f, Time.deltaTime * 1.4f);
            }

            transform.position = desiredPos;
            transform.LookAt(_pivotPos);
        }

        private void HandleMouseAndKeyboardInput(WorldSimulationCore core, bool uiBlocking)
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;

            // Left-click in 3D viewport selects InteractableWorldObject
            if (!uiBlocking && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Vector2 mPos = mouse.position.ReadValue();
                Ray ray = _cam.ScreenPointToRay(mPos);
                if (Physics.Raycast(ray, out var hit, 500f))
                {
                    var io = hit.collider.GetComponentInParent<InteractableWorldObject>();
                    if (io != null && WorldEngineHub.Instance != null)
                    {
                        WorldEngineHub.Instance.SelectObject(io.ObjectId);
                    }
                }
            }

            // Right mouse drag rotates camera and overrides EventCinematography automatically
            if (!uiBlocking && mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0.01f)
                {
                    if (core.CameraMode == CameraModeType.EventCinematography)
                        core.CameraMode = CameraModeType.WorldOverview;
                    _targetYaw += delta.x * 0.24f;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * 0.20f, 6f, 78f);
                }
            }

            // Scroll zooms cleanly
            if (!uiBlocking && mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    _targetDistance = Mathf.Clamp(_targetDistance - scroll * 0.08f, 12f, 340f);
                }
            }

            // WASD manual movement
            if (kb != null)
            {
                // Quick 'P' toggles presentation mode clean HUD ('H' is reserved for horse whistle)
                if (kb.pKey.wasPressedThisFrame && !IsTypingInTextField())
                    core.PresentationMode = !core.PresentationMode;

                Vector3 move = Vector3.zero;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.z += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.z -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                if (kb.eKey.isPressed) move.y += 0.7f;
                if (kb.qKey.isPressed) move.y -= 0.7f;

                if (move.sqrMagnitude > 0.01f && !IsTypingInTextField())
                {
                    if (core.CameraMode == CameraModeType.EventCinematography)
                        core.CameraMode = CameraModeType.FreeFly;

                    float speed = (kb.leftShiftKey.isPressed ? 65f : 28f) * Time.deltaTime;
                    if (core.CameraMode == CameraModeType.FreeFly || core.CameraMode == CameraModeType.GroundExploration)
                    {
                        Quaternion yawRot = Quaternion.Euler(0f, _targetYaw, 0f);
                        Vector3 worldStep = (yawRot * new Vector3(move.x, 0f, move.z) + Vector3.up * move.y) * speed;
                        _freeFlyPos += worldStep;
                        _freeFlyPos.x = Mathf.Clamp(_freeFlyPos.x, -280f, 280f);
                        _freeFlyPos.z = Mathf.Clamp(_freeFlyPos.z, -280f, 280f);
                    }
                    else
                    {
                        Quaternion yawRot = Quaternion.Euler(0f, _yaw, 0f);
                        _targetPivot += yawRot * new Vector3(move.x, 0f, move.z) * speed;
                        _targetPivot.x = Mathf.Clamp(_targetPivot.x, -240f, 240f);
                        _targetPivot.z = Mathf.Clamp(_targetPivot.z, -240f, 240f);
                        _targetPivot.y = WorldTopology.SampleHeight(_targetPivot.x, _targetPivot.z) + 3f;
                    }
                }
            }
        }

        private void UpdateFreeOrGroundTransform(WorldSimulationCore core)
        {
            if (core.CameraMode == CameraModeType.GroundExploration)
            {
                float groundH = WorldTopology.SampleHeight(_freeFlyPos.x, _freeFlyPos.z);
                _freeFlyPos.y = Mathf.Lerp(_freeFlyPos.y, groundH + 2.4f, Time.deltaTime * 10f);
            }
            else
            {
                _freeFlyPos = ClampAboveTerrain(_freeFlyPos, 2.2f);
            }

            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, Time.deltaTime * 12f);
            _pitch = Mathf.Lerp(_pitch, Mathf.Clamp(_targetPitch, -45f, 75f), Time.deltaTime * 12f);
            transform.position = Vector3.Lerp(transform.position, _freeFlyPos, Time.deltaTime * 12f);
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
        }

        public void ApplyModePreset(CameraModeType mode)
        {
            switch (mode)
            {
                case CameraModeType.WorldOverview:
                    _targetPivot = new Vector3(0f, 18f, 5f);
                    _targetYaw = 14f;
                    _targetPitch = 27f;
                    _targetDistance = 215f;
                    break;
                case CameraModeType.FreeFly:
                    _freeFlyPos = ClampAboveTerrain(transform.position, 3f);
                    break;
                case CameraModeType.GroundExploration:
                    var info = WorldRegionCatalog.Get(WorldEngineHub.Instance != null ? WorldEngineHub.Instance.Core.FocusedRegion : WorldRegionId.J_RuralSettlement);
                    _freeFlyPos = new Vector3(info.CenterXZ.x, WorldTopology.SampleHeight(info.CenterXZ.x, info.CenterXZ.y) + 2.4f, info.CenterXZ.y - 14f);
                    _targetPitch = 6f;
                    break;
                case CameraModeType.PresentationOrbit:
                    _targetPivot = new Vector3(4f, 18f, 12f);
                    _targetPitch = 24f;
                    _targetDistance = 178f;
                    break;
            }
        }

        public void FrameRegion(WorldRegionId region)
        {
            var info = WorldRegionCatalog.Get(region);
            float h = WorldTopology.SampleHeight(info.CenterXZ.x, info.CenterXZ.y);
            _targetPivot = new Vector3(info.CenterXZ.x, h + 4f, info.CenterXZ.y);

            switch (region)
            {
                case WorldRegionId.A_MountainRange:
                    _targetYaw = 8f; _targetPitch = 20f; _targetDistance = 155f; break;
                case WorldRegionId.B_HighlandLake:
                    _targetYaw = 28f; _targetPitch = 26f; _targetDistance = 95f; break;
                case WorldRegionId.C_WaterfallAndStreams:
                    _targetYaw = -16f; _targetPitch = 20f; _targetDistance = 68f; break;
                case WorldRegionId.G_RoadsAndBridges:
                    _targetYaw = 35f; _targetPitch = 24f; _targetDistance = 58f; break;
                case WorldRegionId.H_WindmillHill:
                    _targetYaw = 42f; _targetPitch = 18f; _targetDistance = 42f; break;
                case WorldRegionId.I_WatermillAndGate:
                    _targetYaw = -32f; _targetPitch = 22f; _targetDistance = 46f; break;
                case WorldRegionId.J_RuralSettlement:
                    _targetYaw = -28f; _targetPitch = 24f; _targetDistance = 66f; break;
                case WorldRegionId.K_Campsite:
                    _targetYaw = 34f; _targetPitch = 24f; _targetDistance = 32f; break;
                case WorldRegionId.L_CelebrationArea:
                    _targetYaw = -36f; _targetPitch = 22f; _targetDistance = 52f; break;
                default:
                    _targetYaw = 22f; _targetPitch = 25f; _targetDistance = 75f; break;
            }
            if (WorldEngineHub.Instance != null && WorldEngineHub.Instance.Core.CameraMode != CameraModeType.FreeFly)
                WorldEngineHub.Instance.Core.CameraMode = CameraModeType.RegionInspection;
        }

        public void SetDirectShot(Vector3 pivot, float yaw, float pitch, float distance)
        {
            _targetPivot = _pivotPos = pivot;
            _targetYaw = _yaw = yaw;
            _targetPitch = _pitch = pitch;
            _targetDistance = _distance = distance;
            if (WorldEngineHub.Instance != null && WorldEngineHub.Instance.Core != null)
                WorldEngineHub.Instance.Core.CameraMode = CameraModeType.RegionInspection;
            SnapImmediately();
        }

        public void SnapImmediately()
        {
            _pivotPos = _targetPivot;
            _yaw = _targetYaw;
            _pitch = _targetPitch;
            _distance = _targetDistance;
            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.position = ClampAboveTerrain(_pivotPos - rot * Vector3.forward * _distance, 2.2f);
            transform.LookAt(_pivotPos);
        }

        private void HandleEventCue(string eventTitle, string targetTag)
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;
            if (!hub.Core.AutoEventFramingEnabled) return;
            if (hub.Core.CameraMode == CameraModeType.FreeFly || hub.Core.CameraMode == CameraModeType.GroundExploration) return;

            if (_eventCooldowns.TryGetValue(eventTitle, out float nextAllowed) && Time.time < nextAllowed)
                return;
            _eventCooldowns[eventTitle] = Time.time + 14f;

            WorldRegionId region = targetTag switch
            {
                "RegionA" => WorldRegionId.A_MountainRange,
                "RegionD" => WorldRegionId.D_Forest,
                "RegionG" => WorldRegionId.G_RoadsAndBridges,
                "RegionL" => WorldRegionId.L_CelebrationArea,
                _ => WorldRegionId.F_RiverBasin
            };
            FrameRegion(region);
            hub.Core.CameraMode = CameraModeType.EventCinematography;
            _eventCueTimer = 6.5f;
        }

        private static Vector3 ClampAboveTerrain(Vector3 pos, float clearance)
        {
            float floor = WorldTopology.SampleHeight(pos.x, pos.z);
            if (Physics.Raycast(new Vector3(pos.x, pos.y + 80f, pos.z), Vector3.down, out RaycastHit hit, 180f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.point.y > floor) floor = hit.point.y;
            }
            floor += clearance;
            if (pos.y < floor) pos.y = floor;
            return pos;
        }

        private bool IsPointerOverInteractiveUI()
        {
            if (hudDocument == null || hudDocument.rootVisualElement == null || Mouse.current == null) return false;
            var panel = hudDocument.rootVisualElement.panel;
            if (panel == null) return false;
            Vector2 screenPos = Mouse.current.position.ReadValue();
            screenPos.y = Screen.height - screenPos.y;
            Vector2 panelPos = RuntimePanelUtils.ScreenToPanel(panel, screenPos);
            var picked = panel.Pick(panelPos);
            return picked != null && picked.pickingMode == PickingMode.Position && !picked.ClassListContains("passthrough-layer");
        }

        private bool IsTypingInTextField()
        {
            if (hudDocument == null || hudDocument.rootVisualElement == null || hudDocument.rootVisualElement.focusController == null)
                return false;
            return hudDocument.rootVisualElement.focusController.focusedElement is TextField;
        }
    }
}
