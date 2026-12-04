using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.Exploration
{
    public enum HorseGait
    {
        Idle = 0,
        Walk = 1,
        Trot = 2,
        Canter = 3,
        Gallop = 4
    }

    /// <summary>
    /// 5-gait rideable equestrian controller backed by Mesh2Motion 56-bone Horse Animator
    /// (Idle, Walk, Trot, Run, Rear, Eating, Turn_Left, Turn_Right), momentum & turn inertia,
    /// slope/water checks, lightning/rockfall/fire startle reactions (bypassable in CreativeMode),
    /// hoofbeat audio, and programmatic auto-ride hooks for real physical route traversal QA.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class HorseController : MonoBehaviour
    {
        [Header("Equestrian Locomotion")]
        public float walkSpeed = 3.0f;
        public float trotSpeed = 6.2f;
        public float canterSpeed = 9.5f;
        public float gallopSpeed = 13.8f;
        public float turnSpeedWalk = 95f;
        public float turnSpeedGallop = 56f;
        public float acceleration = 11f;
        public float deceleration = 14f;
        public float gravity = -20f;

        [Header("References")]
        public Transform riderSeatAnchor;
        public Animator horseAnimator;
        public AudioSource horseAudioSource;
        public AudioClip clipHoofWalk;
        public AudioClip clipHoofTrot;
        public AudioClip clipHoofGallop;
        public AudioClip clipSnort;

        private CharacterController _cc;
        private float _currentSpeed;
        private float _verticalVelocity;
        private float _hoofAccum;
        private bool _rightHoofNext;
        private float _startleCooldown;
        private Transform _tailBone;
        private float _secondaryPhase;
        private int _lastLightningSeen = -1;
        private int _lastRockfallSeen = -1;
        private bool _isAutoRiding;
        private Vector3 _autoRideWorldDir;
        private HorseGait _autoRideTargetGait;

        public HorseGait CurrentGait { get; private set; } = HorseGait.Idle;
        public HorseGait RequestedGait { get; private set; } = HorseGait.Trot;
        public bool IsRidden { get; private set; }
        public bool IsBeingRecalled { get; set; }
        public float CurrentSpeedMetersPerSec => _currentSpeed;
        public bool IsStartled => StartleTimer > 0f;
        public float StartleTimer { get; private set; }

        private static readonly int AnimSpeed = Animator.StringToHash("Speed");
        private static readonly int AnimGait = Animator.StringToHash("Gait");
        private static readonly int AnimRearTrigger = Animator.StringToHash("Rear");

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (horseAnimator == null)
                horseAnimator = GetComponentInChildren<Animator>(true);
            if (riderSeatAnchor == null)
                riderSeatAnchor = FindDeepChild(transform, "RiderSeat") ?? FindDeepChild(transform, "spine_2") ?? transform;
            _tailBone = FindDeepChild(transform, "tail_1") ?? FindDeepChild(transform, "tail_01") ?? FindDeepChild(transform, "tail");
        }

        private void Start()
        {
            var hub = WorldEngineHub.Instance;
            if (hub?.Core != null)
            {
                _lastLightningSeen = hub.Core.LightningCount;
                _lastRockfallSeen = hub.Core.RockfallsTriggered;
            }
            SnapToGroundSafely();
        }

        public void SnapToGroundSafely()
        {
            Vector3 p = transform.position;
            if (Physics.Raycast(new Vector3(p.x, p.y + 40f, p.z), Vector3.down, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && !hit.collider.transform.IsChildOf(transform))
                    p.y = hit.point.y + 0.05f;
            }
            else
            {
                p.y = WorldTopology.SampleHeight(p.x, p.z) + 0.05f;
            }
            if (_cc != null)
            {
                _cc.enabled = false;
                transform.position = p;
                _cc.enabled = true;
            }
        }

        public void SetRidden(bool ridden)
        {
            IsRidden = ridden;
            if (!ridden)
            {
                RequestedGait = HorseGait.Trot;
                ClearAutoRide();
            }
        }

        public bool SetGait(HorseGait gait)
        {
            RequestedGait = gait;
            return true;
        }

        public void ClearStartle()
        {
            StartleTimer = 0f;
            _startleCooldown = 0f;
        }

        public void TriggerStartle(string reason = "Environmental hazard")
        {
            var mgr = ExperienceModeManager.Instance;
            if (mgr != null && mgr.AllowsFreeCameraOrCreativeBypass) return;
            if (_startleCooldown > 0f) return;

            StartleTimer = 1.65f;
            _startleCooldown = 5.0f;
            if (horseAnimator != null) horseAnimator.SetTrigger(AnimRearTrigger);
            if (horseAudioSource != null && clipSnort != null) horseAudioSource.PlayOneShot(clipSnort, 0.85f);
        }

        public void SetAutoRide(Vector3 worldDirXZ, HorseGait gait)
        {
            _isAutoRiding = true;
            worldDirXZ.y = 0f;
            _autoRideWorldDir = worldDirXZ.sqrMagnitude > 0.0001f ? worldDirXZ.normalized : Vector3.zero;
            _autoRideTargetGait = gait;
            RequestedGait = gait;
        }

        public void ClearAutoRide()
        {
            _isAutoRiding = false;
            _autoRideWorldDir = Vector3.zero;
        }

        /// <summary>
        /// Moves the unmounted horse toward a target spot during [H] whistle recall without teleporting.
        /// </summary>
        public void StepRecallMove(Vector3 targetWorldPos, float dt)
        {
            Vector3 toTarget = targetWorldPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            if (dist < 2.2f)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, deceleration * dt);
                CurrentGait = HorseGait.Idle;
                ApplyGravityAndMove(transform.forward, _currentSpeed, dt);
                return;
            }

            Vector3 dir = toTarget / dist;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, dt * 12f);
            float targetSpeed = dist > 12f ? canterSpeed : trotSpeed;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, acceleration * dt);
            CurrentGait = dist > 12f ? HorseGait.Canter : HorseGait.Trot;
            ApplyGravityAndMove(transform.forward, _currentSpeed, dt);
            UpdateHorseAnimator();
            StepHoofAudio(dt);
        }

        private void Update()
        {
            if (_cc == null || !_cc.enabled) return;

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            EvaluateEnvironmentalStartle();

            if (ExperienceModeManager.Instance != null && ExperienceModeManager.Instance.AllowsFreeCameraOrCreativeBypass)
                StartleTimer = 0f;

            if (_startleCooldown > 0f) _startleCooldown -= dt;
            if (StartleTimer > 0f)
            {
                StartleTimer -= dt;
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, deceleration * 1.4f * dt);
                CurrentGait = HorseGait.Idle;
                ApplyGravityAndMove(transform.forward, _currentSpeed, dt);
                UpdateHorseAnimator();
                return;
            }

            if (!IsRidden)
            {
                if (IsBeingRecalled)
                    return;

                // When unmounted & not actively recalled, gently bleed velocity to zero
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, deceleration * dt);
                CurrentGait = _currentSpeed > 0.3f ? HorseGait.Walk : HorseGait.Idle;
                ApplyGravityAndMove(transform.forward, _currentSpeed, dt);
                UpdateHorseAnimator();
                return;
            }

            var mgr = ExperienceModeManager.Instance;
            bool uiBlocked = mgr != null && mgr.IsUiBlockingGameplayInput;

            if (_isAutoRiding)
            {
                if (_autoRideWorldDir.sqrMagnitude > 0.001f)
                {
                    Quaternion targetRot = Quaternion.LookRotation(_autoRideWorldDir, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeedWalk * 1.5f * dt);
                    float tgtSpeed = GetSpeedForGait(_autoRideTargetGait);
                    _currentSpeed = Mathf.MoveTowards(_currentSpeed, tgtSpeed, acceleration * dt);
                    CurrentGait = _autoRideTargetGait;
                }
                else
                {
                    _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, deceleration * dt);
                    CurrentGait = _currentSpeed > 0.3f ? HorseGait.Walk : HorseGait.Idle;
                }
            }
            else if (!uiBlocked)
            {
                HandleManualMountedInput(dt);
            }
            else
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, deceleration * dt);
                CurrentGait = _currentSpeed > 0.3f ? HorseGait.Walk : HorseGait.Idle;
            }

            ApplyGravityAndMove(transform.forward, _currentSpeed, dt);
            AlignHorseToGroundSlope(dt);
            UpdateHorseAnimator();
            StepHoofAudio(dt);
        }

        private void HandleManualMountedInput(float dt)
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            float throttle = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 0.45f;

            float steer = 0f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;

            if (kb.leftShiftKey.wasPressedThisFrame && RequestedGait < HorseGait.Gallop)
                RequestedGait = (HorseGait)((int)RequestedGait + 1);
            if (kb.leftCtrlKey.wasPressedThisFrame && RequestedGait > HorseGait.Walk)
                RequestedGait = (HorseGait)((int)RequestedGait - 1);

            if (Mathf.Abs(steer) > 0.01f)
            {
                float tSpeed = Mathf.Lerp(turnSpeedWalk, turnSpeedGallop, Mathf.Clamp01(_currentSpeed / gallopSpeed));
                transform.Rotate(Vector3.up, steer * tSpeed * dt, Space.World);
            }

            float speedMod = EvaluateHorseSurfaceSpeedModifier();
            if (throttle > 0.05f)
            {
                HorseGait effectiveGait = (kb.leftShiftKey.isPressed && RequestedGait >= HorseGait.Trot)
                    ? HorseGait.Gallop
                    : (RequestedGait == HorseGait.Idle ? HorseGait.Walk : RequestedGait);

                float tgtSpeed = GetSpeedForGait(effectiveGait) * speedMod;
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, tgtSpeed, acceleration * dt);
                CurrentGait = ClassifySpeedToGait(_currentSpeed);
            }
            else if (throttle < -0.05f)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, -1.8f, deceleration * dt);
                CurrentGait = HorseGait.Walk;
            }
            else
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, deceleration * dt);
                CurrentGait = ClassifySpeedToGait(_currentSpeed);
            }
        }

        private void EvaluateEnvironmentalStartle()
        {
            var hub = WorldEngineHub.Instance;
            if (hub?.Core == null) return;
            var core = hub.Core;

            if (core.LightningCount != _lastLightningSeen)
            {
                _lastLightningSeen = core.LightningCount;
                TriggerStartle("Lightning flash");
            }
            else if (core.RockfallsTriggered != _lastRockfallSeen)
            {
                _lastRockfallSeen = core.RockfallsTriggered;
                TriggerStartle("Rockfall tremor");
            }
        }

        private float EvaluateHorseSurfaceSpeedModifier()
        {
            var mgr = ExperienceModeManager.Instance;
            if (mgr != null && mgr.AllowsFreeCameraOrCreativeBypass) return 1.15f;

            var core = WorldEngineHub.Instance?.Core;
            Vector3 p = transform.position;
            float mod = 1f;
            if (WorldTopology.IsInRiverOrLakeWater(p.x, p.z, out float waterY))
            {
                float bedY = WorldTopology.SampleHeight(p.x, p.z);
                if (waterY - bedY > 0.2f) mod *= 0.52f;
            }
            else if (core != null && core.SnowAccumulation > 0.25f)
            {
                mod *= 0.80f;
            }
            else if (core != null && core.SurfaceMud > 0.35f && WorldTopology.GetRoadDistance(p.x, p.z) > 4f)
            {
                mod *= 0.84f;
            }
            return mod;
        }

        private void ApplyGravityAndMove(Vector3 moveDir, float speed, float dt)
        {
            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -3.0f;
            else _verticalVelocity += gravity * dt;

            // Block wading into deep Highland Lake / deep mid-river outside CreativeMode
            Vector3 nextXZ = transform.position + moveDir * (speed * dt + 0.9f);
            var mgr = ExperienceModeManager.Instance;
            bool creative = mgr != null && mgr.AllowsFreeCameraOrCreativeBypass;
            if (!creative && speed > 0.05f && WorldTopology.IsInRiverOrLakeWater(nextXZ.x, nextXZ.z, out float wy))
            {
                float bedY = WorldTopology.SampleHeight(nextXZ.x, nextXZ.z);
                bool onBridge = Physics.Raycast(new Vector3(nextXZ.x, wy + 3f, nextXZ.z),
                    Vector3.down, out RaycastHit hit, 3.6f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y >= wy - 0.1f;
                if (!onBridge && wy - bedY > 1.25f)
                    speed = 0f;
            }

            Vector3 vel = moveDir * speed;
            vel.y = _verticalVelocity;
            _cc.Move(vel * dt);

            float lim = WorldTopology.HalfSize - 14f;
            Vector3 pos = transform.position;
            if (Mathf.Abs(pos.x) > lim || Mathf.Abs(pos.z) > lim)
            {
                _cc.enabled = false;
                transform.position = new Vector3(Mathf.Clamp(pos.x, -lim, lim), pos.y, Mathf.Clamp(pos.z, -lim, lim));
                _cc.enabled = true;
            }
        }

        private void AlignHorseToGroundSlope(float dt)
        {
            if (Physics.Raycast(transform.position + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                // Clamp terrain normal pitch/roll to <= 28 degrees so horse stays realistic across steep gullies
                Vector3 clampedUp = hit.normal.normalized;
                float tilt = Vector3.Angle(Vector3.up, clampedUp);
                if (tilt > 28f)
                    clampedUp = Vector3.Slerp(Vector3.up, clampedUp, 28f / tilt).normalized;

                Vector3 fwdOnPlane = Vector3.ProjectOnPlane(transform.forward, clampedUp).normalized;
                if (fwdOnPlane.sqrMagnitude > 0.01f)
                {
                    Quaternion desired = Quaternion.LookRotation(fwdOnPlane, clampedUp);
                    transform.rotation = Quaternion.Slerp(transform.rotation, desired, dt * 8f);
                }
            }
        }

        private void LateUpdate()
        {
            if (_tailBone != null)
            {
                _secondaryPhase += Time.deltaTime * (1.8f + Mathf.Abs(_currentSpeed) * 0.65f);
                float swish = Mathf.Sin(_secondaryPhase) * (6f + Mathf.Clamp01(Mathf.Abs(_currentSpeed) / gallopSpeed) * 14f);
                _tailBone.localRotation *= Quaternion.Euler(0f, swish * 0.015f, 0f);
            }
        }

        private void UpdateHorseAnimator()
        {
            if (horseAnimator == null || !horseAnimator.isActiveAndEnabled) return;
            horseAnimator.SetFloat(AnimSpeed, Mathf.Abs(_currentSpeed));
            horseAnimator.SetInteger(AnimGait, (int)CurrentGait);
        }

        private void StepHoofAudio(float dt)
        {
            if (!_cc.isGrounded || Mathf.Abs(_currentSpeed) < 0.4f)
            {
                _hoofAccum = 0f;
                return;
            }

            float strideMeters = CurrentGait >= HorseGait.Canter ? 2.6f : (CurrentGait == HorseGait.Trot ? 2.1f : 1.7f);
            _hoofAccum += Mathf.Abs(_currentSpeed) * dt;
            if (_hoofAccum < strideMeters) return;
            _hoofAccum = 0f;
            _rightHoofNext = !_rightHoofNext;

            if (WorldTopology.IsInRiverOrLakeWater(transform.position.x, transform.position.z, out float wy) && wy - transform.position.y > -0.15f)
            {
                WaterAndWetnessFXSystem.EnsureExists().EmitWaterRipple(new Vector3(transform.position.x, wy, transform.position.z), 0.55f, 2.5f, 10);
            }
            else
            {
                GroundPrintTrailSystem.EnsureExists().EmitPrint(transform.position, transform.forward, GroundPrintKind.Hoofstep, _rightHoofNext);
            }

            AudioClip clip = CurrentGait >= HorseGait.Canter ? clipHoofGallop
                           : (CurrentGait == HorseGait.Trot ? clipHoofTrot : clipHoofWalk);
            if (horseAudioSource != null && clip != null)
            {
                horseAudioSource.pitch = Random.Range(0.92f, 1.07f);
                horseAudioSource.PlayOneShot(clip, CurrentGait >= HorseGait.Canter ? 0.80f : 0.55f);
            }
        }

        private float GetSpeedForGait(HorseGait gait)
        {
            return gait switch
            {
                HorseGait.Walk => walkSpeed,
                HorseGait.Trot => trotSpeed,
                HorseGait.Canter => canterSpeed,
                HorseGait.Gallop => gallopSpeed,
                _ => 0f
            };
        }

        private HorseGait ClassifySpeedToGait(float spd)
        {
            float abs = Mathf.Abs(spd);
            if (abs < 0.35f) return HorseGait.Idle;
            if (abs < 4.5f) return HorseGait.Walk;
            if (abs < 7.8f) return HorseGait.Trot;
            if (abs < 11.4f) return HorseGait.Canter;
            return HorseGait.Gallop;
        }

        private static Transform FindDeepChild(Transform root, string exactName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == exactName) return t;
            return null;
        }
    }
}
