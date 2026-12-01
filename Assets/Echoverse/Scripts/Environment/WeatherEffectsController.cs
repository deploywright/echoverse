using Echoverse.Core;
using UnityEngine;

namespace Echoverse.Environment
{
    /// <summary>
    /// Drives directional lighting, atmospheric fog, rain particles, wind forces,
    /// and synthesized procedural thunder audio from the live WeatherState.
    /// </summary>
    public sealed class WeatherEffectsController : MonoBehaviour
    {
        [Header("Scene Lighting & Atmosphere")]
        [SerializeField] private Light directionalLight;
        [SerializeField] private ParticleSystem rainParticles;
        [SerializeField] private ParticleSystem rainSplashParticles;
        [SerializeField] private AudioSource weatherAudioSource;

        [Header("Lighting Mood Values")]
        [SerializeField] private Color clearSunColor = new Color(1.0f, 0.95f, 0.86f);
        [SerializeField] private Color stormSunColor = new Color(0.74f, 0.82f, 0.92f);
        [SerializeField] private Color clearFogColor = new Color(0.75f, 0.84f, 0.91f);
        [SerializeField] private Color stormFogColor = new Color(0.49f, 0.56f, 0.63f);
        [SerializeField] private Color clearAmbientSky = new Color(0.68f, 0.80f, 0.94f);
        [SerializeField] private Color stormAmbientSky = new Color(0.47f, 0.54f, 0.63f);
        [SerializeField] private Color ambientEquator = new Color(0.56f, 0.60f, 0.56f);
        [SerializeField] private Color ambientGround = new Color(0.34f, 0.31f, 0.26f);

        private AudioClip _thunderClip;

        private void Awake()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            BuildProceduralThunderClip();
        }

        public void ApplySnapshot(SimulationSnapshot snapshot)
        {
            if (snapshot == null) return;
            var w = snapshot.Weather;
            float storm = Mathf.Clamp01(w.CloudCoverage * 0.65f + w.RainIntensity * 0.55f);

            if (directionalLight != null)
            {
                Color baseSun = Color.Lerp(clearSunColor, stormSunColor, storm);
                float baseIntensity = Mathf.Lerp(1.62f, 0.92f, storm);
                float lightningBoost = w.ThunderFlash * 2.4f;

                directionalLight.color = Color.Lerp(baseSun, new Color(0.86f, 0.92f, 1.0f), w.ThunderFlash * 0.85f);
                directionalLight.intensity = baseIntensity + lightningBoost;
                directionalLight.shadowStrength = Mathf.Lerp(0.78f, 0.46f, storm);
            }

            RenderSettings.ambientSkyColor = Color.Lerp(clearAmbientSky, stormAmbientSky, storm)
                                           + new Color(0.35f, 0.42f, 0.60f) * w.ThunderFlash;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambientEquator, stormFogColor, storm * 0.45f);
            RenderSettings.ambientGroundColor = Color.Lerp(ambientGround, new Color(0.28f, 0.30f, 0.32f), storm * 0.4f);

            RenderSettings.fogColor = Color.Lerp(clearFogColor, stormFogColor, storm)
                                    + new Color(0.25f, 0.30f, 0.42f) * (w.ThunderFlash * 0.5f);
            RenderSettings.fogDensity = Mathf.Lerp(0.0032f, 0.0078f, Mathf.Clamp01(w.RainIntensity * 0.72f + w.CloudCoverage * 0.35f));

            if (rainParticles != null)
            {
                var emission = rainParticles.emission;
                emission.rateOverTime = w.RainIntensity > 0.02f ? Mathf.Lerp(140f, 2000f, w.RainIntensity) : 0f;

                var vel = rainParticles.velocityOverLifetime;
                vel.enabled = true;
                vel.x = w.WindIntensity * 6.4f;
                vel.z = -w.WindIntensity * 1.6f;

                if (w.RainIntensity > 0.02f && !rainParticles.isPlaying)
                {
                    rainParticles.Play();
                }
                else if (w.RainIntensity <= 0.02f && rainParticles.isPlaying && rainParticles.particleCount == 0)
                {
                    rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            if (rainSplashParticles != null)
            {
                var sEm = rainSplashParticles.emission;
                sEm.rateOverTime = w.RainIntensity > 0.06f ? Mathf.Lerp(35f, 320f, w.RainIntensity) : 0f;

                if (w.RainIntensity > 0.06f && !rainSplashParticles.isPlaying)
                {
                    rainSplashParticles.Play();
                }
                else if (w.RainIntensity <= 0.06f && rainSplashParticles.isPlaying && rainSplashParticles.particleCount == 0)
                {
                    rainSplashParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        public void PlayThunderAudio()
        {
            if (weatherAudioSource == null || _thunderClip == null) return;
            weatherAudioSource.pitch = Random.Range(0.92f, 1.08f);
            weatherAudioSource.PlayOneShot(_thunderClip, 0.65f);
        }

        private void BuildProceduralThunderClip()
        {
            const int sampleRate = 22050;
            const float duration = 2.4f;
            int count = Mathf.RoundToInt(sampleRate * duration);
            float[] samples = new float[count];
            var rng = new System.Random(109);

            float lp1 = 0f;
            float lp2 = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sampleRate;
                float crack = Mathf.Exp(-t * 14f) * (t < 0.25f ? 0.9f : 0f);
                float rumbleEnv = Mathf.Clamp01(t * 6f) * Mathf.Exp(-t * 1.45f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 = Mathf.Lerp(lp1, white, 0.035f);
                lp2 = Mathf.Lerp(lp2, white, 0.22f);
                samples[i] = Mathf.Clamp((lp1 * rumbleEnv * 1.8f) + (lp2 * crack * 0.7f), -1f, 1f);
            }

            _thunderClip = AudioClip.Create("ProceduralThunder", count, 1, sampleRate, false);
            _thunderClip.SetData(samples, 0);
        }
    }
}
