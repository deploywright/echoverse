using System;
using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Systems
{
    [Serializable]
    public sealed class MusicTrackEntry
    {
        public string TrackId;
        public string DisplayTitle;
        public MusicProfileType SuggestedProfile;
        public AudioClip Clip;
    }

    /// <summary>
    /// Genuine real-time audio spectrum & beat-onset analyzer feeding the Music-Reactive World.
    /// Plays local CC0 audio cleanly at 1.0x without altering weather, flooding, temperature, or physical terrain.
    /// </summary>
    public sealed class MusicReactiveController : MonoBehaviour
    {
        public AudioSource musicAudioSource;
        public List<MusicTrackEntry> tracks = new List<MusicTrackEntry>();
        public List<Light> reactiveCelebrationLights = new List<Light>();
        public List<Transform> reactivePulseProps = new List<Transform>();

        private readonly float[] _spectrum = new float[256];
        private float _prevEnergy;
        private float _beatCooldown;
        private Color _activeAccentColor = new Color(0.35f, 0.75f, 1.0f);

        private static readonly int PropMusicEnergy = Shader.PropertyToID("_MusicEnergy");
        private static readonly int PropMusicAccent = Shader.PropertyToID("_MusicAccentColor");

        private void Awake()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.TrackValidator = HasTrack;
                hub.OnMusicPlayRequested += HandlePlayTrack;
                hub.OnMusicPauseRequested += HandlePause;
                hub.OnMusicStopRequested += HandleStop;
                hub.OnMusicSeekRequested += HandleSeek;
                hub.OnResetVisualsRequested += _ => HandleStop();
            }
        }

        private void Start()
        {
            for (int i = 0; i < tracks.Count; i++)
            {
                var c = tracks[i]?.Clip;
                if (c != null && c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData();
            }
        }

        private void OnDestroy()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                if (hub.TrackValidator == HasTrack) hub.TrackValidator = null;
                hub.OnMusicPlayRequested -= HandlePlayTrack;
                hub.OnMusicPauseRequested -= HandlePause;
                hub.OnMusicStopRequested -= HandleStop;
                hub.OnMusicSeekRequested -= HandleSeek;
            }
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;
            var core = hub.Core;

            if (_beatCooldown > 0f) _beatCooldown -= Time.deltaTime;

            if (musicAudioSource != null && musicAudioSource.isPlaying)
            {
                core.MusicPlaying = true;
                musicAudioSource.GetSpectrumData(_spectrum, 0, FFTWindow.BlackmanHarris);

                float bass = SumBand(1, 7) * 5.2f;
                float mid = SumBand(8, 42) * 8.5f;
                float high = SumBand(43, 140) * 14f;
                float total = Mathf.Clamp01((bass * 0.45f + mid * 0.35f + high * 0.2f));

                core.MusicBass = Mathf.Lerp(core.MusicBass, Mathf.Clamp01(bass), Time.deltaTime * 14f);
                core.MusicMid = Mathf.Lerp(core.MusicMid, Mathf.Clamp01(mid), Time.deltaTime * 14f);
                core.MusicHigh = Mathf.Lerp(core.MusicHigh, Mathf.Clamp01(high), Time.deltaTime * 14f);
                core.MusicEnergy = Mathf.Lerp(core.MusicEnergy, total, Time.deltaTime * 12f);

                bool onset = (total - _prevEnergy) > 0.14f && _beatCooldown <= 0f;
                core.BeatDetected = onset;
                if (onset) _beatCooldown = 0.22f;
                _prevEnergy = Mathf.Lerp(_prevEnergy, total, Time.deltaTime * 6f);
            }
            else
            {
                core.MusicPlaying = false;
                core.MusicBass = Mathf.MoveTowards(core.MusicBass, 0f, Time.deltaTime * 2.5f);
                core.MusicMid = Mathf.MoveTowards(core.MusicMid, 0f, Time.deltaTime * 2.5f);
                core.MusicHigh = Mathf.MoveTowards(core.MusicHigh, 0f, Time.deltaTime * 2.5f);
                core.MusicEnergy = Mathf.MoveTowards(core.MusicEnergy, 0f, Time.deltaTime * 2.5f);
                core.BeatDetected = false;
            }

            ApplyVisualMusicResponse(core);
        }

        private float SumBand(int startBin, int endBin)
        {
            float sum = 0f;
            int count = Mathf.Max(1, endBin - startBin + 1);
            for (int i = startBin; i <= endBin && i < _spectrum.Length; i++)
                sum += _spectrum[i];
            return sum / count;
        }

        private void ApplyVisualMusicResponse(WorldSimulationCore core)
        {
            Color profCol = core.MusicProfile switch
            {
                MusicProfileType.Calm => new Color(0.32f, 0.78f, 0.92f),
                MusicProfileType.Epic => new Color(1.0f, 0.42f, 0.18f),
                MusicProfileType.Mysterious => new Color(0.54f, 0.34f, 0.96f),
                MusicProfileType.Celebration => new Color(1.0f, 0.80f, 0.26f),
                MusicProfileType.Energetic => new Color(0.24f, 0.96f, 0.65f),
                _ => Color.white
            };
            _activeAccentColor = Color.Lerp(_activeAccentColor, profCol, Time.deltaTime * 4f);

            float scale = core.MusicEnergy * core.MusicReactionIntensity;
            Shader.SetGlobalFloat(PropMusicEnergy, scale);
            Shader.SetGlobalColor(PropMusicAccent, _activeAccentColor);

            for (int i = 0; i < reactiveCelebrationLights.Count; i++)
            {
                var l = reactiveCelebrationLights[i];
                if (l == null) continue;
                bool active = scale > 0.03f || core.CelebrationLightsActive || core.FestivalActive;
                l.enabled = active && !core.PowerOutageActive;
                if (l.enabled)
                {
                    l.color = Color.Lerp(new Color(1.0f, 0.74f, 0.36f), _activeAccentColor, Mathf.Clamp01(scale * 1.2f));
                    l.intensity = 2.4f + core.MusicBass * core.MusicReactionIntensity * 4.5f;
                }
            }

            for (int i = 0; i < reactivePulseProps.Count; i++)
            {
                var p = reactivePulseProps[i];
                if (p == null) continue;
                float s = 1f + scale * 0.18f * Mathf.Sin(Time.time * 6f + i);
                p.localScale = new Vector3(1f, s, 1f);
            }
        }

        public bool HasTrack(string trackId)
        {
            if (string.IsNullOrEmpty(trackId) || tracks == null) return false;
            for (int i = 0; i < tracks.Count; i++)
            {
                if (tracks[i] != null && string.Equals(tracks[i].TrackId, trackId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private void HandlePlayTrack(string trackId)
        {
            if (musicAudioSource == null) return;
            MusicTrackEntry match = null;
            for (int i = 0; i < tracks.Count; i++)
            {
                if (string.Equals(tracks[i].TrackId, trackId, StringComparison.OrdinalIgnoreCase))
                {
                    match = tracks[i];
                    break;
                }
            }
            if (match == null && tracks.Count > 0) match = tracks[0];
            if (match == null || match.Clip == null) return;

            if (musicAudioSource.clip != match.Clip)
            {
                if (match.Clip.loadState == AudioDataLoadState.Unloaded)
                    match.Clip.LoadAudioData();
                musicAudioSource.clip = match.Clip;
                musicAudioSource.time = 0f;
            }
            musicAudioSource.pitch = 1.0f; // Never distorted by simulation clock!
            musicAudioSource.Play();

            if (WorldEngineHub.Instance != null)
                WorldEngineHub.Instance.Core.ActiveTrackName = match.TrackId;
        }

        private void HandlePause()
        {
            if (musicAudioSource != null && musicAudioSource.isPlaying) musicAudioSource.Pause();
        }

        private void HandleStop()
        {
            if (musicAudioSource != null)
            {
                musicAudioSource.Stop();
                if (musicAudioSource.clip != null) musicAudioSource.time = 0f;
            }
        }

        private void HandleSeek(float normalized01)
        {
            if (musicAudioSource == null || musicAudioSource.clip == null) return;
            musicAudioSource.time = Mathf.Clamp01(normalized01) * Mathf.Max(0.1f, musicAudioSource.clip.length - 0.05f);
        }

        public float NormalizedProgress =>
            (musicAudioSource != null && musicAudioSource.clip != null && musicAudioSource.clip.length > 0.01f)
                ? musicAudioSource.time / musicAudioSource.clip.length
                : 0f;
    }
}
