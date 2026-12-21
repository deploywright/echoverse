using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.Exploration
{
    /// <summary>
    /// Playable rowboat controller for Highland Lake & Lower River Basin.
    /// Supports [E] boarding/exiting onto dry shore/dock, W/S rowing throttle, A/D steering,
    /// live hydrology surface elevation, wave bobbing, winter ice-freeze lock,
    /// hard waterfall safety crest limit, and programmatic QA navigation hooks.
    /// </summary>
    public sealed class BoatController : MonoBehaviour, IContextInteractable
    {
        [Header("Boat Identity & Bounds")]
        public string boatId = "Boat_PlayableLake";
        public bool isHighlandLakeBoat = true;
        public Transform helmSeatAnchor;
        public Transform preferredDockExitAnchor;
        public Transform deckExitAnchor;
        public Transform leftOarPivot;
        public Transform rightOarPivot;
        public ExplorationSurface explorationSurface;

        [Header("Hydrodynamics")]
        public float maxForwardSpeed = 5.4f;
        public float maxReverseSpeed = 2.4f;
        public float turnRateDeg = 58f;
        public float acceleration = 4.8f;
        public float waterDrag = 2.2f;

        [Header("Audio")]
        public AudioSource waterLapAudioSource;
        public AudioClip clipWaterLap;

        private PlayerCharacterController _occupant;
        private float _forwardSpeed;
        private float _yawDeg;
        private float _bobPhase;
        private float _oarPhase;
        private float _wakeAccum;
        private bool _autoControl;
        private float _autoThrottle;
        private float _autoSteer;
        private BoxCollider _hull;
        private Vector2 _initialMooring;

        public bool IsOccupied => _occupant != null;
        public bool IsFrozenInIce { get; private set; }
        public float CurrentSpeed => _forwardSpeed;
        public string StatusWarning { get; private set; } = string.Empty;

        public string InteractionId => boatId;
        public Vector3 InteractionOrigin => transform.position + Vector3.up * 0.5f;
        public float MaxInteractDistance => 6.0f;

        private void Awake()
        {
            // Upgrade the old scene's mooring as well as newly generated prefabs.
            var start=transform.position;
            if (isHighlandLakeBoat && Vector2.Distance(new Vector2(start.x,start.z),new Vector2(29,121.5f))<.1f)
            {
                var berth=WorldTopology.HighlandLakeBoatSpawnXZ;
                transform.position=new Vector3(berth.x,start.y,berth.y);
            }
            _yawDeg = transform.eulerAngles.y;
            _initialMooring = new Vector2(transform.position.x, transform.position.z);
            _hull = GetComponent<BoxCollider>();
            if (helmSeatAnchor == null)
            {
                var anchorGo = new GameObject("HelmSeatAnchor");
                anchorGo.transform.SetParent(transform, false);
                anchorGo.transform.localPosition = new Vector3(0f, 0.42f, -0.15f);
                helmSeatAnchor = anchorGo.transform;
            }
            FitTimber();
            if (leftOarPivot == null) leftOarPivot = transform.Find("OarLeftPivot");
            if (rightOarPivot == null) rightOarPivot = transform.Find("OarRightPivot");
        }

        readonly System.Collections.Generic.List<Mesh> fittedTimber = new();

        void FitTimber()
        {
            foreach(var filter in GetComponentsInChildren<MeshFilter>())
            {
                bool hull=filter.name=="BoatHull";
                if(!hull && filter.name!="Oar_Left" && filter.name!="Oar_Right") continue;
                if(!filter.sharedMesh || !filter.sharedMesh.isReadable) continue;
                var mesh=filter.mesh;
                fittedTimber.Add(mesh);
                if(hull)
                {
                    var uv=mesh.uv;
                    for(int i=0;i<uv.Length;i++) uv[i]*=.32f;
                    mesh.uv=uv;
                    continue;
                }
                // Shorten only the inboard section. Keep the pivot and blade unchanged.
                float side=Mathf.Sign(transform.InverseTransformPoint(filter.transform.position).x);
                var vertices=mesh.vertices;
                for(int i=0;i<vertices.Length;i++)
                {
                    float inward=-vertices[i].x*side;
                    if(inward<=.32f) continue;
                    float trim=(inward-.32f)*.60f;
                    vertices[i]+=new Vector3(side*trim,-trim*.35f,-trim*.1f);
                }
                mesh.vertices=vertices;
                mesh.RecalculateBounds();
            }
        }

        void OnDestroy()
        {
            foreach(var mesh in fittedTimber) if(mesh) Destroy(mesh);
        }

        private void OnEnable()
        {
            if (PlayerInteractionSystem.Instance != null)
                PlayerInteractionSystem.Instance.Register(this);
        }

        private void OnDisable()
        {
            if (PlayerInteractionSystem.Instance != null)
                PlayerInteractionSystem.Instance.Unregister(this);
        }

        private void Start()
        {
            if (PlayerInteractionSystem.Instance != null)
                PlayerInteractionSystem.Instance.Register(this);
        }

        public bool CanInteract(PlayerCharacterController player)
        {
            if (player == null || player.IsMounted) return false;
            if (player.IsBoating && _occupant != player) return false;
            return true;
        }

        public string GetPromptText(PlayerCharacterController player)
        {
            if (_occupant == player)
                return isHighlandLakeBoat ? "Press [E] to Step Onto Shore / Dock" : "Press [E] to Leave River Boat";
            return isHighlandLakeBoat ? "Press [E] to Board Highland Lake Boat" : "Press [E] to Board River Boat";
        }

        public void Interact(PlayerCharacterController player)
        {
            if (player == null) return;
            if (_occupant == player) ExitBoat();
            else Board(player);
        }

        public bool Board(PlayerCharacterController player)
        {
            if (player == null || player.IsMounted || player.IsBoating || _occupant != null) return false;
            _occupant = player;
            var bones=player.GetComponentsInChildren<Transform>(true);
            // Imported pivot labels are mirrored relative to the seated character.
            rower=player.GetComponentInChildren<SkinnedMeshRenderer>(true);
            gripShape=rower && rower.sharedMesh ? rower.sharedMesh.GetBlendShapeIndex("OarGrip") : -1;
            torso=System.Array.Find(bones,b=>b.name=="Spine02");
            appliedLean=false;
            port=new RowingArm(bones,"Left",rightOarPivot,-1);
            starboard=new RowingArm(bones,"Right",leftOarPivot,1);
            player.SetBoatingState(true);
            player.transform.SetParent(helmSeatAnchor, false);
            player.transform.localPosition = Vector3.zero;
            player.transform.localRotation = Quaternion.identity;

            if (ExperienceModeManager.Instance != null)
                ExperienceModeManager.Instance.IsBoating = true;
            return true;
        }

        public bool ExitBoat()
        {
            if (_occupant == null) return false;
            bool deckAvailable = deckExitAnchor != null &&
                Vector3.Distance(transform.position, deckExitAnchor.position) <= 3.2f &&
                Physics.Raycast(deckExitAnchor.position + Vector3.up, Vector3.down, out RaycastHit deckHit, 1.2f,
                    ~0, QueryTriggerInteraction.Ignore) && deckHit.collider.transform == deckExitAnchor.parent;
            if (explorationSurface != null && !deckAvailable &&
                (preferredDockExitAnchor == null ||
                 Vector3.Distance(transform.position, preferredDockExitAnchor.position) > MaxInteractDistance ||
                 ExplorationSurface.TryWaterAt(explorationSurface, preferredDockExitAnchor.position, out _)))
            {
                StatusWarning = "Return to the landing to step ashore.";
                return false;
            }
            var p = _occupant;
            _occupant = null;
            if(rower && gripShape>=0) rower.SetBlendShapeWeight(gripShape,0);
            rower=null;
            port?.ResetShoulder();
            starboard?.ResetShoulder();
            port=starboard=null;
            _autoControl = false;

            Vector3 exitPos = deckAvailable ? deckExitAnchor.position + Vector3.up * 0.05f : ResolveSafeExitSpot();
            p.transform.SetParent(null, true);
            p.transform.position = exitPos;
            p.transform.rotation = Quaternion.Euler(0f, _yawDeg, 0f);
            p.SetBoatingState(false);
            p.SnapToGroundSafely();

            if (ExperienceModeManager.Instance != null)
                ExperienceModeManager.Instance.IsBoating = false;
            return true;
        }

        public void SetAutoControl(float throttle, float steer)
        {
            _autoControl = true;
            _autoThrottle = Mathf.Clamp(throttle, -1f, 1f);
            _autoSteer = Mathf.Clamp(steer, -1f, 1f);
        }

        public void ClearAutoControl()
        {
            _autoControl = false;
            _autoThrottle = 0f;
            _autoSteer = 0f;
        }

        SkinnedMeshRenderer rower;
        int gripShape=-1;
        RowingArm port, starboard;
        Transform torso;
        Quaternion basePose, leanedPose;
        bool appliedLean;

        sealed class RowingArm
        {
            readonly Transform shoulder, elbow, hand, pivot;
            readonly float sign;
            Quaternion restClavicle, posedClavicle;
            bool protracted;

            public void ResetShoulder()
            {
                if(!protracted || !shoulder) return;
                if(Quaternion.Angle(shoulder.parent.localRotation,posedClavicle)<.001f)
                    shoulder.parent.localRotation=restClavicle;
                protracted=false;
            }

            public RowingArm(Transform[] bones,string side,Transform pivot,float sign)
            {
                shoulder=System.Array.Find(bones,b=>b.name==side+"Arm");
                elbow=System.Array.Find(bones,b=>b.name==side+"ForeArm");
                hand=System.Array.Find(bones,b=>b.name==side+"Hand");
                this.pivot=pivot;
                this.sign=sign;
            }

            Quaternion PalmRotation(Transform boat)
            {
                var across=pivot.TransformDirection(new Vector3(sign,-.35f,-.1f)).normalized*sign;
                var along=Vector3.ProjectOnPlane(boat.forward,across).normalized;
                var dorsal=Vector3.Cross(along,across);
                return Quaternion.LookRotation(dorsal,along)
                    *Quaternion.Inverse(Quaternion.LookRotation(new Vector3(-sign*.6f,0,.8f),Vector3.up));
            }

            Vector3 WristTarget(Transform boat)
            {
                var grip=pivot.TransformPoint(new Vector3(-sign*.36f,.126f,.035f));
                var offset=new Vector3(sign*.024f,.1f,-.032f);
                return grip-PalmRotation(boat)*offset;
            }

            public float ReachDeficit(Transform boat)
            {
                if(!pivot || !shoulder || !elbow || !hand) return 0;
                var target=WristTarget(boat);
                return Vector3.Distance(shoulder.position,target)
                    -Vector3.Distance(shoulder.position,elbow.position)-Vector3.Distance(elbow.position,hand.position);
            }

            public void Pose(Transform boat)
            {
                if(!pivot || !shoulder || !elbow || !hand) return;
                // Grip centre on the sloping oak shaft, offset back to the wrist joint.
                var target=WristTarget(boat);
                // Protract the collarbone at full reach rather than stretching the forearm.
                var clavicle=shoulder.parent;
                if(clavicle && clavicle.name.EndsWith("Shoulder"))
                {
                    var span=shoulder.position-clavicle.position;
                    var deficit=ReachDeficit(boat);
                    if(deficit>0 && span.sqrMagnitude>.0001f)
                    {
                        restClavicle=clavicle.localRotation;
                        var reach=Vector3.ProjectOnPlane(target-shoulder.position,span);
                        var turn=Quaternion.FromToRotation(span,span+reach.normalized*(deficit*1.24f));
                        clavicle.rotation=Quaternion.RotateTowards(Quaternion.identity,turn,30)*clavicle.rotation;
                        posedClavicle=clavicle.localRotation;
                        protracted=true;
                    }
                }
                var offset=target-shoulder.position;
                float a=Vector3.Distance(shoulder.position,elbow.position);
                float b=Vector3.Distance(elbow.position,hand.position);
                if(a<.01f || b<.01f || offset.sqrMagnitude<.0001f) return;
                float d=Mathf.Clamp(offset.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
                var axis=offset.normalized;
                float along=(a*a+d*d-b*b)/(2*d);
                var pole=Vector3.ProjectOnPlane(boat.right*sign*.68f-boat.up,axis).normalized;
                var upper=axis*along+pole*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                var wristRotation=PalmRotation(boat);
                shoulder.rotation=Quaternion.FromToRotation(elbow.position-shoulder.position,upper)*shoulder.rotation;
                elbow.rotation=Quaternion.FromToRotation(hand.position-elbow.position,target-elbow.position)*elbow.rotation;
                hand.rotation=wristRotation;
            }
        }

        void LateUpdate()
        {
            if(!_occupant) return;
            port?.ResetShoulder();
            starboard?.ResetShoulder();
            // Reach the catch with the torso before solving the elbows. Restore
            // our previous offset if animation did not sample a new pose this frame.
            if(torso && port!=null && starboard!=null)
            {
                if(appliedLean && Quaternion.Angle(torso.localRotation,leanedPose)<.001f)
                    torso.localRotation=basePose;
                basePose=torso.localRotation;
                float reach=Mathf.Max(port.ReachDeficit(transform),starboard.ReachDeficit(transform));
                torso.rotation=Quaternion.AngleAxis(Mathf.Clamp(reach*190f,0,25),transform.right)*torso.rotation;
                leanedPose=torso.localRotation;
                appliedLean=true;
            }
            if(rower && gripShape>=0) rower.SetBlendShapeWeight(gripShape,100);
            port?.Pose(transform);
            starboard?.Pose(transform);
        }

        private void Update()
        {
            float dt = Mathf.Min(0.05f, Time.deltaTime);
            float previousYaw = _yawDeg;
            var hub = WorldEngineHub.Instance;
            var core = hub != null ? hub.Core : null;
            var mgr = ExperienceModeManager.Instance;

            float iceCov = core != null ? core.SurfaceIceCoverage : 0f;
            bool creative = mgr != null && mgr.AllowsFreeCameraOrCreativeBypass;
            IsFrozenInIce = !creative && iceCov > 0.65f;

            float throttle = 0f;
            float steer = 0f;
            if (IsOccupied)
            {
                var kb = Keyboard.current;
                if (_autoControl)
                {
                    throttle = _autoThrottle;
                    steer = _autoSteer;
                }
                else if (kb != null && (mgr == null || !mgr.IsUiBlockingGameplayInput))
                {
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
                    if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                    if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;

                    if (PlayerInteractionSystem.Instance == null && kb.eKey.wasPressedThisFrame)
                    {
                        ExitBoat();
                        return;
                    }
                }
            }

            if (IsFrozenInIce)
            {
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, acceleration * 2f * dt);
                StatusWarning = IsOccupied ? "Water Frozen — Rowing Locked by Surface Ice" : string.Empty;
            }
            else
            {
                StatusWarning = string.Empty;
                float targetSpd = throttle >= 0f ? throttle * maxForwardSpeed : throttle * maxReverseSpeed;
                float rate = Mathf.Abs(throttle) > 0.05f ? acceleration : waterDrag;
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, targetSpd, rate * dt);

                if (Mathf.Abs(steer) > 0.01f && IsOccupied)
                {
                    float speedFactor = 0.45f + 0.55f * Mathf.Clamp01(Mathf.Abs(_forwardSpeed) / maxForwardSpeed);
                    _yawDeg = Mathf.Repeat(_yawDeg + steer * turnRateDeg * speedFactor * dt, 360f);
                }
            }

            // Integrate planar motion & enforce natural waterway containment + waterfall crest clamp
            Vector3 fwd = Quaternion.Euler(0f, _yawDeg, 0f) * Vector3.forward;
            Vector3 nextPos = transform.position + fwd * (_forwardSpeed * dt);

            Vector2 planarPosition = new Vector2(nextPos.x, nextPos.z);
            bool atMooring = !IsOccupied && (planarPosition - _initialMooring).sqrMagnitude <= 2.5f * 2.5f;
            if (!isHighlandLakeBoat && core != null && !IsFrozenInIce && !atMooring)
            {
                // Gentle downstream river current drift along -Z when floating free
                nextPos.z -= Mathf.Clamp(core.RiverFlow, 0f, 1.4f) * (IsOccupied ? 0.35f : 0.05f) * dt;
            }

            // The highland pier starts at x=29.7. Reserve room for the hull
            // and the blades when reversing towards either outer corner.
            if(isHighlandLakeBoat && nextPos.x>27.4f && nextPos.x<39 && Mathf.Abs(nextPos.z-122)<3.9f
                && (transform.position.x<=27.4f || Mathf.Abs(transform.position.z-122)>=3.9f))
            {
                if(transform.position.x<=27.4f) nextPos.x=27.4f;
                else nextPos.z=transform.position.z;
                _forwardSpeed*=.25f;
            }
            nextPos = ClampToWaterCorridor(nextPos);
            if (explorationSurface != null && GetMinimumHullDepth(nextPos, _yawDeg) < 0.28f)
                _yawDeg = previousYaw;

            // Sync buoyancy height & subtle pitch/roll to live lake/river height
            float surfY = explorationSurface != null ? explorationSurface.waterHeight : isHighlandLakeBoat
                ? WorldTopology.HighlandLakeBaseSurfaceY + (core != null ? (core.HighlandLakeLevel - 0.58f) * 0.9f : 0f)
                : WorldTopology.GetRiverBaseSurfaceY(nextPos.z) + (core != null ? core.RiverFlow * 0.14f : 0f);

            float waveAmp = (1f - iceCov * 0.9f) * (0.04f + (core != null ? core.WindStrength * 0.05f : 0f));
            _bobPhase += dt * (2.1f + (core != null ? core.WindStrength * 1.4f : 0f));
            nextPos.y = surfY - 0.06f + Mathf.Sin(_bobPhase) * waveAmp;

            transform.position = nextPos;
            float roll = Mathf.Cos(_bobPhase * 0.8f) * (2.2f + Mathf.Abs(steer) * 3.5f) * (1f - iceCov);
            float pitch = -Mathf.Clamp(_forwardSpeed / maxForwardSpeed, -1f, 1f) * 2.5f + Mathf.Sin(_bobPhase * 1.1f) * 1.4f * (1f - iceCov);
            transform.rotation = Quaternion.Euler(pitch, _yawDeg, roll);

            // Animate wooden oars & emit bow/oar wake ripples while rowing + drive seated rower sync
            float rowEffort = IsOccupied && !IsFrozenInIce
                ? Mathf.Clamp01(Mathf.Abs(_forwardSpeed) / Mathf.Max(0.5f, maxForwardSpeed) + Mathf.Abs(steer) * 0.45f)
                : 0f;
            if (_occupant != null)
                _occupant.SetBoatRowingSpeed(rowEffort);

            float activeEff = (!IsFrozenInIce && (Mathf.Abs(_forwardSpeed) > 0.25f || Mathf.Abs(steer) > 0.1f)) ? 1f : 0f;
            if (activeEff > 0f)
            {
                float prevPhase = _oarPhase;
                _oarPhase += dt * (2.8f + Mathf.Clamp01(Mathf.Abs(_forwardSpeed) / maxForwardSpeed) * 3.4f);
                float dirSign = _forwardSpeed >= -0.05f ? 1f : -1f;
                float strokeL = Mathf.Sin(_oarPhase) * 21f * dirSign * (1f - Mathf.Clamp01(steer) * 0.45f);
                // The shaft already slopes down by 20 degrees in bind space.
                float lift = 3f-7f*Mathf.Cos(_oarPhase);
                float strokeR = Mathf.Sin(_oarPhase) * 21f * dirSign * (1f - Mathf.Clamp01(-steer) * 0.45f);
                if (leftOarPivot != null) leftOarPivot.localRotation = Quaternion.Euler(0, -strokeL, lift);
                if (rightOarPivot != null) rightOarPivot.localRotation = Quaternion.Euler(0, strokeR, -lift);

                var fx = WaterAndWetnessFXSystem.EnsureExists();
                // Oar-blade catch ripple each half-stroke when blades dip cleanly into the surface
                if (Mathf.Sin(prevPhase) <= 0f && Mathf.Sin(_oarPhase) > 0f)
                {
                    Vector3 bladeL = leftOarPivot ? leftOarPivot.TransformPoint(new Vector3(1.28f,-.45f,-.13f)) : transform.position+transform.right*1.85f;
                    Vector3 bladeR = rightOarPivot ? rightOarPivot.TransformPoint(new Vector3(-1.28f,-.45f,-.13f)) : transform.position-transform.right*1.85f;
                    bladeL.y = surfY;
                    bladeR.y = surfY;
                    fx.EmitWaterRipple(bladeL, 0.35f, 1.85f, 5);
                    fx.EmitWaterRipple(bladeR, 0.35f, 1.85f, 5);
                }

                _wakeAccum += dt * (Mathf.Abs(_forwardSpeed) + Mathf.Abs(steer) * 1.5f);
                if (_wakeAccum > 0.52f)
                {
                    _wakeAccum = 0f;
                    if (Mathf.Abs(_forwardSpeed) > 0.25f)
                    {
                        Vector3 travel = fwd * dirSign;
                        fx.EmitBoatWake(new Vector3(nextPos.x, surfY, nextPos.z) - travel * 2.55f, travel);
                    }
                }
            }
            else
            {
                if (leftOarPivot != null) leftOarPivot.localRotation = Quaternion.Slerp(leftOarPivot.localRotation, Quaternion.Euler(0, 0, 8f), dt * 4f);
                if (rightOarPivot != null) rightOarPivot.localRotation = Quaternion.Slerp(rightOarPivot.localRotation, Quaternion.Euler(0, 0, -8f), dt * 4f);
            }

            if (waterLapAudioSource != null && clipWaterLap != null)
            {
                bool moving = IsOccupied && Mathf.Abs(_forwardSpeed) > 0.6f && !IsFrozenInIce;
                if (moving && !waterLapAudioSource.isPlaying)
                {
                    waterLapAudioSource.clip = clipWaterLap;
                    waterLapAudioSource.loop = true;
                    waterLapAudioSource.Play();
                }
                else if (!moving && waterLapAudioSource.isPlaying)
                {
                    waterLapAudioSource.Stop();
                }
            }
        }

        private Vector3 ClampToWaterCorridor(Vector3 pos)
        {
            if (explorationSurface != null)
            {
                if (GetMinimumHullDepth(pos, _yawDeg) >= 0.28f)
                    return pos;
                _forwardSpeed *= 0.4f;
                return transform.position;
            }
            if (isHighlandLakeBoat)
            {
                // Hard Waterfall & Sluice safety limit: never cross south of Z = 98.5m into waterfall drop
                pos.z = Mathf.Max(pos.z, 98.5f);

                // Keep comfortably floating within lake shoreline ellipse
                Vector2 rel = new Vector2(
                    (pos.x - WorldTopology.HighlandLakeCenter.x) / (WorldTopology.HighlandLakeRx * 0.82f),
                    (pos.z - WorldTopology.HighlandLakeCenter.y) / (WorldTopology.HighlandLakeRz * 0.78f));
                float mag = rel.magnitude;
                if (mag > 1.0f)
                {
                    rel /= mag;
                    pos.x = WorldTopology.HighlandLakeCenter.x + rel.x * (WorldTopology.HighlandLakeRx * 0.82f);
                    pos.z = Mathf.Max(98.5f, WorldTopology.HighlandLakeCenter.y + rel.y * (WorldTopology.HighlandLakeRz * 0.78f));
                    _forwardSpeed *= 0.4f;
                }
            }
            else
            {
                // Keep River Boat safely between Plunge Pool tail (Z = 42) and South Bypass Bridge (Z = -114)
                pos.z = Mathf.Clamp(pos.z, -112f, 44f);
                float rCenter = WorldTopology.GetRiverCenterX(pos.z);
                float maxLat = Mathf.Max(4.5f, WorldTopology.GetRiverHalfWidth(pos.z) - 2.6f);
                if (Mathf.Abs(pos.x - rCenter) > maxLat)
                {
                    pos.x = rCenter + Mathf.Sign(pos.x - rCenter) * maxLat;
                    _forwardSpeed *= 0.4f;
                }
            }
            return pos;
        }

        public float GetMinimumHullDepth(Vector3 position, float yaw)
        {
            if (explorationSurface == null)
                return float.NegativeInfinity;
            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            Vector3 center = _hull != null ? _hull.center : Vector3.zero;
            Vector3 half = _hull != null ? _hull.size * 0.5f : Vector3.zero;
            float minimum = float.PositiveInfinity;
            for (int fore = -1; fore <= 1; fore++)
            for (int side = -1; side <= 1; side++)
            {
                Vector3 local = center + new Vector3(side * half.x, 0f, fore * half.z);
                Vector3 point = position + heading * Vector3.Scale(local, transform.lossyScale);
                if (!ExplorationSurface.TryWaterAt(explorationSurface, point, out float elevation))
                    return 0f;
                minimum = Mathf.Min(minimum, elevation - ExplorationSurface.GroundAt(explorationSurface, point));
            }
            return minimum;
        }

        private Vector3 ResolveSafeExitSpot()
        {
            if (preferredDockExitAnchor != null &&
                Vector3.Distance(transform.position, preferredDockExitAnchor.position) <= 15f)
            {
                return preferredDockExitAnchor.position + Vector3.up * 0.25f;
            }

            if (isHighlandLakeBoat)
            {
                float dDock = Vector2.Distance(new Vector2(transform.position.x, transform.position.z), WorldTopology.HighlandLakeDockEntryXZ);
                if (dDock <= 16f)
                {
                    return new Vector3(WorldTopology.HighlandLakeDockEntryXZ.x,
                        WorldTopology.SampleHeight(WorldTopology.HighlandLakeDockEntryXZ.x, WorldTopology.HighlandLakeDockEntryXZ.y) + 0.15f,
                        WorldTopology.HighlandLakeDockEntryXZ.y);
                }

                // Radial shore projection outward from Highland Lake center
                Vector2 dir = (new Vector2(transform.position.x, transform.position.z) - WorldTopology.HighlandLakeCenter).normalized;
                if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
                for (float r = 4f; r <= 68f; r += 2f)
                {
                    Vector2 cand = new Vector2(transform.position.x, transform.position.z) + dir * r;
                    if (!WorldTopology.IsInRiverOrLakeWater(cand.x, cand.y, out _))
                        return new Vector3(cand.x, WorldTopology.SampleHeight(cand.x, cand.y) + 0.15f, cand.y);
                }
            }
            else
            {
                float rCenter = WorldTopology.GetRiverCenterX(transform.position.z);
                float half = WorldTopology.GetRiverHalfWidth(transform.position.z) + 3.2f;
                float side = transform.position.x >= rCenter ? 1f : -1f;
                float ex = rCenter + side * half;
                return new Vector3(ex, WorldTopology.SampleHeight(ex, transform.position.z) + 0.15f, transform.position.z);
            }

            Vector2 fb = isHighlandLakeBoat ? WorldTopology.HighlandLakeDockEntryXZ : WorldTopology.RiverDockEntryXZ;
            return new Vector3(fb.x, WorldTopology.SampleHeight(fb.x, fb.y) + 0.2f, fb.y);
        }
    }
}
