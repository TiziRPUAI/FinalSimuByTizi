namespace SeismicSimulator.Controller
{
    /// <summary>
    /// Máquina de estados finitos (FSM) del ciclo de vida de cada ensayo sísmico.
    /// </summary>
    public enum SimulationState
    {
        Initializing,
        Ready,
        Running,
        Settling,
        Finished
    }
}
