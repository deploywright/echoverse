using System;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Systems
{
    [Serializable]
    public sealed class FireSourceRig
    {
        public string FireId;
        public bool IsSheltered;
        public ParticleSystem FlameParticles;
        public ParticleSystem SmokeParticles;
        public ParticleSystem EmberParticles;
        public Light FireLight;
        public float BaseLightIntensity = 4.8f;
    }

    /// <summary>
    /// Controls exposed and sheltered fire sources, wind-deflected smoke plumes, embers,
    /// flickering local firelight, and rain extinguishment.
    /// </summary>
    public sealed class FireAndSmokeController : MonoBehaviour
    {
        public FireSourceRig exposedCampfire;
        public FireSourceRig shelteredHearth;
        public FireSourceRig nearbyBrushFire;
        public ParticleSystem innChimneySmoke;
        public ParticleSystem blacksmithChimneySmoke;
        public ParticleSystem campfireSteamParticles;
        public Renderer[] scorchableVegetationNearCamp;
        public AudioSource fireCrackleAudioSource;

        private MaterialPropertyBlock _scorchMpb;
        private bool _lastScorched;

        private void Awake() => _scorchMpb = new MaterialPropertyBlock();

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;
            var core = hub.Core;

            float windRad = core.WindDirectionDeg * Mathf.Deg2Rad;
            Vector3 windVel = new Vector3(Mathf.Sin(windRad), 0f, Mathf.Cos(windRad)) * (1.2f + core.WindStrength * 8.5f);

            UpdateFireRig(exposedCampfire, core.ExposedCampfireLit, core.ExposedCampfireStrength, windVel, core.RainIntensity);
            UpdateFireRig(shelteredHearth, core.ShelteredHearthLit, core.ShelteredHearthStrength, windVel * 0.45f, 0f);
            UpdateFireRig(nearbyBrushFire, core.NearbyBrushFireLit, core.NearbyBrushFireStrength, windVel, core.RainIntensity);

            if (fireCrackleAudioSource != null && fireCrackleAudioSource.clip != null)
            {
                float maxStr = Mathf.Max(
                    core.ExposedCampfireLit ? core.ExposedCampfireStrength : 0f,
                    core.ShelteredHearthLit ? core.ShelteredHearthStrength * 0.85f : 0f);
                if (maxStr > 0.04f && fireCrackleAudioSource.clip.loadState == AudioDataLoadState.Unloaded)
                    fireCrackleAudioSource.clip.LoadAudioData();
                fireCrackleAudioSource.volume = Mathf.MoveTowards(fireCrackleAudioSource.volume, maxStr * 0.65f, Time.deltaTime * 1.5f);
                if (maxStr > 0.04f && !fireCrackleAudioSource.isPlaying) fireCrackleAudioSource.Play();
                else if (maxStr <= 0.02f && fireCrackleAudioSource.isPlaying && fireCrackleAudioSource.volume <= 0.015f) fireCrackleAudioSource.Pause();
            }

            UpdateSmokeStream(innChimneySmoke, core.VillageHearthLit, 0.8f, windVel + Vector3.up * 2.4f);
            UpdateSmokeStream(blacksmithChimneySmoke, core.BlacksmithForgeLit, 1.0f, windVel + Vector3.up * 2.8f);
            UpdateSmokeStream(campfireSteamParticles, core.CampfireSteamIntensity > 0.05f, core.CampfireSteamIntensity, windVel * 0.4f + Vector3.up * 2.5f);

            if (scorchableVegetationNearCamp != null && _lastScorched != core.VegetationScorchedNearCamp)
            {
                _lastScorched = core.VegetationScorchedNearCamp;
                Color tint = _lastScorched ? new Color(0.18f, 0.14f, 0.12f, 1f) : Color.white;
                _scorchMpb.SetColor("_BaseColor", tint);
                _scorchMpb.SetColor("baseColorFactor", tint);
                for (int i = 0; i < scorchableVegetationNearCamp.Length; i++)
                {
                    if (scorchableVegetationNearCamp[i] != null)
                        scorchableVegetationNearCamp[i].SetPropertyBlock(_lastScorched ? _scorchMpb : null);
                }
            }
        }

        private static void UpdateFireRig(FireSourceRig rig, bool lit, float strength, Vector3 windVel, float rain)
        {
            if (rig == null) return;
            float s = lit ? Mathf.Clamp01(strength) : 0f;

            if (rig.FlameParticles != null)
            {
                var em = rig.FlameParticles.emission;
                em.rateOverTime = s > 0.02f ? 28f * s : 0f;
            }
            if (rig.EmberParticles != null)
            {
                var em = rig.EmberParticles.emission;
                em.rateOverTime = s > 0.1f ? 14f * s : 0f;
                var v = rig.EmberParticles.velocityOverLifetime;
                v.enabled = true;
                v.x = windVel.x * 1.15f;
                v.z = windVel.z * 1.15f;
                v.y = 2.6f;
            }
            // Emit light steam/residual smoke right after rain puts out fire
            bool smoldering = !lit && rain > 0.15f && rig.SmokeParticles != null;
            float smokeStrength = s > 0.02f ? s : (smoldering ? 0.35f : 0f);
            UpdateSmokeStream(rig.SmokeParticles, smokeStrength > 0.02f, smokeStrength, windVel + Vector3.up * 2.1f);

            if (rig.FireLight != null)
            {
                float flicker = 0.85f + 0.30f * Mathf.PerlinNoise(Time.time * 8.5f, rig.GetHashCode() * 0.17f);
                rig.FireLight.enabled = s > 0.02f;
                rig.FireLight.intensity = rig.BaseLightIntensity * s * flicker;
            }
        }

        private static void UpdateSmokeStream(ParticleSystem ps, bool active, float strength, Vector3 velocity)
        {
            if (ps == null) return;
            var em = ps.emission;
            em.rateOverTime = active ? (16f * Mathf.Clamp01(strength)) : 0f;
            var v = ps.velocityOverLifetime;
            v.enabled = true;
            v.x = velocity.x;
            v.y = velocity.y;
            v.z = velocity.z;
        }
    }
}
