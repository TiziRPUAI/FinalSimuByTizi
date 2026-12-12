using System;

namespace SeismicSimulator.Model
{
    /// <summary>
    /// Paquete de telemetría instantánea en C# puro emitido por el Controller hacia la View.
    /// Desacopla por completo los instrumentos UI de la capa física y de persistencia.
    /// </summary>
    [Serializable]
    public class StructuralTelemetryFrame
    {
        public SeismicResults results;
        public float elapsedTime;
        public float totalDuration;

        public float liveTableDispX;
        public float livePgaG;
        public float liveRoofDispX;
        public float liveControlRoofDispX;
        public float liveTmdDispX;

        public float towerKineticEnergyJ;
        public float tmdEnergyDissipatedJ;
        public float actuatorForceN;
        public float actuatorEnergyJ;
        public float maxStressPercent;

        public float phaseDifferenceDeg;
        public bool isTmdOptimal;
        public float towerNaturalFreqHz;
        public float tmdFreqHz;

        public bool isTwinMode;
        public int floorCount;

        public float[] floorDriftPercent;
        public float[] columnStressMatrix;
        public bool[] columnBrokenMatrix;

        public float[] spectrumBins;
        public float spectrumMinHz;
        public float spectrumMaxHz;
        public float dominantFrequencyHz;
    }
}
