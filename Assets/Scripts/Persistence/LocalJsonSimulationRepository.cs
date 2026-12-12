using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Persistence
{
    /// <summary>
    /// Implementación 100% offline del repositorio mediante JSON local en Application.persistentDataPath.
    /// Maneja de forma segura archivos inexistentes, JSON corrupto y operaciones asincrónicas de I/O.
    /// </summary>
    public class LocalJsonSimulationRepository : SimulationRepository
    {
        private const string HistoryFileName = "seismic_simulation_history.json";

        private readonly SemaphoreSlim ioLock = new SemaphoreSlim(1, 1);
        private string resolvedFilePath;

        public override string StoragePath
        {
            get
            {
                EnsureFilePathResolved();
                return resolvedFilePath;
            }
        }

        private void Awake()
        {
            EnsureFilePathResolved();
            Debug.Log($"[LocalJsonSimulationRepository] Inicializado. Archivo de persistencia JSON: {resolvedFilePath}");
        }

        private void OnDestroy()
        {
            ioLock.Dispose();
        }

        public override async Task SaveAsync(SimulationRecord record)
        {
            if (record == null)
            {
                Debug.LogWarning("[LocalJsonSimulationRepository] SaveAsync ignorado: registro nulo.");
                return;
            }

            EnsureFilePathResolved();
            SimulationRecord safeCopy = record.Clone();

            await ioLock.WaitAsync();
            try
            {
                SimulationHistoryWrapper wrapper = await ReadWrapperUnlockedAsync();
                int existingIndex = wrapper.records.FindIndex(r => r != null && string.Equals(r.id, safeCopy.id, StringComparison.Ordinal));
                if (existingIndex >= 0)
                {
                    wrapper.records[existingIndex] = safeCopy;
                }
                else
                {
                    wrapper.records.Add(safeCopy);
                }

                await WriteWrapperUnlockedAsync(wrapper);
                Debug.Log($"[LocalJsonSimulationRepository] Registro '{safeCopy.id}' guardado correctamente en: {resolvedFilePath}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LocalJsonSimulationRepository] Error al guardar registro en '{resolvedFilePath}': {ex.Message}");
            }
            finally
            {
                ioLock.Release();
            }
        }

        public override async Task<SimulationRecord> LoadAsync(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return null;
            }

            EnsureFilePathResolved();

            await ioLock.WaitAsync();
            try
            {
                SimulationHistoryWrapper wrapper = await ReadWrapperUnlockedAsync();
                for (int i = 0; i < wrapper.records.Count; i++)
                {
                    SimulationRecord entry = wrapper.records[i];
                    if (entry != null && string.Equals(entry.id, id, StringComparison.Ordinal))
                    {
                        return entry.Clone();
                    }
                }

                return null;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LocalJsonSimulationRepository] Error al leer registro '{id}': {ex.Message}");
                return null;
            }
            finally
            {
                ioLock.Release();
            }
        }

        public override async Task AddToHistoryAsync(SimulationRecord record)
        {
            if (record == null)
            {
                Debug.LogWarning("[LocalJsonSimulationRepository] AddToHistoryAsync ignorado: registro nulo.");
                return;
            }

            EnsureFilePathResolved();
            SimulationRecord safeCopy = record.Clone();

            await ioLock.WaitAsync();
            try
            {
                SimulationHistoryWrapper wrapper = await ReadWrapperUnlockedAsync();
                wrapper.records.Add(safeCopy);
                await WriteWrapperUnlockedAsync(wrapper);
                Debug.Log($"[LocalJsonSimulationRepository] Historial actualizado ({wrapper.records.Count} registros). Guardado en: {resolvedFilePath}");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LocalJsonSimulationRepository] Error al agregar registro al historial en '{resolvedFilePath}': {ex.Message}");
            }
            finally
            {
                ioLock.Release();
            }
        }

        public override async Task<List<SimulationRecord>> LoadHistoryAsync()
        {
            EnsureFilePathResolved();

            await ioLock.WaitAsync();
            try
            {
                SimulationHistoryWrapper wrapper = await ReadWrapperUnlockedAsync();
                var result = new List<SimulationRecord>(wrapper.records.Count);
                for (int i = 0; i < wrapper.records.Count; i++)
                {
                    if (wrapper.records[i] != null)
                    {
                        result.Add(wrapper.records[i].Clone());
                    }
                }

                return result;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LocalJsonSimulationRepository] Error al cargar historial desde '{resolvedFilePath}': {ex.Message}");
                return new List<SimulationRecord>();
            }
            finally
            {
                ioLock.Release();
            }
        }

        private void EnsureFilePathResolved()
        {
            if (string.IsNullOrEmpty(resolvedFilePath))
            {
                resolvedFilePath = Path.Combine(Application.persistentDataPath, HistoryFileName);
            }
        }

        private async Task<SimulationHistoryWrapper> ReadWrapperUnlockedAsync()
        {
            if (!File.Exists(resolvedFilePath))
            {
                return new SimulationHistoryWrapper();
            }

            string rawJson = await File.ReadAllTextAsync(resolvedFilePath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return new SimulationHistoryWrapper();
            }

            try
            {
                SimulationHistoryWrapper parsed = JsonUtility.FromJson<SimulationHistoryWrapper>(rawJson);
                if (parsed == null || parsed.records == null)
                {
                    Debug.LogWarning($"[LocalJsonSimulationRepository] JSON vacío o con formato inesperado en '{resolvedFilePath}'. Se usará un historial nuevo.");
                    return new SimulationHistoryWrapper();
                }

                return parsed;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LocalJsonSimulationRepository] JSON corrupto en '{resolvedFilePath}' ({ex.Message}). Se iniciará un historial limpio.");
                return new SimulationHistoryWrapper();
            }
        }

        private async Task WriteWrapperUnlockedAsync(SimulationHistoryWrapper wrapper)
        {
            string directory = Path.GetDirectoryName(resolvedFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonUtility.ToJson(wrapper, true);
            await File.WriteAllTextAsync(resolvedFilePath, json, Encoding.UTF8);
        }
    }
}
