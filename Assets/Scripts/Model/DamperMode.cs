namespace SeismicSimulator.Model
{
    /// <summary>
    /// Tecnología de control sísmico montada sobre la azotea de la torre.
    /// </summary>
    public enum DamperMode
    {
        None = 0,
        SlidingTMD = 1,
        PendulumTMD = 2,
        ActiveTMD_PID = 3
    }
}
