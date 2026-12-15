using Echoverse.Systems;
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
        private float _followDistance;
        private bool _hasFollowDistance;
        private bool _wasCursorLockedLastFrame;
        private readonly RaycastHit[] _cameraHits = new RaycastHit[16];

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
            {
                _hasFollowDistance = false;
                _wasCursorLockedLastFrame = false;
                return;
            }

            if (player == null) player = FindFirstObjectByType<PlayerCharacterController>();
            if (player == null) return;

            bool uiBlocked = mgr.IsUiBlockingGameplayInput;
            bool isLockedNow = Cursor.lockState == CursorLockMode.Locked;
            if (!uiBlocked)
            {
                var mouse = Mouse.current;
                if (mouse != null)
                {
                    if (MouseLookActive(mouse) && (!isLockedNow || _wasCursorLockedLastFrame))
                    {
                        Vector2 delta = Vector2.ClampMagnitude(mouse.delta.ReadValue(), 140f);
                        _yaw = Mathf.Repeat(_yaw + delta.x * mouseSensitivity, 360f);
                        _pitch = Mathf.Clamp(_pitch - delta.y * mouseSensitivity, -60f, 75f);
                    }

                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f && mgr.Perspective == ExplorationViewPerspective.ThirdPerson)
                    {
                        _distanceOffset = Mathf.Clamp(_distanceOffset - Mathf.Sign(scroll) * 0.45f, -1.8f, 6.0f);
                    }
                }
                _wasCursorLockedLastFrame = isLockedNow;
            }
            else
            {
                _wasCursorLockedLastFrame = false;
            }

            player.YawDegrees = _yaw;

            BoatController activeBoat = null;
            if (player.IsBoating && boats != null)
            {
                for (int i = 0; i < boats.Length; i++)
                    if (boats[i] != null && boats[i].IsOccupied) { activeBoat = boats[i]; break; }
            }

            Vector3 desiredPos;
            if (mgr.Perspective == ExplorationViewPerspective.FirstPerson)
                _hasFollowDistance = false;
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

                float requestedDistance = Mathf.Clamp(baseDist + _distanceOffset, minFollowDistance, maxFollowDistance);
                float smoothing = 1f - Mathf.Exp(-Time.deltaTime * 14f);
                _smoothedRot = _hasFollowDistance
                    ? Quaternion.Slerp(_smoothedRot, desiredRot, smoothing)
                    : desiredRot;
                Vector3 castDirection = -(_smoothedRot * Vector3.forward);
                float clearDistance = FindClearFollowDistance(targetPivot, castDirection, requestedDistance, activeBoat);
                // Retract immediately. Ease back out only along the current, freshly tested line of sight.
                _followDistance = !_hasFollowDistance || clearDistance <= _followDistance
                    ? clearDistance
                    : Mathf.Lerp(_followDistance, clearDistance, smoothing);
                _hasFollowDistance = true;
                _smoothedPos = targetPivot + castDirection * _followDistance;
            }

            transform.SetPositionAndRotation(_smoothedPos, _smoothedRot);
        }

        private float FindClearFollowDistance(Vector3 pivot, Vector3 direction, float requested, BoatController activeBoat)
        {
            const float radius = 0.24f;
            const float surfaceGap = 0.08f;
            int count = Physics.SphereCastNonAlloc(pivot, radius, direction, _cameraHits, requested,
                ~0, QueryTriggerInteraction.Ignore);
            RaycastHit[] hits = _cameraHits;
            if (count == hits.Length)
            {
                hits = Physics.SphereCastAll(pivot, radius, direction, requested, ~0, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }

            float clear = requested;
            for (int i = 0; i < count; i++)
            {
                Collider collider = hits[i].collider;
                if (collider == null ||
                    collider.transform.IsChildOf(player.transform) ||
                    (horse != null && collider.transform.IsChildOf(horse.transform)) ||
                    (activeBoat != null && collider.transform.IsChildOf(activeBoat.transform)))
                    continue;

                clear = Mathf.Min(clear, Mathf.Max(0f, hits[i].distance - surfaceGap));
            }
            return clear;
        }

        private static bool MouseLookActive(Mouse mouse)
        {
            // Support RMB drag cleanly alongside standard desktop look without fighting cursor clicks
            return mouse.rightButton.isPressed || Cursor.lockState == CursorLockMode.Locked;
        }
    }
}
