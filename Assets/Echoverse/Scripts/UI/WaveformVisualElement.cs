using UnityEngine;
using UnityEngine.UIElements;

namespace Echoverse.UI
{
    /// <summary>
    /// Custom Painter2D UI Toolkit control displaying soundscape waveform bars,
    /// playback cursor, and subtle neutral wave pulse for unclassified audio.
    /// </summary>
    [UxmlElement]
    public partial class WaveformVisualElement : VisualElement
    {
        private float[] _bars = new float[64];
        private float _progress;
        private float _liveLevel;
        private float _neutralPulse;

        public WaveformVisualElement()
        {
            generateVisualContent += OnGenerateVisualContent;
        }

        public void UpdateWaveform(float[] bars, float progress01, float liveLevel, float neutralPulse)
        {
            if (bars != null && bars.Length > 0)
            {
                if (_bars == null || _bars.Length != bars.Length)
                {
                    _bars = new float[bars.Length];
                }
                System.Array.Copy(bars, _bars, bars.Length);
            }

            _progress = Mathf.Clamp01(progress01);
            _liveLevel = Mathf.Clamp01(liveLevel);
            _neutralPulse = Mathf.Clamp01(neutralPulse);
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            Rect rect = contentRect;
            if (rect.width < 4f || rect.height < 4f) return;

            var p = ctx.painter2D;
            float w = rect.width;
            float h = rect.height;
            float midY = rect.y + h * 0.5f;

            // Center baseline
            p.strokeColor = new Color(0.55f, 0.68f, 0.82f, 0.22f);
            p.lineWidth = 1f;
            p.BeginPath();
            p.MoveTo(new Vector2(rect.x, midY));
            p.LineTo(new Vector2(rect.x + w, midY));
            p.Stroke();

            int count = _bars != null ? _bars.Length : 0;
            if (count > 0)
            {
                float step = w / count;
                float barW = Mathf.Max(1.5f, step * 0.58f);

                for (int i = 0; i < count; i++)
                {
                    float barNorm = Mathf.Clamp(_bars[i], 0.05f, 1f);
                    float t = i / (float)count;
                    bool passed = t <= _progress;

                    float amp = barNorm * (h * 0.44f);
                    if (_liveLevel > 0.02f && Mathf.Abs(t - _progress) < 0.08f)
                    {
                        amp = Mathf.Min(h * 0.47f, amp * (1f + _liveLevel * 0.45f));
                    }

                    p.fillColor = passed
                        ? new Color(0.22f, 0.74f, 0.97f, 0.92f)
                        : new Color(0.45f, 0.57f, 0.70f, 0.48f);

                    float bx = rect.x + i * step + (step - barW) * 0.5f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(bx, midY - amp));
                    p.LineTo(new Vector2(bx + barW, midY - amp));
                    p.LineTo(new Vector2(bx + barW, midY + amp));
                    p.LineTo(new Vector2(bx, midY + amp));
                    p.ClosePath();
                    p.Fill();
                }
            }

            // Subtle neutral wave reaction when unknown/unclassified audio triggers uncertainty state
            if (_neutralPulse > 0.01f)
            {
                p.strokeColor = new Color(0.96f, 0.62f, 0.04f, _neutralPulse * 0.65f);
                p.lineWidth = 1.6f;
                p.BeginPath();
                const int pts = 40;
                for (int i = 0; i <= pts; i++)
                {
                    float u = i / (float)pts;
                    float px = rect.x + u * w;
                    float py = midY + Mathf.Sin(u * Mathf.PI * 6f + _neutralPulse * 10f) * (h * 0.25f * _neutralPulse);
                    if (i == 0) p.MoveTo(new Vector2(px, py));
                    else p.LineTo(new Vector2(px, py));
                }
                p.Stroke();
            }

            // Playhead cursor
            float curX = rect.x + _progress * w;
            p.strokeColor = new Color(0.95f, 0.97f, 1.0f, 0.85f);
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(curX, rect.y + 2f));
            p.LineTo(new Vector2(curX, rect.y + h - 2f));
            p.Stroke();
        }
    }
}
