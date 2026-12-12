using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SeismicSimulator.Model;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Osciloscopio / Sismógrafo vectorial multi-traza renderizado directamente en uGUI
    /// mediante OnPopulateMesh(VertexHelper), 100% procedural y sin assets externos.
    /// Traza simultáneamente: Mesa (Cian), Azotea (Amarillo), TMD (Ámbar) y Torre Control / Comparativa B (Rojo).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ProceduralWaveformGraph : MaskableGraphic
    {
        [SerializeField] private int maxLiveSamples = 180;
        [SerializeField] private float minAutoScaleMeters = 0.25f;
        [SerializeField] private float lineThickness = 2.2f;

        [Header("Paleta de Grilla y Trazas")]
        [SerializeField] private Color gridMinorColor = new Color(0.14f, 0.22f, 0.34f, 0.38f);
        [SerializeField] private Color gridMajorColor = new Color(0.20f, 0.34f, 0.48f, 0.65f);
        [SerializeField] private Color zeroAxisColor = new Color(0.35f, 0.55f, 0.72f, 0.85f);

        [SerializeField] private Color tableColor = new Color(0.13f, 0.83f, 0.93f, 1f);
        [SerializeField] private Color roofColor = new Color(0.98f, 0.82f, 0.14f, 1f);
        [SerializeField] private Color tmdColor = new Color(0.98f, 0.50f, 0.12f, 1f);
        [SerializeField] private Color controlColor = new Color(0.97f, 0.34f, 0.34f, 0.92f);

        private readonly List<float> tableSeries = new List<float>(256);
        private readonly List<float> roofSeries = new List<float>(256);
        private readonly List<float> tmdSeries = new List<float>(256);
        private readonly List<float> controlSeries = new List<float>(256);
        private bool showControlTrace;

        public float CurrentScaleMaxMeters { get; private set; } = 0.25f;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void ClearGraph()
        {
            tableSeries.Clear();
            roofSeries.Clear();
            tmdSeries.Clear();
            controlSeries.Clear();
            showControlTrace = false;
            CurrentScaleMaxMeters = minAutoScaleMeters;
            SetVerticesDirty();
        }

        public void PushSample(float tableDispX, float roofDispX, float tmdDispX, float controlRoofDispX, bool hasControlTrace)
        {
            showControlTrace = hasControlTrace;

            tableSeries.Add(tableDispX);
            roofSeries.Add(roofDispX);
            tmdSeries.Add(tmdDispX);
            controlSeries.Add(controlRoofDispX);

            if (tableSeries.Count > maxLiveSamples)
            {
                tableSeries.RemoveAt(0);
                roofSeries.RemoveAt(0);
                tmdSeries.RemoveAt(0);
                controlSeries.RemoveAt(0);
            }

            SetVerticesDirty();
        }

        public void LoadStaticSeries(List<TelemetrySample> primary, List<TelemetrySample> secondaryOverlay = null)
        {
            tableSeries.Clear();
            roofSeries.Clear();
            tmdSeries.Clear();
            controlSeries.Clear();
            showControlTrace = false;

            if (primary != null && primary.Count > 0)
            {
                bool hasSecondary = secondaryOverlay != null && secondaryOverlay.Count > 0;
                showControlTrace = hasSecondary;

                for (int i = 0; i < primary.Count; i++)
                {
                    TelemetrySample s = primary[i];
                    if (s == null)
                    {
                        continue;
                    }

                    tableSeries.Add(s.tableDispX);
                    roofSeries.Add(s.roofDispX);
                    tmdSeries.Add(s.tmdDispX);

                    if (hasSecondary)
                    {
                        int secIdx = Mathf.Clamp(i, 0, secondaryOverlay.Count - 1);
                        controlSeries.Add(secondaryOverlay[secIdx] != null ? secondaryOverlay[secIdx].roofDispX : 0f);
                    }
                    else if (Mathf.Abs(s.controlRoofDispX) > 0.0001f)
                    {
                        showControlTrace = true;
                        controlSeries.Add(s.controlRoofDispX);
                    }
                    else
                    {
                        controlSeries.Add(0f);
                    }
                }
            }

            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = GetPixelAdjustedRect();
            if (rect.width <= 4f || rect.height <= 4f)
            {
                return;
            }

            DrawGrid(vh, rect);

            int count = tableSeries.Count;
            if (count < 2)
            {
                CurrentScaleMaxMeters = minAutoScaleMeters;
                return;
            }

            float peak = minAutoScaleMeters;
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Abs(tableSeries[i]);
                float b = Mathf.Abs(roofSeries[i]);
                float c = Mathf.Abs(tmdSeries[i]);
                if (a > peak) peak = a;
                if (b > peak) peak = b;
                if (c > peak) peak = c;
                if (showControlTrace && i < controlSeries.Count)
                {
                    float d = Mathf.Abs(controlSeries[i]);
                    if (d > peak) peak = d;
                }
            }

            CurrentScaleMaxMeters = peak * 1.12f;

            if (showControlTrace)
            {
                DrawSeries(vh, rect, controlSeries, CurrentScaleMaxMeters, controlColor, dashed: true, lineThickness * 0.95f);
            }

            DrawSeries(vh, rect, tableSeries, CurrentScaleMaxMeters, tableColor, dashed: false, lineThickness * 0.85f);
            DrawSeries(vh, rect, tmdSeries, CurrentScaleMaxMeters, tmdColor, dashed: false, lineThickness * 0.90f);
            DrawSeries(vh, rect, roofSeries, CurrentScaleMaxMeters, roofColor, dashed: false, lineThickness * 1.10f);
        }

        private void DrawGrid(VertexHelper vh, Rect rect)
        {
            const int cols = 10;
            const int rows = 6;

            for (int c = 0; c <= cols; c++)
            {
                float x = Mathf.Lerp(rect.xMin, rect.xMax, c / (float)cols);
                Color col = (c % 5 == 0) ? gridMajorColor : gridMinorColor;
                float w = (c % 5 == 0) ? 1.2f : 0.8f;
                AddLineSegment(vh, new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), w, col);
            }

            for (int r = 0; r <= rows; r++)
            {
                float y = Mathf.Lerp(rect.yMin, rect.yMax, r / (float)rows);
                bool isCenter = r == rows / 2;
                Color col = isCenter ? zeroAxisColor : (r % 3 == 0 ? gridMajorColor : gridMinorColor);
                float w = isCenter ? 1.6f : 0.8f;
                AddLineSegment(vh, new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), w, col);
            }
        }

        private static void DrawSeries(
            VertexHelper vh,
            Rect rect,
            List<float> values,
            float yMax,
            Color lineColor,
            bool dashed,
            float thickness)
        {
            int count = values.Count;
            if (count < 2)
            {
                return;
            }

            float midY = (rect.yMin + rect.yMax) * 0.5f;
            float halfH = rect.height * 0.46f;
            float invCount = 1f / (count - 1);

            for (int i = 0; i < count - 1; i++)
            {
                if (dashed && (i % 3 == 2))
                {
                    continue;
                }

                float x0 = Mathf.Lerp(rect.xMin, rect.xMax, i * invCount);
                float x1 = Mathf.Lerp(rect.xMin, rect.xMax, (i + 1) * invCount);
                float y0 = midY + Mathf.Clamp(values[i] / yMax, -1f, 1f) * halfH;
                float y1 = midY + Mathf.Clamp(values[i + 1] / yMax, -1f, 1f) * halfH;

                AddLineSegment(vh, new Vector2(x0, y0), new Vector2(x1, y1), thickness, lineColor);
            }
        }

        public static void AddLineSegment(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color col)
        {
            Vector2 dir = b - a;
            float len = dir.magnitude;
            if (len < 0.001f)
            {
                return;
            }

            Vector2 normal = new Vector2(-dir.y, dir.x) * (thickness * 0.5f / len);
            int baseIdx = vh.currentVertCount;

            vh.AddVert(a - normal, col, Vector2.zero);
            vh.AddVert(a + normal, col, Vector2.zero);
            vh.AddVert(b + normal, col, Vector2.zero);
            vh.AddVert(b - normal, col, Vector2.zero);

            vh.AddTriangle(baseIdx, baseIdx + 1, baseIdx + 2);
            vh.AddTriangle(baseIdx, baseIdx + 2, baseIdx + 3);
        }
    }
}
