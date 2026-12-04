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
        }

        private void Start()
        {
            for (int i = 0; i < agents.Count; i++)
            {
                agents[i].TargetPos = agents[i].HomePosition;
                agents[i].StateTimer = (i * 1.7f) % 5f;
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
