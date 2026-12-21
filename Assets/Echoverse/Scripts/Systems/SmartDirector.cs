using System;
using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Echoverse.Systems
{
    /// <summary>
    /// Phase 12 YouTube Filming Suite:
    ///   - Cinematic camera modes (Follow NPC, Orbit, Dolly, Over-Shoulder, Aerial, Smooth Damping)
    ///   - Smart Director [F12] that detects interesting emergent events and frames them smoothly
    ///   - Episode tag & shot metadata logging
    /// </summary>
    public sealed class SmartDirector : MonoBehaviour
    {
        public static SmartDirector Instance { get; private set; }
        public enum ShotMode { Off, FollowNpc, Orbit, Dolly, OverShoulder, Aerial }
        public ShotMode Mode { get; private set; } = ShotMode.Off;
        public bool AutoDirectEnabled { get; private set; }
        public string ActiveTargetNpcId { get; private set; } = "";
        public string EpisodeTag = "EP01";
        public string LastShotReason { get; private set; } = "Idle";

        VillageMarket _market;
        ValleyAI _ai;
        Vector3 _focusPos;
        float _orbitAngle;
        float _dollyPhase;
        float _shotTimer;
        Vector3 _camVel;
        readonly List<string> _shotLog = new();
        public IReadOnlyList<string> ShotLog => _shotLog;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Start()
        {
            _market = FindFirstObjectByType<VillageMarket>();
            _ai = FindFirstObjectByType<ValleyAI>();
        }

        public void FollowNpc(string npcId, ShotMode shot = ShotMode.FollowNpc)
        {
            ActiveTargetNpcId = npcId;
            Mode = shot;
            _shotTimer = 14f;
            LastShotReason = $"Manual {shot}: {npcId}";
            LogShot(npcId, shot.ToString(), LastShotReason, false);
        }

        public void FocusPoint(Vector3 pos)
        {
            _focusPos = pos;
            Mode = ShotMode.Orbit;
            ActiveTargetNpcId = "";
            _shotTimer = 12f;
        }

        public void SetMode(ShotMode mode)
        {
            Mode = mode;
            if (mode == ShotMode.Off) AutoDirectEnabled = false;
        }

        void LogShot(string npc, string angle, string reason, bool spontaneous)
        {
            _shotLog.Add($"{DateTime.UtcNow:HH:mm:ss} | {EpisodeTag} | {(spontaneous ? "SPONTANEOUS" : "CONTROLLED")} | {angle} | {npc} | {reason}");
            if (_shotLog.Count > 50) _shotLog.RemoveAt(0);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f12Key.wasPressedThisFrame)
            {
                AutoDirectEnabled = !AutoDirectEnabled;
                if (!AutoDirectEnabled) { Mode = ShotMode.Off; LastShotReason = "Director off"; }
                else { _shotTimer = 0f; LastShotReason = "Smart Director scanning valley..."; }
            }

            if (AutoDirectEnabled && _market != null)
            {
                _shotTimer -= Time.unscaledDeltaTime;
                if (_shotTimer <= 0f) PickInterestingEvent();
            }

            if (Mode != ShotMode.Off && Camera.main != null)
                DriveCamera(Camera.main.transform, Time.unscaledDeltaTime);
        }

        void PickInterestingEvent()
        {
            var list = _market.GetResidentSummaries();
            if (list.Count == 0) { _shotTimer = 3f; return; }
            // Priority 1: fight or intervene
            var fighter = list.Find(r => r.activity == "fight" || r.activity == "intervene");
            if (fighter != null)
            {
                ActiveTargetNpcId = fighter.npcId; Mode = ShotMode.Orbit; _shotTimer = 10f;
                LastShotReason = $"Conflict detected: {fighter.npcId} ({fighter.activity})";
                LogShot(fighter.npcId, "Orbit", LastShotReason, true);
                return;
            }
            // Priority 2: active AI conversation
            if (_ai != null && _ai.ActiveChatCount > 0 && _ai.LastLine != null)
            {
                string speaker = (string)_ai.LastLine["npc_id"] ?? list[0].npcId;
                ActiveTargetNpcId = speaker; Mode = ShotMode.OverShoulder; _shotTimer = 11f;
                LastShotReason = $"Active dialogue: {speaker}";
                LogShot(speaker, "OverShoulder", LastShotReason, true);
                return;
            }
            // Priority 3: active outdoor job/outing (fish/farm/hunt/cook)
            var active = list.Find(r => r.activity == "fish" || r.activity == "farm" || r.activity == "hunt" || r.activity == "cook");
            if (active != null)
            {
                ActiveTargetNpcId = active.npcId; Mode = ShotMode.Dolly; _shotTimer = 12f;
                LastShotReason = $"Activity highlight: {active.npcId} ({active.activity})";
                LogShot(active.npcId, "Dolly", LastShotReason, true);
                return;
            }
            // Priority 4: aerial valley establishing shot
            Mode = ShotMode.Aerial; ActiveTargetNpcId = ""; _focusPos = list[0].position; _shotTimer = 10f;
            LastShotReason = "Establishing aerial sweep";
            LogShot("valley", "Aerial", LastShotReason, true);
        }

        void DriveCamera(Transform cam, float dt)
        {
            Vector3 anchor = _focusPos;
            if (!string.IsNullOrEmpty(ActiveTargetNpcId) && _market != null)
            {
                var found = _market.GetResidentSummaries().Find(r => r.npcId == ActiveTargetNpcId);
                if (found != null) anchor = found.position + Vector3.up * 1.45f;
            }

            Vector3 desiredPos = cam.position;
            switch (Mode)
            {
                case ShotMode.FollowNpc:
                    desiredPos = anchor + new Vector3(0f, 1.8f, -4.4f);
                    break;
                case ShotMode.Orbit:
                    _orbitAngle += dt * 16f;
                    desiredPos = anchor + Quaternion.Euler(0, _orbitAngle, 0) * new Vector3(0f, 2.2f, -5.2f);
                    break;
                case ShotMode.Dolly:
                    _dollyPhase += dt * 0.45f;
                    desiredPos = anchor + new Vector3(Mathf.Sin(_dollyPhase) * 3.8f, 1.9f, -4.8f - Mathf.Cos(_dollyPhase) * 1.2f);
                    break;
                case ShotMode.OverShoulder:
                    desiredPos = anchor + new Vector3(1.1f, 0.7f, -2.6f);
                    break;
                case ShotMode.Aerial:
                    _orbitAngle += dt * 6f;
                    desiredPos = anchor + Quaternion.Euler(0, _orbitAngle, 0) * new Vector3(0f, 26f, -38f);
                    break;
            }
            cam.position = Vector3.SmoothDamp(cam.position, desiredPos, ref _camVel, 0.55f, Mathf.Infinity, dt);
            var look = Quaternion.LookRotation((anchor - cam.position).normalized);
            cam.rotation = Quaternion.Slerp(cam.rotation, look, dt * 4.5f);
        }
    }
}
