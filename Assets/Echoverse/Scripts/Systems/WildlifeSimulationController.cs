using System;
using System.Collections.Generic;
using Echoverse.Exploration;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Systems
{
    public enum WildlifeKind
    {
        Deer,
        Stag,
        Fox,
        Wolf,
        Bird,
        Fish,
        Bee
    }

    [Serializable]
    public sealed class WildlifeAgentEntry
    {
        public string Id;
        public WildlifeKind Kind;
        public Transform Transform;
        public Animator Animator;
        public Vector3 HomePosition;
        public Vector3 ShelterPosition;
        public float RoamRadius = 18f;
        public float OrbitSpeed = 1f;
        public float Phase;
        [HideInInspector] public WildlifeBehaviorState State = WildlifeBehaviorState.Roam;
        [HideInInspector] public Vector3 TargetPos;
        [HideInInspector] public float StateTimer;
        [HideInInspector] public float FleeTimer;
    }

    /// <summary>
    /// Runs finite state machines for all valley wildlife species (quadrupeds, flying flocks,
    /// river/lake fish schools, meadow bees, and nocturnal fireflies) responding to storms,
    /// nightfall, rockfalls, tree falls, fire spread, and fireworks.
    /// </summary>
    public sealed class WildlifeSimulationController : MonoBehaviour
    {
        public List<WildlifeAgentEntry> agents = new List<WildlifeAgentEntry>();
        public ParticleSystem firefliesForest;
        public ParticleSystem firefliesMeadow;

        private float _alertDangerTimer;
        private Vector3 _dangerOrigin;
        private WildlifeBehaviorState _manualDirective = WildlifeBehaviorState.Roam;
        private float _directiveTimer;
        private PlayerCharacterController _cachedPlayer;
        private HorseController _cachedHorse;
        private bool _expandedWildlifeSpawned;
        private Transform _expandedRoot;

        private static readonly int AnimStateHash = Animator.StringToHash("State");

        private void Awake()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnWildlifeTriggerRequested += HandleWildlifeTrigger;
                hub.OnResetVisualsRequested += _ => ResetWildlife();
            }
        }

        private void OnDestroy()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnWildlifeTriggerRequested -= HandleWildlifeTrigger;
            }
            if (_expandedRoot != null)
            {
                Destroy(_expandedRoot.gameObject);
                _expandedRoot = null;
            }
        }

        private void Start()
        {
            ExpandValleyWildlifeIfNeeded();
            for (int i = 0; i < agents.Count; i++)
            {
                agents[i].TargetPos = agents[i].HomePosition;
                agents[i].StateTimer = (i * 1.7f) % 5f;
            }
        }

        private void ExpandValleyWildlifeIfNeeded()
        {
            if (_expandedWildlifeSpawned || agents == null || agents.Count == 0 || agents.Count >= 24) return;
            _expandedWildlifeSpawned = true;

            WildlifeAgentEntry FindTemplate(WildlifeKind kind)
            {
                for (int i = 0; i < agents.Count; i++)
                    if (agents[i] != null && agents[i].Kind == kind && agents[i].Transform != null)
                        return agents[i];
                return null;
            }

            var deerTpl = FindTemplate(WildlifeKind.Deer);
            var stagTpl = FindTemplate(WildlifeKind.Stag);
            var foxTpl = FindTemplate(WildlifeKind.Fox);
            var wolfTpl = FindTemplate(WildlifeKind.Wolf);
            var fishTpl = FindTemplate(WildlifeKind.Fish);
            var birdTpl = FindTemplate(WildlifeKind.Bird);

            _expandedRoot = new GameObject("ExpandedValleyWildlife").transform;
            _expandedRoot.SetParent(transform, false);

            void SpawnClone(WildlifeAgentEntry template, string id, WildlifeKind kind, Vector3 home, Vector3 shelter,
                float roamRadius, float orbitSpeed, float phase, float scaleFactor, bool snapTerrain)
            {
                if (template == null || template.Transform == null) return;
                var go = Instantiate(template.Transform.gameObject, _expandedRoot);
                go.name = id;
                go.SetActive(true);
                go.transform.localScale = template.Transform.localScale * scaleFactor;
                if (snapTerrain)
                {
                    home.y = WorldTopology.SampleHeight(home.x, home.z);
                    shelter.y = WorldTopology.SampleHeight(shelter.x, shelter.z);
                }
                go.transform.position = home;
                agents.Add(new WildlifeAgentEntry
                {
                    Id = id,
                    Kind = kind,
                    Transform = go.transform,
                    Animator = go.GetComponentInChildren<Animator>(),
                    HomePosition = home,
                    ShelterPosition = shelter,
                    RoamRadius = roamRadius,
                    OrbitSpeed = orbitSpeed,
                    Phase = phase,
                });
            }

            // Deer & Stag herds (+5)
            SpawnClone(deerTpl, "deer_meadow_3", WildlifeKind.Deer, new Vector3(134f, 0f, 18f), new Vector3(-70f, 0f, 38f), 22f, 0.8f, 1.3f, 0.94f, true);
            SpawnClone(deerTpl, "deer_orchard_edge_1", WildlifeKind.Deer, new Vector3(138f, 0f, -48f), new Vector3(148f, 0f, -28f), 18f, 0.82f, 2.7f, 0.98f, true);
            SpawnClone(deerTpl, "deer_forest_edge_1", WildlifeKind.Deer, new Vector3(-98f, 0f, -18f), new Vector3(-118f, 0f, 12f), 20f, 0.78f, 0.9f, 0.92f, true);
            SpawnClone(deerTpl, "deer_forest_edge_2", WildlifeKind.Deer, new Vector3(-108f, 0f, -28f), new Vector3(-120f, 0f, 10f), 19f, 0.84f, 3.8f, 1.02f, true);
            SpawnClone(stagTpl, "stag_mill_ridge_1", WildlifeKind.Stag, new Vector3(-146f, 0f, -112f), new Vector3(-158f, 0f, -82f), 24f, 0.85f, 4.9f, 1.05f, true);

            // Fox & Wolf (+2)
            SpawnClone(foxTpl, "fox_east_woods_1", WildlifeKind.Fox, new Vector3(146f, 0f, 52f), new Vector3(158f, 0f, 68f), 18f, 1.0f, 2.2f, 0.96f, true);
            SpawnClone(wolfTpl, "wolf_north_pass_1", WildlifeKind.Wolf, new Vector3(-92f, 0f, 118f), new Vector3(-122f, 0f, 130f), 26f, 0.95f, 5.1f, 1.04f, true);

            // River & Lake Fish schools (+6)
            var lakeC = WorldTopology.HighlandLakeCenter;
            float lakeY = WorldTopology.HighlandLakeBaseSurfaceY - 0.45f;
            SpawnClone(fishTpl, "fish_lake_2", WildlifeKind.Fish, new Vector3(lakeC.x - 10f, lakeY, lakeC.y + 8f), new Vector3(lakeC.x - 10f, lakeY, lakeC.y + 8f), 6.5f, 0.66f, 1.1f, 0.95f, false);
            SpawnClone(fishTpl, "fish_lake_3", WildlifeKind.Fish, new Vector3(lakeC.x + 12f, lakeY, lakeC.y - 6f), new Vector3(lakeC.x + 12f, lakeY, lakeC.y - 6f), 6.0f, 0.72f, 3.4f, 1.08f, false);
            float[] fishZ = { 14f, -30f, -64f, -104f };
            for (int i = 0; i < fishZ.Length; i++)
            {
                float z = fishZ[i];
                var fp = new Vector3(WorldTopology.GetRiverCenterX(z), WorldTopology.GetRiverBaseSurfaceY(z) - 0.42f, z);
                SpawnClone(fishTpl, $"fish_river_{6 + i}", WildlifeKind.Fish, fp, fp, 5.5f, 0.68f + i * 0.05f, i * 1.55f, 0.90f + (i % 3) * 0.12f, false);
            }

            // Flying Bird flocks (+5)
            var birdAnchors = new (Vector3 pos, float radius, float speed, float scale)[]
            {
                (new Vector3(88f, 38f, -74f), 34f, 0.36f, 1.00f),
                (new Vector3(-24f, 48f, 92f), 46f, 0.28f, 1.12f),
                (new Vector3(12f, 44f, 122f), 42f, 0.32f, 0.95f),
                (new Vector3(112f, 36f, -118f), 32f, 0.44f, 0.92f),
                (new Vector3(-118f, 42f, -152f), 48f, 0.30f, 1.06f),
            };
            for (int i = 0; i < birdAnchors.Length; i++)
            {
                var b = birdAnchors[i];
                SpawnClone(birdTpl, $"bird_flock_{5 + i}", WildlifeKind.Bird, b.pos, new Vector3(-75f, 22f, 35f), b.radius, b.speed, i * 1.25f + 0.4f, b.scale, false);
            }
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;
            var core = hub.Core;
            float dt = Time.deltaTime * (core.LegacyEngine.Clock.IsPaused ? 0f : Mathf.Min(4f, core.LegacyEngine.Clock.TimeScale));

            if (_alertDangerTimer > 0f) _alertDangerTimer = Mathf.Max(0f, _alertDangerTimer - dt);
            if (_directiveTimer > 0f) _directiveTimer = Mathf.Max(0f, _directiveTimer - dt);

            bool stormShelter = core.RainIntensity > 0.45f || core.HailIntensity > 0.25f || core.LightningFlash > 0.2f;
            bool isNight = core.TimeOfDayHours >= 20f || core.TimeOfDayHours <= 5.5f;

            if (_cachedPlayer == null) _cachedPlayer = FindFirstObjectByType<PlayerCharacterController>();
            if (_cachedHorse == null) _cachedHorse = FindFirstObjectByType<HorseController>();
            Vector3 playerPos = _cachedPlayer != null ? _cachedPlayer.transform.position : new Vector3(9999f, 0f, 9999f);
            bool playerCrouching = _cachedPlayer != null && _cachedPlayer.IsCrouching && !_cachedPlayer.IsMounted;
            float horseSpeed = _cachedHorse != null ? Mathf.Abs(_cachedHorse.CurrentSpeedMetersPerSec) : 0f;
            Vector3 horsePos = _cachedHorse != null ? _cachedHorse.transform.position : new Vector3(9999f, 0f, 9999f);

            int fleeing = 0;
            int sheltered = 0;

            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                if (a.Transform == null) continue;

                // Evaluate player/horse proximity startle radius for wild quadrupeds
                bool proximitySpooked = false;
                if (a.Kind == WildlifeKind.Deer || a.Kind == WildlifeKind.Stag || a.Kind == WildlifeKind.Fox || a.Kind == WildlifeKind.Wolf)
                {
                    float alertRadius = playerCrouching ? 7.5f : (horseSpeed > 5.0f ? 22f : 14f);
                    float dPlayer = Vector3.Distance(a.Transform.position, playerPos);
                    float dHorse = Vector3.Distance(a.Transform.position, horsePos);
                    if (dPlayer < alertRadius || (horseSpeed > 2.0f && dHorse < alertRadius))
                    {
                        proximitySpooked = true;
                        _dangerOrigin = dHorse < dPlayer ? horsePos : playerPos;
                    }
                    else if (a.State == WildlifeBehaviorState.Flee && Mathf.Min(dPlayer, dHorse) < 30f && _alertDangerTimer <= 0f)
                    {
                        proximitySpooked = true; // Keep fleeing until safe distance reached
                    }
                }

                // Evaluate state transitions
                if (_directiveTimer > 0f && (_manualDirective == WildlifeBehaviorState.Flee || _manualDirective == WildlifeBehaviorState.SeekShelter))
                {
                    a.State = _manualDirective;
                }
                else if (_alertDangerTimer > 0f || proximitySpooked)
                {
                    a.State = a.Kind == WildlifeKind.Fish ? WildlifeBehaviorState.Swim : WildlifeBehaviorState.Flee;
                }
                else if (stormShelter && a.Kind != WildlifeKind.Fish)
                {
                    a.State = WildlifeBehaviorState.SeekShelter;
                }
                else if (isNight && (a.Kind == WildlifeKind.Deer || a.Kind == WildlifeKind.Stag || a.Kind == WildlifeKind.Bee))
                {
                    a.State = WildlifeBehaviorState.Rest;
                }
                else if (a.State == WildlifeBehaviorState.Flee || a.State == WildlifeBehaviorState.SeekShelter || a.State == WildlifeBehaviorState.Rest)
                {
                    a.State = a.Kind == WildlifeKind.Bird ? WildlifeBehaviorState.Fly :
                              a.Kind == WildlifeKind.Fish ? WildlifeBehaviorState.Swim : WildlifeBehaviorState.Return;
                }

                if (a.State == WildlifeBehaviorState.Flee) fleeing++;
                if (a.State == WildlifeBehaviorState.SeekShelter || a.State == WildlifeBehaviorState.Rest) sheltered++;

                StepAgentMovementAndAnim(a, dt, core.RiverFlow);
            }

            core.WildlifeTotalCount = agents.Count;
            core.WildlifeFleeingCount = fleeing;
            core.WildlifeShelteredCount = sheltered;

            UpdateFireflies(firefliesForest, core.FirefliesActive);
            UpdateFireflies(firefliesMeadow, core.FirefliesActive);
        }

        private void StepAgentMovementAndAnim(WildlifeAgentEntry a, float dt, float riverFlow)
        {
            if (a.Kind == WildlifeKind.Bird)
            {
                float speedBoost = a.State == WildlifeBehaviorState.Flee ? 1.9f : (a.State == WildlifeBehaviorState.SeekShelter ? 0.6f : 1.0f);
                float angle = Time.time * a.OrbitSpeed * speedBoost + a.Phase;
                float r = a.State == WildlifeBehaviorState.SeekShelter ? 6f : a.RoamRadius;
                float altOffset = a.State == WildlifeBehaviorState.Flee ? 12f : (a.State == WildlifeBehaviorState.SeekShelter ? -4f : Mathf.Sin(angle * 2f) * 2.5f);
                Vector3 next = a.HomePosition + new Vector3(Mathf.Cos(angle) * r, altOffset, Mathf.Sin(angle) * r);
                Vector3 dir = next - a.Transform.position;
                if (dir.sqrMagnitude > 0.01f) a.Transform.rotation = Quaternion.Slerp(a.Transform.rotation, Quaternion.LookRotation(dir.normalized), Time.deltaTime * 5f);
                a.Transform.position = Vector3.Lerp(a.Transform.position, next, Mathf.Clamp01(dt * 3f + 0.05f));
                return;
            }

            if (a.Kind == WildlifeKind.Fish)
            {
                float ang = Time.time * a.OrbitSpeed * (0.65f + riverFlow * 0.45f) + a.Phase;
                Vector3 next = a.HomePosition + new Vector3(Mathf.Cos(ang) * a.RoamRadius, Mathf.Sin(ang * 2f) * 0.25f, Mathf.Sin(ang) * (a.RoamRadius * 0.65f));
                Vector3 dir = next - a.Transform.position;
                if (dir.sqrMagnitude > 0.001f) a.Transform.rotation = Quaternion.LookRotation(dir.normalized);
                a.Transform.position = next;
                return;
            }

            if (a.Kind == WildlifeKind.Bee)
            {
                bool active = a.State != WildlifeBehaviorState.SeekShelter && a.State != WildlifeBehaviorState.Rest;
                a.Transform.gameObject.SetActive(active);
                if (!active) return;
                float ang = Time.time * 2.2f + a.Phase;
                a.Transform.position = a.HomePosition + new Vector3(Mathf.Cos(ang) * 3.5f, 1.4f + Mathf.Sin(ang * 3f) * 0.45f, Mathf.Sin(ang * 1.4f) * 3.2f);
                a.Transform.Rotate(Vector3.up, dt * 120f);
                return;
            }

            // Quadruped (Deer, Stag, Fox, Wolf)
            a.StateTimer -= dt;
            float moveSpeed = 0f;
            int animIdx = 0; // 0=Idle, 1=Eat, 2=Walk, 3=Gallop

            if (a.State == WildlifeBehaviorState.Flee)
            {
                if (Vector3.Distance(a.Transform.position, a.TargetPos) < 3f || a.StateTimer <= 0f)
                {
                    Vector3 away = (a.Transform.position - _dangerOrigin);
                    away.y = 0f;
                    if (away.sqrMagnitude < 0.5f) away = Vector3.left;
                    a.TargetPos = a.HomePosition + away.normalized * (a.RoamRadius + 18f);
                    a.TargetPos.x = Mathf.Clamp(a.TargetPos.x, -210f, 210f);
                    a.TargetPos.z = Mathf.Clamp(a.TargetPos.z, -210f, 175f);
                    a.StateTimer = 4f;
                }
                moveSpeed = 9.5f;
                animIdx = 3;
            }
            else if (a.State == WildlifeBehaviorState.SeekShelter)
            {
                a.TargetPos = a.ShelterPosition;
                float d = Vector2.Distance(new Vector2(a.Transform.position.x, a.Transform.position.z), new Vector2(a.ShelterPosition.x, a.ShelterPosition.z));
                moveSpeed = d > 2.2f ? 5.2f : 0f;
                animIdx = d > 2.2f ? 2 : 0;
            }
            else if (a.State == WildlifeBehaviorState.Return)
            {
                a.TargetPos = a.HomePosition;
                float d = Vector2.Distance(new Vector2(a.Transform.position.x, a.Transform.position.z), new Vector2(a.HomePosition.x, a.HomePosition.z));
                if (d < 2.8f) a.State = WildlifeBehaviorState.Roam;
                moveSpeed = 3.2f;
                animIdx = 2;
            }
            else if (a.State == WildlifeBehaviorState.Rest)
            {
                moveSpeed = 0f;
                animIdx = 1; // Grazing/Resting low head
            }
            else // Roam / Idle cycle
            {
                float d = Vector2.Distance(new Vector2(a.Transform.position.x, a.Transform.position.z), new Vector2(a.TargetPos.x, a.TargetPos.z));
                if (d < 1.8f && a.StateTimer <= 0f)
                {
                    float ang = Mathf.Sin(Time.time * 0.7f + a.Phase * 3.1f) * Mathf.PI;
                    a.TargetPos = a.HomePosition + new Vector3(Mathf.Cos(ang) * a.RoamRadius, 0f, Mathf.Sin(ang) * a.RoamRadius);
                    a.StateTimer = 5f + (a.Phase % 4f);
                }
                if (d > 1.8f)
                {
                    moveSpeed = 2.6f;
                    animIdx = 2;
                }
                else
                {
                    moveSpeed = 0f;
                    animIdx = 1;
                }
            }

            if (moveSpeed > 0.05f && dt > 0f)
            {
                Vector3 delta = a.TargetPos - a.Transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.04f)
                {
                    Vector3 step = delta.normalized * Mathf.Min(delta.magnitude, moveSpeed * dt);
                    Vector3 nextPos = a.Transform.position + step;
                    nextPos.y = WorldTopology.SampleHeight(nextPos.x, nextPos.z);
                    a.Transform.position = nextPos;
                    Vector3 slopeN = SampleGroundNormal(nextPos.x, nextPos.z);
                    Vector3 fwdFlat = delta.normalized;
                    Vector3 upRef = Vector3.Slerp(Vector3.up, slopeN, 0.55f);
                    Quaternion targetRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwdFlat, upRef).normalized, upRef);
                    a.Transform.rotation = Quaternion.Slerp(a.Transform.rotation, targetRot, Time.deltaTime * 4.2f);
                }
            }
            else
            {
                var pos = a.Transform.position;
                pos.y = WorldTopology.SampleHeight(pos.x, pos.z);
                a.Transform.position = pos;
            }

            if (a.Animator != null && a.Animator.runtimeAnimatorController != null)
            {
                a.Animator.SetInteger(AnimStateHash, animIdx);
            }
        }

        private void HandleWildlifeTrigger(string signal)
        {
            if (signal == "flee_rockfall") { TriggerAlert(new Vector3(-65f, 40f, 155f), 11f); }
            else if (signal == "flee_tree") { TriggerAlert(new Vector3(-68f, 15f, -32f), 9f); }
            else if (signal == "flee_fireworks") { TriggerAlert(new Vector3(WorldTopology.CelebrationCenter.x, 22f, WorldTopology.CelebrationCenter.y), 12f); }
            else if (signal == "startle" || signal == "flee") { TriggerAlert(Vector3.zero, 9f); }
            else if (signal == "seek_shelter") { _manualDirective = WildlifeBehaviorState.SeekShelter; _directiveTimer = 14f; }
            else if (signal == "return" || signal == "roam") { _alertDangerTimer = 0f; _directiveTimer = 0f; }
        }

        public void TriggerAlert(Vector3 origin, float seconds)
        {
            _dangerOrigin = origin;
            _alertDangerTimer = Mathf.Max(_alertDangerTimer, seconds);
        }

        public void ResetWildlife()
        {
            _alertDangerTimer = 0f;
            _directiveTimer = 0f;
            for (int i = 0; i < agents.Count; i++)
            {
                var a = agents[i];
                a.State = a.Kind == WildlifeKind.Bird ? WildlifeBehaviorState.Fly :
                          a.Kind == WildlifeKind.Fish ? WildlifeBehaviorState.Swim : WildlifeBehaviorState.Roam;
                if (a.Transform != null)
                {
                    a.Transform.position = a.HomePosition;
                    a.TargetPos = a.HomePosition;
                }
            }
        }

        private static Vector3 SampleGroundNormal(float x, float z)
        {
            float hL = WorldTopology.SampleHeight(x - 0.8f, z);
            float hR = WorldTopology.SampleHeight(x + 0.8f, z);
            float hD = WorldTopology.SampleHeight(x, z - 0.8f);
            float hU = WorldTopology.SampleHeight(x, z + 0.8f);
            return new Vector3(hL - hR, 1.6f, hD - hU).normalized;
        }

        private static void UpdateFireflies(ParticleSystem ps, bool active)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = active ? 22f : 0f;
        }
    }
}
