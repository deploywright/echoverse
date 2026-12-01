using Echoverse.Core;
using UnityEngine;

namespace Echoverse.Environment
{
    /// <summary>
    /// Renders a subtle animated contour ring on the terrain around the currently inspected zone.
    /// </summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class ZoneHighlightVisual : MonoBehaviour
    {
        [SerializeField] private int segments = 48;
        private LineRenderer _line;
        private ZoneId _activeZone = ZoneId.Z03_LowRoad;
        private bool _visible = true;

        private void Awake()
        {
            _line = GetComponent<LineRenderer>();
            _line.useWorldSpace = true;
            _line.loop = true;
            _line.positionCount = segments;
            _line.startWidth = 0.09f;
            _line.endWidth = 0.09f;
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            if (_line != null) _line.enabled = visible;
        }

        public void HighlightZone(ZoneId zone)
        {
            _activeZone = zone;
            RebuildRing();
        }

        private void Update()
        {
            if (!_visible || _line == null) return;
            float alpha = 0.42f + 0.25f * Mathf.Sin(Time.unscaledTime * 2.5f);
            Color c = new Color(0.28f, 0.80f, 0.94f, alpha);
            _line.startColor = c;
            _line.endColor = c;
        }

        private void RebuildRing()
        {
            if (_line == null) return;
            Vector3 center = TerrainTopology.GetZoneFocusCenter(_activeZone);
            float rx = _activeZone switch
            {
                ZoneId.Z01_UpstreamHill => 11.5f,
                ZoneId.Z02_ForestSlope => 9.5f,
                ZoneId.Z03_LowRoad => 8.0f,
                ZoneId.Z04_DrainageChannel => 5.5f,
                ZoneId.Z05_River => 11.0f,
                _ => 7.0f
            };
            float rz = _activeZone switch
            {
                ZoneId.Z01_UpstreamHill => 7.5f,
                ZoneId.Z02_ForestSlope => 6.0f,
                ZoneId.Z03_LowRoad => 3.5f,
                ZoneId.Z04_DrainageChannel => 6.5f,
                ZoneId.Z05_River => 4.5f,
                _ => 6.0f
            };

            for (int i = 0; i < segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float wx = center.x + Mathf.Cos(a) * rx;
                float wz = center.z + Mathf.Sin(a) * rz;
                float wy = TerrainTopology.SampleHeight(wx, wz) + 0.14f;
                _line.SetPosition(i, new Vector3(wx, wy, wz));
            }
        }
    }
}
