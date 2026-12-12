using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Persistence
{
    /// <summary>
    /// Exportador científico 100% offline a formato CSV UTF-8 en Application.persistentDataPath.
    /// Genera resumen paramétrico y serie temporal muestreada (10 Hz) para análisis externo en Excel / Python / MATLAB.
    /// </summary>
    public static class SimulationCsvExporter
    {
        public static async Task<string> ExportRecordToCsvAsync(SimulationRecord record)
        {
            if (record == null)
            {
                Debug.LogWarning("[SimulationCsvExporter] No se puede exportar: registro nulo.");
                return string.Empty;
            }

            string fileName = $"seismic_record_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{ShortId(record.id)}.csv";
            string filePath = Path.Combine(Application.persistentDataPath, fileName);

            var sb = new StringBuilder(4096);
            CultureInfo inv = CultureInfo.InvariantCulture;

            SeismicParameters p = record.parameters ?? SeismicParameters.CreateDefault();
            SeismicResults r = record.results ?? new SeismicResults();
            string label = !string.IsNullOrWhiteSpace(record.experimentLabel) ? record.experimentLabel : p.experimentLabel;

            sb.AppendLine("# RESUMEN DEL ENSAYO SISMICO");
            sb.AppendLine("id,timestamp_utc,experiment_label,wave_type,amplitude_m,frequency_hz,transverse_z_pct,floors,cross_bracing,base_isolation,twin_mode,damper_mode,break_force_n,tmd_mass_kg,tmd_stiffness_n_m,tmd_damping_ns_m,max_pga_g,max_roof_disp_m,max_drift_pct,fractured_joints,collapsed_floors,survival_time_s,tmd_energy_j,actuator_energy_j,dominant_freq_hz,control_roof_disp_m,peak_reduction_pct,final_state");
            sb.AppendLine(string.Format(
                inv,
                "{0},{1},{2},{3},{4:F4},{5:F3},{6:F1},{7},{8},{9},{10},{11},{12:F1},{13:F2},{14:F2},{15:F2},{16:F4},{17:F4},{18:F3},{19},{20},{21:F3},{22:F3},{23:F3},{24:F3},{25:F4},{26:F2},{27}",
                EscapeCsv(record.id),
                EscapeCsv(record.timestamp),
                EscapeCsv(label),
                p.waveType,
                p.amplitude,
                p.frequencyHz,
                p.transverseZRatio * 100f,
                p.floorCount,
                p.crossBracingEnabled,
                p.baseIsolationEnabled,
                p.twinTowerMode,
                p.damperMode,
                p.structuralBreakForce,
                p.tmdMass,
                p.tmdStiffness,
                p.tmdDamping,
                r.maxPgaG,
                r.maxRoofDisplacement,
                r.maxInterStoryDriftPct,
                r.fracturedJointsCount,
                r.collapsedFloorsCount,
                r.survivalTime,
                r.tmdEnergyDissipatedJ,
                r.actuatorEnergyJ,
                r.dominantFrequencyHz,
                r.controlMaxRoofDisplacement,
                r.peakReductionPercent,
                EscapeCsv(r.finalStructuralState)));

            sb.AppendLine();
            sb.AppendLine("# SERIE TEMPORAL MUESTREADA (10 Hz)");
            sb.AppendLine("time_s,table_disp_x_m,table_accel_g,roof_disp_x_m,control_roof_disp_x_m,tmd_disp_x_m,max_stress_ratio");

            if (record.samples != null)
            {
                for (int i = 0; i < record.samples.Count; i++)
                {
                    TelemetrySample s = record.samples[i];
                    if (s == null)
                    {
                        continue;
                    }

                    sb.AppendLine(string.Format(
                        inv,
                        "{0:F3},{1:F5},{2:F5},{3:F5},{4:F5},{5:F5},{6:F4}",
                        s.time,
                        s.tableDispX,
                        s.tableAccelG,
                        s.roofDispX,
                        s.controlRoofDispX,
                        s.tmdDispX,
                        s.maxStressRatio));
                }
            }

            await WriteCsvSafeAsync(filePath, sb.ToString());
            return filePath;
        }

        public static async Task<string> ExportHistoryToCsvAsync(List<SimulationRecord> records)
        {
            string fileName = $"seismic_history_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
            string filePath = Path.Combine(Application.persistentDataPath, fileName);

            var sb = new StringBuilder(4096);
            CultureInfo inv = CultureInfo.InvariantCulture;

            sb.AppendLine("id,timestamp_utc,experiment_label,wave_type,amplitude_m,frequency_hz,transverse_z_pct,floors,cross_bracing,base_isolation,twin_mode,damper_mode,break_force_n,tmd_mass_kg,tmd_stiffness_n_m,tmd_damping_ns_m,max_pga_g,max_roof_disp_m,max_drift_pct,fractured_joints,collapsed_floors,survival_time_s,tmd_energy_j,actuator_energy_j,dominant_freq_hz,control_roof_disp_m,peak_reduction_pct,final_state");

            if (records != null)
            {
                for (int i = 0; i < records.Count; i++)
                {
                    SimulationRecord rec = records[i];
                    if (rec == null)
                    {
                        continue;
                    }

                    SeismicParameters p = rec.parameters ?? SeismicParameters.CreateDefault();
                    SeismicResults r = rec.results ?? new SeismicResults();
                    string label = !string.IsNullOrWhiteSpace(rec.experimentLabel) ? rec.experimentLabel : p.experimentLabel;

                    sb.AppendLine(string.Format(
                        inv,
                        "{0},{1},{2},{3},{4:F4},{5:F3},{6:F1},{7},{8},{9},{10},{11},{12:F1},{13:F2},{14:F2},{15:F2},{16:F4},{17:F4},{18:F3},{19},{20},{21:F3},{22:F3},{23:F3},{24:F3},{25:F4},{26:F2},{27}",
                        EscapeCsv(rec.id),
                        EscapeCsv(rec.timestamp),
                        EscapeCsv(label),
                        p.waveType,
                        p.amplitude,
                        p.frequencyHz,
                        p.transverseZRatio * 100f,
                        p.floorCount,
                        p.crossBracingEnabled,
                        p.baseIsolationEnabled,
                        p.twinTowerMode,
                        p.damperMode,
                        p.structuralBreakForce,
                        p.tmdMass,
                        p.tmdStiffness,
                        p.tmdDamping,
                        r.maxPgaG,
                        r.maxRoofDisplacement,
                        r.maxInterStoryDriftPct,
                        r.fracturedJointsCount,
                        r.collapsedFloorsCount,
                        r.survivalTime,
                        r.tmdEnergyDissipatedJ,
                        r.actuatorEnergyJ,
                        r.dominantFrequencyHz,
                        r.controlMaxRoofDisplacement,
                        r.peakReductionPercent,
                        EscapeCsv(r.finalStructuralState)));
                }
            }

            await WriteCsvSafeAsync(filePath, sb.ToString());
            return filePath;
        }

        private static async Task WriteCsvSafeAsync(string filePath, string content)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await File.WriteAllTextAsync(filePath, content, new UTF8Encoding(true));
            Debug.Log($"[SimulationCsvExporter] CSV exportado exitosamente en: {filePath}");
        }

        private static string ShortId(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return "0000";
            }

            return id.Length <= 6 ? id : id.Substring(0, 6);
        }

        private static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0)
            {
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }

            return value;
        }
    }
}
