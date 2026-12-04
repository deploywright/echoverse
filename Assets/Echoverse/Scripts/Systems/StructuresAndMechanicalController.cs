using System;
using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Systems
{
    [Serializable]
    public sealed class BuoyantObjectEntry
    {
        public string ObjectId;
        public Transform Transform;
        public bool IsLakeBody;
        public Vector3 AnchorPos;
        public float TetherRadius = 2.4f;
        public bool DriftsDownstream;
        public float Phase;
    }

    /// <summary>
    /// Controls all mechanical machines (Windmill, Watermill, Water Gate, Bell Tower),
    /// interactive structures (Doors, Shutters, Street Lanterns, Glowing Windows),
    /// wind-driven objects (Flags, Banners, Wind Chimes), and local-water buoyant props.
    /// </summary>
    public sealed class StructuresAndMechanicalController : MonoBehaviour
    {
        [Header("Mechanical Systems")]
        public Transform windmillBody;
        public Transform windmillRotor;
        public Transform watermillWheelRotor;
        public Transform waterGateLeaf;
        public Vector3 waterGateClosedLocalPos = new Vector3(0f, 1.05f, 0f);
        public Vector3 waterGateOpenLocalPos = new Vector3(0f, 3.15f, 0f);
        public Transform bellPivot;
        public AudioSource bellAudioSource;
        public AudioSource millCreakAudioSource;

        [Header("Interactive Structures")]
        public List<Transform> hingedDoors = new List<Transform>();
        public List<Transform> hingedFenceGates = new List<Transform>();
        public List<Transform> windShutters = new List<Transform>();
        public List<ParticleSystem> roofRainDripEmitters = new List<ParticleSystem>();
        public List<Light> streetAndInteriorLights = new List<Light>();
        public List<Renderer> windowEmissionRenderers = new List<Renderer>();
        public Color warmWindowColor = new Color(1.0f, 0.72f, 0.32f);

        [Header("Interactive Objects & Buoyancy")]
        public List<Transform> windFlagsAndBanners = new List<Transform>();
        public List<Transform> windChimes = new List<Transform>();
        public List<Transform> hangingSwayObjects = new List<Transform>();
        public AudioSource windChimeAudioSource;
        public List<BuoyantObjectEntry> buoyantObjects = new List<BuoyantObjectEntry>();

        private float _lastDoorDeg;
        private bool _bellWasRinging;
        private MaterialPropertyBlock _winMpb;
        private float[] _lightBaseIntensities;

        private static readonly int PropEmission = Shader.PropertyToID("emissiveFactor");
        private static readonly int PropUrpEmission = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            _winMpb = new MaterialPropertyBlock();
            _lightBaseIntensities = new float[streetAndInteriorLights.Count];
            for (int i = 0; i < streetAndInteriorLights.Count; i++)
                _lightBaseIntensities[i] = streetAndInteriorLights[i] != null ? streetAndInteriorLights[i].intensity : 2.5f;
        }

        private void Start()
        {
            if (WorldEngineHub.Instance != null && WorldEngineHub.Instance.Core != null)
                WorldEngineHub.Instance.Core.FloatingDebrisCount = buoyantObjects.Count;
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;
            var core = hub.Core;
            float dt = Time.deltaTime * (core.LegacyEngine.Clock.IsPaused ? 0f : Mathf.Min(6f, core.LegacyEngine.Clock.TimeScale));

            StepMechanicals(core, dt);
            StepStructures(core, dt);
            StepWindObjectsAndBuoyancy(core, dt);
        }

        private void StepMechanicals(WorldSimulationCore core, float dt)
        {
            if (windmillRotor != null && core.WindmillRpm > 0.05f)
            {
                float degPerSec = core.WindmillRpm * 6f;
                windmillRotor.Rotate(Vector3.forward, degPerSec * dt, Space.Self);
            }

            if (watermillWheelRotor != null && core.WaterwheelRpm > 0.05f)
            {
                float degPerSec = core.WaterwheelRpm * 6f;
                watermillWheelRotor.Rotate(Vector3.right, -degPerSec * dt, Space.Self);
            }

            if (waterGateLeaf != null)
            {
                Vector3 targetPos = Vector3.Lerp(waterGateClosedLocalPos, waterGateOpenLocalPos, core.WaterGateOpening);
                waterGateLeaf.localPosition = Vector3.MoveTowards(waterGateLeaf.localPosition, targetPos, Time.deltaTime * 3.5f);
            }

            if (bellPivot != null)
            {
                if (core.BellRinging)
                {
                    if (!_bellWasRinging && bellAudioSource != null && !bellAudioSource.isPlaying)
                        bellAudioSource.Play();
                    _bellWasRinging = true;
                    float swing = Mathf.Sin(Time.time * 9.5f) * 24f;
                    bellPivot.localRotation = Quaternion.Euler(swing, 0f, 0f);
                }
                else
                {
                    _bellWasRinging = false;
                    bellPivot.localRotation = Quaternion.Slerp(bellPivot.localRotation, Quaternion.identity, Time.deltaTime * 5f);
                }
            }

            if (millCreakAudioSource != null && millCreakAudioSource.clip != null)
            {
                float machAct = Mathf.Clamp01(Mathf.Max(core.WindmillRpm, core.WaterwheelRpm) / 28f);
                if (machAct > 0.08f && millCreakAudioSource.clip.loadState == AudioDataLoadState.Unloaded)
                    millCreakAudioSource.clip.LoadAudioData();
                millCreakAudioSource.volume = Mathf.MoveTowards(millCreakAudioSource.volume, machAct * 0.28f, Time.deltaTime * 0.8f);
                if (machAct > 0.08f && !millCreakAudioSource.isPlaying) millCreakAudioSource.Play();
                else if (machAct <= 0.05f && millCreakAudioSource.isPlaying && millCreakAudioSource.volume <= 0.01f) millCreakAudioSource.Pause();
            }
        }

        private void StepStructures(WorldSimulationCore core, float dt)
        {
            float targetDoorDeg = core.DoorsOpen ? 82f : 0f;
            _lastDoorDeg = Mathf.MoveTowards(_lastDoorDeg, targetDoorDeg, Time.deltaTime * 160f);
            for (int i = 0; i < hingedDoors.Count; i++)
            {
                if (hingedDoors[i] != null)
                    hingedDoors[i].localRotation = Quaternion.Euler(0f, _lastDoorDeg, 0f);
            }
            for (int i = 0; i < hingedFenceGates.Count; i++)
            {
                if (hingedFenceGates[i] != null)
                    hingedFenceGates[i].localRotation = Quaternion.Euler(0f, _lastDoorDeg * 0.9f, 0f);
            }
            for (int i = 0; i < roofRainDripEmitters.Count; i++)
            {
                var ps = roofRainDripEmitters[i];
                if (ps == null) continue;
                var em = ps.emission;
                em.rateOverTime = core.RainIntensity > 0.12f ? core.RainIntensity * 38f : 0f;
            }

            for (int i = 0; i < windShutters.Count; i++)
            {
                if (windShutters[i] != null)
                {
                    float offset = Mathf.Sin(Time.time * 3.8f + i * 1.4f) * (core.WindStrength * 16f);
                    windShutters[i].localRotation = Quaternion.Euler(0f, offset, 0f);
                }
            }

            float musicPulse = core.MusicPlaying ? (core.MusicEnergy * core.MusicReactionIntensity * 0.45f) : 0f;
            bool lightsOn = core.VillageLightsOn;
            for (int i = 0; i < streetAndInteriorLights.Count; i++)
            {
                var l = streetAndInteriorLights[i];
                if (l == null) continue;
                l.enabled = lightsOn;
                if (lightsOn)
                {
                    float baseI = (i < _lightBaseIntensities.Length) ? _lightBaseIntensities[i] : 2.6f;
                    l.intensity = baseI * (1f + musicPulse);
                }
            }

            Color emCol = lightsOn ? warmWindowColor * (1.8f + musicPulse * 1.6f) : Color.black;
            _winMpb.SetColor(PropEmission, emCol);
            _winMpb.SetColor(PropUrpEmission, emCol);
            for (int i = 0; i < windowEmissionRenderers.Count; i++)
            {
                var r = windowEmissionRenderers[i];
                if (r == null) continue;
                var mats = r.sharedMaterials;
                for (int mIdx = 0; mIdx < mats.Length; mIdx++)
                {
                    var sm = mats[mIdx];
                    if (sm != null && sm.name.IndexOf("Window", StringComparison.OrdinalIgnoreCase) >= 0)
                        r.SetPropertyBlock(_winMpb, mIdx);
                }
            }
        }

        private void StepWindObjectsAndBuoyancy(WorldSimulationCore core, float dt)
        {
            float wStr = core.WindStrength + core.WindGustStrength * 0.45f;
            for (int i = 0; i < windFlagsAndBanners.Count; i++)
            {
                var f = windFlagsAndBanners[i];
                if (f == null) continue;
                float flutter = Mathf.Sin(Time.time * (3.5f + wStr * 10f) + i * 1.1f) * (4f + wStr * 14f);
                f.rotation = Quaternion.Euler(flutter * 0.25f, core.WindDirectionDeg + flutter * 0.6f, wStr * 12f + flutter * 0.2f);
            }

            for (int i = 0; i < windChimes.Count; i++)
            {
                var ch = windChimes[i];
                if (ch == null) continue;
                float sway = Mathf.Sin(Time.time * (2.5f + wStr * 6f) + i) * (wStr * 22f);
                ch.localRotation = Quaternion.Euler(sway, 0f, sway * 0.6f);
            }
            for (int i = 0; i < hangingSwayObjects.Count; i++)
            {
                var hObj = hangingSwayObjects[i];
                if (hObj == null) continue;
                float sway = Mathf.Sin(Time.time * (1.8f + wStr * 5f) + i * 1.7f) * (3f + wStr * 18f);
                hObj.localRotation = Quaternion.Euler(sway, 0f, sway * 0.5f);
            }
            if (windChimeAudioSource != null)
            {
                float targetVol = wStr > 0.28f ? Mathf.Clamp01((wStr - 0.25f) * 0.7f) : 0f;
                windChimeAudioSource.volume = Mathf.MoveTowards(windChimeAudioSource.volume, targetVol, Time.deltaTime * 1.5f);
                if (targetVol > 0.05f && !windChimeAudioSource.isPlaying) windChimeAudioSource.Play();
                else if (targetVol <= 0.01f && windChimeAudioSource.isPlaying && windChimeAudioSource.volume <= 0.01f) windChimeAudioSource.Pause();
            }

            float iceFreeze = core.SurfaceIceCoverage;
            for (int i = 0; i < buoyantObjects.Count; i++)
            {
                var b = buoyantObjects[i];
                if (b.Transform == null) continue;
                Vector3 pos = b.Transform.position;

                if (b.DriftsDownstream && dt > 0f && iceFreeze < 0.7f)
                {
                    pos.z -= core.RiverFlow * 1.8f * dt;
                    if (pos.z < -230f) pos.z = 48f;
                    pos.x = WorldTopology.GetRiverCenterX(pos.z) + Mathf.Sin(b.Phase) * 3.5f;
                }
                else
                {
                    // Gentle tethered sway on lake/river dock
                    float ang = Time.time * 0.45f + b.Phase;
                    pos.x = b.AnchorPos.x + Mathf.Sin(ang) * Mathf.Min(0.45f, b.TetherRadius * 0.2f) * (1f - iceFreeze);
                    pos.z = b.AnchorPos.z + Mathf.Cos(ang * 0.8f) * Mathf.Min(0.35f, b.TetherRadius * 0.2f) * (1f - iceFreeze);
                }

                float waterY = b.IsLakeBody
                    ? WorldTopology.HighlandLakeBaseSurfaceY + (core.HighlandLakeLevel - 0.85f) * 1.45f
                    : WorldTopology.GetRiverBaseSurfaceY(pos.z) + (core.RiverFlow - 0.55f) * 0.85f;
                float bedY = WorldTopology.SampleHeight(pos.x, pos.z);
                float waterDepthHere = waterY - bedY;
                bool floating = waterDepthHere > 0.22f && iceFreeze < 0.85f;
                float bob = floating ? Mathf.Sin(Time.time * 2.1f + b.Phase) * (0.05f + core.WindStrength * 0.07f) : 0f;
                pos.y = Mathf.Max(bedY + 0.02f, waterY - 0.10f) + bob;

                b.Transform.position = pos;
                float roll = floating ? Mathf.Sin(Time.time * 1.7f + b.Phase) * (1.8f + core.WindStrength * 4.5f) : 0f;
                float pitch = floating ? Mathf.Cos(Time.time * 1.4f + b.Phase) * (1.4f + core.WindStrength * 2.5f) : 0f;
                b.Transform.localRotation = Quaternion.Euler(pitch, b.Transform.localEulerAngles.y, roll);
            }
        }
    }
}
