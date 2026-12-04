using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Systems
{
    /// <summary>
    /// Executes composable Special World Events: Fireworks, Sky Lantern Releases,
    /// Festival Banners & Lighting, Meteor Shower, Double Rainbow Arc, and Lighting Outage.
    /// </summary>
    public sealed class SpecialEventsController : MonoBehaviour
    {
        [Header("Event Visual Objects")]
        public ParticleSystem fireworksParticles;
        public Light fireworksFlashLight;
        public AudioSource fireworkAudioSource;
        public Transform skyLanternsGroup;
        public GameObject rainbowArcVisual;
        public GameObject festivalDecorGroup;
        public ParticleSystem meteorShowerParticles;

        private readonly List<Transform> _lanternTransforms = new List<Transform>();
        private Vector3[] _lanternBasePos;
        private float _nextFireworkBurst;

        private void Awake()
        {
            if (skyLanternsGroup != null)
            {
                for (int i = 0; i < skyLanternsGroup.childCount; i++)
                    _lanternTransforms.Add(skyLanternsGroup.GetChild(i));
                _lanternBasePos = new Vector3[_lanternTransforms.Count];
                for (int i = 0; i < _lanternTransforms.Count; i++)
                    _lanternBasePos[i] = _lanternTransforms[i].localPosition;
            }

            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnSpecialEventTriggered += HandleEventTriggered;
                hub.OnResetVisualsRequested += _ => ResetAllEvents();
            }
        }

        private void OnDestroy()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null) hub.OnSpecialEventTriggered -= HandleEventTriggered;
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;
            var core = hub.Core;

            // Fireworks bursts + sky flash
            if (fireworksParticles != null)
            {
                var em = fireworksParticles.emission;
                em.rateOverTime = core.FireworksActive ? 9.5f : 0f;
                if (core.FireworksActive && Time.time >= _nextFireworkBurst)
                {
                    _nextFireworkBurst = Time.time + Random.Range(1.2f, 2.2f);
                    fireworksParticles.Emit(36);
                    if (fireworkAudioSource != null && fireworkAudioSource.clip != null)
                        fireworkAudioSource.PlayOneShot(fireworkAudioSource.clip, 0.65f);
                    if (fireworksFlashLight != null)
                    {
                        fireworksFlashLight.enabled = true;
                        fireworksFlashLight.color = Color.HSVToRGB(Random.value, 0.82f, 1f);
                        fireworksFlashLight.intensity = 18f;
                    }
                }
            }
            if (fireworksFlashLight != null && fireworksFlashLight.enabled)
            {
                fireworksFlashLight.intensity = Mathf.MoveTowards(fireworksFlashLight.intensity, 0f, Time.deltaTime * 28f);
                if (fireworksFlashLight.intensity <= 0.05f) fireworksFlashLight.enabled = false;
            }

            // Rising sky lanterns over Celebration Plaza & Highland Lake
            if (skyLanternsGroup != null)
            {
                bool showLanterns = core.LanternsActive;
                if (skyLanternsGroup.gameObject.activeSelf != showLanterns)
                    skyLanternsGroup.gameObject.SetActive(showLanterns);
                if (showLanterns)
                {
                    float windRad = core.WindDirectionDeg * Mathf.Deg2Rad;
                    Vector3 drift = new Vector3(Mathf.Sin(windRad), 0f, Mathf.Cos(windRad)) * (1.2f + core.WindStrength * 8f);
                    for (int i = 0; i < _lanternTransforms.Count; i++)
                    {
                        float cycle = Mathf.Repeat(Time.time * 0.08f + i * 0.13f, 1f);
                        Vector3 p = _lanternBasePos[i] + new Vector3(
                            Mathf.Sin(Time.time + i) * 1.4f + drift.x * cycle * 8f,
                            cycle * 55f,
                            Mathf.Cos(Time.time * 0.8f + i) * 1.4f + drift.z * cycle * 8f);
                        _lanternTransforms[i].localPosition = p;
                    }
                }
            }

            if (rainbowArcVisual != null && rainbowArcVisual.activeSelf != core.RainbowActive)
                rainbowArcVisual.SetActive(core.RainbowActive);

            if (festivalDecorGroup != null)
            {
                bool showFest = core.FestivalActive || core.CelebrationLightsActive;
                if (festivalDecorGroup.activeSelf != showFest) festivalDecorGroup.SetActive(showFest);
            }

            if (meteorShowerParticles != null)
            {
                var em = meteorShowerParticles.emission;
                em.rateOverTime = core.MeteorShowerActive ? 3.5f : 0f;
            }
        }

        private void HandleEventTriggered(SpecialEventType evt, bool on)
        {
            if (evt == SpecialEventType.Fireworks && on && fireworksParticles != null)
            {
                fireworksParticles.Play();
                _nextFireworkBurst = Time.time;
            }
        }

        public void ResetAllEvents()
        {
            if (fireworksFlashLight != null) fireworksFlashLight.enabled = false;
            if (skyLanternsGroup != null)
            {
                skyLanternsGroup.gameObject.SetActive(false);
                for (int i = 0; i < _lanternTransforms.Count; i++)
                    _lanternTransforms[i].localPosition = _lanternBasePos[i];
            }
            if (rainbowArcVisual != null) rainbowArcVisual.SetActive(false);
            if (festivalDecorGroup != null) festivalDecorGroup.SetActive(false);
        }
    }
}
