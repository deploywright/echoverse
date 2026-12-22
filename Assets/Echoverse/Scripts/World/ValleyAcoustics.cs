using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Echoverse.World
{
    /// <summary>
    /// Section 13 Acoustic Layer:
    ///   - Smooth indoor/outdoor AudioLowPassFilter occlusion (22 kHz outdoors <-> 1.65 kHz sheltered/indoors)
    ///   - Preserves pitch = 1.0f invariant regardless of simulation clock speed
    ///   - Local offline English NPC voice/TTS queue via NPCAIService POST /tts with 3D spatial AudioSource
    ///     anchored on the speaking NPC and strict overlap guard (max 1 concurrent speaker).
    /// </summary>
    public sealed class ValleyAcoustics : MonoBehaviour
    {
        public static ValleyAcoustics Instance { get; private set; }
        public float CurrentCutoffHz { get; private set; } = 22000f;
        public bool IsOccluded { get; private set; }
        public bool TtsEnabled = true;
        public string TtsEndpoint = "http://127.0.0.1:8766/tts";
        public string ActiveSpeakerId { get; private set; } = "";
        public string LastVoicePlayed { get; private set; } = "";
        public int SpokenClipCount { get; private set; }
        public bool LastPlaybackSpatial { get; private set; }
        public int QueuedLines => _queue.Count;

        AudioLowPassFilter _lowPass;
        VillageMarket _market;
        readonly Queue<(string npcId, string text, string emotion)> _queue = new();
        float _speakBusyUntil;
        bool _fetchingTts;
        AudioSource _activeSource;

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

        Transform FindSpeakerTransform(string npcId)
        {
            if (!_market) _market = FindFirstObjectByType<VillageMarket>();
            if (_market)
            {
                var summaries = _market.GetResidentSummaries();
                for (int i = 0; i < summaries.Count; i++)
                {
                    if (summaries[i].npcId == npcId)
                    {
                        var go = GameObject.Find($"Resident_{i}_BellSquare") ?? GameObject.Find(npcId);
                        if (go) return go.transform;
                    }
                }
            }
            var fallback = GameObject.Find("Resident_0_BellSquare");
            return fallback ? fallback.transform : transform;
        }

        IEnumerator FetchAndPlayTts(string npcId, string text, string emotion)
        {
            _fetchingTts = true;
            string safeText = text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", " ");
            string json = $"{{\"npc_id\":\"{npcId}\",\"text\":\"{safeText}\",\"emotion\":\"{emotion}\"}}";
            using var req = new UnityWebRequest(TtsEndpoint, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 12,
            };
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
            _fetchingTts = false;

            if (req.result != UnityWebRequest.Result.Success)
            {
                float fallbackDur = Mathf.Clamp(1.2f + text.Length * 0.048f, 1.5f, 6.5f);
                _speakBusyUntil = Time.unscaledTime + fallbackDur;
                yield break;
            }

            byte[] wav = req.downloadHandler.data;
            AudioClip clip = DecodePcm16Wav(wav, $"TTS_{npcId}");
            if (!clip)
            {
                _speakBusyUntil = Time.unscaledTime + 1.5f;
                yield break;
            }

            Transform speaker = FindSpeakerTransform(npcId);
            var src = speaker.GetComponent<AudioSource>();
            if (!src) src = speaker.gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = 1.0f; // True 3D spatial attenuation from the resident's position
            src.minDistance = 2.5f;
            src.maxDistance = 32f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.pitch = 1.0f; // Permanent AGENTS.md invariant
            src.volume = 0.85f;
            src.Play();

            _activeSource = src;
            LastVoicePlayed = req.GetResponseHeader("X-TTS-Voice") ?? "local-en";
            LastPlaybackSpatial = src.spatialBlend >= 0.99f;
            SpokenClipCount++;
            _speakBusyUntil = Time.unscaledTime + clip.length + 0.15f;
        }

        static AudioClip DecodePcm16Wav(byte[] wav, string clipName)
        {
            if (wav == null || wav.Length < 44) return null;
            int channels = BitConverter.ToInt16(wav, 22);
            int sampleRate = BitConverter.ToInt32(wav, 24);
            int bits = BitConverter.ToInt16(wav, 34);
            if (channels < 1 || sampleRate <= 0 || bits != 16) return null;

            int pos = 12;
            int dataOffset = -1, dataSize = 0;
            while (pos + 8 <= wav.Length)
            {
                string chunkId = Encoding.ASCII.GetString(wav, pos, 4);
                int chunkSize = BitConverter.ToInt32(wav, pos + 4);
                if (chunkId == "data") { dataOffset = pos + 8; dataSize = Mathf.Min(chunkSize, wav.Length - dataOffset); break; }
                pos += 8 + chunkSize;
            }
            if (dataOffset < 0 || dataSize <= 2) return null;

            int sampleCount = dataSize / 2;
            float[] samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
                samples[i] = BitConverter.ToInt16(wav, dataOffset + i * 2) / 32768f;

            var clip = AudioClip.Create(clipName, sampleCount / channels, channels, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam)
            {
                if (!_lowPass || _lowPass.gameObject != cam.gameObject)
                {
                    _lowPass = cam.GetComponent<AudioLowPassFilter>();
                    if (!_lowPass) _lowPass = cam.gameObject.AddComponent<AudioLowPassFilter>();
                }

                // Overhead roof raycast detects interiors / awnings cleanly
                bool underRoof = Physics.Raycast(cam.transform.position + Vector3.up * 0.25f, Vector3.up, 3.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                IsOccluded = underRoof;
                float targetHz = underRoof ? 1650f : 22000f;
                CurrentCutoffHz = Mathf.MoveTowards(CurrentCutoffHz, targetHz, Time.unscaledDeltaTime * 28000f);
                _lowPass.cutoffFrequency = CurrentCutoffHz;
            }

            // Enforce overlap limit (max 1 active NPC spoken line at a time)
            if (!_fetchingTts && Time.unscaledTime >= _speakBusyUntil)
            {
                ActiveSpeakerId = "";
                if (_queue.Count > 0)
                {
                    var next = _queue.Dequeue();
                    ActiveSpeakerId = next.npcId;
                    if (TtsEnabled)
                    {
                        StartCoroutine(FetchAndPlayTts(next.npcId, next.text, next.emotion));
                    }
                    else
                    {
                        float dur = Mathf.Clamp(1.2f + next.text.Length * 0.048f, 1.5f, 6.5f);
                        _speakBusyUntil = Time.unscaledTime + dur;
                    }
                }
            }
        }
    }
}
