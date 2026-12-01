using System;
using System.Collections;
using System.IO;
using Echoverse.AI;
using UnityEngine;
using UnityEngine.Networking;

namespace Echoverse.Audio
{
    /// <summary>
    /// Handles soundscape audio import, natural 1x playback independent of simulation time-compression,
    /// waveform sampling, live output metering, and sound understanding provider integration.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class SoundscapePlayerService : MonoBehaviour
    {
        private const int WaveformBarCount = 64;

        private AudioSource _audioSource;
        private AudioClip _currentClip;
        private ISoundUnderstandingProvider _provider;
        private readonly float[] _waveformBars = new float[WaveformBarCount];
        private readonly float[] _spectrumSamples = new float[256];
        private float _lastAnalysisTime = -10f;

        public string LoadedClipName { get; private set; } = "No audio loaded";
        public string LoadedFilePath { get; private set; } = string.Empty;
        public bool HasClip => _currentClip != null;
        public bool IsPlaying => _audioSource != null && _audioSource.isPlaying;
        public float Duration => _currentClip != null ? _currentClip.length : 0f;
        public float PlaybackPosition => _audioSource != null && _currentClip != null ? _audioSource.time : 0f;
        public float CurrentOutputLevel { get; private set; }
        public float NeutralWaveReaction { get; private set; }
        public float[] WaveformBars => _waveformBars;
        public SoundUnderstandingResult LastAnalysis { get; private set; }

        public event Action OnClipLoaded;
        public event Action<SoundUnderstandingResult> OnAnalysisCompleted;
        public event Action<string> OnLoadError;

        private void Awake()
        {
            _audioSource = GetComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.pitch = 1f; // Always natural 1x speed even under accelerated simulation
            _provider = new UnconfiguredSoundProvider();
        }

        public void SetUnderstandingProvider(ISoundUnderstandingProvider provider)
        {
            _provider = provider ?? new UnconfiguredSoundProvider();
        }

        public ISoundUnderstandingProvider Provider => _provider;

        public void LoadAudioFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                OnLoadError?.Invoke($"Audio file not found: {filePath}");
                return;
            }

            StartCoroutine(LoadAudioFileCoroutine(filePath));
        }

        /// <summary>
        /// Generates a clean 12-second neutral ambient test clip so soundscape playback and
        /// time-compression can be tested even without importing an external file.
        /// </summary>
        public void LoadBuiltInNeutralTestClip()
        {
            const int sampleRate = 22050;
            const int seconds = 12;
            int totalSamples = sampleRate * seconds;
            float[] samples = new float[totalSamples];

            var rng = new System.Random(42);
            float lp = 0f;
            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 1.2f) * Mathf.PI * 0.5f) *
                            Mathf.Sin(Mathf.Clamp01((seconds - t) / 1.2f) * Mathf.PI * 0.5f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = Mathf.Lerp(lp, white, 0.08f);
                float chime = Mathf.Sin(2f * Mathf.PI * 220f * t) * 0.04f +
                              Mathf.Sin(2f * Mathf.PI * 330f * t) * 0.025f;
                float pulse = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 0.45f * t);
                samples[i] = (lp * 0.38f * pulse + chime) * env;
            }

            var clip = AudioClip.Create("NeutralTestSoundscape_12s", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            ApplyLoadedClip(clip, "NeutralTestSoundscape (12s built-in sample)", string.Empty);
        }

        public void Play()
        {
            if (_currentClip == null) return;
            _audioSource.pitch = 1.0f;
            if (_audioSource.time >= _currentClip.length - 0.05f)
            {
                _audioSource.time = 0f;
            }
            _audioSource.Play();
            EvaluateAnalysisNow();
        }

        public void Pause()
        {
            if (_audioSource == null) return;
            _audioSource.Pause();
        }

        public void Stop()
        {
            if (_audioSource == null) return;
            _audioSource.Stop();
            _audioSource.time = 0f;
            CurrentOutputLevel = 0f;
        }

        public void EvaluateAnalysisNow()
        {
            if (_currentClip == null || _provider == null) return;
            var result = _provider.AnalyzeClip(_currentClip, PlaybackPosition);
            LastAnalysis = result;
            if (!result.ShouldAffectEnvironment && _currentClip != null)
            {
                NeutralWaveReaction = 1.0f;
            }
            OnAnalysisCompleted?.Invoke(result);
        }

        private void Update()
        {
            if (_audioSource != null)
            {
                // Enforce natural 1x audio speed regardless of SimulationClock acceleration
                _audioSource.pitch = 1.0f;
            }

            if (NeutralWaveReaction > 0f)
            {
                NeutralWaveReaction = Mathf.MoveTowards(NeutralWaveReaction, 0f, Time.unscaledDeltaTime * 0.75f);
            }

            if (_audioSource != null && _audioSource.isPlaying && _currentClip != null)
            {
                _audioSource.GetOutputData(_spectrumSamples, 0);
                double sum = 0;
                for (int i = 0; i < _spectrumSamples.Length; i++)
                {
                    sum += _spectrumSamples[i] * _spectrumSamples[i];
                }
                CurrentOutputLevel = Mathf.Clamp01(Mathf.Sqrt((float)(sum / _spectrumSamples.Length)) * 4.0f);

                if (Time.realtimeSinceStartup - _lastAnalysisTime >= 1.5f)
                {
                    _lastAnalysisTime = Time.realtimeSinceStartup;
                    var result = _provider.AnalyzeClip(_currentClip, _audioSource.time);
                    LastAnalysis = result;
                    OnAnalysisCompleted?.Invoke(result);
                }
            }
            else
            {
                CurrentOutputLevel = Mathf.MoveTowards(CurrentOutputLevel, 0f, Time.unscaledDeltaTime * 4f);
            }
        }

        private IEnumerator LoadAudioFileCoroutine(string filePath)
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            AudioType audioType = ext switch
            {
                ".wav" => AudioType.WAV,
                ".ogg" => AudioType.OGGVORBIS,
                ".mp3" => AudioType.MPEG,
                ".aiff" => AudioType.AIFF,
                ".aif" => AudioType.AIFF,
                _ => AudioType.UNKNOWN
            };

            if (audioType == AudioType.UNKNOWN)
            {
                OnLoadError?.Invoke($"Unsupported audio format '{ext}'. Supported: .wav, .ogg, .mp3, .aiff");
                yield break;
            }

            string uri = new Uri(filePath).AbsoluteUri;
            using var req = UnityWebRequestMultimedia.GetAudioClip(uri, audioType);
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                OnLoadError?.Invoke($"Failed to import audio: {req.error}");
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
            if (clip == null || clip.samples <= 0)
            {
                OnLoadError?.Invoke("Loaded audio clip is empty or invalid.");
                yield break;
            }

            clip.name = Path.GetFileName(filePath);
            ApplyLoadedClip(clip, clip.name, filePath);
        }

        private void ApplyLoadedClip(AudioClip clip, string displayName, string filePath)
        {
            if (_audioSource.isPlaying) _audioSource.Stop();
            if (_currentClip != null) Destroy(_currentClip);

            _currentClip = clip;
            _audioSource.clip = _currentClip;
            _audioSource.time = 0f;
            LoadedClipName = displayName;
            LoadedFilePath = filePath;

            BuildWaveformBars(_currentClip);
            LastAnalysis = _provider?.AnalyzeClip(_currentClip, 0f);
            OnClipLoaded?.Invoke();
            if (LastAnalysis != null)
            {
                if (!LastAnalysis.ShouldAffectEnvironment) NeutralWaveReaction = 1.0f;
                OnAnalysisCompleted?.Invoke(LastAnalysis);
            }
        }

        private void BuildWaveformBars(AudioClip clip)
        {
            Array.Clear(_waveformBars, 0, WaveformBarCount);
            if (clip == null || clip.samples <= 0) return;

            int channels = Mathf.Max(1, clip.channels);
            int samplesPerBar = Mathf.Max(1, clip.samples / WaveformBarCount);
            float[] buf = new float[Mathf.Min(4096, samplesPerBar * channels)];

            float maxPeak = 0.001f;
            for (int b = 0; b < WaveformBarCount; b++)
            {
                int offset = Mathf.Min(clip.samples - 1, b * samplesPerBar);
                int countToRead = Mathf.Min(buf.Length / channels, clip.samples - offset);
                if (countToRead <= 0) continue;

                float[] readBuf = countToRead * channels == buf.Length ? buf : new float[countToRead * channels];
                if (!clip.GetData(readBuf, offset)) continue;

                float peak = 0f;
                for (int i = 0; i < readBuf.Length; i++)
                {
                    float a = Mathf.Abs(readBuf[i]);
                    if (a > peak) peak = a;
                }

                _waveformBars[b] = peak;
                if (peak > maxPeak) maxPeak = peak;
            }

            for (int b = 0; b < WaveformBarCount; b++)
            {
                _waveformBars[b] = Mathf.Clamp01(_waveformBars[b] / maxPeak);
            }
        }
    }
}
