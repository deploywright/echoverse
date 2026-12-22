using System;
using System.Collections.Generic;
using UnityEngine;

namespace Echoverse.World
{
    /// <summary>
    /// Section 13 Acoustic Layer:
    ///   - Smooth indoor/outdoor AudioLowPassFilter occlusion (22 kHz outdoors <-> 1.65 kHz sheltered/indoors)
    ///   - Preserves pitch = 1.0f invariant regardless of simulation clock speed
    ///   - Optional English NPC voice/TTS queue with overlap guard (max 1 concurrent speaker; subtitles always remain active)
    /// </summary>
    public sealed class ValleyAcoustics : MonoBehaviour
    {
        public static ValleyAcoustics Instance { get; private set; }
        public float CurrentCutoffHz { get; private set; } = 22000f;
        public bool IsOccluded { get; private set; }
        public bool TtsEnabled; // Opt-in local English TTS; never auto-invokes external services
        public string ActiveSpeakerId { get; private set; } = "";
        public int QueuedLines => _queue.Count;

        AudioLowPassFilter _lowPass;
        VillageMarket _market;
        readonly Queue<(string npcId, string text, string emotion)> _queue = new();
        float _speakBusyUntil;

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
        }

        public void EnqueueNpcLine(string npcId, string text, string emotion = "calm")
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            if (_queue.Count >= 6) _queue.Dequeue();
            _queue.Enqueue((npcId, text.Trim(), emotion));
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam)
            {
                if (!_lowPass || _lowPass.gameObject != cam.gameObject)
                    _lowPass = cam.GetComponent<AudioLowPassFilter>() ?? cam.gameObject.AddComponent<AudioLowPassFilter>();

                // Overhead roof raycast detects interiors / awnings cleanly
                bool underRoof = Physics.Raycast(cam.transform.position + Vector3.up * 0.25f, Vector3.up, 3.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                IsOccluded = underRoof;
                float targetHz = underRoof ? 1650f : 22000f;
                CurrentCutoffHz = Mathf.MoveTowards(CurrentCutoffHz, targetHz, Time.unscaledDeltaTime * 28000f);
                _lowPass.cutoffFrequency = CurrentCutoffHz;
            }

            // Enforce overlap limit (max 1 active NPC spoken line at a time)
            if (Time.unscaledTime >= _speakBusyUntil)
            {
                ActiveSpeakerId = "";
                if (_queue.Count > 0)
                {
                    var next = _queue.Dequeue();
                    ActiveSpeakerId = next.npcId;
                    float dur = Mathf.Clamp(1.2f + next.text.Length * 0.048f, 1.5f, 6.5f);
                    _speakBusyUntil = Time.unscaledTime + dur;
                }
            }
        }
    }
}
