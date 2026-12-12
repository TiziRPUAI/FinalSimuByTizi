namespace SeismicSimulator.Model
{
    /// <summary>
    /// Perfiles de onda sísmica soportados por la mesa vibratoria.
    /// </summary>
    public enum SeismicWaveType
    {
        Sinusoidal = 0,
        FrequencySweep = 1,
        NearFaultPulse = 2,
        SyntheticElCentro = 3,
        SyntheticKobe = 4
    }
}
