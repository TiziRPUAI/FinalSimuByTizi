using System;
using UnityEngine;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Visualizador reactivo de estrés estructural por elemento (losa + 4 columnas individuales)
    /// mediante MaterialPropertyBlock (cero instanciación de materiales).
    /// Soporta enlace dinámico al reconstruir torres (4–8 pisos) y modo Torres Gemelas.
    /// </summary>
    public class StructuralStressVisualizer : MonoBehaviour
    {
        [Serializable]
        public class FloorVisualData
        {
            public Renderer slabRenderer;
            public Renderer[] columnRenderers;
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Header("Visuales Enlazados")]
        [SerializeField] private FloorVisualData[] protectedFloors;
        [SerializeField] private FloorVisualData[] controlFloors;

        [Header("Paleta de Estrés Estructural")]
        [SerializeField] private Color stableColor = new Color(0.08f, 0.72f, 0.65f, 1f);
        [SerializeField] private Color tensionColor = new Color(0.98f, 0.80f, 0.08f, 1f);
        [SerializeField] private Color criticalColor = new Color(0.94f, 0.24f, 0.24f, 1f);
        [SerializeField] private Color fracturedColor = new Color(0.75f, 0.08f, 0.12f, 1f);

        private MaterialPropertyBlock propertyBlock;

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();
            ResetVisuals();
        }

        public void BindTowerVisuals(bool isControlTower, FloorVisualData[] floorsData)
        {
            if (isControlTower)
            {
                controlFloors = floorsData;
            }
            else
            {
                protectedFloors = floorsData;
            }

            ResetTowerVisuals(floorsData);
        }

        public void ResetVisuals()
        {
            ResetTowerVisuals(protectedFloors);
            ResetTowerVisuals(controlFloors);
        }

        public void UpdateTowerStress(bool isControlTower, float[] columnStressMatrix, bool[] columnBrokenMatrix, int floorCount)
        {
            FloorVisualData[] target = isControlTower ? controlFloors : protectedFloors;
            if (target == null || columnStressMatrix == null || columnBrokenMatrix == null)
            {
                return;
            }

            EnsurePropertyBlock();
            int safeFloors = Mathf.Min(floorCount, target.Length);

            for (int f = 0; f < safeFloors; f++)
            {
                FloorVisualData floor = target[f];
                if (floor == null)
                {
                    continue;
                }

                float maxFloorStress = 0f;
                bool anyColumnBroken = false;

                if (floor.columnRenderers != null)
                {
                    int colCount = Mathf.Min(4, floor.columnRenderers.Length);
                    for (int c = 0; c < colCount; c++)
                    {
                        int idx = f * 4 + c;
                        if (idx >= columnStressMatrix.Length || idx >= columnBrokenMatrix.Length)
                        {
                            break;
                        }

                        bool isBroken = columnBrokenMatrix[idx];
                        float stress = Mathf.Clamp01(columnStressMatrix[idx]);

                        if (isBroken) anyColumnBroken = true;
                        if (stress > maxFloorStress) maxFloorStress = stress;

                        EvaluateElementColors(stress, isBroken, out Color colAlbedo, out Color colEmission);
                        ApplyRendererColor(floor.columnRenderers[c], colAlbedo, colEmission);
                    }
                }

                // Slab adopts the worst structural state among its 4 supporting columns
                EvaluateElementColors(maxFloorStress, anyColumnBroken && maxFloorStress >= 0.99f, out Color slabAlbedo, out Color slabEmission);
                ApplyRendererColor(floor.slabRenderer, slabAlbedo, slabEmission);
            }
        }

        private void ResetTowerVisuals(FloorVisualData[] target)
        {
            if (target == null)
            {
                return;
            }

            EnsurePropertyBlock();
            for (int f = 0; f < target.Length; f++)
            {
                FloorVisualData floor = target[f];
                if (floor == null)
                {
                    continue;
                }

                ApplyRendererColor(floor.slabRenderer, stableColor, Color.black);
                if (floor.columnRenderers != null)
                {
                    for (int c = 0; c < floor.columnRenderers.Length; c++)
                    {
                        ApplyRendererColor(floor.columnRenderers[c], stableColor, Color.black);
                    }
                }
            }
        }

        private void EvaluateElementColors(float stress, bool isBroken, out Color albedo, out Color emission)
        {
            if (isBroken)
            {
                float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 8f);
                albedo = fracturedColor;
                emission = new Color(0.55f * pulse, 0.04f, 0.04f, 1f);
                return;
            }

            if (stress <= 0.45f)
            {
                albedo = Color.Lerp(stableColor, tensionColor, stress / 0.45f);
            }
            else
            {
                albedo = Color.Lerp(tensionColor, criticalColor, Mathf.Clamp01((stress - 0.45f) / 0.55f));
            }

            float emissionFactor = stress > 0.55f ? (stress - 0.55f) / 0.45f : 0f;
            emission = albedo * (0.32f * emissionFactor);
        }

        private void ApplyRendererColor(Renderer rend, Color albedo, Color emission)
        {
            if (rend == null)
            {
                return;
            }

            rend.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, albedo);
            propertyBlock.SetColor(ColorId, albedo);
            propertyBlock.SetColor(EmissionColorId, emission);
            rend.SetPropertyBlock(propertyBlock);
        }

        private void EnsurePropertyBlock()
        {
            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }
        }
    }
}
