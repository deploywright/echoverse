using Echoverse.Systems;
using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.Exploration
{
    /// <summary>
    /// Seamless unified camera arbiter unifying First-Person, Third-Person, Mounted Horse,
    /// Boat Follow, Creative Mode, World Director Overview, and Cinematic Presentation cameras.
    /// Guarantees single camera handoff without double-transforms fighting ValleyCameraDirector.
    /// </summary>
    [DefaultExecutionOrder(45)]
    public sealed class UnifiedCameraSystem : MonoBehaviour
    {
        public static UnifiedCameraSystem Instance { get; private set; }
        public static bool IsDirectFollowActive { get; private set; }

        [Header("Scene Actors")]
        public PlayerCharacterController player;
        public HorseController horse;
        public BoatController[] boats;
        public ValleyCameraDirector directorCamera;

        [Header("Follow Settings")]
        public float mouseSensitivity = 0.18f;
        public float thirdPersonDistance = 4.6f;
        public float horseFollowDistance = 6.2f;
        public float boatFollowDistance = 7.4f;
        public float minFollowDistance = 2.4f;
        public float maxFollowDistance = 12.5f;

        private float _yaw = 0f;
        private float _pitch = 14f;
        private float _distanceOffset = 0f;
        private Vector3 _smoothedPos;
        private Quaternion _smoothedRot = Quaternion.identity;
        private bool _initialized;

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
            if (Instance == this)
            {
                Instance = null;
                IsDirectFollowActive = false;
            }
        }

        private void Start()
        {
            if (directorCamera == null) directorCamera = GetComponent<ValleyCameraDirector>();
            if (directorCamera == null) directorCamera = FindFirstObjectByType<ValleyCameraDirector>();
            if (player == null) player = FindFirstObjectByType<PlayerCharacterController>();
            if (horse == null) horse = FindFirstObjectByType<HorseController>();
            if (boats == null || boats.Length == 0) boats = FindObjectsByType<BoatController>(FindObjectsSortMode.None);

            if (player != null) _yaw = player.transform.eulerAngles.y;
            _smoothedPos = transform.position;
            _smoothedRot = transform.rotation;
            _initialized = true;
        }

        public void SetCameraAngles(float yawDeg, float pitchDeg)
        {
            _yaw = yawDeg;
            _pitch = Mathf.Clamp(pitchDeg, -65f, 75f);
            if (player != null) player.YawDegrees = _yaw;
        }

        private void LateUpdate()
        {
            if (!_initialized) return;
            var mgr = ExperienceModeManager.Instance;
            if (mgr == null) return;

            bool useExplorationFollow =
                mgr.CurrentMode == ExperienceMode.ImmersiveExploration ||
                mgr.CurrentMode == ExperienceMode.CreativeMode;

            IsDirectFollowActive = useExplorationFollow;
            if (!useExplorationFollow)
                return; // Let ValleyCameraDirector own WorldDirectorMode / CinematicMode camera smoothly

            if (player == null) player = FindFirstObjectByType<PlayerCharacterController>();
            if (player == null) return;

            bool uiBlocked = mgr.IsUiBlockingGameplayInput;
            if (!uiBlocked)
            {
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    if (MouseLookActive(mouse))
                    {
                        _yaw = Mathf.Repeat(_yaw + delta.x * mouseSensitivity, 360f);
                        _pitch = Mathf.Clamp(_pitch - delta.y * mouseSensitivity, -60f, 75f);
                    }

                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f && mgr.Perspective == ExplorationViewPerspective.ThirdPerson)
                    {
                        _distanceOffset = Mathf.Clamp(_distanceOffset - Mathf.Sign(scroll) * 0.45f, -1.8f, 6.0f);
                    }
                }
            }

            player.YawDegrees = _yaw;

            BoatController activeBoat = null;
            if (player.IsBoating && boats != null)
            {
                for (int i = 0; i < boats.Length; i++)
                    if (boats[i] != null && boats[i].IsOccupied) { activeBoat = boats[i]; break; }
            }

            Vector3 desiredPos;
            Quaternion desiredRot = Quaternion.Euler(_pitch, _yaw, 0f);

            if (mgr.Perspective == ExplorationViewPerspective.FirstPerson && !player.IsMounted && !player.IsBoating)
            {
                Transform eye = player.firstPersonEyeAnchor;
                desiredPos = eye != null ? eye.position : player.transform.position + Vector3.up * 1.62f;
                _smoothedPos = desiredPos;
                _smoothedRot = desiredRot;
            }
            else if (mgr.Perspective == ExplorationViewPerspective.FirstPerson && (player.IsMounted || player.IsBoating))
            {
                Vector3 headPos = player.transform.position + Vector3.up * 1.48f + (Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward * 0.14f);
                _smoothedPos = Vector3.Lerp(_smoothedPos, headPos, 1f - Mathf.Exp(-Time.deltaTime * 22f));
                _smoothedRot = desiredRot;
            }
            else
            {
                Vector3 targetPivot;
                float baseDist;
                if (activeBoat != null)
                {
                    targetPivot = activeBoat.transform.position + Vector3.up * 1.45f;
                    baseDist = boatFollowDistance;
                }
                else if (player.IsMounted && horse != null)
                {
                    targetPivot = horse.transform.position + Vector3.up * 1.85f;
                    baseDist = horseFollowDistance;
                }
                else
                {
                    targetPivot = player.thirdPersonLookTarget != null
                        ? player.thirdPersonLookTarget.position
                        : player.transform.position + Vector3.up * 1.48f;
                    baseDist = thirdPersonDistance;
                }

                float finalDist = Mathf.Clamp(baseDist + _distanceOffset, minFollowDistance, maxFollowDistance);
                Vector3 camBack = desiredRot * Vector3.forward;
                desiredPos = targetPivot - camBack * finalDist;

                // Terrain & Solid Geometry Collision Pull-In (ignoring character & horse triggers)
                if (Physics.SphereCast(targetPivot, 0.24f, -camBack, out RaycastHit hit, finalDist, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != null &&
                        !hit.collider.transform.IsChildOf(player.transform) &&
                        (horse == null || !hit.collider.transform.IsChildOf(horse.transform)))
                    {
                        desiredPos = targetPivot - camBack * Mathf.Max(1.05f, hit.distance - 0.18f);
                    }
                }

                float minTerrainY = WorldTopology.SampleHeight(desiredPos.x, desiredPos.z) + 0.55f;
                if (desiredPos.y < minTerrainY) desiredPos.y = minTerrainY;

                float tLerp = 1f - Mathf.Exp(-Time.deltaTime * 14f);
                _smoothedPos = Vector3.Lerp(_smoothedPos, desiredPos, tLerp);
                _smoothedRot = Quaternion.Slerp(_smoothedRot, desiredRot, tLerp);
            }

            transform.SetPositionAndRotation(_smoothedPos, _smoothedRot);
        }

        private static bool MouseLookActive(Mouse mouse)
        {
            // Support RMB drag cleanly alongside standard desktop look without fighting cursor clicks
            return mouse.rightButton.isPressed || Cursor.lockState == CursorLockMode.Locked;
        }
    }
}
