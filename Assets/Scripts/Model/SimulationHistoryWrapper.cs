using System;
using System.Collections.Generic;

namespace SeismicSimulator.Model
{
    /// <summary>
    /// Contenedor serializable para compatibilidad completa con JsonUtility.
    /// </summary>
    [Serializable]
    public class SimulationHistoryWrapper
    {
        public List<SimulationRecord> records = new List<SimulationRecord>();

        public SimulationHistoryWrapper Clone()
        {
            var copy = new SimulationHistoryWrapper();
            if (records == null)
            {
                return copy;
            }

            for (int i = 0; i < records.Count; i++)
            {
                if (records[i] != null)
                {
                    copy.records.Add(records[i].Clone());
                }
            }

            return copy;
        }
    }
}
