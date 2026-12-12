using System;
using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Simulation
{
    /// <summary>
    /// Generador determinístico offline de perfiles sísmicos multieje (X + Z transversal).
    /// Soporta onda senoidal, barrido Chirp, pulso Ricker de falla cercana y sismos sintéticos
    /// determinísticos estilo El Centro (1940) y Kobe (1995) con envolvente de Jennings.
    /// </summary>
    [Serializable]
    public class SeismicWaveGenerator
    {
        private const int HarmonicCount = 24;

        private float[] elCentroFreqs;
        private float[] elCentroAmps;
        private float[] elCentroPhasesX;
        private float[] elCentroPhasesZ;
        private float elCentroNorm = 1f;

        private float[] kobeFreqs;
        private float[] kobeAmps;
        private float[] kobePhasesX;
        private float[] kobePhasesZ;
        private float kobeNorm = 1f;

        private float continuousPhaseX;
        private float continuousPhaseZ;
        private float currentSweepFreqHz;

        public float CurrentEffectiveFrequencyHz => currentSweepFreqHz;

        public SeismicWaveGenerator()
        {
            InitializeHarmonicBanks();
        }

        public void Reset()
        {
            continuousPhaseX = 0f;
            continuousPhaseZ = 0f;
            currentSweepFreqHz = 0.5f;
        }

        public Vector2 EvaluateDisplacementXZ(
            float dt,
            float elapsed,
            float duration,
            SeismicWaveType waveType,
            float amplitude,
            float frequencyHz,
            float transverseZRatio,
            float envelope)
        {
            if (elCentroFreqs == null || kobeFreqs == null)
            {
                InitializeHarmonicBanks();
            }

            float safeDuration = Mathf.Max(1f, duration);
            float safeFreq = Mathf.Max(0.1f, frequencyHz);
            float zScale = Mathf.Clamp01(transverseZRatio);
            float smoothEnv = envelope * envelope * (3f - 2f * envelope);

            float normX = 0f;
            float normZ = 0f;

            switch (waveType)
            {
                case SeismicWaveType.Sinusoidal:
                {
                    currentSweepFreqHz = safeFreq;
                    continuousPhaseX += 2f * Mathf.PI * safeFreq * dt;
                    continuousPhaseZ += 2f * Mathf.PI * (safeFreq * 1.12f) * dt;
                    WrapPhases();

                    normX = smoothEnv * Mathf.Sin(continuousPhaseX);
                    normZ = smoothEnv * 0.82f * Mathf.Cos(continuousPhaseZ);
                    break;
                }

                case SeismicWaveType.FrequencySweep:
                {
                    float u = Mathf.Clamp01(elapsed / safeDuration);
                    currentSweepFreqHz = Mathf.Lerp(0.5f, 5.0f, u);
                    continuousPhaseX += 2f * Mathf.PI * currentSweepFreqHz * dt;
                    continuousPhaseZ += 2f * Mathf.PI * (currentSweepFreqHz * 1.08f) * dt;
                    WrapPhases();

                    normX = smoothEnv * Mathf.Sin(continuousPhaseX);
                    normZ = smoothEnv * 0.82f * Mathf.Cos(continuousPhaseZ);
                    break;
                }

                case SeismicWaveType.NearFaultPulse:
                {
                    currentSweepFreqHz = safeFreq;
                    float t0 = Mathf.Min(2.6f, safeDuration * 0.25f);
                    float startFade = Mathf.Clamp01(elapsed / 0.35f);
                    startFade = startFade * startFade * (3f - 2f * startFade);

                    normX = startFade * EvaluateRicker(elapsed - t0, safeFreq);
                    normZ = startFade * 0.85f * EvaluateRicker(elapsed - (t0 + 0.18f), safeFreq * 1.10f);
                    break;
                }

                case SeismicWaveType.SyntheticElCentro:
                {
                    currentSweepFreqHz = 1.65f;
                    float jennings = EvaluateJenningsEnvelope(elapsed, safeDuration, 0.14f, 0.56f, 2.8f);
                    normX = jennings * EvaluateHarmonicSum(elapsed, elCentroFreqs, elCentroAmps, elCentroPhasesX, elCentroNorm);
                    normZ = jennings * 0.85f * EvaluateHarmonicSum(elapsed, elCentroFreqs, elCentroAmps, elCentroPhasesZ, elCentroNorm);
                    break;
                }

                case SeismicWaveType.SyntheticKobe:
                {
                    currentSweepFreqHz = 1.45f;
                    float jennings = EvaluateJenningsEnvelope(elapsed, safeDuration, 0.10f, 0.42f, 3.4f);
                    float pulseBoost = EvaluateRicker(elapsed - safeDuration * 0.22f, 1.35f) * 0.42f;
                    float rawX = EvaluateHarmonicSum(elapsed, kobeFreqs, kobeAmps, kobePhasesX, kobeNorm) * 0.72f + pulseBoost;
                    float rawZ = EvaluateHarmonicSum(elapsed, kobeFreqs, kobeAmps, kobePhasesZ, kobeNorm) * 0.72f + pulseBoost * 0.65f;

                    normX = jennings * SoftLimitTanh(rawX);
                    normZ = jennings * 0.85f * SoftLimitTanh(rawZ);
                    break;
                }
            }

            return new Vector2(amplitude * normX, amplitude * zScale * normZ);
        }

        private void WrapPhases()
        {
            const float limit = 2f * Mathf.PI * 1000f;
            if (continuousPhaseX > limit) continuousPhaseX -= limit;
            if (continuousPhaseZ > limit) continuousPhaseZ -= limit;
        }

        private void InitializeHarmonicBanks()
        {
            BuildBank(
                seed: 1940,
                minFreq: 0.65f,
                maxFreq: 4.20f,
                dominantPeakHz: 1.50f,
                bandwidth: 0.85f,
                out elCentroFreqs,
                out elCentroAmps,
                out elCentroPhasesX,
                out elCentroPhasesZ,
                out elCentroNorm);

            BuildBank(
                seed: 1995,
                minFreq: 0.75f,
                maxFreq: 3.70f,
                dominantPeakHz: 1.40f,
                bandwidth: 0.80f,
                out kobeFreqs,
                out kobeAmps,
                out kobePhasesX,
                out kobePhasesZ,
                out kobeNorm);
        }

        private static void BuildBank(
            int seed,
            float minFreq,
            float maxFreq,
            float dominantPeakHz,
            float bandwidth,
            out float[] freqs,
            out float[] amps,
            out float[] phasesX,
            out float[] phasesZ,
            out float peakNorm)
        {
            var rng = new System.Random(seed);
            freqs = new float[HarmonicCount];
            amps = new float[HarmonicCount];
            phasesX = new float[HarmonicCount];
            phasesZ = new float[HarmonicCount];

            for (int i = 0; i < HarmonicCount; i++)
            {
                float t = i / (float)(HarmonicCount - 1);
                float jitter = (float)(rng.NextDouble() - 0.5) * 0.08f;
                float f = Mathf.Lerp(minFreq, maxFreq, t) + jitter;
                freqs[i] = Mathf.Max(0.4f, f);

                float dist = (f - dominantPeakHz) / bandwidth;
                // Realistic Kanai-Tajimi seismic displacement roll-off (~1 / f^1.5 above corner frequency)
                float highFreqRollOff = 1f / Mathf.Pow(Mathf.Max(1f, f / 1.4f), 1.5f);
                float kanaiWeight = (Mathf.Exp(-0.5f * dist * dist) + 0.15f) * highFreqRollOff;
                amps[i] = kanaiWeight * (0.75f + 0.5f * (float)rng.NextDouble());

                phasesX[i] = (float)(rng.NextDouble() * Math.PI * 2.0);
                phasesZ[i] = (float)(rng.NextDouble() * Math.PI * 2.0);
            }

            // Deterministic peak normalization over a 12s reference window
            float maxObserved = 0.001f;
            for (int s = 0; s <= 240; s++)
            {
                float time = s * 0.05f;
                float sum = 0f;
                for (int i = 0; i < HarmonicCount; i++)
                {
                    sum += amps[i] * Mathf.Sin(2f * Mathf.PI * freqs[i] * time + phasesX[i]);
                }

                float abs = Mathf.Abs(sum);
                if (abs > maxObserved)
                {
                    maxObserved = abs;
                }
            }

            peakNorm = maxObserved * 0.95f;
        }

        private static float EvaluateHarmonicSum(float t, float[] freqs, float[] amps, float[] phases, float norm)
        {
            float sum = 0f;
            for (int i = 0; i < freqs.Length; i++)
            {
                sum += amps[i] * Mathf.Sin(2f * Mathf.PI * freqs[i] * t + phases[i]);
            }

            // Smooth C-infinity soft limiter avoids artificial numerical acceleration spikes
            return SoftLimitTanh(sum / Mathf.Max(0.001f, norm));
        }

        private static float SoftLimitTanh(float value)
        {
            return (float)Math.Tanh(value);
        }

        private static float EvaluateRicker(float tau, float freqHz)
        {
            float a = Mathf.PI * freqHz * tau;
            float a2 = a * a;
            if (a2 > 36f)
            {
                return 0f;
            }

            return (1f - 2f * a2) * Mathf.Exp(-a2);
        }

        private static float EvaluateJenningsEnvelope(float t, float duration, float t1Ratio, float t2Ratio, float decayRate)
        {
            float u = Mathf.Clamp01(t / duration);
            float env;
            if (u < t1Ratio)
            {
                float r = u / Mathf.Max(0.01f, t1Ratio);
                env = r * r;
            }
            else if (u <= t2Ratio)
            {
                env = 1f;
            }
            else
            {
                float tail = (u - t2Ratio) / Mathf.Max(0.05f, 1f - t2Ratio);
                env = Mathf.Exp(-decayRate * tail);
            }

            // Smoothstep fade-out at the very end so velocity and acceleration smoothly approach zero
            if (u > 0.92f)
            {
                float endFade = Mathf.Clamp01((1f - u) / 0.08f);
                env *= endFade * endFade * (3f - 2f * endFade);
            }

            return env;
        }
    }
}
