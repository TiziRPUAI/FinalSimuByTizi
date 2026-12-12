using System;
using System.Collections.Generic;

namespace SeismicSimulator.Model
{
    /// <summary>
    /// Registro inmutable de una ejecución completa de simulación sísmica.
    /// Incluye etiqueta de ensayo, parámetros completos, resultados y serie temporal muestreada a 10 Hz.
    /// </summary>
    [Serializable]
    public class SimulationRecord
    {
        public string id;
        public string timestamp;
        public string experimentLabel;
        public SeismicParameters parameters;
        public SeismicResults results;
        public List<TelemetrySample> samples = new List<TelemetrySample>();

        public SimulationRecord()
        {
            id = Guid.NewGuid().ToString("N");
            timestamp = DateTime.UtcNow.ToString("O");
            parameters = SeismicParameters.CreateDefault();
            experimentLabel = parameters.experimentLabel;
            results = new SeismicResults();
            samples = new List<TelemetrySample>();
        }

        public SimulationRecord(
            SeismicParameters parameters,
            SeismicResults results,
            List<TelemetrySample> sampledSeries = null,
            string labelOverride = null)
        {
            id = Guid.NewGuid().ToString("N");
            timestamp = DateTime.UtcNow.ToString("O");
            this.parameters = parameters != null ? parameters.Clone() : SeismicParameters.CreateDefault();
            this.results = results != null ? results.Clone() : new SeismicResults();
            experimentLabel = !string.IsNullOrWhiteSpace(labelOverride)
                ? labelOverride
                : this.parameters.experimentLabel;

            samples = new List<TelemetrySample>();
            if (sampledSeries != null)
            {
                for (int i = 0; i < sampledSeries.Count; i++)
                {
                    if (sampledSeries[i] != null)
                    {
                        samples.Add(sampledSeries[i].Clone());
                    }
                }
            }
        }

        public SimulationRecord Clone()
        {
            var clonedSamples = new List<TelemetrySample>();
            if (samples != null)
            {
                for (int i = 0; i < samples.Count; i++)
                {
                    if (samples[i] != null)
                    {
                        clonedSamples.Add(samples[i].Clone());
                    }
                }
            }

            SeismicParameters clonedParams = parameters != null ? parameters.Clone() : SeismicParameters.CreateDefault();
            return new SimulationRecord
            {
                id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id,
                timestamp = string.IsNullOrEmpty(timestamp) ? DateTime.UtcNow.ToString("O") : timestamp,
                experimentLabel = !string.IsNullOrWhiteSpace(experimentLabel) ? experimentLabel : clonedParams.experimentLabel,
                parameters = clonedParams,
                results = results != null ? results.Clone() : new SeismicResults(),
                samples = clonedSamples
            };
        }
    }
}
