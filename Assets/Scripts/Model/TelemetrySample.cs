using System;

namespace SeismicSimulator.Model
{
    /// <summary>
    /// Muestra temporal compacta (10 Hz) almacenada dentro de SimulationRecord
    /// para re-inspeccionar o superponer la gráfica de cualquier ensayo histórico.
    /// </summary>
    [Serializable]
    public class TelemetrySample
    {
        public float time;
        public float tableDispX;
        public float tableAccelG;
        public float roofDispX;
        public float controlRoofDispX;
        public float tmdDispX;
        public float maxStressRatio;

        public TelemetrySample Clone()
        {
            return new TelemetrySample
            {
                time = time,
                tableDispX = tableDispX,
                tableAccelG = tableAccelG,
                roofDispX = roofDispX,
                controlRoofDispX = controlRoofDispX,
                tmdDispX = tmdDispX,
                maxStressRatio = maxStressRatio
            };
        }
    }
}
