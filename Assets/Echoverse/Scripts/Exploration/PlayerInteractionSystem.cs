using System.Collections.Generic;
using Echoverse.Systems;
using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.Exploration
{
    public interface IContextInteractable
    {
        string InteractionId { get; }
        string GetPromptText(PlayerCharacterController player);
        bool CanInteract(PlayerCharacterController player);
        void Interact(PlayerCharacterController player);
        Vector3 InteractionOrigin { get; }
        float MaxInteractDistance { get; }
    }

    /// <summary>
    /// Detects the closest valid context-sensitive interactable (Horse, Lake/River Boats,
    /// Water Gate, Exposed/Sheltered Fires, Settlement Doors, Bell Tower) and dispatches [E] interactions.
    /// </summary>
    public sealed class PlayerInteractionSystem : MonoBehaviour
    {
        public static PlayerInteractionSystem Instance { get; private set; }
        public PlayerCharacterController player;

        public string ActivePrompt { get; private set; } = string.Empty;
        public string ActiveInteractableId { get; private set; } = string.Empty;
        public string LastInteractionFeedback { get; private set; } = string.Empty;

        private readonly List<IContextInteractable> _contextTargets = new List<IContextInteractable>();
        private IContextInteractable _bestTarget;
        private InteractableWorldObject _bestWorldObj;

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
            if (Instance == this) Instance = null;
        }

        public void Register(IContextInteractable interactable)
        {
            if (interactable != null && !_contextTargets.Contains(interactable))
                _contextTargets.Add(interactable);
        }

        public void Unregister(IContextInteractable interactable)
        {
            _contextTargets.Remove(interactable);
        }

        private void Update()
        {
            if (player == null) player = FindFirstObjectByType<PlayerCharacterController>();
            var mgr = ExperienceModeManager.Instance;
            if (player == null || (mgr != null && mgr.CurrentMode == ExperienceMode.WorldDirectorMode))
            {
                ActivePrompt = string.Empty;
                ActiveInteractableId = string.Empty;
                _bestTarget = null;
                _bestWorldObj = null;
                return;
            }

            EvaluateNearestInteractable();

            var kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame && (mgr == null || !mgr.IsUiBlockingGameplayInput))
            {
                TriggerActiveInteraction();
            }
        }

        public bool TriggerActiveInteraction()
        {
            EvaluateNearestInteractable();
            if (_bestTarget != null)
            {
                _bestTarget.Interact(player);
                LastInteractionFeedback = $"Interacted: {_bestTarget.InteractionId}";
                return true;
            }

            if (_bestWorldObj != null)
            {
                TriggerWorldObjectAction(_bestWorldObj);
                return true;
            }

            return false;
        }

        private void EvaluateNearestInteractable()
        {
            _bestTarget = null;
            _bestWorldObj = null;
            ActivePrompt = string.Empty;
            ActiveInteractableId = string.Empty;

            if (player == null) return;
            Vector3 p = player.transform.position;
            float bestDist = float.MaxValue;

            for (int i = 0; i < _contextTargets.Count; i++)
            {
                var t = _contextTargets[i];
                if (t == null || !t.CanInteract(player)) continue;
                float d = Vector3.Distance(p, t.InteractionOrigin);
                if (d <= t.MaxInteractDistance && d < bestDist)
                {
                    bestDist = d;
                    _bestTarget = t;
                }
            }

            if (_bestTarget != null)
            {
                ActivePrompt = _bestTarget.GetPromptText(player);
                ActiveInteractableId = _bestTarget.InteractionId;
                return;
            }

            // Fallback: check nearby InteractableWorldObject props (Water Gate, Campfire, Bell, Doors)
            if (!player.IsMounted && !player.IsBoating)
            {
                foreach (var wo in InteractableWorldObject.All)
                {
                    if (wo == null) continue;
                    string mapped = GetPromptForWorldObject(wo);
                    if (string.IsNullOrEmpty(mapped)) continue;
                    float d = Vector3.Distance(p, wo.transform.position);
                    if (d <= 5.2f && d < bestDist)
                    {
                        bestDist = d;
                        _bestWorldObj = wo;
                        ActivePrompt = mapped;
                        ActiveInteractableId = wo.ObjectId;
                    }
                }
            }
        }

        private static string GetPromptForWorldObject(InteractableWorldObject wo)
        {
            string id = (wo.ObjectId ?? string.Empty).ToLowerInvariant();
            if (id.Contains("water_gate") || id.Contains("sluice")) return "Press [E] to Toggle Water Gate";
            if (id.Contains("campfire") || id.Contains("hearth")) return "Press [E] to Toggle Fire";
            if (id.Contains("bell")) return "Press [E] to Ring Settlement Bell";
            if (id.Contains("door") || id.Contains("inn") || id.Contains("cottage") || id.Contains("blacksmith")) return "Press [E] to Open / Close Door";
            if (id.Contains("culvert") || id.Contains("drain")) return "Press [E] to Toggle Drainage Culvert";
            return string.Empty;
        }

        private void TriggerWorldObjectAction(InteractableWorldObject wo)
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null || wo == null) return;
            string id = (wo.ObjectId ?? string.Empty).ToLowerInvariant();
            hub.SelectObject(wo.ObjectId);

            if (id.Contains("water_gate") || id.Contains("sluice"))
            {
                float next = hub.Core.WaterGateOpening > 0.5f ? 0.1f : 1.0f;
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_water_gate", Value = next });
                LastInteractionFeedback = $"Water Gate set to {next:P0}";
            }
            else if (id.Contains("campfire"))
            {
                bool next = !hub.Core.ExposedCampfireLit;
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_exposed", Flag = next });
                LastInteractionFeedback = $"Exposed Campfire {(next ? "Lit" : "Extinguished")}";
            }
            else if (id.Contains("hearth"))
            {
                bool next = !hub.Core.ShelteredHearthLit;
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "fire.set_state", TargetId = "camp_sheltered", Flag = next });
                LastInteractionFeedback = $"Sheltered Hearth {(next ? "Lit" : "Extinguished")}";
            }
            else if (id.Contains("bell"))
            {
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "events.trigger", Option = "BellEvent", Flag = true, Value = 8f });
                LastInteractionFeedback = "Settlement Bell Rung";
            }
            else if (id.Contains("culvert") || id.Contains("drain"))
            {
                bool next = !hub.Core.DrainageObstructed;
                hub.ExecuteAction(new WorldActionRequest { CapabilityId = "hydrology.set_drainage_obstructed", Flag = next, Option = "Manual check" });
                LastInteractionFeedback = $"Culvert {(next ? "Obstructed" : "Cleared")}";
            }
            else
            {
                bool next = !hub.Core.DoorsOpen;
                hub.Core.SetDoorsOpen(next);
                LastInteractionFeedback = $"Settlement Doors {(next ? "Opened" : "Closed")}";
            }
        }
    }
}
