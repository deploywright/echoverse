using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Echoverse.World
{
    public sealed partial class VillageMarket
    {
        internal SkinnedMeshRenderer VoiceFace(string id) =>
            Lookup(id)?.body.GetComponentInChildren<SkinnedMeshRenderer>();

        public Transform VoiceAnchor(string id)
        {
            var resident = Lookup(id);
            if (resident == null) return null;
            return resident.head ? resident.head : resident.body;
        }
    }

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
        public bool IsPlayerReplyActive { get; private set; }

        AudioLowPassFilter _lowPass;
        VillageMarket _market;
        readonly Queue<(string npcId, string text, string emotion)> _queue = new();
        bool _paused;
        string _pendingSpeaker;
        bool _fetchingTts => _pendingSpeaker != null;

        public bool HasSpeech(string id)
        {
            if (!TtsEnabled || string.IsNullOrEmpty(id)) return false;
            if (ActiveSpeakerId == id || _pendingSpeaker == id) return true;
            foreach (var line in _queue)
                if (line.npcId == id) return true;
            return false;
        }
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
            if (!TtsEnabled || string.IsNullOrWhiteSpace(text) || !Audible(npcId)) return;
            if (_queue.Count >= 6) _queue.Dequeue();
            _queue.Enqueue((npcId, text.Trim(), emotion));
        }

        public void EnqueuePlayerReply(string npcId, string text, string emotion = "calm")
        {
            if (!TtsEnabled || string.IsNullOrWhiteSpace(text) || !Audible(npcId)) return;
            _queue.Clear();
            StopAllCoroutines();
            _pendingSpeaker = null;
            ReleaseVoice();
            IsPlayerReplyActive = true;
            StartCoroutine(FetchAndPlayTts(npcId, text.Trim(), emotion));
        }

        public void InterruptBackgroundSpeech()
        {
            _queue.Clear();
            if (!IsPlayerReplyActive)
            {
                StopAllCoroutines();
                _pendingSpeaker = null;
                ReleaseVoice();
            }
        }

        public void PruneSettlementSpeech(string departedSettlement)
        {
            if (string.IsNullOrEmpty(departedSettlement)) return;
            if (!_market) _market = FindFirstObjectByType<VillageMarket>();
            if (!_market) return;

            int count = _queue.Count;
            for (int i = 0; i < count; i++)
            {
                var line = _queue.Dequeue();
                if (!string.Equals(_market.ResidentSettlement(line.npcId), departedSettlement, StringComparison.OrdinalIgnoreCase))
                    _queue.Enqueue(line);
            }

            if (IsPlayerReplyActive) return;
            bool activeDeparted = !string.IsNullOrEmpty(ActiveSpeakerId) &&
                string.Equals(_market.ResidentSettlement(ActiveSpeakerId), departedSettlement, StringComparison.OrdinalIgnoreCase);
            bool pendingDeparted = !string.IsNullOrEmpty(_pendingSpeaker) &&
                string.Equals(_market.ResidentSettlement(_pendingSpeaker), departedSettlement, StringComparison.OrdinalIgnoreCase);
            if (pendingDeparted)
            {
                StopAllCoroutines();
                _pendingSpeaker = null;
            }
            if (activeDeparted)
                ReleaseVoice();
        }

        public void PruneDistantSpeech(float maxDistance = 18f)
        {
            if (!_market) _market = FindFirstObjectByType<VillageMarket>();
            var cam = Camera.main;
            if (!_market || !cam) return;
            float maxSq = maxDistance * maxDistance;
            Vector3 camPos = cam.transform.position;

            bool Beyond(string id)
            {
                var anchor = _market.VoiceAnchor(id);
                return !anchor || (anchor.position - camPos).sqrMagnitude > maxSq;
            }

            int count = _queue.Count;
            for (int i = 0; i < count; i++)
            {
                var line = _queue.Dequeue();
                if (!Beyond(line.npcId))
                    _queue.Enqueue(line);
            }

            if (IsPlayerReplyActive) return;
            if (!string.IsNullOrEmpty(_pendingSpeaker) && Beyond(_pendingSpeaker))
            {
                StopAllCoroutines();
                _pendingSpeaker = null;
            }
            if (!string.IsNullOrEmpty(ActiveSpeakerId) && Beyond(ActiveSpeakerId))
                ReleaseVoice();
        }

        readonly float[] _signal = new float[512];
        SkinnedMeshRenderer _face;
        int _jaw = -1;
        float _open;
        public float JawWeight => _open;

        void LateUpdate()
        {
            if (!_face || _jaw < 0 || _paused || !_activeSource) return;
            _activeSource.GetOutputData(_signal, 0);
            float energy = 0;
            foreach (float value in _signal) energy += value * value;
            float target = 100f * Mathf.InverseLerp(.002f,.095f,Mathf.Sqrt(energy / _signal.Length));
            float rate = target > _open ? 32f : 17f;
            _open = Mathf.Lerp(_open, target, 1 - Mathf.Exp(-rate * Time.unscaledDeltaTime));
            _face.SetBlendShapeWeight(_jaw, _open);
        }

        void ReleaseVoice()
        {
            if (_face && _jaw >= 0) _face.SetBlendShapeWeight(_jaw, 0);
            _face = null;
            _jaw = -1;
            _open = 0;
            if (_activeSource)
            {
                _activeSource.Stop();
                Destroy(_activeSource.gameObject);
            }
            if (_clip) Destroy(_clip);
            _clip = null;
            _activeSource = null;
            ActiveSpeakerId = "";
            IsPlayerReplyActive = false;
        }

        AudioClip _clip;

        public void InterruptSpeech()
        {
            StopAllCoroutines();
            _pendingSpeaker = null;
            _queue.Clear();
            ReleaseVoice();
        }

        void OnDisable() => InterruptSpeech();

        bool Audible(string id)
        {
            if (!_market || !Camera.main) return false;
            var anchor = _market.VoiceAnchor(id);
            return anchor && anchor.gameObject.activeInHierarchy &&
                (anchor.position - Camera.main.transform.position).sqrMagnitude < 32f * 32f;
        }

        IEnumerator FetchAndPlayTts(string npcId, string text, string emotion)
        {
            _pendingSpeaker = npcId;
            string json = Newtonsoft.Json.JsonConvert.SerializeObject(new { npc_id = npcId, text, emotion });
            using var req = new UnityWebRequest(TtsEndpoint, "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 12,
            };
            req.SetRequestHeader("Content-Type", "application/json");
            yield return req.SendWebRequest();
            _pendingSpeaker = null;

            if (req.result != UnityWebRequest.Result.Success || !TtsEnabled || !Audible(npcId))
            {
                IsPlayerReplyActive = false;
                yield break;
            }
            var clip = DecodePcm16Wav(req.downloadHandler.data, $"TTS_{npcId}");
            if (!clip)
            {
                IsPlayerReplyActive = false;
                yield break;
            }
            _clip = clip;
            var speaker = _market.VoiceAnchor(npcId);
            var emitter = new GameObject("Speech_" + npcId);
            emitter.transform.SetParent(speaker, false);
            var src = emitter.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.dopplerLevel = 0;
            src.clip = clip;
            src.spatialBlend = 1.0f; // True 3D spatial attenuation from the resident's position
            src.minDistance = 2.5f;
            src.maxDistance = 32f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.pitch = 1.0f; // Permanent AGENTS.md invariant
            src.volume = 0.85f;
            src.Play();

            _activeSource = src;
            _face = _market.VoiceFace(npcId);
            _jaw = _face && _face.sharedMesh ? _face.sharedMesh.GetBlendShapeIndex("SpeechJaw") : -1;
            LastVoicePlayed = req.GetResponseHeader("X-TTS-Voice") ?? "local-en";
            LastPlaybackSpatial = src.spatialBlend >= 0.99f;
            SpokenClipCount++;
            ActiveSpeakerId = npcId;
            if (_paused) src.Pause();
        }

        static AudioClip DecodePcm16Wav(byte[] wav, string clipName)
        {
            if (wav == null || wav.Length < 44) return null;
            if (Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" ||
                Encoding.ASCII.GetString(wav, 8, 4) != "WAVE") return null;
            int channels = 0, sampleRate = 0, dataOffset = -1, dataSize = 0;
            for (int pos = 12; pos <= wav.Length - 8;)
            {
                string chunkId = Encoding.ASCII.GetString(wav, pos, 4);
                int size = BitConverter.ToInt32(wav, pos + 4);
                pos += 8;
                if (size < 0 || size > wav.Length - pos) return null;
                if (chunkId == "fmt ")
                {
                    if (size < 16 || BitConverter.ToInt16(wav, pos) != 1 ||
                        BitConverter.ToInt16(wav, pos + 14) != 16) return null;
                    channels = BitConverter.ToInt16(wav, pos + 2);
                    sampleRate = BitConverter.ToInt32(wav, pos + 4);
                }
                if (chunkId == "data") { dataOffset = pos; dataSize = size; break; }
                pos += size + (size & 1);
            }
            if (channels < 1 || channels > 2 || sampleRate < 8000 || sampleRate > 96000 ||
                dataOffset < 0 || dataSize == 0 || dataSize % (2 * channels) != 0 ||
                dataSize > sampleRate * channels * 2 * 60) return null;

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

            if (!TtsEnabled)
            {
                if (_fetchingTts || _clip || _queue.Count > 0) InterruptSpeech();
                return;
            }
            var hub = WorldEngineHub.Instance;
            bool pause = AudioListener.pause || Time.timeScale == 0 ||
                (hub && hub.Core != null && hub.Core.LegacyEngine.Clock.IsPaused);
            if (_activeSource && pause != _paused)
            {
                if (pause) _activeSource.Pause();
                else _activeSource.UnPause();
            }
            _paused = pause;
            if (pause || _fetchingTts) return;
            if (_activeSource && _activeSource.isPlaying && Audible(ActiveSpeakerId)) return;
            if (_clip) ReleaseVoice();
            while (_queue.Count > 0)
            {
                var next = _queue.Dequeue();
                if (!Audible(next.npcId)) continue;
                StartCoroutine(FetchAndPlayTts(next.npcId, next.text, next.emotion));
                break;
            }
        }
    }
}
