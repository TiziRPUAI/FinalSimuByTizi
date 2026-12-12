using UnityEngine;
using UnityEngine.UI;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Gráfico vectorial de Perfil de Deriva de Entrepiso (Inter-story Drift Ratio %)
    /// piso por piso con umbrales normativos de ingeniería civil (0.7% IO / 2.0% Colapso).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ProceduralDriftChart : MaskableGraphic
    {
        public const float ImmediateOccupancyThreshold = 0.7f;
        public const float CollapseRiskThreshold = 2.0f;

        [SerializeField] private Color gridColor = new Color(0.18f, 0.28f, 0.42f, 0.55f);
        [SerializeField] private Color safeBarColor = new Color(0.13f, 0.83f, 0.72f, 0.95f);
        [SerializeField] private Color lifeSafetyBarColor = new Color(0.98f, 0.78f, 0.14f, 0.95f);
        [SerializeField] private Color collapseBarColor = new Color(0.95f, 0.26f, 0.26f, 0.95f);
        [SerializeField] private Color ioThresholdLineColor = new Color(0.16f, 0.88f, 0.62f, 0.75f);
        [SerializeField] private Color collapseThresholdLineColor = new Color(0.97f, 0.30f, 0.30f, 0.85f);

        private float[] driftValues = new float[8];
        private int activeFloorCount = 6;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void ClearChart()
        {
            for (int i = 0; i < driftValues.Length; i++)
            {
                driftValues[i] = 0f;
            }

            SetVerticesDirty();
        }

        public void UpdateDrifts(float[] floorDriftPercent, int floorCount)
        {
            activeFloorCount = Mathf.Clamp(floorCount, 1, 8);
            if (floorDriftPercent != null)
            {
                int count = Mathf.Min(activeFloorCount, floorDriftPercent.Length);
                for (int i = 0; i < count; i++)
                {
                    driftValues[i] = Mathf.Max(0f, floorDriftPercent[i]);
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

            float maxScale = 3.2f;
            for (int i = 0; i < activeFloorCount; i++)
            {
                if (driftValues[i] * 1.15f > maxScale)
                {
                    maxScale = driftValues[i] * 1.15f;
                }
            }

            // Grid lines
            for (int g = 0; g <= 4; g++)
            {
                float x = Mathf.Lerp(rect.xMin, rect.xMax, g / 4f);
                ProceduralWaveformGraph.AddLineSegment(vh, new Vector2(x, rect.yMin), new Vector2(x, rect.yMax), 1f, gridColor);
            }

            // Bars from bottom (Floor 1) to top (Roof)
            float rowH = rect.height / activeFloorCount;
            float padY = Mathf.Max(2f, rowH * 0.18f);

            for (int f = 0; f < activeFloorCount; f++)
            {
                float drift = driftValues[f];
                float ratio = Mathf.Clamp01(drift / maxScale);
                float yMin = rect.yMin + f * rowH + padY;
                float yMax = rect.yMin + (f + 1) * rowH - padY;

                // Subtle bar track
                AddSolidRect(vh, new Rect(rect.xMin, yMin, rect.width, yMax - yMin), new Color(0.08f, 0.12f, 0.22f, 0.6f));

                if (ratio > 0.002f)
                {
                    Color barColor = drift < ImmediateOccupancyThreshold
                        ? safeBarColor
                        : (drift <= CollapseRiskThreshold ? lifeSafetyBarColor : collapseBarColor);

                    AddSolidRect(vh, new Rect(rect.xMin, yMin, rect.width * ratio, yMax - yMin), barColor);
                }
            }

            // Normative threshold vertical lines drawn on top of bars
            float ioX = rect.xMin + rect.width * Mathf.Clamp01(ImmediateOccupancyThreshold / maxScale);
            float colX = rect.xMin + rect.width * Mathf.Clamp01(CollapseRiskThreshold / maxScale);
            ProceduralWaveformGraph.AddLineSegment(vh, new Vector2(ioX, rect.yMin), new Vector2(ioX, rect.yMax), 1.8f, ioThresholdLineColor);
            ProceduralWaveformGraph.AddLineSegment(vh, new Vector2(colX, rect.yMin), new Vector2(colX, rect.yMax), 1.8f, collapseThresholdLineColor);
        }

        private static void AddSolidRect(VertexHelper vh, Rect r, Color col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(new Vector3(r.xMin, r.yMin, 0f), col, Vector2.zero);
            vh.AddVert(new Vector3(r.xMin, r.yMax, 0f), col, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMax, 0f), col, Vector2.zero);
            vh.AddVert(new Vector3(r.xMax, r.yMin, 0f), col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }
}
