using System;

namespace SeismicSimulator.Model
{
    /// <summary>
    /// Métricas y resultado estructural final de una corrida de simulación sísmica.
    /// Clase C# pura (sin dependencias de MonoBehaviour, UnityEngine ni UI).
    /// </summary>
    [Serializable]
    public class SeismicResults
    {
        public const string StateStable = "Estable";
        public const string StateDamaged = "Dañado";
        public const string StateCollapsed = "Colapsado";

        public float maxRoofDisplacement;
        public int fracturedJointsCount;
        public int collapsedFloorsCount;
        public float survivalTime;
        public string finalStructuralState = StateStable;

        // Extensión Fase 2 — Métricas de laboratorio y modo comparativo Dual
        public float maxPgaG;
        public float maxInterStoryDriftPct;
        public float tmdEnergyDissipatedJ;
        public float actuatorEnergyJ;
        public float controlMaxRoofDisplacement;
        public int controlFracturedJointsCount;
        public int controlCollapsedFloorsCount;
        public float peakReductionPercent;
        public float dominantFrequencyHz;

        public SeismicResults()
        {
            Reset();
        }

        public void Reset()
        {
            maxRoofDisplacement = 0f;
            fracturedJointsCount = 0;
            collapsedFloorsCount = 0;
            survivalTime = 0f;
            finalStructuralState = StateStable;

            maxPgaG = 0f;
            maxInterStoryDriftPct = 0f;
            tmdEnergyDissipatedJ = 0f;
            actuatorEnergyJ = 0f;
            controlMaxRoofDisplacement = 0f;
            controlFracturedJointsCount = 0;
            controlCollapsedFloorsCount = 0;
            peakReductionPercent = 0f;
            dominantFrequencyHz = 0f;
        }

        public SeismicResults Clone()
        {
            return new SeismicResults
            {
                maxRoofDisplacement = maxRoofDisplacement,
                fracturedJointsCount = fracturedJointsCount,
                collapsedFloorsCount = collapsedFloorsCount,
                survivalTime = survivalTime,
                finalStructuralState = string.IsNullOrEmpty(finalStructuralState) ? StateStable : finalStructuralState,
                maxPgaG = maxPgaG,
                maxInterStoryDriftPct = maxInterStoryDriftPct,
                tmdEnergyDissipatedJ = tmdEnergyDissipatedJ,
                actuatorEnergyJ = actuatorEnergyJ,
                controlMaxRoofDisplacement = controlMaxRoofDisplacement,
                controlFracturedJointsCount = controlFracturedJointsCount,
                controlCollapsedFloorsCount = controlCollapsedFloorsCount,
                peakReductionPercent = peakReductionPercent,
                dominantFrequencyHz = dominantFrequencyHz
            };
        }
    }
}
