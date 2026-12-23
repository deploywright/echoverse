using System;
using System.Collections.Generic;
using Echoverse.Exploration;
using Echoverse.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.World
{
    public sealed partial class VillageMarket
    {
        static readonly string[] ResidentDisplayNames =
        {
            "Thomas Miller", "Jakob Klein", "Martha Brenner",
            "Clara Vogt", "Martin Keller", "Lukas Weber",
            "Hannah Lindner", "Felix Gruber", "Greta Hofer",
            "Heinrich Roth", "Otto Wagner", "Elsa Schwarz",
        };

        static readonly (string name, Vector2 center)[] SettlementAnchors =
        {
            ("Bell Square", new Vector2(96f, -76f)),
            ("Orchard End", new Vector2(109f, -124f)),
            ("Mill Hill", new Vector2(-122f, -159f)),
        };

        Vector3 _lastSpatialPlayerPos;
        bool _hasSpatialPlayerPos;
        Vector3 _lastSpatialVelocity;

        internal string ResidentDisplayName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            int idx = System.Array.IndexOf(Ids, id);
            if (idx >= 0 && idx < ResidentDisplayNames.Length)
                return ResidentDisplayNames[idx];
            return id.Replace('_', ' ');
        }

        internal string ResidentSettlement(string id) => Lookup(id)?.settlement;

        internal Vector3 PlayerReferencePosition()
        {
            if (explorer) return explorer.transform.position;
            var cam = Camera.main;
            return cam ? cam.transform.position : Vector3.zero;
        }

        internal float DistanceToPlayer(string id)
        {
            var p = Lookup(id);
            if (p == null || !p.body) return float.PositiveInfinity;
            if (!explorer && !Camera.main) return float.PositiveInfinity;
            return Vector3.Distance(PlayerReferencePosition(), p.body.position);
        }

        bool HasClearLineOfSightToResident(Vector3 fromPos, Resident p)
        {
            Vector3 targetEye = p.head ? p.head.position : p.body.position + Vector3.up * 1.55f;
            if (!Physics.Linecast(fromPos, targetEye, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return true;
            if (explorer && hit.transform.IsChildOf(explorer.transform))
                return true;
            return hit.transform.IsChildOf(p.body);
        }

        internal bool TryFindFocusedResident(
            float maxDistance,
            float minFacingDot,
            out string npcId,
            out string npcName,
            out float distance,
            out float facingDot)
        {
            npcId = null;
            npcName = null;
            distance = -1f;
            facingDot = 0f;

            var cam = Camera.main;
            if (!cam && !explorer) return false;

            Vector3 origin = explorer ? explorer.transform.position : cam.transform.position;
            Vector3 eyeOrigin = explorer ? explorer.transform.position + Vector3.up * 1.55f : cam.transform.position;
            Vector3 lookFwd = cam ? cam.transform.forward : explorer.transform.forward;
            Vector3 flatFwd = Vector3.ProjectOnPlane(lookFwd, Vector3.up);
            if (flatFwd.sqrMagnitude > 0.0001f) flatFwd.Normalize();
            else flatFwd = Vector3.forward;

            float bestScore = float.NegativeInfinity;
            int count = Mathf.Min(people.Count, Ids.Length);
            for (int i = 0; i < count; i++)
            {
                var p = people[i];
                if (p == null || !p.body || !p.body.gameObject.activeInHierarchy) continue;

                Vector3 toBody = p.body.position - origin;
                float dist = toBody.magnitude;
                if (dist > maxDistance || dist < 0.05f) continue;

                Vector3 flatTo = Vector3.ProjectOnPlane(toBody, Vector3.up);
                float flatDot = flatTo.sqrMagnitude > 0.0001f ? Vector3.Dot(flatFwd, flatTo.normalized) : 1f;

                Vector3 targetEye = p.head ? p.head.position : p.body.position + Vector3.up * 1.55f;
                Vector3 toEye = targetEye - eyeOrigin;
                float viewDot = toEye.sqrMagnitude > 0.0001f ? Vector3.Dot(lookFwd.normalized, toEye.normalized) : 1f;

                float dot = Mathf.Max(flatDot, viewDot);
                if (dot < minFacingDot) continue;
                if (!HasClearLineOfSightToResident(eyeOrigin, p)) continue;

                float score = dot * 2.0f - (dist / Mathf.Max(0.1f, maxDistance));
                if (score > bestScore)
                {
                    bestScore = score;
                    npcId = Ids[i];
                    npcName = ResidentDisplayName(npcId);
                    distance = dist;
                    facingDot = dot;
                }
            }

            return npcId != null;
        }

        internal List<string> FindOverhearingResidents(string targetNpcId, float radius = 5.0f)
        {
            var result = new List<string>();
            Vector3 center = PlayerReferencePosition();
            if (!explorer && !Camera.main)
            {
                var target = Lookup(targetNpcId);
                if (target == null || !target.body) return result;
                center = target.body.position;
            }
            float maxSq = radius * radius;
            int count = Mathf.Min(people.Count, Ids.Length);
            for (int i = 0; i < count; i++)
            {
                string id = Ids[i];
                if (id == targetNpcId) continue;
                var p = people[i];
                if (p == null || !p.body || !p.body.gameObject.activeInHierarchy) continue;
                if ((p.body.position - center).sqrMagnitude <= maxSq)
                    result.Add(id);
            }
            return result;
        }

        internal void FacePlayer(string id, float holdSec = 15f)
        {
            var p = Lookup(id);
            if (p == null || !p.body) return;
            if (p.partner != null)
            {
                p.partner.partner = null;
                p.partner = null;
            }
            p.talkingTo = null;
            Vector3 toward = Vector3.ProjectOnPlane(PlayerReferencePosition() - p.body.position, Vector3.up);
            if (toward.sqrMagnitude > 0.0025f) p.facing = toward.normalized;
            p.order = new ValleyOrder
            {
                npc_id = id,
                action = "wait",
                target_location = "stay",
                speed_mode = "idle",
                gesture = "none",
                duration_sec = holdSec,
            };
            p.remaining = holdSec;
            p.orderTime = 0f;
            p.destination = p.body.position;
        }

        internal void KeepFacingPlayer(string id)
        {
            var p = Lookup(id);
            if (p == null || !p.body) return;
            if (p.order != null && p.order.action != "wait") return;
            Vector3 toward = Vector3.ProjectOnPlane(PlayerReferencePosition() - p.body.position, Vector3.up);
            if (toward.sqrMagnitude > 0.0025f) p.facing = toward.normalized;
        }

        internal void ApplyPlayerReplyGesture(string id, string gesture, float holdSec = 12f)
        {
            var p = Lookup(id);
            if (p == null || !p.body) return;
            Vector3 toward = Vector3.ProjectOnPlane(PlayerReferencePosition() - p.body.position, Vector3.up);
            if (toward.sqrMagnitude > 0.0025f) p.facing = toward.normalized;
            p.order = new ValleyOrder
            {
                npc_id = id,
                action = "wait",
                target_location = "stay",
                speed_mode = "idle",
                gesture = string.IsNullOrEmpty(gesture) ? "none" : gesture,
                duration_sec = holdSec,
            };
            p.remaining = holdSec;
            p.orderTime = 0f;
            p.destination = p.body.position;
        }

        internal bool DirectTowardsPlayer(string id, string gesture, float durationSec = 10f)
        {
            var p = Lookup(id);
            if (p == null || !p.body) return false;

            Vector3 playerPos = PlayerReferencePosition();
            Vector3 fromPlayer = p.body.position - playerPos;
            fromPlayer.y = 0f;
            if (fromPlayer.sqrMagnitude < 0.01f) fromPlayer = -transform.forward;
            else fromPlayer.Normalize();

            Vector3 standSpot = playerPos + fromPlayer * 2.2f;
            Vector3 fromStall = standSpot - p.stall;
            fromStall.y = 0f;
            if (fromStall.magnitude > 24f)
                standSpot = p.stall + fromStall.normalized * 24f;

            if (WorldTopology.IsInRiverOrLakeWater(standSpot.x, standSpot.z, out _))
                standSpot = p.body.position;

            var order = new ValleyOrder
            {
                npc_id = id,
                action = "inspect",
                target_location = "stay",
                speed_mode = "walk",
                gesture = string.IsNullOrEmpty(gesture) ? "none" : gesture,
                duration_sec = durationSec,
            };
            if (!Direct(order)) return false;
            p.destination = Ground(standSpot.x, standSpot.z);
            return true;
        }

        internal void ReleasePlayerFocus(string id)
        {
            var p = Lookup(id);
            if (p != null && p.order != null && p.order.action == "wait" && string.IsNullOrEmpty(p.order.look_at_npc_id))
            {
                p.order = null;
                p.remaining = 0f;
            }
        }

        internal void ComputePlayerSpatial(
            float dt,
            out string currentSettlement,
            out string approachingSettlement,
            List<string> nearbyNpcIds,
            out float[] posArray,
            out float[] fwdArray)
        {
            Vector3 pos = PlayerReferencePosition();
            if (_hasSpatialPlayerPos && dt > 0.0001f)
            {
                Vector3 instVel = (pos - _lastSpatialPlayerPos) / dt;
                instVel.y = 0f;
                _lastSpatialVelocity = Vector3.Lerp(_lastSpatialVelocity, instVel, 1f - Mathf.Exp(-6f * dt));
            }
            else
            {
                _lastSpatialVelocity = Vector3.zero;
            }
            _lastSpatialPlayerPos = pos;
            _hasSpatialPlayerPos = true;

            float speed = _lastSpatialVelocity.magnitude;
            var cam = Camera.main;
            Vector3 fallbackFwd = cam ? cam.transform.forward : (explorer ? explorer.transform.forward : Vector3.forward);
            Vector3 headingXZ = speed >= 1.0f ? _lastSpatialVelocity.normalized : Vector3.ProjectOnPlane(fallbackFwd, Vector3.up);
            if (headingXZ.sqrMagnitude > 0.0001f) headingXZ.Normalize();
            else headingXZ = Vector3.forward;

            Vector2 posXZ = new Vector2(pos.x, pos.z);
            currentSettlement = null;
            float bestCurrentDist = 42f;
            foreach (var anchor in SettlementAnchors)
            {
                float d = Vector2.Distance(posXZ, anchor.center);
                if (d <= bestCurrentDist)
                {
                    bestCurrentDist = d;
                    currentSettlement = anchor.name;
                }
            }

            approachingSettlement = null;
            float minDot = speed >= 1.2f ? 0.55f : 0.78f;
            float maxApproachDist = speed >= 1.2f ? 240f : 110f;
            float bestApproachScore = float.NegativeInfinity;
            Vector2 h2 = new Vector2(headingXZ.x, headingXZ.z);
            foreach (var anchor in SettlementAnchors)
            {
                if (anchor.name == currentSettlement) continue;
                Vector2 to = anchor.center - posXZ;
                float d = to.magnitude;
                if (d > maxApproachDist || d < 1f) continue;
                float dot = Vector2.Dot(to / d, h2);
                if (dot < minDot) continue;
                float score = dot - d * 0.002f;
                if (score > bestApproachScore)
                {
                    bestApproachScore = score;
                    approachingSettlement = anchor.name;
                }
            }

            nearbyNpcIds.Clear();
            float nearSq = 22f * 22f;
            int count = Mathf.Min(people.Count, Ids.Length);
            for (int i = 0; i < count; i++)
            {
                var p = people[i];
                if (p == null || !p.body || !p.body.gameObject.activeInHierarchy) continue;
                if ((p.body.position - pos).sqrMagnitude <= nearSq)
                    nearbyNpcIds.Add(Ids[i]);
            }

            posArray = new[]
            {
                Mathf.Round(pos.x * 10f) / 10f,
                Mathf.Round(pos.y * 10f) / 10f,
                Mathf.Round(pos.z * 10f) / 10f,
            };
            fwdArray = new[]
            {
                Mathf.Round(headingXZ.x * 100f) / 100f,
                0f,
                Mathf.Round(headingXZ.z * 100f) / 100f,
            };
        }
    }

    public sealed partial class ValleyAI
    {
        const float FocusMaxDistance = 7.0f;
        const float FocusMinDot = 0.42f;
        const float StickyTimeoutSec = 15.0f;
        const float StickyBreakDistance = 9.5f;
        const float OverhearRadius = 5.0f;
        const float VoiceContextInterval = 0.25f;
        const float SpatialInterval = 0.75f;

        public string FocusedNpcId { get; private set; }
        public string FocusedNpcName { get; private set; }
        public float FocusedNpcDistance { get; private set; } = -1f;
        public float FocusedNpcDot { get; private set; }
        public string LockedNpcId { get; private set; }
        public string ActivePlayerNpcId { get; private set; }
        public string LastPlayerReplyNpcId { get; private set; }
        public string LastPlayerReplyText { get; private set; }
        public string CurrentSettlement { get; private set; }
        public string ApproachingSettlement { get; private set; }
        public event Action<JObject> OnPlayerReply;

        float _activePlayerNpcUntil;
        float _otherNpcFocusTimer;
        float _playerReplyUntil;
        float _nextVoiceCtxTime;
        float _nextSpatialTime;
        string _playerConvId;
        string _lastSentCtxKey;
        string _lastSentSpatialKey;
        string _lastSettlement;
        string _lastApproaching;
        readonly List<string> _nearbyNpcBuffer = new();
        GUIStyle _voiceBadgeStyle;
        GUIStyle _voicePillStyle;
        GUIStyle _voiceReplyHeaderStyle;

        bool VoiceRoutingUiVisible =>
            Listening ||
            !string.IsNullOrEmpty(LockedNpcId) ||
            !string.IsNullOrEmpty(ActivePlayerNpcId) ||
            !string.IsNullOrEmpty(FocusedNpcId) ||
            (!string.IsNullOrEmpty(LastPlayerReplyNpcId) && Time.time < _playerReplyUntil);

        void UpdateVoiceRouting(WorldSimulationCore core)
        {
            if (!market) return;

            if (market.TryFindFocusedResident(
                FocusMaxDistance, FocusMinDot,
                out string fId, out string fName, out float fDist, out float fDot))
            {
                FocusedNpcId = fId;
                FocusedNpcName = fName;
                FocusedNpcDistance = fDist;
                FocusedNpcDot = fDot;
            }
            else
            {
                FocusedNpcId = null;
                FocusedNpcName = null;
                FocusedNpcDistance = -1f;
                FocusedNpcDot = 0f;
            }

            bool uiBlocking =
                (ValleyStudioUI.Instance != null && ValleyStudioUI.Instance.IsAnyPanelOpen) ||
                (ExperienceModeManager.Instance != null && ExperienceModeManager.Instance.IsUiBlockingGameplayInput);

            if (!uiBlocking && Keyboard.current?.tKey.wasPressedThisFrame == true)
            {
                if (!string.IsNullOrEmpty(LockedNpcId))
                {
                    if (!string.IsNullOrEmpty(FocusedNpcId) && FocusedNpcId != LockedNpcId)
                    {
                        string oldLocked = LockedNpcId;
                        market.ReleasePlayerFocus(oldLocked);
                        if (ActivePlayerNpcId == oldLocked)
                            EndPlayerConversation(keepLock: false);
                        LockedNpcId = FocusedNpcId;
                        market.FacePlayer(LockedNpcId, StickyTimeoutSec);
                    }
                    else
                    {
                        string oldLocked = LockedNpcId;
                        LockedNpcId = null;
                        if (ActivePlayerNpcId != oldLocked)
                            market.ReleasePlayerFocus(oldLocked);
                    }
                }
                else if (!string.IsNullOrEmpty(FocusedNpcId))
                {
                    LockedNpcId = FocusedNpcId;
                    market.FacePlayer(LockedNpcId, StickyTimeoutSec);
                }
                _lastSentCtxKey = null;
            }

            if (!string.IsNullOrEmpty(LockedNpcId) && market.DistanceToPlayer(LockedNpcId) > StickyBreakDistance)
            {
                string oldLocked = LockedNpcId;
                if (ActivePlayerNpcId == oldLocked)
                    EndPlayerConversation(keepLock: false);
                else
                {
                    market.ReleasePlayerFocus(oldLocked);
                    LockedNpcId = null;
                }
                _lastSentCtxKey = null;
            }

            if (!string.IsNullOrEmpty(ActivePlayerNpcId))
            {
                bool switchingToOther =
                    !string.IsNullOrEmpty(FocusedNpcId) &&
                    FocusedNpcId != ActivePlayerNpcId &&
                    FocusedNpcDistance < 5.5f &&
                    FocusedNpcDot > 0.72f;
                _otherNpcFocusTimer = switchingToOther ? _otherNpcFocusTimer + Time.unscaledDeltaTime : 0f;

                bool tooFar = market.DistanceToPlayer(ActivePlayerNpcId) > StickyBreakDistance;
                bool unlocked = LockedNpcId != ActivePlayerNpcId;
                bool timedOut = unlocked && Time.time >= _activePlayerNpcUntil;
                bool lookedAwayAtOther = unlocked && _otherNpcFocusTimer >= 0.45f;
                if (tooFar || timedOut || lookedAwayAtOther)
                    EndPlayerConversation(keepLock: false);
            }
            else
            {
                _otherNpcFocusTimer = 0f;
            }

            string orientId = !string.IsNullOrEmpty(LockedNpcId) ? LockedNpcId : ActivePlayerNpcId;
            if (!string.IsNullOrEmpty(orientId))
                market.KeepFacingPlayer(orientId);

            string weather = core != null ? core.ActiveWeatherPreset.ToString() : "Clear";
            string ctxKey = $"{FocusedNpcId}|{LockedNpcId}|{ActivePlayerNpcId}|{weather}";
            if (AudioOnline && (ctxKey != _lastSentCtxKey || Time.unscaledTime >= _nextVoiceCtxTime))
            {
                _lastSentCtxKey = ctxKey;
                _nextVoiceCtxTime = Time.unscaledTime + VoiceContextInterval;
                audio.Post(new
                {
                    type = "set_voice_context",
                    payload = new
                    {
                        focused_npc_id = FocusedNpcId,
                        focused_npc_name = FocusedNpcName,
                        focused_npc_distance = FocusedNpcDistance >= 0f ? (object)(Mathf.Round(FocusedNpcDistance * 10f) / 10f) : null,
                        facing_dot = FocusedNpcId != null ? (object)(Mathf.Round(FocusedNpcDot * 100f) / 100f) : null,
                        active_conversation_npc_id = ActivePlayerNpcId,
                        locked_npc_id = LockedNpcId,
                        weather,
                    }
                });
            }

            market.ComputePlayerSpatial(
                Time.unscaledDeltaTime,
                out string curSt,
                out string apprSt,
                _nearbyNpcBuffer,
                out float[] posArray,
                out float[] fwdArray);
            CurrentSettlement = curSt;
            ApproachingSettlement = apprSt;

            if (!string.IsNullOrEmpty(_lastSettlement) && curSt != _lastSettlement)
            {
                ValleyAcoustics.Instance?.PruneSettlementSpeech(_lastSettlement);
                ValleyAcoustics.Instance?.PruneDistantSpeech(18f);
            }
            else if (!string.IsNullOrEmpty(apprSt) && apprSt != _lastApproaching)
            {
                ValleyAcoustics.Instance?.PruneDistantSpeech(18f);
            }
            _lastSettlement = curSt;
            _lastApproaching = apprSt;

            string spatialKey = $"{curSt}|{apprSt}|{FocusedNpcId}|{_nearbyNpcBuffer.Count}";
            if (ResidentsOnline && (spatialKey != _lastSentSpatialKey || Time.unscaledTime >= _nextSpatialTime))
            {
                _lastSentSpatialKey = spatialKey;
                _nextSpatialTime = Time.unscaledTime + SpatialInterval;
                villagers.Post(new
                {
                    type = "player_spatial",
                    payload = new
                    {
                        current_settlement = curSt,
                        approaching_settlement = apprSt,
                        nearby_npc_ids = _nearbyNpcBuffer,
                        focused_npc_id = FocusedNpcId,
                        position = posArray,
                        forward = fwdArray,
                    }
                });
            }
        }

        public void EndPlayerConversation(bool keepLock = false)
        {
            if (!string.IsNullOrEmpty(ActivePlayerNpcId))
            {
                string endingId = ActivePlayerNpcId;
                if (ResidentsOnline)
                    villagers.Post(new { type = "player_end_conversation", npc_id = endingId });
                if (!keepLock || LockedNpcId != endingId)
                    market?.ReleasePlayerFocus(endingId);
            }
            ActivePlayerNpcId = null;
            _activePlayerNpcUntil = 0f;
            _playerConvId = null;
            _otherNpcFocusTimer = 0f;

            if (!keepLock && !string.IsNullOrEmpty(LockedNpcId))
            {
                market?.ReleasePlayerFocus(LockedNpcId);
                LockedNpcId = null;
            }
            _lastSentCtxKey = null;
        }

        void HandleNpcRoutedSpeech(JObject msg, WorldSimulationCore core)
        {
            if (!market || core == null) return;
            string targetId = (string)msg["target_npc_id"] ?? LockedNpcId ?? ActivePlayerNpcId ?? FocusedNpcId;
            string transcript = ((string)msg["transcript"] ?? "").Trim();
            if (string.IsNullOrEmpty(targetId) || string.IsNullOrEmpty(transcript)) return;

            if (!string.IsNullOrEmpty(ActivePlayerNpcId) && ActivePlayerNpcId != targetId)
            {
                if (ResidentsOnline)
                    villagers.Post(new { type = "player_end_conversation", npc_id = ActivePlayerNpcId });
                market.ReleasePlayerFocus(ActivePlayerNpcId);
                _playerConvId = null;
            }

            InterruptNpcChats(targetId);
            ValleyAcoustics.Instance?.InterruptBackgroundSpeech();
            market.FacePlayer(targetId, StickyTimeoutSec);

            ActivePlayerNpcId = targetId;
            _activePlayerNpcUntil = Time.time + StickyTimeoutSec;
            _otherNpcFocusTimer = 0f;
            _playerConvId ??= "player_" + Guid.NewGuid().ToString("N").Substring(0, 8);

            if (ResidentsOnline)
            {
                villagers.Post(new
                {
                    type = "player_speak",
                    payload = new
                    {
                        npc_id = targetId,
                        transcript,
                        conversation_id = _playerConvId,
                        weather = core.ActiveWeatherPreset.ToString(),
                        hour = core.TimeOfDayHours,
                        season = core.Season.ToString(),
                        mood_score = mood,
                        perception = market.BuildPerception(targetId),
                        overhearing_npc_ids = market.FindOverhearingResidents(targetId, OverhearRadius),
                    }
                });
            }

            LastActionSummary = "Voice -> " + market.ResidentDisplayName(targetId);
            _lastSentCtxKey = null;
        }

        void HandlePlayerReply(JObject msg)
        {
            string npcId = (string)msg["npc_id"];
            string say = (string)msg["say"] ?? "";
            string emotion = (string)msg["emotion"] ?? "calm";
            string gesture = (string)msg["gesture"] ?? "none";
            string action = (string)msg["action"] ?? "none";
            string targetLoc = (string)msg["target_location"] ?? "stay";

            LastLine = msg;
            Lines++;
            if (msg.Value<bool>("used_fallback")) Fallbacks++;

            LastPlayerReplyNpcId = npcId;
            LastPlayerReplyText = say;
            _playerReplyUntil = Time.time + Mathf.Clamp(2.2f + say.Length * 0.055f, 4f, 9f);
            if (!string.IsNullOrEmpty(npcId) && ActivePlayerNpcId == npcId)
                _activePlayerNpcUntil = Time.time + StickyTimeoutSec;

            if (!string.IsNullOrWhiteSpace(say) && !string.IsNullOrEmpty(npcId))
                ValleyAcoustics.Instance?.EnqueuePlayerReply(npcId, say, emotion);

            if (market && !string.IsNullOrEmpty(npcId))
            {
                switch (action)
                {
                    case "leave":
                        EndPlayerConversation(keepLock: false);
                        market.Direct(new ValleyOrder
                        {
                            npc_id = npcId,
                            action = "leave",
                            target_location = targetLoc,
                            speed_mode = "walk",
                            gesture = gesture,
                            duration_sec = 14f,
                        });
                        break;
                    case "follow_player":
                        market.DirectTowardsPlayer(npcId, gesture, 12f);
                        break;
                    case "point":
                        market.Direct(new ValleyOrder
                        {
                            npc_id = npcId,
                            action = "survey",
                            target_location = "stay",
                            speed_mode = "idle",
                            gesture = "point",
                            duration_sec = 8f,
                        });
                        break;
                    case "wave":
                        market.Direct(new ValleyOrder
                        {
                            npc_id = npcId,
                            action = "wave",
                            target_location = "stay",
                            speed_mode = "idle",
                            gesture = "wave",
                            duration_sec = 6f,
                        });
                        break;
                    case "shelter":
                        market.Direct(new ValleyOrder
                        {
                            npc_id = npcId,
                            action = "shelter",
                            target_location = "awning",
                            speed_mode = "walk",
                            gesture = gesture,
                            duration_sec = 16f,
                        });
                        break;
                    case "work":
                        market.Direct(new ValleyOrder
                        {
                            npc_id = npcId,
                            action = "work",
                            target_location = targetLoc != "stay" ? targetLoc : "stall",
                            speed_mode = "walk",
                            gesture = gesture,
                            duration_sec = 14f,
                        });
                        break;
                    case "stroll":
                        market.Direct(new ValleyOrder
                        {
                            npc_id = npcId,
                            action = "stroll",
                            target_location = targetLoc,
                            speed_mode = "walk",
                            gesture = gesture,
                            duration_sec = 16f,
                        });
                        break;
                    case "trade":
                    case "help":
                    case "share_food":
                    case "inspect":
                        market.Direct(new ValleyOrder
                        {
                            npc_id = npcId,
                            action = action,
                            target_location = targetLoc,
                            speed_mode = "idle",
                            gesture = gesture,
                            duration_sec = 10f,
                        });
                        break;
                    default:
                        if (!string.IsNullOrEmpty(gesture) && gesture != "none")
                            market.ApplyPlayerReplyGesture(npcId, gesture, 12f);
                        break;
                }
            }

            OnPlayerReply?.Invoke(msg);
            OnLine?.Invoke(msg);
        }

        void DrawVoiceRoutingUI(Camera cam)
        {
            if (!market || HideAllWorldUI) return;

            _voiceBadgeStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                richText = false,
                fontStyle = FontStyle.Bold,
                fontSize = 11,
                normal = { textColor = Color.white },
            };
            _voicePillStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                richText = false,
                fontStyle = FontStyle.Bold,
                fontSize = 11,
                normal = { textColor = new Color(.98f, .94f, .82f) },
            };
            _voiceReplyHeaderStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                richText = false,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(.48f, .92f, .88f) },
            };
            _voiceReplyHeaderStyle.fontSize = Mathf.Clamp(Screen.height / 76, 10, 15);

            // 1. Direct player reply bubble above the speaking NPC
            if (cam && !string.IsNullOrEmpty(LastPlayerReplyNpcId) && !string.IsNullOrEmpty(LastPlayerReplyText) && Time.time < _playerReplyUntil)
            {
                Vector3 anchor = market.Crown(LastPlayerReplyNpcId);
                Vector3 screen = cam.WorldToScreenPoint(anchor);
                float dist = Vector3.Distance(cam.transform.position, anchor);
                if (screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && dist <= 26f &&
                    !Physics.Linecast(cam.transform.position, anchor, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    float width = Mathf.Min(Screen.width * 0.52f, caption.fontSize * 18f);
                    var content = new GUIContent(LastPlayerReplyText);
                    float headerH = _voiceReplyHeaderStyle.fontSize + 6f;
                    float height = caption.CalcHeight(content, width - 24f) + 14f + headerH;
                    var rect = new Rect(
                        Mathf.Clamp(screen.x - width * 0.5f, 6f, Screen.width - width - 6f),
                        Screen.height - screen.y - height,
                        width,
                        height);
                    for (int k = 0; k < 4; k++)
                    {
                        bool hit = false;
                        foreach (var other in _drawnBubbles)
                            if (rect.Overlaps(other)) { rect.y = other.y - height - 6f; hit = true; }
                        if (!hit) break;
                    }
                    if (rect.y >= 0f && rect.yMax <= Screen.height)
                    {
                        _drawnBubbles.Add(rect);
                        float alpha = Mathf.Clamp01((26f - dist) / 6f);
                        GUI.color = new Color(.04f, .09f, .11f, .94f * alpha);
                        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, GUI.color, 0f, 10f);
                        GUI.color = new Color(.28f, .86f, .82f, alpha);
                        GUI.DrawTexture(new Rect(screen.x - 10f, rect.yMax - 2f, 20f, 3f), Texture2D.whiteTexture);
                        GUI.color = new Color(.48f, .92f, .88f, alpha);
                        GUI.Label(new Rect(rect.x + 8f, rect.y + 3f, rect.width - 16f, headerH),
                            market.ResidentDisplayName(LastPlayerReplyNpcId).ToUpperInvariant() + " · TO YOU",
                            _voiceReplyHeaderStyle);
                        GUI.color = new Color(1f, .99f, .95f, alpha);
                        GUI.Label(new Rect(rect.x + 12f, rect.y + headerH, rect.width - 24f, height - headerH), content, caption);
                    }
                }
            }

            // 2. Subtle overhead focus / listening / lock badge
            string badgeId = !string.IsNullOrEmpty(LockedNpcId)
                ? LockedNpcId
                : (!string.IsNullOrEmpty(ActivePlayerNpcId) ? ActivePlayerNpcId : FocusedNpcId);
            if (cam && !string.IsNullOrEmpty(badgeId))
            {
                Vector3 spot = market.Crown(badgeId) + Vector3.up * 0.14f;
                Vector3 screen = cam.WorldToScreenPoint(spot);
                float dist = Vector3.Distance(cam.transform.position, spot);
                if (screen.z > 0f && screen.x >= 0f && screen.x <= Screen.width && dist <= 10.5f &&
                    !Physics.Linecast(cam.transform.position, spot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    bool locked = LockedNpcId == badgeId;
                    bool active = ActivePlayerNpcId == badgeId;
                    string npcName = market.ResidentDisplayName(badgeId);
                    string badgeText = locked
                        ? npcName + " · LOCKED [T]"
                        : (active ? npcName + " · LISTENING" : npcName + " · [T] Lock");
                    float bw = Mathf.Max(148f, badgeText.Length * 6.8f + 18f);
                    float bh = 22f;
                    var brect = new Rect(
                        Mathf.Clamp(screen.x - bw * 0.5f, 6f, Screen.width - bw - 6f),
                        Screen.height - screen.y - bh - 4f,
                        bw,
                        bh);
                    for (int k = 0; k < 4; k++)
                    {
                        bool hit = false;
                        foreach (var other in _drawnBubbles)
                            if (brect.Overlaps(other)) { brect.y = other.y - bh - 6f; hit = true; }
                        if (!hit) break;
                    }
                    if (brect.y >= 0f && brect.yMax <= Screen.height)
                    {
                        _drawnBubbles.Add(brect);
                        GUI.color = new Color(.045f, .075f, .095f, .86f);
                        GUI.DrawTexture(brect, Texture2D.whiteTexture);
                        GUI.color = locked
                            ? new Color(.99f, .76f, .28f, .95f)
                            : (active ? new Color(.22f, .88f, .82f, .95f) : new Color(.72f, .84f, .92f, .85f));
                        GUI.DrawTexture(new Rect(brect.x, brect.y, 3f, brect.height), Texture2D.whiteTexture);
                        GUI.color = Color.white;
                        GUI.Label(new Rect(brect.x + 7f, brect.y, brect.width - 10f, brect.height), badgeText, _voiceBadgeStyle);
                    }
                }
            }

            // 3. Compact bottom-left HUD route pill (zero overlap with ValleyStudioUI bottom-right or LittleListener)
            if (Listening || !string.IsNullOrEmpty(LockedNpcId) || !string.IsNullOrEmpty(ActivePlayerNpcId) || !string.IsNullOrEmpty(FocusedNpcId))
            {
                string target = !string.IsNullOrEmpty(LockedNpcId)
                    ? LockedNpcId
                    : (!string.IsNullOrEmpty(ActivePlayerNpcId) ? ActivePlayerNpcId : FocusedNpcId);
                bool hasNpc = !string.IsNullOrEmpty(target);
                bool isLocked = hasNpc && LockedNpcId == target;
                string pillText = isLocked
                    ? "Voice → " + market.ResidentDisplayName(target) + " (LOCKED)  [T]"
                    : (hasNpc
                        ? "Voice → " + market.ResidentDisplayName(target) + "  [T] Lock"
                        : "Voice → Echo (World)");
                float pw = 285f;
                float ph = 24f;
                var prect = new Rect(14f, Screen.height - 38f, pw, ph);
                GUI.color = new Color(.045f, .07f, .09f, .82f);
                GUI.DrawTexture(prect, Texture2D.whiteTexture);
                GUI.color = isLocked
                    ? new Color(.99f, .76f, .28f, .95f)
                    : (hasNpc ? new Color(.22f, .88f, .82f, .95f) : new Color(.55f, .78f, .95f, .90f));
                GUI.DrawTexture(new Rect(prect.x, prect.y, 3f, prect.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(prect.x + 10f, prect.y + 1f, prect.width - 14f, prect.height - 2f), pillText, _voicePillStyle);
            }
        }
    }
}
