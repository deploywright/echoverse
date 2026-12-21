using System;
using System.Collections.Generic;
using Echoverse.World;
using UnityEngine;

namespace Echoverse.Systems
{
    [Serializable]
    public sealed class ManagedTreeEntry
    {
        public string TreeId;
        public Transform Root;
        public Transform TopplePivot; // Null if not fallable
        public bool IsDeciduous;
        public GameObject StandardVisual;
        public GameObject SnowVisual; // Optional winter snow-covered mesh
        public Renderer[] FoliageRenderers;
        public Vector3 FallDirection = new Vector3(1f, 0f, 0.25f);
        public bool BlocksDrainage;
        [HideInInspector] public bool HasFallen;
        [HideInInspector] public float FallProgress;
        [HideInInspector] public float WindPhase;
    }

    [Serializable]
    public sealed class BreakableBranchEntry
    {
        public string BranchId;
        public Transform BranchTransform;
        public Vector3 RestLocalPosition;
        public Quaternion RestLocalRotation;
        public Vector3 LandingWorldPos;
        [HideInInspector] public bool HasSnapped;
    }

    /// <summary>
    /// Handles seasonal vegetation coloration, winter snow canopy swaps, continuous wind sway,
    /// autumn falling leaf emitters, and persistent fallable trees & breakable branches.
    /// </summary>
    public sealed class ValleyVegetationController : MonoBehaviour
    {
        public List<ManagedTreeEntry> trees = new List<ManagedTreeEntry>();
        public List<BreakableBranchEntry> breakableBranches = new List<BreakableBranchEntry>();
        public ParticleSystem fallingLeavesParticles;
        public AudioSource treeImpactAudioSource;

        private MaterialPropertyBlock _mpb;
        private SeasonType _lastSeason = (SeasonType)(-1);
        private bool _lastSnowActive;
        private float _gustTimer;
        private readonly Dictionary<Renderer, Color[]> _origSlotColors = new Dictionary<Renderer, Color[]>();

        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropGltfColor = Shader.PropertyToID("baseColorFactor");

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            CacheOriginalColors();
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnTreeFallRequested += HandleTreeFallRequested;
                hub.OnBranchBreakRequested += HandleBranchBreakRequested;
                hub.OnResetVisualsRequested += _ => ResetAllVegetation();
            }
        }

        // A runtime canopy can replace a material after Awake. Keep seasonal
        // overrides relative to the replacement rather than the imported tint.
        public void SetCanopyBase(Renderer renderer, int slot, Color tint)
        {
            if (!_origSlotColors.TryGetValue(renderer, out var colors) || slot < 0 || slot >= colors.Length) return;
            colors[slot] = tint;
            _lastSeason = (SeasonType)(-1);
        }

        private void CacheOriginalColors()
        {
            for (int i = 0; i < trees.Count; i++)
            {
                var rends = trees[i].FoliageRenderers;
                if (rends == null) continue;
                for (int r = 0; r < rends.Length; r++)
                {
                    var rend = rends[r];
                    if (rend == null || _origSlotColors.ContainsKey(rend)) continue;
                    var mats = rend.sharedMaterials;
                    var cols = new Color[mats.Length];
                    for (int m = 0; m < mats.Length; m++)
                    {
                        var mat = mats[m];
                        if (mat != null && mat.HasProperty(PropGltfColor)) cols[m] = mat.GetColor(PropGltfColor);
                        else if (mat != null && mat.HasProperty(PropBaseColor)) cols[m] = mat.GetColor(PropBaseColor);
                        else cols[m] = Color.white;
                    }
                    _origSlotColors[rend] = cols;
                }
            }
        }

        private void OnDestroy()
        {
            var hub = WorldEngineHub.Instance;
            if (hub != null)
            {
                hub.OnTreeFallRequested -= HandleTreeFallRequested;
                hub.OnBranchBreakRequested -= HandleBranchBreakRequested;
            }
        }

        private void Update()
        {
            var hub = WorldEngineHub.Instance;
            if (hub == null || hub.Core == null) return;
            var core = hub.Core;

            bool snowCanopy = core.SnowAccumulation > 0.35f || (core.Season == SeasonType.Winter && core.SnowIntensity > 0.1f);
            if (_lastSeason != core.Season || _lastSnowActive != snowCanopy)
            {
                ApplySeasonalAppearance(core.Season, snowCanopy);
                _lastSeason = core.Season;
                _lastSnowActive = snowCanopy;
            }

            float wind = core.WindStrength + core.WindGustStrength * 0.5f;
            float windRad = core.WindDirectionDeg * Mathf.Deg2Rad;
            Vector3 windAxis = new Vector3(-Mathf.Cos(windRad), 0f, Mathf.Sin(windRad));
            float t = Time.time;

            for (int i = 0; i < trees.Count; i++)
            {
                var tr = trees[i];
                if (tr.Root == null) continue;

                if (tr.HasFallen && tr.TopplePivot != null)
                {
                    if (tr.FallProgress < 1f)
                    {
                        float prev = tr.FallProgress;
                        tr.FallProgress = Mathf.Min(1f, tr.FallProgress + Time.deltaTime * 0.95f);
                        float ease = tr.FallProgress * tr.FallProgress;
                        tr.TopplePivot.localRotation = Quaternion.AngleAxis(ease * 84f, tr.FallDirection.normalized);
                        if (prev < 0.95f && tr.FallProgress >= 0.95f && treeImpactAudioSource != null && treeImpactAudioSource.clip != null)
                        {
                            treeImpactAudioSource.transform.position = tr.Root.position;
                            treeImpactAudioSource.PlayOneShot(treeImpactAudioSource.clip, 0.85f);
                        }
                    }
                    continue;
                }

                // Gentle wind sway on trees
                if (wind > 0.02f)
                {
                    float sway = (Mathf.Sin(t * (1.2f + wind * 2.5f) + tr.WindPhase) * 0.5f + 0.5f) * wind * 4.2f;
                    tr.Root.localRotation = Quaternion.AngleAxis(sway, windAxis);
                }
            }

            // Storm wind can snap an intact breakable branch when wind > 0.88 sustained
            if (core.WindStrength > 0.88f)
            {
                _gustTimer += Time.deltaTime * core.LegacyEngine.Clock.TimeScale;
                if (_gustTimer > 8f)
                {
                    _gustTimer = 0f;
                    HandleBranchBreakRequested(string.Empty);
                }
            }
            else
            {
                _gustTimer = 0f;
            }

            if (fallingLeavesParticles != null)
            {
                var em = fallingLeavesParticles.emission;
                bool activeLeaves = core.Season == SeasonType.Autumn || (core.WindStrength > 0.55f && core.Season != SeasonType.Winter);
                em.rateOverTime = activeLeaves ? (12f + core.WindStrength * 65f) : 0f;
                var v = fallingLeavesParticles.velocityOverLifetime;
                v.enabled = true;
                v.x = Mathf.Sin(windRad) * (1.5f + core.WindStrength * 8f);
                v.z = Mathf.Cos(windRad) * (1.5f + core.WindStrength * 8f);
                v.y = -1.6f;
            }
        }

        private void ApplySeasonalAppearance(SeasonType season, bool showSnow)
        {
            Color springDecid = new Color(1.02f, 1.12f, 0.92f);
            Color summerDecid = new Color(0.92f, 1.04f, 0.86f);
            Color winterFrost = new Color(0.82f, 0.88f, 0.96f);

            for (int i = 0; i < trees.Count; i++)
            {
                var tr = trees[i];
                if (tr.StandardVisual != null && tr.SnowVisual != null)
                {
                    tr.SnowVisual.SetActive(showSnow);
                    tr.StandardVisual.SetActive(!showSnow);
                }

                if (tr.FoliageRenderers == null) continue;
                Color mult = Color.white;
                if (tr.IsDeciduous)
                {
                    if (season == SeasonType.Spring) mult = springDecid;
                    else if (season == SeasonType.Summer) mult = summerDecid;
                    else if (season == SeasonType.Autumn)
                    {
                        int h = i % 3;
                        mult = h == 0 ? new Color(1.95f, 1.25f, 0.36f)
                             : h == 1 ? new Color(1.78f, 0.82f, 0.28f)
                                      : new Color(1.48f, 0.52f, 0.24f);
                    }
                    else if (season == SeasonType.Winter) mult = winterFrost;
                }
                else if (season == SeasonType.Autumn)
                {
                    mult = new Color(0.90f, 0.96f, 0.84f);
                }
                if (showSnow) mult = Color.Lerp(mult, new Color(1.38f, 1.44f, 1.54f), 0.58f);

                for (int r = 0; r < tr.FoliageRenderers.Length; r++)
                {
                    var rend = tr.FoliageRenderers[r];
                    if (rend == null) continue;
                    var mats = rend.sharedMaterials;
                    if (!_origSlotColors.TryGetValue(rend, out var origCols)) continue;

                    for (int m = 0; m < mats.Length; m++)
                    {
                        var mat = mats[m];
                        if (mat == null) continue;
                        string mn = mat.name.ToLowerInvariant();
                        bool isFoliage = mn.Contains("green") || mn.Contains("orange") || mn.Contains("leaf") || mn.Contains("treeleaf") || mn.Contains("twig") || mn.Contains("leaves");
                        if (!isFoliage) continue;

                        Color c = origCols[m] * mult;
                        c.a = origCols[m].a;
                        _mpb.Clear();
                        _mpb.SetColor(PropBaseColor, c);
                        _mpb.SetColor(PropGltfColor, c);
                        rend.SetPropertyBlock(_mpb, m);
                    }
                }
            }
        }

        private void HandleTreeFallRequested(string treeId)
        {
            ManagedTreeEntry chosen = null;
            for (int i = 0; i < trees.Count; i++)
            {
                var tr = trees[i];
                if (tr.TopplePivot == null || tr.HasFallen) continue;
                if (!string.IsNullOrEmpty(treeId) && tr.TreeId != treeId) continue;
                chosen = tr;
                break;
            }
            if (chosen == null) return;
            chosen.HasFallen = true;
            chosen.FallProgress = 0f;
            if (chosen.BlocksDrainage && WorldEngineHub.Instance != null)
            {
                WorldEngineHub.Instance.Core.SetDrainageObstruction(true, $"Fallen tree ({chosen.TreeId}) blocking culvert");
            }
        }

        private void HandleBranchBreakRequested(string branchId)
        {
            for (int i = 0; i < breakableBranches.Count; i++)
            {
                var b = breakableBranches[i];
                if (b.HasSnapped || b.BranchTransform == null) continue;
                if (!string.IsNullOrEmpty(branchId) && b.BranchId != branchId) continue;
                b.HasSnapped = true;
                b.BranchTransform.position = b.LandingWorldPos;
                b.BranchTransform.rotation = Quaternion.Euler(14f, i * 47f, 78f);
                return;
            }
        }

        public void ResetAllVegetation()
        {
            _lastSeason = (SeasonType)(-1);
            for (int i = 0; i < trees.Count; i++)
            {
                trees[i].HasFallen = false;
                trees[i].FallProgress = 0f;
                if (trees[i].TopplePivot != null) trees[i].TopplePivot.localRotation = Quaternion.identity;
            }
            for (int i = 0; i < breakableBranches.Count; i++)
            {
                var b = breakableBranches[i];
                b.HasSnapped = false;
                if (b.BranchTransform != null)
                {
                    b.BranchTransform.localPosition = b.RestLocalPosition;
                    b.BranchTransform.localRotation = b.RestLocalRotation;
                }
            }
        }
    }
}
