using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.Exploration
{
    /// <summary>
    /// Manages mounting/dismounting onto the saddle seat bone, safe obstacle/water-aware
    /// dismount clearance checks, and [H] whistle horse recall & stuck recovery.
    /// </summary>
    public sealed class HorseMountSystem : MonoBehaviour, IContextInteractable
    {
        public HorseController horse;
        public PlayerCharacterController player;
        public AudioSource saddleAudioSource;
        public AudioClip clipSaddleLeather;
        public float recallStopDistance = 2.6f;

        private bool _isRecalling;
        private Vector3 _recallTarget;

        public string InteractionId => "horse_mount";
        public Vector3 InteractionOrigin => horse != null ? horse.transform.position + Vector3.up * 1.1f : transform.position;
        public float MaxInteractDistance => 3.6f;
        public bool IsRecalling => _isRecalling;
        public string LastDismountNote { get; private set; } = string.Empty;

        private void Awake()
        {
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
            if (targetPlayer == null) targetPlayer = player;
            if (targetPlayer == null) targetPlayer = FindFirstObjectByType<PlayerCharacterController>();
            if (targetPlayer == null || horse == null || targetPlayer.IsBoating || targetPlayer.IsMounted) return false;

            player = targetPlayer;
            _isRecalling = false;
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

            return true;
        }

        public bool Dismount()
        {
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

            return true;
        }

        public bool WhistleRecall(PlayerCharacterController targetPlayer = null)
        {
            if (targetPlayer == null) targetPlayer = player;
            if (targetPlayer == null) targetPlayer = FindFirstObjectByType<PlayerCharacterController>();
            if (targetPlayer == null || horse == null || targetPlayer.IsMounted || targetPlayer.IsBoating) return false;

            player = targetPlayer;
            Vector3 desired = player.transform.position - player.transform.forward * 2.8f + player.transform.right * 1.4f;
            float groundY = ExplorationSurface.GroundAt(horse.explorationSurface, desired);
            desired.y = groundY + 0.05f;

            // Safe stuck/far recovery: if horse is > 45m away or trapped across deep gorge, bring within clear 12m trailside behind player
            float dist = Vector3.Distance(horse.transform.position, player.transform.position);
            if (dist > 45f)
            {
                Vector3 approachSpawn = player.transform.position - player.transform.forward * 12f + player.transform.right * 2.5f;
                approachSpawn.y = ExplorationSurface.GroundAt(horse.explorationSurface, approachSpawn) + 0.08f;
                var cc = horse.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                horse.transform.position = approachSpawn;
                if (cc != null) cc.enabled = true;
            }

            _recallTarget = desired;
            _isRecalling = true;
            horse.IsBeingRecalled = true;
            if (horse.horseAudioSource != null && horse.clipSnort != null)
                horse.horseAudioSource.PlayOneShot(horse.clipSnort, 0.7f);

            return true;
        }

        private void Update()
        {
            if (player == null) player = FindFirstObjectByType<PlayerCharacterController>();
            var mgr = ExperienceModeManager.Instance;
            bool uiBlocked = mgr != null && mgr.IsUiBlockingGameplayInput;

            var kb = Keyboard.current;
            if (kb != null && !uiBlocked)
            {
                if (kb.hKey.wasPressedThisFrame && player != null && !player.IsMounted && !player.IsBoating)
                {
                    WhistleRecall(player);
                }

                if (kb.eKey.wasPressedThisFrame && player != null && player.IsMounted)
                {
                    Dismount();
                }
            }

            if (_isRecalling && horse != null && !horse.IsRidden && player != null)
            {
                _recallTarget = player.transform.position - player.transform.forward * 2.4f + player.transform.right * 1.6f;
                _recallTarget.y = ExplorationSurface.GroundAt(horse.explorationSurface, _recallTarget);
                float d = Vector2.Distance(new Vector2(horse.transform.position.x, horse.transform.position.z),
                                           new Vector2(_recallTarget.x, _recallTarget.z));
                if (d <= recallStopDistance)
                {
                    _isRecalling = false;
                    horse.IsBeingRecalled = false;
                }
                else
                {
                    horse.StepRecallMove(_recallTarget, Mathf.Min(0.05f, Time.deltaTime));
                }
            }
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
                    if (hits[c] is TerrainCollider) continue;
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
