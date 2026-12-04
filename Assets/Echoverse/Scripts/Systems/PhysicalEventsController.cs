using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Systems
{
    /// <summary>
    /// Spawns and simulates dynamic mountain rockfalls with Rigidbody boulders, dust bursts,
    /// water impact splashes, persistent settled debris, and clean clearing/reset.
    /// </summary>
    public sealed class PhysicalEventsController : MonoBehaviour
    {
        public GameObject rockfallBoulderPrefab;
        public Transform mountainChuteOrigin;
        public Transform drainageChuteOrigin;
        public ParticleSystem rockfallDustParticles;
        public ParticleSystem rockSplashParticles;
        public AudioSource impactAudioSource;

        private readonly List<GameObject> _spawnedBoulders = new List<GameObject>();

        private void Awake()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnRockfallRequested += SpawnRockfall;
                hub.OnClearDebrisRequested += ClearSpawnedDebris;
                hub.OnResetVisualsRequested += _ => ClearSpawnedDebris();
            }
        }

        private void OnDestroy()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnRockfallRequested -= SpawnRockfall;
                hub.OnClearDebrisRequested -= ClearSpawnedDebris;
            }
        }

        public void SpawnRockfall(bool towardDrainage)
        {
            if (rockfallBoulderPrefab == null) return;

            Vector3 spawnBase = towardDrainage && drainageChuteOrigin != null
                ? drainageChuteOrigin.position
                : (mountainChuteOrigin != null ? mountainChuteOrigin.position : new Vector3(-58f, 44f, 152f));

            if (rockfallDustParticles != null)
            {
                rockfallDustParticles.transform.position = spawnBase + Vector3.down * 4f;
                rockfallDustParticles.Emit(48);
            }

            for (int i = 0; i < 6; i++)
            {
                Vector3 offset = new Vector3((i - 2.5f) * 2.1f, i * 0.8f, (i % 3) * 1.6f);
                var go = Instantiate(rockfallBoulderPrefab, spawnBase + offset, Quaternion.Euler(i * 37f, i * 61f, i * 19f), transform);
                go.name = $"RockfallBoulder_{_spawnedBoulders.Count}";
                float s = Random.Range(0.85f, 1.45f);
                go.transform.localScale = Vector3.one * s;

                var rb = go.GetComponent<Rigidbody>();
                if (rb == null) rb = go.AddComponent<Rigidbody>();
                rb.mass = 650f * s;
                rb.linearDamping = 0.25f;
                rb.angularDamping = 0.55f;
                Vector3 kick = towardDrainage
                    ? new Vector3(Random.Range(-1.2f, 1.6f), -1.8f, Random.Range(-11f, -7f))
                    : new Vector3(Random.Range(2f, 4.5f), -1.5f, Random.Range(-12f, -7f));
                rb.linearVelocity = kick;

                var io = go.GetComponent<InteractableWorldObject>();
                if (io == null) io = go.AddComponent<InteractableWorldObject>();
                io.Configure(go.name, "Rockfall Boulder Debris", WorldObjectCategory.RockfallOrTerrain,
                    towardDrainage ? WorldRegionId.G_RoadsAndBridges : WorldRegionId.A_MountainRange,
                    "Dislodged mountain boulder resting on valley terrain.");

                _spawnedBoulders.Add(go);
            }

            if (impactAudioSource != null && impactAudioSource.clip != null)
            {
                impactAudioSource.transform.position = spawnBase;
                impactAudioSource.PlayOneShot(impactAudioSource.clip, 0.85f);
            }

            if (rockSplashParticles != null && !towardDrainage)
            {
                rockSplashParticles.Emit(24);
            }
        }

        public void ClearSpawnedDebris()
        {
            for (int i = 0; i < _spawnedBoulders.Count; i++)
            {
                if (_spawnedBoulders[i] != null) Destroy(_spawnedBoulders[i]);
            }
            _spawnedBoulders.Clear();
        }
    }
}
