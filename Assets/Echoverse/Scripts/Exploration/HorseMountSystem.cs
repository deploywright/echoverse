using Echoverse.World;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Echoverse.Exploration
{
    /// <summary>
    /// Manages mounting/dismounting onto the saddle seat bone, safe obstacle/water-aware
    /// dismount clearance checks, and RDR2-style [H] whistle horse recall & follow mode.
    /// </summary>
    public sealed class HorseMountSystem : MonoBehaviour, IContextInteractable
    {
        public HorseController horse;
        public PlayerCharacterController player;
        public AudioSource saddleAudioSource;
        public AudioClip clipSaddleLeather;
        public AudioClip clipWhistleShort;
        public AudioClip clipWhistleLong;
        public AudioClip clipArrivalSnort;
        public float recallStopDistance = 2.6f;

        private bool _isRecalling;
        private Vector3 _recallTarget;
        private int _lastToggleFrame = -1;
        private NavMeshPath _recallPath;
        private int _pathCornerIdx;
        private float _pathRecalcTimer;
        private float _hKeyHoldTime;
        private bool _hHoldTriggeredFollow;
        private float _lastWhistleAudioTime = -10f;
        private float _pendingWhinnyTimer = -1f;
        private float _statusToastTimer;
        private float _stuckTimer;
        private Vector3 _stuckRefPos;
        private bool _urgentGallop;
        private AudioSource _whistleAudioSource;
        private readonly Collider[] _recallOverlap = new Collider[24];
        private static readonly float[] RecallTargetRadii = { 1.9f, 2.5f, 3.2f, 4.0f };

        public string InteractionId => "horse_mount";
        public Vector3 InteractionOrigin => horse != null ? horse.transform.position + Vector3.up * 1.1f : transform.position;
        public float MaxInteractDistance => 3.6f;
        public bool IsRecalling => _isRecalling;
        public bool IsFollowingPlayer { get; private set; }
        public string ActiveRecallStatusText { get; private set; } = string.Empty;
        public string LastDismountNote { get; private set; } = string.Empty;

        private void Awake()
        {
            _recallPath = new NavMeshPath();
            if (horse == null) horse = GetComponent<HorseController>();
            if (horse == null) horse = FindFirstObjectByType<HorseController>();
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

        public bool CanInteract(PlayerCharacterController p)
        {
            if (horse == null || p == null || p.IsBoating) return false;
            return true;
        }

        public string GetPromptText(PlayerCharacterController p)
        {
            return p != null && p.IsMounted ? "Press [E] to Dismount Horse" : "Press [E] to Mount Horse";
        }

        public void Interact(PlayerCharacterController p)
        {
            if (p == null) return;
            if (p.IsMounted) Dismount();
            else Mount(p);
        }

        public bool Mount(PlayerCharacterController targetPlayer = null)
        {
            if (Time.frameCount == _lastToggleFrame) return false;
            if (targetPlayer == null) targetPlayer = player;
            if (targetPlayer == null) targetPlayer = FindFirstObjectByType<PlayerCharacterController>();
            if (targetPlayer == null || horse == null || targetPlayer.IsBoating || targetPlayer.IsMounted) return false;

            player = targetPlayer;
            _isRecalling = false;
            IsFollowingPlayer = false;
            _urgentGallop = false;
            _pendingWhinnyTimer = -1f;
            ActiveRecallStatusText = string.Empty;
            _statusToastTimer = 0f;
            horse.IsBeingRecalled = false;
            horse.SetRidden(true);
            player.SetMountedState(true);

            Transform seat = horse.riderSeatAnchor != null ? horse.riderSeatAnchor : horse.transform;
            player.transform.SetParent(seat, false);
            player.transform.localPosition = Vector3.zero;
            player.transform.localRotation = Quaternion.identity;

            if (ExperienceModeManager.Instance != null)
                ExperienceModeManager.Instance.IsMounted = true;

            if (saddleAudioSource != null && clipSaddleLeather != null)
                saddleAudioSource.PlayOneShot(clipSaddleLeather, 0.7f);

            _lastToggleFrame = Time.frameCount;
            return true;
        }

        public bool Dismount()
        {
            if (Time.frameCount == _lastToggleFrame) return false;
            if (player == null || !player.IsMounted || horse == null) return false;

            Vector3? safePos = FindSafeDismountPosition(out string sideNote);
            LastDismountNote = sideNote;
            if (!safePos.HasValue) return false;

            player.transform.SetParent(null, true);
            player.transform.position = safePos.Value;
            player.transform.rotation = Quaternion.Euler(0f, horse.transform.eulerAngles.y, 0f);
            player.SetMountedState(false);
            player.SnapToGroundSafely();
            horse.SetRidden(false);

            if (ExperienceModeManager.Instance != null)
                ExperienceModeManager.Instance.IsMounted = false;

            if (saddleAudioSource != null && clipSaddleLeather != null)
                saddleAudioSource.PlayOneShot(clipSaddleLeather, 0.65f);

            _lastToggleFrame = Time.frameCount;
            return true;
        }

        public void CancelFollow()
        {
            IsFollowingPlayer = false;
            _isRecalling = false;
            _urgentGallop = false;
            if (horse != null)
                horse.IsBeingRecalled = false;
            ActiveRecallStatusText = "Horse Staying Put";
            _statusToastTimer = 1.8f;
        }

        public bool WhistleRecall(PlayerCharacterController targetPlayer = null, bool followMode = false)
        {
            if (targetPlayer == null) targetPlayer = player;
            if (targetPlayer == null) targetPlayer = FindFirstObjectByType<PlayerCharacterController>();
            if (targetPlayer == null || horse == null || targetPlayer.IsMounted || targetPlayer.IsBoating) return false;

            player = targetPlayer;
            bool wasRecalling = _isRecalling;
            bool escalatingToFollow = followMode && !IsFollowingPlayer;

            PlayWhistleSound(followMode, bypassCooldown: escalatingToFollow);
            player.PlayWhistleGesture(followMode ? 1.05f : 0.72f);

            // Schedule spatial horse whinny answer ~0.42s after human whistle
            _pendingWhinnyTimer = 0.42f;

            float distToPlayer = Vector3.Distance(horse.transform.position, player.transform.position);
            if (!followMode && distToPlayer <= recallStopDistance + 0.5f)
            {
                _isRecalling = false;
                horse.IsBeingRecalled = false;
                _urgentGallop = false;
                ActiveRecallStatusText = "Horse is right beside you";
                _statusToastTimer = 2.0f;
                return true;
            }

            if (wasRecalling && !followMode)
                _urgentGallop = true;

            if (distToPlayer > 65f && TryFindOutOfSightApproachSpot(player, out Vector3 spawnPos))
            {
                var cc = horse.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                horse.transform.position = spawnPos;
                Vector3 faceDir = player.transform.position - spawnPos;
                faceDir.y = 0f;
                if (faceDir.sqrMagnitude > 0.01f)
                    horse.transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
                if (cc != null) cc.enabled = true;
                distToPlayer = Vector3.Distance(horse.transform.position, player.transform.position);
            }

            _recallTarget = ComputeSafeRecallTargetNearPlayer(player);
            _isRecalling = true;
            IsFollowingPlayer = followMode;
            horse.IsBeingRecalled = true;
            _stuckTimer = 0f;
            _stuckRefPos = horse.transform.position;
            _pathRecalcTimer = 0f;
            _statusToastTimer = 0f;
            ActiveRecallStatusText = followMode
                ? $"Horse Following ({distToPlayer:0}m) • Press [H] to Stay"
                : $"Whistled for Horse — Approaching ({distToPlayer:0}m)";

            return true;
        }

        private void Update()
        {
            if (player == null) player = FindFirstObjectByType<PlayerCharacterController>();
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            if (_pendingWhinnyTimer > 0f)
            {
                _pendingWhinnyTimer -= dt;
                if (_pendingWhinnyTimer <= 0f)
                {
                    _pendingWhinnyTimer = -1f;
                    if (horse != null && horse.horseAudioSource != null && horse.clipSnort != null)
                    {
                        float d = player != null ? Vector3.Distance(horse.transform.position, player.transform.position) : 10f;
                        float vol = Mathf.Clamp(1.0f - (d - 12f) * 0.012f, 0.35f, 0.88f);
                        horse.horseAudioSource.PlayOneShot(horse.clipSnort, vol);
                    }
                }
            }

            var mgr = ExperienceModeManager.Instance;
            bool uiBlocked = mgr != null && mgr.IsUiBlockingGameplayInput;

            var kb = Keyboard.current;
            if (kb != null && !uiBlocked)
            {
                if (kb.hKey.wasPressedThisFrame && player != null && !player.IsMounted && !player.IsBoating)
                {
                    _hKeyHoldTime = 0f;
                    _hHoldTriggeredFollow = false;
                    if (IsFollowingPlayer)
                        CancelFollow();
                    else
                        WhistleRecall(player, followMode: false);
                }

                if (kb.hKey.isPressed && !_hHoldTriggeredFollow && player != null && !player.IsMounted && !player.IsBoating)
                {
                    _hKeyHoldTime += dt;
                    if (_hKeyHoldTime >= 0.40f)
                    {
                        _hHoldTriggeredFollow = true;
                        WhistleRecall(player, followMode: true);
                    }
                }

                if (PlayerInteractionSystem.Instance == null && kb.eKey.wasPressedThisFrame && player != null && player.IsMounted)
                {
                    Dismount();
                }
            }

            if (player != null && (player.IsMounted || player.IsBoating))
            {
                if (_isRecalling || IsFollowingPlayer)
                {
                    _isRecalling = false;
                    IsFollowingPlayer = false;
                    _urgentGallop = false;
                    if (horse != null) horse.IsBeingRecalled = false;
                }
            }

            if ((_isRecalling || IsFollowingPlayer) && horse != null && !horse.IsRidden && player != null)
            {
                _recallTarget = ComputeSafeRecallTargetNearPlayer(player);
                float distToPlayer = Vector2.Distance(
                    new Vector2(horse.transform.position.x, horse.transform.position.z),
                    new Vector2(player.transform.position.x, player.transform.position.z));
                float d = Vector2.Distance(
                    new Vector2(horse.transform.position.x, horse.transform.position.z),
                    new Vector2(_recallTarget.x, _recallTarget.z));

                if (IsFollowingPlayer)
                {
                    ActiveRecallStatusText = $"Horse Following ({distToPlayer:0}m) • Press [H] to Stay";
                    if (distToPlayer <= 4.2f)
                    {
                        _isRecalling = false;
                        horse.IsBeingRecalled = false;
                        return;
                    }
                    else if (!_isRecalling && distToPlayer > 5.5f)
                    {
                        _isRecalling = true;
                        horse.IsBeingRecalled = true;
                    }
                    if (!_isRecalling) return;
                }
                else
                {
                    ActiveRecallStatusText = $"Whistled for Horse — Approaching ({distToPlayer:0}m)";
                    if (d <= recallStopDistance)
                    {
                        _isRecalling = false;
                        horse.IsBeingRecalled = false;
                        _urgentGallop = false;
                        ActiveRecallStatusText = "Horse Arrived";
                        _statusToastTimer = 1.8f;
                        AudioClip arrival = clipArrivalSnort != null ? clipArrivalSnort : horse.clipSnort;
                        if (horse.horseAudioSource != null && arrival != null)
                            horse.horseAudioSource.PlayOneShot(arrival, 0.45f);
                        return;
                    }
                }

                // Stuck watchdog: if trapped by rock/fence/steep bank for 2.4s while far away, relocate behind camera
                _stuckTimer += dt;
                if (_stuckTimer >= 2.4f)
                {
                    float progressed = Vector3.Distance(horse.transform.position, _stuckRefPos);
                    _stuckTimer = 0f;
                    _stuckRefPos = horse.transform.position;
                    if (progressed < 1.1f && distToPlayer > 6.5f && TryFindOutOfSightApproachSpot(player, out Vector3 recoverPos))
                    {
                        var cc = horse.GetComponent<CharacterController>();
                        if (cc != null) cc.enabled = false;
                        horse.transform.position = recoverPos;
                        Vector3 faceDir = player.transform.position - recoverPos;
                        faceDir.y = 0f;
                        if (faceDir.sqrMagnitude > 0.01f)
                            horse.transform.rotation = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
                        if (cc != null) cc.enabled = true;
                        _pathRecalcTimer = 0f;
                        _stuckRefPos = horse.transform.position;
                    }
                }

                Vector3 steerTarget = ResolveNavMeshRecallSteerTarget(_recallTarget, dt);
                horse.StepRecallMove(steerTarget, dt, _urgentGallop, distToPlayer);
            }
            else if (_statusToastTimer > 0f)
            {
                _statusToastTimer -= dt;
                if (_statusToastTimer <= 0f)
                    ActiveRecallStatusText = string.Empty;
            }
        }

        private void PlayWhistleSound(bool longWhistle, bool bypassCooldown = false)
        {
            if (!bypassCooldown && Time.unscaledTime - _lastWhistleAudioTime < 0.75f)
                return;

            AudioClip clip = longWhistle
                ? (clipWhistleLong != null ? clipWhistleLong : clipWhistleShort)
                : (clipWhistleShort != null ? clipWhistleShort : clipWhistleLong);

            if (clip == null && horse != null)
                clip = horse.clipSnort;

            if (clip == null) return;

            if (_whistleAudioSource == null)
            {
                GameObject host = player != null ? player.gameObject : gameObject;
                Transform existing = host.transform.Find("WhistleAudioSource");
                if (existing != null) _whistleAudioSource = existing.GetComponent<AudioSource>();
                if (_whistleAudioSource == null)
                {
                    var go = new GameObject("WhistleAudioSource");
                    go.transform.SetParent(host.transform, false);
                    _whistleAudioSource = go.AddComponent<AudioSource>();
                }
                _whistleAudioSource.playOnAwake = false;
                _whistleAudioSource.spatialBlend = 0.05f;
                _whistleAudioSource.volume = 1.0f;
                _whistleAudioSource.pitch = 1.0f;
            }

            _whistleAudioSource.pitch = Random.Range(0.97f, 1.03f);
            _whistleAudioSource.PlayOneShot(clip, 0.95f);
            _lastWhistleAudioTime = Time.unscaledTime;
        }

        private Vector3 ComputeSafeRecallTargetNearPlayer(PlayerCharacterController p)
        {
            Vector3 pPos = p.transform.position;
            Vector3 playerFooting = pPos;
            playerFooting.y = ExplorationSurface.GroundAt(horse.explorationSurface, pPos);

            // Ring search around the player instead of four facing-relative offsets: when the
            // player stands beside a wall (e.g. the Inn) or tree, the old fallback could land the
            // recall target inside that obstacle and the horse would stall at its edge.
            // Pass 0 prefers navmesh-backed spots; pass 1 accepts any validated clear spot.
            Vector3 firstClear = playerFooting;
            bool hasClear = false;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int r = 0; r < RecallTargetRadii.Length; r++)
                {
                    float radius = RecallTargetRadii[r];
                    for (int a = 0; a < 16; a++)
                    {
                        Vector3 dir = Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward;
                        Vector3 candidate = new Vector3(pPos.x + dir.x * radius, pPos.y, pPos.z + dir.z * radius);
                        if (!IsSafeRecallTargetNear(candidate, p, out Vector3 grounded))
                            continue;
                        if (pass == 0)
                        {
                            if (NavMesh.SamplePosition(grounded, out NavMeshHit navHit, 1.5f, NavMesh.AllAreas) &&
                                Vector2.Distance(new Vector2(navHit.position.x, navHit.position.z), new Vector2(grounded.x, grounded.z)) <= 1.5f)
                                return grounded;
                            if (!hasClear)
                            {
                                firstClear = grounded;
                                hasClear = true;
                            }
                        }
                        else
                        {
                            return grounded;
                        }
                    }
                }
            }

            if (hasClear) return firstClear;
            // The player's own footing is always preferable to an unvalidated wall-adjacent fallback.
            return playerFooting;
        }

        private bool IsSafeRecallTargetNear(Vector3 candidate, PlayerCharacterController p, out Vector3 grounded)
        {
            grounded = candidate;
            if (horse == null || horse.explorationSurface == null) return false;
            if (ExplorationSurface.ClampToGroundArea(horse.explorationSurface, candidate, 14f) != candidate)
                return false;

            float groundY = ExplorationSurface.GroundAt(horse.explorationSurface, candidate);
            candidate.y = groundY;

            if (ExplorationSurface.TryWaterAt(horse.explorationSurface, candidate, out float wy) && wy - groundY > 0.45f)
                return false;

            float sx = ExplorationSurface.GroundAt(horse.explorationSurface, candidate + Vector3.right) - groundY;
            float sz = ExplorationSurface.GroundAt(horse.explorationSurface, candidate + Vector3.forward) - groundY;
            float sxB = groundY - ExplorationSurface.GroundAt(horse.explorationSurface, candidate - Vector3.right);
            float szB = groundY - ExplorationSurface.GroundAt(horse.explorationSurface, candidate - Vector3.forward);
            if (Mathf.Sqrt(sx * sx + sz * sz) > 0.55f || Mathf.Sqrt(sxB * sxB + szB * szB) > 0.55f)
                return false;

            int hitCount = Physics.OverlapCapsuleNonAlloc(
                candidate + Vector3.up * 0.30f, candidate + Vector3.up * 1.60f,
                0.55f, _recallOverlap, ~0, QueryTriggerInteraction.Ignore);
            for (int c = 0; c < hitCount; c++)
            {
                Collider col = _recallOverlap[c];
                if (col == null) continue;
                if (col.transform.IsChildOf(horse.transform)) continue;
                if (p != null && col.transform.IsChildOf(p.transform)) continue;
                if (col is TerrainCollider || col.name.StartsWith("ValleyTerrain", System.StringComparison.OrdinalIgnoreCase)) continue;
                return false;
            }

            grounded = candidate;
            return true;
        }

        private Vector3 ResolveNavMeshRecallSteerTarget(Vector3 goalWorld, float dt)
        {
            _recallPath ??= new NavMeshPath();
            _pathRecalcTimer -= dt;
            if (_pathRecalcTimer <= 0f)
            {
                _pathRecalcTimer = 0.45f;
                _pathCornerIdx = 1;
                if (NavMesh.SamplePosition(horse.transform.position, out NavMeshHit startHit, 6f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(goalWorld, out NavMeshHit goalHit, 6f, NavMesh.AllAreas))
                {
                    NavMesh.CalculatePath(startHit.position, goalHit.position, NavMesh.AllAreas, _recallPath);
                }
                else
                {
                    _recallPath.ClearCorners();
                }
            }

            if (_recallPath.status != NavMeshPathStatus.PathInvalid && _recallPath.corners != null && _recallPath.corners.Length > 1)
            {
                while (_pathCornerIdx < _recallPath.corners.Length - 1)
                {
                    Vector3 c = _recallPath.corners[_pathCornerIdx];
                    float cd = Vector2.Distance(
                        new Vector2(horse.transform.position.x, horse.transform.position.z),
                        new Vector2(c.x, c.z));
                    if (cd < 1.6f) _pathCornerIdx++;
                    else break;
                }
                if (_pathCornerIdx < _recallPath.corners.Length)
                    return _recallPath.corners[_pathCornerIdx];
            }

            return goalWorld;
        }

        private bool TryFindOutOfSightApproachSpot(PlayerCharacterController p, out Vector3 spawnSpot)
        {
            Vector3 pPos = p.transform.position;
            Vector3 camFwd = Camera.main != null ? Camera.main.transform.forward : p.transform.forward;
            camFwd.y = 0f;
            Vector3 backDir = camFwd.sqrMagnitude > 0.01f ? -camFwd.normalized : -p.transform.forward;
            backDir.y = 0f;
            backDir.Normalize();

            float[] angles = { 0f, 28f, -28f, 55f, -55f, 90f, -90f };
            float[] radii = { 20f, 18f, 22f };

            for (int r = 0; r < radii.Length; r++)
            {
                for (int a = 0; a < angles.Length; a++)
                {
                    Vector3 dir = Quaternion.Euler(0f, angles[a], 0f) * backDir;
                    Vector3 cand = pPos + dir * radii[r];
                    if (horse.explorationSurface != null &&
                        ExplorationSurface.ClampToGroundArea(horse.explorationSurface, cand, 16f) != cand)
                        continue;

                    if (NavMesh.SamplePosition(cand, out NavMeshHit navHit, 4.5f, NavMesh.AllAreas))
                        cand = navHit.position;

                    float gy = ExplorationSurface.GroundAt(horse.explorationSurface, cand);
                    cand.y = gy;

                    if (ExplorationSurface.TryWaterAt(horse.explorationSurface, cand, out float wy) && wy - gy > 0.40f)
                        continue;

                    float sx = Mathf.Abs(ExplorationSurface.GroundAt(horse.explorationSurface, cand + Vector3.right) - gy);
                    float sz = Mathf.Abs(ExplorationSurface.GroundAt(horse.explorationSurface, cand + Vector3.forward) - gy);
                    if (Mathf.Sqrt(sx * sx + sz * sz) > 0.49f)
                        continue;

                    Collider[] hits = Physics.OverlapCapsule(cand + Vector3.up * 0.65f, cand + Vector3.up * 1.75f, 0.55f, ~0, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int c = 0; c < hits.Length; c++)
                    {
                        if (hits[c].transform.IsChildOf(horse.transform) || hits[c].transform.IsChildOf(p.transform)) continue;
                        if (hits[c] is TerrainCollider || hits[c].name.StartsWith("ValleyTerrain", System.StringComparison.OrdinalIgnoreCase)) continue;
                        blocked = true;
                        break;
                    }
                    if (!blocked)
                    {
                        spawnSpot = cand;
                        return true;
                    }
                }
            }

            spawnSpot = Vector3.zero;
            return false;
        }

        private Vector3? FindSafeDismountPosition(out string note)
        {
            Vector3 hPos = horse.transform.position;
            Vector3[] candidates =
            {
                -horse.transform.right * 1.45f,
                 horse.transform.right * 1.45f,
                -horse.transform.forward * 1.95f,
                 horse.transform.forward * 1.95f
            };
            string[] labels = { "Left", "Right", "Rear", "Front" };

            for (int i = 0; i < candidates.Length; i++)
            {
                Vector3 test = hPos + candidates[i];
                if (horse.explorationSurface != null &&
                    ExplorationSurface.ClampToGroundArea(horse.explorationSurface, test, 14f) != test)
                    continue;
                float terrainY = ExplorationSurface.GroundAt(horse.explorationSurface, test);
                test.y = terrainY;

                // Ensure not inside deep water
                if (ExplorationSurface.TryWaterAt(horse.explorationSurface, test, out float wy) && wy - terrainY > 0.45f)
                    continue;

                // Ensure slope is reasonable (< 36 deg)
                float sx = Mathf.Abs(ExplorationSurface.GroundAt(horse.explorationSurface, test + Vector3.right) - terrainY);
                float sz = Mathf.Abs(ExplorationSurface.GroundAt(horse.explorationSurface, test + Vector3.forward) - terrainY);
                if (Mathf.Sqrt(sx * sx + sz * sz) > 0.72f)
                    continue;

                // Check physical obstacle clearance ignoring horse/player colliders
                Collider[] hits = Physics.OverlapCapsule(test + Vector3.up * 0.45f, test + Vector3.up * 1.55f, 0.34f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int c = 0; c < hits.Length; c++)
                {
                    if (hits[c].transform.IsChildOf(horse.transform) || hits[c].transform.IsChildOf(player.transform)) continue;
                    if (hits[c] is TerrainCollider || hits[c].name.StartsWith("ValleyTerrain", System.StringComparison.OrdinalIgnoreCase)) continue;
                    blocked = true;
                    break;
                }

                if (!blocked)
                {
                    note = $"Dismounted cleanly on {labels[i]}";
                    return test + Vector3.up * 0.08f;
                }
            }

            if (horse.explorationSurface != null)
            {
                note = "No safe dismount position";
                return null;
            }

            note = "Fallback rear dismount";
            Vector3 fallback = hPos - horse.transform.forward * 1.6f;
            fallback.y = ExplorationSurface.GroundAt(horse.explorationSurface, fallback) + 0.1f;
            return fallback;
        }
    }
}
