using Echoverse.Core;
using UnityEngine;

namespace Echoverse.Environment
{
    /// <summary>
    /// Pushes continuous per-zone simulation state and global weather values into URP shader uniforms.
    /// Never contains simulation logic itself.
    /// </summary>
    public sealed class EnvironmentMaterialBinder : MonoBehaviour
    {
        private static readonly int ZoneStateArrayId = Shader.PropertyToID("_EchoverseZoneState");
        private static readonly int RainId = Shader.PropertyToID("_EchoverseRain");
        private static readonly int WindId = Shader.PropertyToID("_EchoverseWind");
        private static readonly int CloudsId = Shader.PropertyToID("_EchoverseClouds");
        private static readonly int LightningId = Shader.PropertyToID("_EchoverseLightning");
        private static readonly int SelectedZoneId = Shader.PropertyToID("_SelectedZone");
        private static readonly int HighlightPulseId = Shader.PropertyToID("_HighlightPulse");

        [SerializeField] private Renderer terrainRenderer;
        private readonly Vector4[] _zoneVectors = new Vector4[ZoneMetadata.ZoneCount];
        private MaterialPropertyBlock _terrainMpb;
        private bool _highlightEnabled = true;

        private void Awake()
        {
            _terrainMpb = new MaterialPropertyBlock();
        }

        public void SetHighlightEnabled(bool enabled)
        {
            _highlightEnabled = enabled;
        }

        public void ApplySnapshot(SimulationSnapshot snapshot, ZoneId selectedZone)
        {
            if (snapshot == null || snapshot.Zones == null) return;

            for (int i = 0; i < ZoneMetadata.ZoneCount; i++)
            {
                _zoneVectors[i] = snapshot.Zones[i].ToShaderZoneVector();
            }

            Shader.SetGlobalVectorArray(ZoneStateArrayId, _zoneVectors);
            Shader.SetGlobalFloat(RainId, snapshot.Weather.RainIntensity);
            Shader.SetGlobalFloat(WindId, snapshot.Weather.WindIntensity);
            Shader.SetGlobalFloat(CloudsId, snapshot.Weather.CloudCoverage);
            Shader.SetGlobalFloat(LightningId, snapshot.Weather.ThunderFlash);

            if (terrainRenderer != null)
            {
                if (_terrainMpb == null) _terrainMpb = new MaterialPropertyBlock();
                terrainRenderer.GetPropertyBlock(_terrainMpb);
                _terrainMpb.SetFloat(SelectedZoneId, _highlightEnabled ? (float)(int)selectedZone : -1f);
                float pulse = _highlightEnabled ? 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 2.4f) : 0f;
                _terrainMpb.SetFloat(HighlightPulseId, pulse);
                terrainRenderer.SetPropertyBlock(_terrainMpb);
            }
        }
    }
}
