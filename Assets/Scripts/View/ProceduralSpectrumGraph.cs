using UnityEngine;
using UnityEngine.UI;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Analizador Espectral DFT en tiempo real (0.5 Hz - 6.0 Hz) renderizado vectorialmente en uGUI.
    /// Resalta automáticamente la frecuencia dominante de respuesta estructural de la azotea.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ProceduralSpectrumGraph : MaskableGraphic
    {
        [SerializeField] private Color gridColor = new Color(0.18f, 0.28f, 0.42f, 0.45f);
        [SerializeField] private Color binColor = new Color(0.13f, 0.83f, 0.93f, 0.72f);
        [SerializeField] private Color peakBinColor = new Color(0.98f, 0.56f, 0.12f, 1f);

        private float[] spectrumBins = new float[24];
        private int peakIndex = -1;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void ClearSpectrum()
        {
            for (int i = 0; i < spectrumBins.Length; i++)
            {
                spectrumBins[i] = 0f;
            }

            peakIndex = -1;
            SetVerticesDirty();
        }

        public void UpdateSpectrum(float[] bins, float minHz, float maxHz, float dominantHz)
        {
            if (bins == null || bins.Length == 0)
            {
                ClearSpectrum();
                return;
            }

            if (spectrumBins.Length != bins.Length)
            {
                spectrumBins = new float[bins.Length];
            }

            float maxMag = 0.0001f;
            int bestIdx = -1;

            for (int i = 0; i < bins.Length; i++)
            {
                spectrumBins[i] = Mathf.Max(0f, bins[i]);
                if (spectrumBins[i] > maxMag)
                {
                    maxMag = spectrumBins[i];
                    bestIdx = i;
                }
            }

            peakIndex = dominantHz > 0.05f ? bestIdx : -1;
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

            // Grid
            for (int r = 0; r <= 3; r++)
            {
                float y = Mathf.Lerp(rect.yMin, rect.yMax, r / 3f);
                ProceduralWaveformGraph.AddLineSegment(vh, new Vector2(rect.xMin, y), new Vector2(rect.xMax, y), 0.9f, gridColor);
            }

            int count = spectrumBins.Length;
            if (count == 0)
            {
                return;
            }

            float maxVal = 0.001f;
            for (int i = 0; i < count; i++)
            {
                if (spectrumBins[i] > maxVal)
                {
                    maxVal = spectrumBins[i];
                }
            }

            float stepW = rect.width / count;
            float gap = Mathf.Max(1.5f, stepW * 0.22f);

            for (int i = 0; i < count; i++)
            {
                float hNorm = Mathf.Clamp01(spectrumBins[i] / maxVal);
                float h = Mathf.Max(2f, rect.height * 0.92f * hNorm);
                float x = rect.xMin + i * stepW + gap * 0.5f;
                float w = Mathf.Max(2f, stepW - gap);
                Color col = (i == peakIndex) ? peakBinColor : binColor;

                int idx = vh.currentVertCount;
                vh.AddVert(new Vector3(x, rect.yMin, 0f), col, Vector2.zero);
                vh.AddVert(new Vector3(x, rect.yMin + h, 0f), col, Vector2.zero);
                vh.AddVert(new Vector3(x + w, rect.yMin + h, 0f), col, Vector2.zero);
                vh.AddVert(new Vector3(x + w, rect.yMin, 0f), col, Vector2.zero);
                vh.AddTriangle(idx, idx + 1, idx + 2);
                vh.AddTriangle(idx, idx + 2, idx + 3);
            }
        }
    }
}
