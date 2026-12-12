using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Persistence
{
    /// <summary>
    /// Contrato abstracto del patrón Repository para desacoplar la lógica de persistencia del Controller.
    /// </summary>
    public abstract class SimulationRepository : MonoBehaviour
    {
        public abstract string StoragePath { get; }

        public abstract Task SaveAsync(SimulationRecord record);

        public abstract Task<SimulationRecord> LoadAsync(string id);

        public abstract Task AddToHistoryAsync(SimulationRecord record);

        public abstract Task<List<SimulationRecord>> LoadHistoryAsync();
    }
}
