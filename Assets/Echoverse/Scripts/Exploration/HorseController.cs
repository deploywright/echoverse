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
        public ExplorationSurface explorationSurface;
        public Animator horseAnimator;
        public bool alignFrontHooves = true;
        public bool alignHindHooves = true;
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
        private readonly FrontLeg[] _frontLegs = new FrontLeg[2];
        private readonly FrontLeg[] _hindLegs = new FrontLeg[2];
        private readonly RaycastHit[] _groundHits = new RaycastHit[8];

        private struct FrontLeg
        {
            public Transform upper, lower, ankle, marker;
        }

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
            if (_cc != null) _cc.minMoveDistance = 0f;
            if (horseAnimator == null)
                horseAnimator = GetComponentInChildren<Animator>(true);
            if (riderSeatAnchor == null)
                riderSeatAnchor = FindDeepChild(transform, "RiderSeat") ?? FindDeepChild(transform, "spine_2") ?? transform;
            _tailBone = FindDeepChild(transform, "tail_1") ?? FindDeepChild(transform, "tail_01") ?? FindDeepChild(transform, "tail");
            _frontLegs[0] = FindFrontLeg("l");
            _frontLegs[1] = FindFrontLeg("r");
            _hindLegs[0] = FindHindLeg("l");
            _hindLegs[1] = FindHindLeg("r");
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
        /// Moves the unmounted horse toward a target spot during [H] whistle recall with RDR2 distance-driven gaits,
        /// horizontal obstacle whisker steering, deep-water lookahead avoidance, and ground slope alignment.
        /// </summary>
        public void StepRecallMove(Vector3 targetWorldPos, float dt, bool urgentGallop = false, float distToPlayerOverride = -1f)
        {
            Vector3 toTarget = targetWorldPos - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            float effectiveDist = distToPlayerOverride >= 0f ? distToPlayerOverride : dist;

            if (dist < 2.2f && effectiveDist < 2.6f)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, deceleration * 1.4f * dt);
                CurrentGait = ClassifySpeedToGait(_currentSpeed);
                ApplyGravityAndMove(transform.forward, _currentSpeed, dt);
                AlignHorseToGroundSlope(dt);
                UpdateHorseAnimator();
                StepHoofAudio(dt);
                return;
            }

            Vector3 desiredDir = dist > 0.05f ? toTarget / dist : transform.forward;
            desiredDir = ComputeRecallObstacleAvoidanceDir(desiredDir);

            Quaternion rot = Quaternion.LookRotation(desiredDir, Vector3.up);
            float turnRate = effectiveDist > 12f ? 11f : 14f;
            transform.rotation = Quaternion.Slerp(transform.rotation, rot, dt * turnRate);

            HorseGait chosenGait;
            float targetSpeed;
            if (effectiveDist > 22f || (urgentGallop && effectiveDist > 9f))
            {
                chosenGait = HorseGait.Gallop;
                targetSpeed = gallopSpeed;
            }
            else if (effectiveDist > 11f)
            {
                chosenGait = HorseGait.Canter;
                targetSpeed = canterSpeed;
            }
            else if (effectiveDist > 5.2f)
            {
                chosenGait = HorseGait.Trot;
                targetSpeed = trotSpeed;
            }
            else
            {
                chosenGait = HorseGait.Walk;
                float arrivalEase = Mathf.Clamp01((effectiveDist - 1.8f) / 3.4f);
                targetSpeed = walkSpeed * Mathf.Lerp(0.55f, 1.0f, arrivalEase);
            }

            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, acceleration * 1.15f * dt);
            CurrentGait = chosenGait;
            ApplyGravityAndMove(transform.forward, _currentSpeed, dt);
            AlignHorseToGroundSlope(dt);
            UpdateHorseAnimator();
            StepHoofAudio(dt);
        }

        private Vector3 ComputeRecallObstacleAvoidanceDir(Vector3 desiredDir)
        {
            Vector3 probeOrigin = transform.position + Vector3.up * 0.9f;
            float[] whiskerAngles = { 0f, -24f, 24f, -52f, 52f };
            float[] whiskerDists = new float[whiskerAngles.Length];
            bool centerBlocked = false;

            for (int i = 0; i < whiskerAngles.Length; i++)
            {
                Vector3 rayDir = Quaternion.Euler(0f, whiskerAngles[i], 0f) * desiredDir;
                float clearDist = 3.8f;
                int hits = Physics.RaycastNonAlloc(probeOrigin, rayDir, _groundHits, 3.8f, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < hits; h++)
                {
                    Collider col = _groundHits[h].collider;
                    if (col == null || col.transform.IsChildOf(transform)) continue;
                    if (col is TerrainCollider || col.name.StartsWith("ValleyTerrain", System.StringComparison.Ordinal)) continue;
                    if (col.GetComponentInParent<PlayerCharacterController>() != null) continue;
                    if (_groundHits[h].distance < clearDist)
                        clearDist = _groundHits[h].distance;
                }

                // Also discourage stepping straight into deep water unless no dry corridor exists
                Vector3 aheadWaterProbe = transform.position + rayDir * 2.5f;
                if (ExplorationSurface.TryWaterAt(explorationSurface, aheadWaterProbe, out float wy))
                {
                    float bedY = ExplorationSurface.GroundAt(explorationSurface, aheadWaterProbe);
                    bool onBridge = Physics.Raycast(new Vector3(aheadWaterProbe.x, wy + 3f, aheadWaterProbe.z),
                        Vector3.down, out RaycastHit bridgeHit, 3.6f, ~0, QueryTriggerInteraction.Ignore) && bridgeHit.point.y >= wy - 0.1f;
                    if (!onBridge && wy - bedY > 1.05f)
                        clearDist = Mathf.Min(clearDist, 1.4f);
                }

                whiskerDists[i] = clearDist;
                if (i == 0 && clearDist < 3.1f)
                    centerBlocked = true;
            }

            if (!centerBlocked) return desiredDir;

            int bestIdx = 0;
            float bestClear = whiskerDists[0];
            for (int i = 1; i < whiskerAngles.Length; i++)
            {
                if (whiskerDists[i] > bestClear)
                {
                    bestClear = whiskerDists[i];
                    bestIdx = i;
                }
            }

            if (bestIdx == 0 || bestClear <= whiskerDists[0] + 0.3f)
                return desiredDir;

            Vector3 avoidDir = Quaternion.Euler(0f, whiskerAngles[bestIdx], 0f) * desiredDir;
            float blendWeight = Mathf.Clamp01(1f - whiskerDists[0] / 3.1f);
            return Vector3.Slerp(desiredDir, avoidDir, 0.45f + 0.45f * blendWeight).normalized;
        }

        private void Update()
        {
            if (_cc == null || !_cc.enabled) return;

            EvaluateEnvironmentalStartle();
            // Preserve scaled elapsed time on slow render frames without taking a large collision step.
            float elapsed = Time.deltaTime;
            int count = Mathf.Max(1, Mathf.CeilToInt(elapsed / 0.05f));
            for (int i = 0; i < count; i++)
                StepLocomotion(elapsed / count, i == 0);
        }

        private void StepLocomotion(float dt, bool firstStep)
        {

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

            if (!IsRidden && !_isAutoRiding)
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
                HandleManualMountedInput(dt, firstStep);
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

        private void HandleManualMountedInput(float dt, bool firstStep)
        {
            var kb = Keyboard.current;
            if (kb == null) return;

            float throttle = 0f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 0.45f;

            float steer = 0f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;

            if (firstStep && kb.leftShiftKey.wasPressedThisFrame && RequestedGait < HorseGait.Gallop)
                RequestedGait = (HorseGait)((int)RequestedGait + 1);
            if (firstStep && kb.leftCtrlKey.wasPressedThisFrame && RequestedGait > HorseGait.Walk)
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
            if (ExplorationSurface.TryWaterAt(explorationSurface, p, out float waterY))
            {
                float bedY = ExplorationSurface.GroundAt(explorationSurface, p);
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
            bool wasGrounded = _cc.isGrounded;
            if (wasGrounded && _verticalVelocity < 0f) _verticalVelocity = -6.5f;
            else _verticalVelocity += gravity * dt;

            // Block wading into deep Highland Lake / deep mid-river outside CreativeMode
            Vector3 nextXZ = transform.position + moveDir * (speed * dt + 0.9f);
            var mgr = ExperienceModeManager.Instance;
            bool creative = mgr != null && mgr.AllowsFreeCameraOrCreativeBypass;
            if (!creative && speed > 0.05f && ExplorationSurface.TryWaterAt(explorationSurface, nextXZ, out float wy))
            {
                float bedY = ExplorationSurface.GroundAt(explorationSurface, nextXZ);
                bool onBridge = Physics.Raycast(new Vector3(nextXZ.x, wy + 3f, nextXZ.z),
                    Vector3.down, out RaycastHit hit, 3.6f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y >= wy - 0.1f;
                if (!onBridge && wy - bedY > 1.25f)
                    speed = 0f;
            }

            Vector3 vel = moveDir * speed;
            vel.y = _verticalVelocity;
            _cc.Move(vel * dt);

            // Keep horse reliably grounded across convex slope crests and mesh quadrant seams at high FPS
            if (!_cc.isGrounded && _verticalVelocity <= 0f)
            {
                float maxSnap = wasGrounded ? Mathf.Max(0.68f, _cc.stepOffset + 0.18f) : 0.22f;
                Vector3 probeOrigin = transform.position + Vector3.up * 0.45f;
                int hitCount = Physics.RaycastNonAlloc(probeOrigin, Vector3.down, _groundHits, 0.45f + maxSnap, ~0, QueryTriggerInteraction.Ignore);
                float bestY = float.NegativeInfinity;
                bool foundGround = false;
                for (int i = 0; i < hitCount; i++)
                {
                    var h = _groundHits[i];
                    if (h.collider == null || h.collider.transform.IsChildOf(transform)) continue;
                    if (h.point.y > transform.position.y + 0.15f) continue;
                    if (h.point.y > bestY)
                    {
                        bestY = h.point.y;
                        foundGround = true;
                    }
                }

                if (foundGround)
                {
                    float gap = transform.position.y - bestY;
                    if (gap <= maxSnap)
                    {
                        _cc.Move(Vector3.down * (Mathf.Max(0.05f, gap) + _cc.skinWidth + 0.02f));
                        if (_cc.isGrounded)
                            _verticalVelocity = -6.5f;
                    }
                }
            }

            Vector3 pos = transform.position;
            Vector3 clamped = ExplorationSurface.ClampToGroundArea(explorationSurface, pos, 14f);
            if (pos.x != clamped.x || pos.z != clamped.z)
            {
                _cc.enabled = false;
                transform.position = clamped;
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
            if (horseAnimator != null &&
                horseAnimator.isActiveAndEnabled && CurrentGait <= HorseGait.Trot && _cc.isGrounded)
            {
                if (alignFrontHooves)
                {
                    RaiseFrontHoof(_frontLegs[0], 0.024f);
                    RaiseFrontHoof(_frontLegs[1], 0.024f);
                }
                if (alignHindHooves)
                {
                    RaiseFrontHoof(_hindLegs[0], 0.012f);
                    RaiseFrontHoof(_hindLegs[1], 0.012f);
                }
            }
            if (_tailBone != null)
            {
                _secondaryPhase += Time.deltaTime * (1.8f + Mathf.Abs(_currentSpeed) * 0.65f);
                float swish = Mathf.Sin(_secondaryPhase) * (6f + Mathf.Clamp01(Mathf.Abs(_currentSpeed) / gallopSpeed) * 14f);
                _tailBone.localRotation *= Quaternion.Euler(0f, swish * 0.015f, 0f);
            }
        }

        private FrontLeg FindFrontLeg(string side)
        {
            return new FrontLeg
            {
                upper = FindDeepChild(transform, "front_leg_upper_" + side),
                lower = FindDeepChild(transform, "front_leg_lower_" + side),
                ankle = FindDeepChild(transform, "front_leg_ankle_" + side),
                marker = FindDeepChild(transform, "front_leg_leaf_" + side) ?? FindDeepChild(transform, "front_leg_foot_" + side)
            };
        }

        private FrontLeg FindHindLeg(string side)
        {
            return new FrontLeg
            {
                upper = FindDeepChild(transform, "back_leg_upper_" + side),
                lower = FindDeepChild(transform, "back_leg_lower_" + side),
                ankle = FindDeepChild(transform, "back_leg_ankle_" + side),
                marker = FindDeepChild(transform, "back_leg_leaf_" + side) ?? FindDeepChild(transform, "back_leg_toe_" + side)
            };
        }

        private void RaiseFrontHoof(FrontLeg leg, float soleOffset)
        {
            if (leg.upper == null || leg.lower == null || leg.ankle == null || leg.marker == null)
                return;
            Vector3 marker = leg.marker.position;
            float lift = ExplorationSurface.GroundAt(explorationSurface, marker) + soleOffset - marker.y;
            if (lift <= 0.002f)
                return;

            Vector3 shoulder = leg.upper.position;
            Vector3 knee = leg.lower.position;
            Vector3 ankle = leg.ankle.position;
            Vector3 toward = ankle + Vector3.up * Mathf.Min(lift, 0.17f) - shoulder;
            float upperLength = Vector3.Distance(shoulder, knee);
            float lowerLength = Vector3.Distance(knee, ankle);
            float distance = Mathf.Clamp(toward.magnitude,
                Mathf.Abs(upperLength - lowerLength) + 0.001f, upperLength + lowerLength - 0.001f);
            Vector3 axis = toward.normalized;
            Vector3 bend = Vector3.ProjectOnPlane(knee - shoulder, axis).normalized;
            if (bend.sqrMagnitude < 0.5f)
                return;

            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance)
                / (2f * distance);
            float offset = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 targetKnee = shoulder + axis * along + bend * offset;
            Vector3 targetAnkle = shoulder + axis * distance;
            Quaternion ankleRotation = leg.ankle.rotation;
            leg.upper.rotation = Quaternion.FromToRotation(knee - shoulder, targetKnee - shoulder) * leg.upper.rotation;
            leg.lower.rotation = Quaternion.FromToRotation(leg.ankle.position - leg.lower.position,
                targetAnkle - leg.lower.position) * leg.lower.rotation;
            leg.ankle.rotation = ankleRotation;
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

            if (ExplorationSurface.TryWaterAt(explorationSurface, transform.position, out float wy) && wy - transform.position.y > -0.15f)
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
