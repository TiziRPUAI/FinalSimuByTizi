using System;

namespace SeismicSimulator.Model
{
    /// <summary>
    /// Parámetros de configuración del ensayo sísmico, estructura y sistema TMD.
    /// Clase C# pura (sin dependencias de MonoBehaviour, UnityEngine ni UI).
    /// </summary>
    [Serializable]
    public class SeismicParameters
    {
        public const float MinAmplitude = 0.05f;
        public const float MaxAmplitude = 1.50f;
        public const float DefaultAmplitude = 0.25f;

        public const float MinFrequencyHz = 0.50f;
        public const float MaxFrequencyHz = 6.00f;
        public const float DefaultFrequencyHz = 1.50f;

        public const float MinTransverseZRatio = 0.0f;
        public const float MaxTransverseZRatio = 1.0f;
        public const float DefaultTransverseZRatio = 0.0f;

        public const float MinStructuralBreakForce = 50f;
        public const float MaxStructuralBreakForce = 2000f;
        public const float DefaultStructuralBreakForce = 950f;

        public const int MinFloorCount = 4;
        public const int MaxFloorCount = 8;
        public const int DefaultFloorCount = 6;

        public const float MinTmdMass = 1.0f;
        public const float MaxTmdMass = 50.0f;
        public const float DefaultTmdMass = 6.0f;

        public const float MinTmdStiffness = 20f;
        public const float MaxTmdStiffness = 1200f;
        public const float DefaultTmdStiffness = 211.3f;

        public const float MinTmdDamping = 1f;
        public const float MaxTmdDamping = 150f;
        public const float DefaultTmdDamping = 26.5f;

        public const bool DefaultTmdEnabled = true;
        public const float DefaultSimulationDuration = 12.0f;

        // Constantes estructurales calibradas del modelo físico multi-columna (4 columnas + losa por piso)
        public const float CalibratedStoryMassKg = 2.0f;
        public const float CalibratedBaseStoryStiffness = 3056.8f;
        public const float CrossBracingStiffnessMultiplier = 1.60f;
        public const float BaseIsolationStiffnessRatio = 0.18f;

        public float amplitude = DefaultAmplitude;
        public float frequencyHz = DefaultFrequencyHz;
        public float structuralBreakForce = DefaultStructuralBreakForce;
        public float tmdMass = DefaultTmdMass;
        public bool tmdEnabled = DefaultTmdEnabled;
        public float simulationDuration = DefaultSimulationDuration;

        // Extensión Fase 2 — Laboratorio de Ingeniería Sísmica
        public SeismicWaveType waveType = SeismicWaveType.Sinusoidal;
        public float transverseZRatio = DefaultTransverseZRatio;
        public int floorCount = DefaultFloorCount;
        public bool crossBracingEnabled = false;
        public bool baseIsolationEnabled = false;
        public bool twinTowerMode = false;
        public DamperMode damperMode = DamperMode.SlidingTMD;
        public float tmdStiffness = DefaultTmdStiffness;
        public float tmdDamping = DefaultTmdDamping;
        public string experimentLabel = "Ensayo Personalizado";

        public SeismicParameters()
        {
            SyncDamperEnabledFlag();
        }

        public SeismicParameters(
            float amplitude,
            float frequencyHz,
            float structuralBreakForce,
            float tmdMass,
            bool tmdEnabled,
            float simulationDuration = DefaultSimulationDuration)
        {
            this.amplitude = amplitude;
            this.frequencyHz = frequencyHz;
            this.structuralBreakForce = structuralBreakForce;
            this.tmdMass = tmdMass;
            this.tmdEnabled = tmdEnabled;
            this.damperMode = tmdEnabled ? DamperMode.SlidingTMD : DamperMode.None;
            this.simulationDuration = simulationDuration;
            Clamp();
        }

        public static SeismicParameters CreateDefault()
        {
            var parameters = new SeismicParameters
            {
                amplitude = DefaultAmplitude,
                frequencyHz = DefaultFrequencyHz,
                structuralBreakForce = DefaultStructuralBreakForce,
                tmdMass = DefaultTmdMass,
                simulationDuration = DefaultSimulationDuration,
                waveType = SeismicWaveType.Sinusoidal,
                transverseZRatio = DefaultTransverseZRatio,
                floorCount = DefaultFloorCount,
                crossBracingEnabled = false,
                baseIsolationEnabled = false,
                twinTowerMode = false,
                damperMode = DamperMode.SlidingTMD,
                experimentLabel = "Ensayo Base (Den Hartog)"
            };

            ApplyDenHartogTuning(parameters);
            parameters.Clamp();
            return parameters;
        }

        public static void ApplyDenHartogTuning(SeismicParameters parameters)
        {
            if (parameters == null)
            {
                return;
            }

            parameters.Clamp();
            ComputeDenHartogOptimal(
                parameters.floorCount,
                parameters.crossBracingEnabled,
                parameters.baseIsolationEnabled,
                parameters.tmdMass,
                out _,
                out _,
                out float optK,
                out float optC);

            parameters.tmdStiffness = ClampValue(optK, MinTmdStiffness, MaxTmdStiffness);
            parameters.tmdDamping = ClampValue(optC, MinTmdDamping, MaxTmdDamping);
        }

        /// <summary>
        /// Calcula analíticamente la frecuencia fundamental de la torre (f1) y los parámetros óptimos
        /// de sintonización de Den Hartog según masa modal efectiva, número de pisos, arriostramiento y aislación basal.
        /// </summary>
        public static void ComputeDenHartogOptimal(
            int floors,
            bool crossBracing,
            bool baseIsolation,
            float tmdMassKg,
            out float naturalFreqHz,
            out float effectiveModalMassKg,
            out float optimalStiffness,
            out float optimalDamping)
        {
            int n = floors < MinFloorCount ? MinFloorCount : (floors > MaxFloorCount ? MaxFloorCount : floors);
            double mStory = CalibratedStoryMassKg;
            double kStory = CalibratedBaseStoryStiffness * (crossBracing ? CrossBracingStiffnessMultiplier : 1.0);
            double sinTerm = Math.Sin(Math.PI / (2.0 * (2 * n + 1)));
            double lambda1 = 4.0 * sinTerm * sinTerm;
            double omega1 = Math.Sqrt(lambda1 * kStory / mStory);

            if (baseIsolation)
            {
                double kBuildEq = 0.85 * n * mStory * omega1 * omega1;
                double kIso = BaseIsolationStiffnessRatio * CalibratedBaseStoryStiffness;
                double kSeries = 1.0 / ((1.0 / kIso) + (1.0 / kBuildEq));
                omega1 = Math.Sqrt(kSeries / (0.92 * n * mStory));
                effectiveModalMassKg = (float)(0.92 * n * mStory);
            }
            else
            {
                effectiveModalMassKg = (float)(0.85 * n * mStory);
            }

            naturalFreqHz = (float)(omega1 / (2.0 * Math.PI));

            double mD = ClampValue(tmdMassKg, MinTmdMass, MaxTmdMass);
            double mu = mD / Math.Max(1.0, effectiveModalMassKg);
            double fRatioOpt = 1.0 / (1.0 + mu);
            double zetaOpt = Math.Sqrt((3.0 * mu) / (8.0 * (1.0 + mu)));
            double omegaTmd = omega1 * fRatioOpt;

            optimalStiffness = (float)(mD * omegaTmd * omegaTmd);
            optimalDamping = (float)(2.0 * zetaOpt * mD * omegaTmd);
        }

        public void SyncDamperEnabledFlag()
        {
            tmdEnabled = damperMode != DamperMode.None;
        }

        public void Clamp()
        {
            amplitude = ClampValue(amplitude, MinAmplitude, MaxAmplitude);
            frequencyHz = ClampValue(frequencyHz, MinFrequencyHz, MaxFrequencyHz);
            transverseZRatio = ClampValue(transverseZRatio, MinTransverseZRatio, MaxTransverseZRatio);
            structuralBreakForce = ClampValue(structuralBreakForce, MinStructuralBreakForce, MaxStructuralBreakForce);
            floorCount = floorCount < MinFloorCount ? MinFloorCount : (floorCount > MaxFloorCount ? MaxFloorCount : floorCount);
            tmdMass = ClampValue(tmdMass, MinTmdMass, MaxTmdMass);
            tmdStiffness = ClampValue(tmdStiffness, MinTmdStiffness, MaxTmdStiffness);
            tmdDamping = ClampValue(tmdDamping, MinTmdDamping, MaxTmdDamping);
            simulationDuration = simulationDuration < 1.0f ? 1.0f : simulationDuration;
            if (string.IsNullOrWhiteSpace(experimentLabel))
            {
                experimentLabel = "Ensayo Personalizado";
            }

            SyncDamperEnabledFlag();
        }

        public SeismicParameters Clone()
        {
            return new SeismicParameters
            {
                amplitude = amplitude,
                frequencyHz = frequencyHz,
                structuralBreakForce = structuralBreakForce,
                tmdMass = tmdMass,
                tmdEnabled = damperMode != DamperMode.None,
                simulationDuration = simulationDuration,
                waveType = waveType,
                transverseZRatio = transverseZRatio,
                floorCount = floorCount,
                crossBracingEnabled = crossBracingEnabled,
                baseIsolationEnabled = baseIsolationEnabled,
                twinTowerMode = twinTowerMode,
                damperMode = damperMode,
                tmdStiffness = tmdStiffness,
                tmdDamping = tmdDamping,
                experimentLabel = experimentLabel
            };
        }

        private static float ClampValue(float value, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return min;
            }

            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }
}
