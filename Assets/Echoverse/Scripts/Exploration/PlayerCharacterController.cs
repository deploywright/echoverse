using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.Exploration
{
    public enum PlayerSurfaceType
    {
        Grass = 0,
        DirtTrail = 1,
        WoodBridge = 2,
        Snow = 3,
        ShallowWater = 4
    }

    /// <summary>
    /// Grounded CharacterController-based outdoor explorer supporting 1P & 3P perspectives,
    /// slope/traction modifiers from live soil/snow/water states, Animator state driving,
    /// contextual surface footstep SFX, and real physics-driven automation hooks (no teleporting).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerCharacterController : MonoBehaviour
    {
        [Header("Locomotion Speeds (m/s)")]
        public float walkSpeed = 3.2f;
        public float sprintSpeed = 6.2f;
        public float creativeFastSpeed = 11.5f;
        public float crouchSpeed = 1.9f;
        public float jumpSpeed = 5.4f;
        public float gravity = -19.5f;
        public float rotationSpeed = 12f;

        [Header("References")]
        public Transform visualRoot;
        public Transform firstPersonEyeAnchor;
        public Transform thirdPersonLookTarget;
        public ExplorationSurface explorationSurface;
        public Animator animator;
        public AudioSource footstepAudioSource;

        [Header("Contextual Footstep Clips")]
        public AudioClip clipStepGrass;
        public AudioClip clipStepDirt;
        public AudioClip clipStepWood;
        public AudioClip clipStepSnow;
        public AudioClip clipStepWater;

        private CharacterController _cc;
        private Renderer[] _visualRenderers;
        private float _verticalVelocity;
        private bool _isCrouching;
        private float _footstepAccum;
        private bool _rightFootNext;
        private float _yawDeg;
        private readonly RaycastHit[] _groundHits = new RaycastHit[12];

        // Programmatic physical locomotion driver for automated QA & soak tests
        private bool _autoMoveActive;
        private Vector3 _autoMoveWorldDir;
        private bool _autoMoveSprint;

        // 3P Whistle hand-to-mouth gesture bones & timer
        private Transform _rightArmBone;
        private Transform _rightForeArmBone;
        private Transform _rightHandBone;
        private Transform _headBone;
        private float _whistleGestureTimer;
        private float _whistleGestureDuration = 0.72f;

        public bool IsMounted { get; private set; }
        public bool IsBoating { get; private set; }
        public bool IsCrouching => _isCrouching;
        public bool IsWhistleGestureActive => _whistleGestureTimer > 0f;
        public float CurrentHorizontalSpeed { get; private set; }
        public PlayerSurfaceType CurrentSurface { get; private set; }
        public float CurrentSpeedModifier { get; private set; } = 1f;
        public bool IsGrounded => _cc != null && _cc.isGrounded;
        public float YawDegrees
        {
            get => _yawDeg;
            set => _yawDeg = value;
        }

        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimMounted = Animator.StringToHash("Mounted");
        private static readonly int AnimBoating = Animator.StringToHash("Boating");
        private static readonly int AnimCrouching = Animator.StringToHash("Crouching");
        private static readonly int AnimRowSpeed = Animator.StringToHash("RowSpeed");
        private static readonly int AnimGrounded = Animator.StringToHash("Grounded");

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (_cc != null) _cc.minMoveDistance = 0f;
            if (visualRoot == null && transform.childCount > 0)
                visualRoot = transform.Find("RangerVisual") ?? transform.GetChild(0);
            if (animator == null && visualRoot != null)
                animator = visualRoot.GetComponentInChildren<Animator>(true);

            _visualRenderers = visualRoot != null
                ? visualRoot.GetComponentsInChildren<Renderer>(true)
                : GetComponentsInChildren<Renderer>(true);

            CacheUpperBodyBones();

            _yawDeg = transform.eulerAngles.y;

            if (ExperienceModeManager.Instance != null)
                ExperienceModeManager.Instance.OnPerspectiveChanged += OnPerspectiveChanged;
        }

        private void CacheUpperBodyBones()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "RightArm") _rightArmBone = t;
                else if (t.name == "RightForeArm") _rightForeArmBone = t;
                else if (t.name == "RightHand") _rightHandBone = t;
                else if (t.name == "Head") _headBone = t;
            }
        }

        public void PlayWhistleGesture(float duration = 0.72f)
        {
            if (IsMounted || IsBoating) return;
            _whistleGestureDuration = Mathf.Max(0.25f, duration);
            _whistleGestureTimer = _whistleGestureDuration;
        }

        private void OnDestroy()
        {
            if (ExperienceModeManager.Instance != null)
                ExperienceModeManager.Instance.OnPerspectiveChanged -= OnPerspectiveChanged;
        }

        private void Start()
        {
            RefreshPerspectiveVisibility();
            SnapToGroundSafely();
        }

        public void SnapToGroundSafely()
        {
            Vector3 p = transform.position;
            float probeTopY = Mathf.Max(p.y + 2.5f, ExplorationSurface.GroundAt(explorationSurface, p) + 2.5f);
            int hitCount = Physics.RaycastNonAlloc(new Vector3(p.x, probeTopY, p.z), Vector3.down, _groundHits, 60f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = float.NegativeInfinity;
            bool foundGround = false;
            for (int i = 0; i < hitCount; i++)
            {
                var h = _groundHits[i];
                if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                if (h.point.y > bestY)
                {
                    bestY = h.point.y;
                    foundGround = true;
                }
            }
            p.y = foundGround ? bestY : ExplorationSurface.GroundAt(explorationSurface, p);

            if (_cc != null)
            {
                _cc.enabled = false;
                transform.position = p;
                _cc.enabled = true;
            }
            else
            {
                transform.position = p;
            }
        }

        public void SetMountedState(bool mounted)
        {
            IsMounted = mounted;
            if (mounted) _isCrouching = false;
            if (_cc != null) _cc.enabled = !mounted && !IsBoating;
            if (animator != null)
            {
                animator.SetBool(AnimMounted, mounted);
                animator.SetBool(AnimBoating, IsBoating);
                animator.SetBool(AnimCrouching, false);
            }
            if (mounted) CurrentHorizontalSpeed = 0f;
            RefreshPerspectiveVisibility();
        }

        public void SetBoatingState(bool boating)
        {
            IsBoating = boating;
            if (boating) _isCrouching = false;
            if (_cc != null) _cc.enabled = !boating && !IsMounted;
            if (animator != null)
            {
                animator.SetBool(AnimBoating, boating);
                animator.SetBool(AnimMounted, IsMounted);
                animator.SetBool(AnimCrouching, false);
                if (!boating) animator.SetFloat(AnimRowSpeed, 0f);
            }
            if (boating) CurrentHorizontalSpeed = 0f;
            RefreshPerspectiveVisibility();
        }

        public void SetBoatRowingSpeed(float normalizedEffort)
        {
            if (animator != null && animator.isActiveAndEnabled)
                animator.SetFloat(AnimRowSpeed, Mathf.Clamp01(normalizedEffort));
        }

        public void SetAutoWorldMove(Vector3 worldDirectionXZ, bool sprint)
        {
            _autoMoveActive = true;
            worldDirectionXZ.y = 0f;
            _autoMoveWorldDir = worldDirectionXZ.sqrMagnitude > 0.0001f ? worldDirectionXZ.normalized : Vector3.zero;
            _autoMoveSprint = sprint;
        }

        public void ClearAutoMove()
        {
            _autoMoveActive = false;
            _autoMoveWorldDir = Vector3.zero;
            _autoMoveSprint = false;
        }

        private void OnPerspectiveChanged(ExplorationViewPerspective _)
        {
            RefreshPerspectiveVisibility();
        }

        public void RefreshPerspectiveVisibility()
        {
            if (_visualRenderers == null) return;
            var mgr = ExperienceModeManager.Instance;
            bool hideLocalMesh = mgr != null &&
                                 mgr.Perspective == ExplorationViewPerspective.FirstPerson &&
                                 !IsMounted && !IsBoating &&
                                 mgr.CurrentMode != ExperienceMode.WorldDirectorMode;

            for (int i = 0; i < _visualRenderers.Length; i++)
            {
                if (_visualRenderers[i] != null)
                    _visualRenderers[i].enabled = !hideLocalMesh;
            }
        }

        private void Update()
        {
            if (IsMounted || IsBoating || _cc == null || !_cc.enabled)
                return;

            var mgr = ExperienceModeManager.Instance;
            if (mgr != null && mgr.CurrentMode == ExperienceMode.WorldDirectorMode && !_autoMoveActive)
            {
                UpdateAnimator(0f, true);
                return;
            }

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            bool uiBlocked = mgr != null && mgr.IsUiBlockingGameplayInput;

            Vector3 desiredMoveDir = Vector3.zero;
            bool sprint = false;
            bool wantJump = false;

            if (_autoMoveActive)
            {
                desiredMoveDir = _autoMoveWorldDir;
                sprint = _autoMoveSprint;
            }
            else if (!uiBlocked)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    float h = 0f;
                    float v = 0f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;

                    if (kb.cKey.wasPressedThisFrame)
                        _isCrouching = !_isCrouching;

                    sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                    wantJump = kb.spaceKey.wasPressedThisFrame;

                    if (Mathf.Abs(h) > 0.01f || Mathf.Abs(v) > 0.01f)
                    {
                        Quaternion camRot = Quaternion.Euler(0f, _yawDeg, 0f);
                        Vector3 fwd = camRot * Vector3.forward;
                        Vector3 right = camRot * Vector3.right;
                        desiredMoveDir = (fwd * v + right * h).normalized;
                    }
                }
            }

            EvaluateSurfaceAndModifiers(out float speedMod);
            CurrentSpeedModifier = speedMod;

            bool creative = mgr != null && mgr.AllowsFreeCameraOrCreativeBypass;
            float baseSpeed = _isCrouching ? crouchSpeed : (sprint ? (creative ? creativeFastSpeed : sprintSpeed) : walkSpeed);
            float targetSpeed = desiredMoveDir.sqrMagnitude > 0.01f ? baseSpeed * speedMod : 0f;

            // Gentle deep-water block outside Creative Mode so player stays grounded near shores/docks
            Vector3 nextStepCheck = transform.position + desiredMoveDir * (targetSpeed * dt + 0.55f);
            if (!creative && ExplorationSurface.TryWaterAt(explorationSurface, nextStepCheck, out float waterSurfY))
            {
                float bedY = ExplorationSurface.GroundAt(explorationSurface, nextStepCheck);
                bool onBridgeOrDock = Physics.Raycast(new Vector3(nextStepCheck.x, waterSurfY + 3f, nextStepCheck.z),
                    Vector3.down, out RaycastHit surfHit, 3.6f, ~0, QueryTriggerInteraction.Ignore) &&
                    surfHit.point.y >= waterSurfY - 0.1f;

                if (!onBridgeOrDock && waterSurfY - bedY > 1.05f)
                {
                    targetSpeed = 0f;
                    desiredMoveDir = Vector3.zero;
                }
            }

            bool wasGrounded = _cc.isGrounded;
            bool jumpedThisFrame = false;
            if (wasGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -2.2f;
                if (wantJump && !_isCrouching)
                {
                    _verticalVelocity = jumpSpeed;
                    jumpedThisFrame = true;
                }
            }
            else
            {
                _verticalVelocity += gravity * dt;
            }

            // Smooth facing rotation toward movement (3P) or camera yaw (1P)
            if (mgr != null && mgr.Perspective == ExplorationViewPerspective.FirstPerson)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _yawDeg, 0f), dt * rotationSpeed * 1.4f);
            }
            else if (desiredMoveDir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredMoveDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * rotationSpeed);
            }

            Vector3 velocity = desiredMoveDir * targetSpeed;
            velocity.y = _verticalVelocity;
            _cc.Move(velocity * dt);

            if (wasGrounded && !jumpedThisFrame && !_cc.isGrounded && _verticalVelocity <= 0f)
            {
                float maxSnap = Mathf.Max(0.55f, _cc.stepOffset + 0.12f);
                Vector3 probeOrigin = transform.position + Vector3.up * 0.4f;
                int hitCount = Physics.RaycastNonAlloc(probeOrigin, Vector3.down, _groundHits, 0.4f + maxSnap, ~0, QueryTriggerInteraction.Ignore);
                float bestY = float.NegativeInfinity;
                bool foundGround = false;
                for (int i = 0; i < hitCount; i++)
                {
                    var h = _groundHits[i];
                    if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                    if (h.point.y > transform.position.y + 0.12f) continue;
                    if (h.point.y > bestY)
                    {
                        bestY = h.point.y;
                        foundGround = true;
                    }
                }
                if (foundGround)
                {
                    float gap = transform.position.y - bestY;
                    if (gap > 0.002f && gap <= maxSnap)
                    {
                        _cc.Move(Vector3.down * (gap + _cc.skinWidth + 0.01f));
                        if (_cc.isGrounded)
                            _verticalVelocity = -2.2f;
                    }
                }
            }

            Vector3 clamped = ExplorationSurface.ClampToGroundArea(explorationSurface, transform.position, 12f);
            if (clamped.x != transform.position.x || clamped.z != transform.position.z)
            {
                _cc.enabled = false;
                transform.position = clamped;
                _cc.enabled = true;
            }

            CurrentHorizontalSpeed = targetSpeed;
            UpdateAnimator(targetSpeed / Mathf.Max(1f, sprintSpeed), _cc.isGrounded);
            StepFootstepAudio(targetSpeed, dt);
        }

        private void EvaluateSurfaceAndModifiers(out float speedMod)
        {
            speedMod = 1f;
            var mgr = ExperienceModeManager.Instance;
            bool creative = mgr != null && mgr.AllowsFreeCameraOrCreativeBypass;

            Vector3 p = transform.position;
            float roadDist = explorationSurface == null ? WorldTopology.GetRoadDistance(p.x, p.z) : float.PositiveInfinity;
            bool inWater = ExplorationSurface.TryWaterAt(explorationSurface, p, out float waterY);
            float groundY = ExplorationSurface.GroundAt(explorationSurface, p);

            var hub = WorldEngineHub.Instance;
            var core = hub != null ? hub.Core : null;

            if (p.y > groundY + 0.35f)
            {
                CurrentSurface = PlayerSurfaceType.WoodBridge;
                return;
            }

            if (inWater && waterY - groundY > 0.08f)
            {
                CurrentSurface = PlayerSurfaceType.ShallowWater;
                if (!creative) speedMod *= 0.62f;
                return;
            }

            if (core != null && (core.SnowAccumulation > 0.22f || (p.y > 48f && core.AmbientTempC < 2f)))
            {
                CurrentSurface = PlayerSurfaceType.Snow;
                if (!creative) speedMod *= 0.78f;
                return;
            }

            if (roadDist < 4.0f)
            {
                CurrentSurface = PlayerSurfaceType.DirtTrail;
                if (core != null && core.SurfaceMud > 0.45f && !creative) speedMod *= 0.90f;
                return;
            }

            CurrentSurface = PlayerSurfaceType.Grass;
            if (core != null && core.SurfaceMud > 0.30f && !creative) speedMod *= 0.84f;
        }

        private void UpdateAnimator(float normalizedSpeed, bool grounded)
        {
            if (animator == null || !animator.isActiveAndEnabled) return;
            animator.SetFloat(AnimSpeed, Mathf.Clamp01(normalizedSpeed));
            animator.SetBool(AnimGrounded, grounded);
            animator.SetBool(AnimCrouching, _isCrouching);
        }

        private void StepFootstepAudio(float speed, float dt)
        {
            if (!_cc.isGrounded || speed < 0.35f)
            {
                _footstepAccum = 0f;
                return;
            }

            _footstepAccum += speed * dt;
            if (_footstepAccum < 1.55f) return;
            _footstepAccum = 0f;
            _rightFootNext = !_rightFootNext;

            if (CurrentSurface == PlayerSurfaceType.ShallowWater)
            {
                if (ExplorationSurface.TryWaterAt(explorationSurface, transform.position, out float wy))
                    WaterAndWetnessFXSystem.EnsureExists().EmitWaterRipple(new Vector3(transform.position.x, wy, transform.position.z), 0.38f, 1.95f, 7);
            }
            else if (CurrentSurface != PlayerSurfaceType.WoodBridge)
            {
                GroundPrintTrailSystem.EnsureExists().EmitPrint(transform.position, transform.forward, GroundPrintKind.Footstep, _rightFootNext);
            }

            AudioClip clip = CurrentSurface switch
            {
                PlayerSurfaceType.DirtTrail => clipStepDirt,
                PlayerSurfaceType.WoodBridge => clipStepWood,
                PlayerSurfaceType.Snow => clipStepSnow,
                PlayerSurfaceType.ShallowWater => clipStepWater,
                _ => clipStepGrass
            };

            if (footstepAudioSource != null && clip != null)
            {
                footstepAudioSource.pitch = Random.Range(0.92f, 1.08f);
                footstepAudioSource.PlayOneShot(clip, Mathf.Clamp01(speed / sprintSpeed) * 0.65f + 0.15f);
            }
        }

        private void LateUpdate()
        {
            if (_whistleGestureTimer <= 0f) return;

            _whistleGestureTimer -= Time.deltaTime;
            if (IsMounted || IsBoating || _whistleGestureTimer <= 0f)
            {
                if (IsMounted || IsBoating) _whistleGestureTimer = 0f;
                return;
            }

            if (_rightArmBone == null || _rightForeArmBone == null || _rightHandBone == null)
                CacheUpperBodyBones();
            if (_rightArmBone == null || _rightForeArmBone == null || _rightHandBone == null)
                return;

            float progress = Mathf.Clamp01(1f - (_whistleGestureTimer / Mathf.Max(0.1f, _whistleGestureDuration)));
            // Fast rise to mouth, natural sustained whistle hold, smooth drop back down
            float w = Mathf.Pow(Mathf.Sin(progress * Mathf.PI), 0.72f);
            if (w <= 0.01f) return;

            Vector3 elbowGoalWorld = transform.TransformPoint(new Vector3(0.32f, 1.35f, 0.22f));
            Vector3 curUpperDir = (_rightForeArmBone.position - _rightArmBone.position);
            Vector3 tgtUpperDir = (elbowGoalWorld - _rightArmBone.position);
            if (curUpperDir.sqrMagnitude > 0.0001f && tgtUpperDir.sqrMagnitude > 0.0001f)
            {
                Quaternion armDelta = Quaternion.FromToRotation(curUpperDir.normalized, tgtUpperDir.normalized);
                _rightArmBone.rotation = Quaternion.Slerp(Quaternion.identity, armDelta, w) * _rightArmBone.rotation;
            }

            Vector3 mouthGoalWorld = _headBone != null
                ? _headBone.position + transform.forward * 0.15f + transform.right * 0.03f - transform.up * 0.02f
                : transform.TransformPoint(new Vector3(0.03f, 1.55f, 0.16f));
            Vector3 curForeDir = (_rightHandBone.position - _rightForeArmBone.position);
            Vector3 tgtForeDir = (mouthGoalWorld - _rightForeArmBone.position);
            if (curForeDir.sqrMagnitude > 0.0001f && tgtForeDir.sqrMagnitude > 0.0001f)
            {
                Quaternion foreDelta = Quaternion.FromToRotation(curForeDir.normalized, tgtForeDir.normalized);
                _rightForeArmBone.rotation = Quaternion.Slerp(Quaternion.identity, foreDelta, w) * _rightForeArmBone.rotation;
            }

            if (_headBone != null)
            {
                Quaternion headTilt = Quaternion.AngleAxis(-6f * w, transform.right);
                _headBone.rotation = headTilt * _headBone.rotation;
            }
        }
    }
}
