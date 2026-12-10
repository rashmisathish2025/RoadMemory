using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RoadMemory.Dashboard
{
    /// <summary>
    /// Native Unity UI MaskableGraphic line chart for rolling vehicle telemetry & sensor waveforms.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class VehicleTelemetryGraph : MaskableGraphic
    {
        public float minY = 0f;
        public float maxY = 40f;
        public bool autoScaleY = false;
        public float lineThickness = 2.4f;

        private readonly List<float> _primary = new List<float>();
        private readonly List<float> _secondary = new List<float>();
        public Color primaryColor = new Color(0.13f, 0.85f, 0.95f, 1f);
        public Color secondaryColor = new Color(0.96f, 0.62f, 0.14f, 0.95f);
        public Color gridColor = new Color(1f, 1f, 1f, 0.08f);

        public void SetData(IList<float> primarySeries, IList<float> secondarySeries = null)
        {
            _primary.Clear();
            if (primarySeries != null)
            {
                for (int i = 0; i < primarySeries.Count; i++) _primary.Add(primarySeries[i]);
            }

            _secondary.Clear();
            if (secondarySeries != null)
            {
                for (int i = 0; i < secondarySeries.Count; i++) _secondary.Add(secondarySeries[i]);
            }

            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            float w = rect.width;
            float h = rect.height;
            if (w <= 4f || h <= 4f) return;

            float x0 = rect.xMin + 4f;
            float y0 = rect.yMin + 4f;
            float uw = w - 8f;
            float uh = h - 8f;

            // Draw subtle horizontal grid lines
            for (int g = 0; g <= 3; g++)
            {
                float gy = y0 + (g / 3f) * uh;
                AddSegment(vh, new Vector2(x0, gy), new Vector2(x0 + uw, gy), 1f, gridColor);
            }

            float lo = minY;
            float hi = maxY;
            if (autoScaleY && _primary.Count > 0)
            {
                lo = float.MaxValue;
                hi = float.MinValue;
                foreach (float v in _primary) { if (v < lo) lo = v; if (v > hi) hi = v; }
                foreach (float v in _secondary) { if (v < lo) lo = v; if (v > hi) hi = v; }
                if (hi - lo < 0.5f) { lo -= 0.25f; hi += 0.25f; }
            }

            DrawSeries(vh, _secondary, x0, y0, uw, uh, lo, hi, secondaryColor);
            DrawSeries(vh, _primary, x0, y0, uw, uh, lo, hi, primaryColor);
        }

        private void DrawSeries(VertexHelper vh, List<float> data, float x0, float y0, float uw, float uh, float lo, float hi, Color col)
        {
            if (data.Count < 2) return;
            float span = Mathf.Max(0.001f, hi - lo);
            int n = data.Count;
            Vector2 prev = Vector2.zero;
            for (int i = 0; i < n; i++)
            {
                float nx = i / (float)(n - 1);
                float ny = Mathf.Clamp01((data[i] - lo) / span);
                Vector2 pt = new Vector2(x0 + nx * uw, y0 + ny * uh);
                if (i > 0)
                    AddSegment(vh, prev, pt, lineThickness, col);
                prev = pt;
            }
        }

        private static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color col)
        {
            Vector2 dir = (b - a);
            if (dir.sqrMagnitude < 0.0001f) return;
            Vector2 n = new Vector2(-dir.y, dir.x).normalized * (thickness * 0.5f);

            int idx = vh.currentVertCount;
            vh.AddVert(a - n, col, Vector2.zero);
            vh.AddVert(a + n, col, Vector2.zero);
            vh.AddVert(b + n, col, Vector2.zero);
            vh.AddVert(b - n, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }
}
