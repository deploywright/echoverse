using Echoverse.Core;
using UnityEngine;

namespace Echoverse.Environment
{
    /// <summary>
    /// Updates physical water surface heights, turbidity, flow velocity, and culvert debris obstruction
    /// strictly from simulation snapshot values.
    /// </summary>
    public sealed class WaterLevelPresenter : MonoBehaviour
    {
        [Header("Water Surface Transforms & Renderers")]
        [SerializeField] private Transform riverTransform;
        [SerializeField] private Renderer riverRenderer;
        [SerializeField] private Transform channelTransform;
        [SerializeField] private Renderer channelRenderer;
        [SerializeField] private Transform roadFloodTransform;
        [SerializeField] private Renderer roadFloodRenderer;

        [Header("Culvert Debris Obstruction")]
        [SerializeField] private Transform obstructionDebrisGroup;
        [SerializeField] private Vector3 debrisClearedOffset = new Vector3(-3.8f, 0.65f, 2.5f);
        [SerializeField] private Vector3 debrisBlockedLocalPos = new Vector3(6.2f, 0.72f, -3.3f);

        [Header("Base Elevations")]
        [SerializeField] private float riverBedY = -0.04f;
        [SerializeField] private float channelWaterZeroY = 0.08f;
        [SerializeField] private float roadFloodZeroY = 0.90f;

        private static readonly int MudFactorId = Shader.PropertyToID("_MudFactor");
        private static readonly int FlowSpeedId = Shader.PropertyToID("_FlowSpeed");
        private static readonly int VisibilityAlphaId = Shader.PropertyToID("_VisibilityAlpha");

        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
        }

        public void ApplySnapshot(SimulationSnapshot snapshot)
        {
            if (snapshot == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            var z02 = snapshot.GetZone(ZoneId.Z02_ForestSlope);
            var z03 = snapshot.GetZone(ZoneId.Z03_LowRoad);
            var z04 = snapshot.GetZone(ZoneId.Z04_DrainageChannel);
            var z05 = snapshot.GetZone(ZoneId.Z05_River);

            // 1. River surface (Z05)
            if (riverTransform != null)
            {
                Vector3 pos = riverTransform.localPosition;
                pos.y = riverBedY + z05.WaterLevel;
                riverTransform.localPosition = pos;
            }
            if (riverRenderer != null)
            {
                ApplyWaterBlock(
                    riverRenderer,
                    mud: Mathf.Clamp01((z02.MudIntensity + z04.MudIntensity) * 0.45f),
                    flowSpeed: 0.45f + z05.Runoff * 1.8f,
                    alpha: 1.0f);
            }

            // 2. Drainage Channel surface (Z04)
            if (channelTransform != null)
            {
                Vector3 pos = channelTransform.localPosition;
                pos.y = channelWaterZeroY + Mathf.Clamp(z04.WaterLevel * 2.15f, -0.08f, 0.92f);
                channelTransform.localPosition = pos;
            }
            if (channelRenderer != null)
            {
                float chT = Mathf.Clamp01((z04.WaterLevel + 0.02f - 0.01f) / 0.05f);
                float chAlpha = chT * chT * (3f - 2f * chT);
                ApplyWaterBlock(
                    channelRenderer,
                    mud: Mathf.Clamp01(z04.MudIntensity * 0.7f + z02.MudIntensity * 0.3f),
                    flowSpeed: z04.Obstructed ? 0.14f : (0.55f + z04.Runoff * 2.2f),
                    alpha: Mathf.Max(0.32f, chAlpha));
            }

            // 3. Road Flood accumulation surface (Z03) — fills depressed road sag organically
            if (roadFloodTransform != null)
            {
                Vector3 pos = roadFloodTransform.localPosition;
                float floodHeight = Mathf.Clamp(z03.WaterLevel * 1.45f, 0f, 0.44f);
                pos.y = roadFloodZeroY + floodHeight;
                roadFloodTransform.localPosition = pos;
            }
            if (roadFloodRenderer != null)
            {
                float floodT = Mathf.Clamp01((z03.WaterLevel - 0.018f) / (0.085f - 0.018f));
                float floodAlpha = floodT * floodT * (3f - 2f * floodT);
                roadFloodRenderer.enabled = floodAlpha > 0.01f;
                if (roadFloodRenderer.enabled)
                {
                    ApplyWaterBlock(
                        roadFloodRenderer,
                        mud: Mathf.Clamp01(z03.MudIntensity * 0.85f),
                        flowSpeed: 0.20f + z03.Runoff * 1.2f,
                        alpha: floodAlpha);
                }
            }

            // 4. Visual debris log/branch cluster in Drainage Channel culvert
            if (obstructionDebrisGroup != null)
            {
                Vector3 target = z04.Obstructed
                    ? debrisBlockedLocalPos
                    : debrisBlockedLocalPos + debrisClearedOffset;
                obstructionDebrisGroup.localPosition = Vector3.Lerp(
                    obstructionDebrisGroup.localPosition,
                    target,
                    Time.deltaTime * 4.5f);
                obstructionDebrisGroup.localRotation = Quaternion.Slerp(
                    obstructionDebrisGroup.localRotation,
                    z04.Obstructed ? Quaternion.Euler(4f, 18f, -6f) : Quaternion.Euler(0f, -24f, 0f),
                    Time.deltaTime * 4.5f);
            }
        }

        private void ApplyWaterBlock(Renderer r, float mud, float flowSpeed, float alpha)
        {
            r.GetPropertyBlock(_mpb);
            _mpb.SetFloat(MudFactorId, Mathf.Clamp01(mud));
            _mpb.SetFloat(FlowSpeedId, Mathf.Clamp(flowSpeed, 0.05f, 3.5f));
            _mpb.SetFloat(VisibilityAlphaId, Mathf.Clamp01(alpha));
            r.SetPropertyBlock(_mpb);
        }
    }
}
