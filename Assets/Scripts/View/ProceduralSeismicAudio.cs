using UnityEngine;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Motor de audio 100% sintetizado por código (AudioClip.Create) sin archivos externos:
    /// - Zumbido hidráulico modulado por velocidad de la mesa.
    /// - Crujido estructural por encima del 65% de estrés.
    /// - Estallido seco en cada fractura OnJointBreak.
    /// - Beep técnico al alcanzar Ready o Finished.
    /// </summary>
    public class ProceduralSeismicAudio : MonoBehaviour
    {
        private const int SampleRate = 44100;

        private AudioSource servoSource;
        private AudioSource creakSource;
        private AudioSource sfxSource;

        private AudioClip servoHumClip;
        private AudioClip creakClip;
        private AudioClip fractureSnapClip;
        private AudioClip readyBeepClip;
        private AudioClip finishedBeepClip;

        private bool isMuted;

        public bool IsMuted => isMuted;

        private void Awake()
        {
            BuildSynthesizedClips();
            ConfigureAudioSources();
        }

        private void OnDestroy()
        {
            if (servoHumClip != null) Destroy(servoHumClip);
            if (creakClip != null) Destroy(creakClip);
            if (fractureSnapClip != null) Destroy(fractureSnapClip);
            if (readyBeepClip != null) Destroy(readyBeepClip);
            if (finishedBeepClip != null) Destroy(finishedBeepClip);
        }

        public void SetMuted(bool muted)
        {
            isMuted = muted;
            if (servoSource != null) servoSource.mute = muted;
            if (creakSource != null) creakSource.mute = muted;
            if (sfxSource != null) sfxSource.mute = muted;
        }

        public void UpdateContinuousAudio(float tableSpeed, float maxStressRatio, bool isActiveRunning)
        {
            if (servoSource == null || creakSource == null)
            {
                return;
            }

            if (!isActiveRunning || isMuted)
            {
                servoSource.volume = Mathf.MoveTowards(servoSource.volume, 0f, Time.unscaledDeltaTime * 3.5f);
                creakSource.volume = Mathf.MoveTowards(creakSource.volume, 0f, Time.unscaledDeltaTime * 4.5f);
                return;
            }

            float normSpeed = Mathf.Clamp01(tableSpeed / 3.5f);
            float targetServoVol = 0.04f + 0.22f * normSpeed;
            servoSource.volume = Mathf.Lerp(servoSource.volume, targetServoVol, Time.unscaledDeltaTime * 10f);
            servoSource.pitch = Mathf.Lerp(servoSource.pitch, 0.78f + 0.55f * normSpeed, Time.unscaledDeltaTime * 8f);

            float creakIntensity = maxStressRatio > 0.65f ? Mathf.Clamp01((maxStressRatio - 0.65f) / 0.35f) : 0f;
            float targetCreakVol = creakIntensity * 0.26f;
            creakSource.volume = Mathf.Lerp(creakSource.volume, targetCreakVol, Time.unscaledDeltaTime * 12f);
            creakSource.pitch = 0.90f + 0.28f * creakIntensity;
        }

        public void PlayFractureSnap()
        {
            if (isMuted || sfxSource == null || fractureSnapClip == null)
            {
                return;
            }

            sfxSource.pitch = Random.Range(0.92f, 1.08f);
            sfxSource.PlayOneShot(fractureSnapClip, 0.72f);
        }

        public void PlayStateBeep(bool isFinished)
        {
            if (isMuted || sfxSource == null)
            {
                return;
            }

            AudioClip clip = isFinished ? finishedBeepClip : readyBeepClip;
            if (clip != null)
            {
                sfxSource.pitch = 1f;
                sfxSource.PlayOneShot(clip, 0.28f);
            }
        }

        private void ConfigureAudioSources()
        {
            servoSource = CreateChildAudioSource("Audio_ServoHydraulic", loop: true, initialClip: servoHumClip);
            creakSource = CreateChildAudioSource("Audio_StructuralCreak", loop: true, initialClip: creakClip);
            sfxSource = CreateChildAudioSource("Audio_FractureAndBeep", loop: false, initialClip: null);

            servoSource.Play();
            creakSource.Play();
        }

        private AudioSource CreateChildAudioSource(string childName, bool loop, AudioClip initialClip)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = loop;
            src.volume = loop ? 0f : 1f;
            src.clip = initialClip;
            return src;
        }

        private void BuildSynthesizedClips()
        {
            servoHumClip = CreateServoHumClip();
            creakClip = CreateCreakClip();
            fractureSnapClip = CreateFractureSnapClip();
            readyBeepClip = CreateBeepClip(784f, 988f);
            finishedBeepClip = CreateBeepClip(988f, 1318f);
        }

        private static AudioClip CreateServoHumClip()
        {
            const float duration = 2.0f;
            int samples = (int)(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float s =
                    0.50f * Mathf.Sin(2f * Mathf.PI * 55f * t) +
                    0.28f * Mathf.Sin(2f * Mathf.PI * 110f * t) +
                    0.12f * Mathf.Sin(2f * Mathf.PI * 165f * t) +
                    0.08f * Mathf.Sin(2f * Mathf.PI * 280f * t);
                data[i] = Mathf.Clamp(s * 0.45f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("Procedural_ServoHum", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateCreakClip()
        {
            const float duration = 1.5f;
            int samples = (int)(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(77);
            float lp = 0f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float mod = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 6f * t);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.86f + noise * 0.14f;
                float groan =
                    0.42f * Mathf.Sin(2f * Mathf.PI * 142f * t + 0.6f * Mathf.Sin(2f * Mathf.PI * 9f * t)) +
                    0.28f * Mathf.Sin(2f * Mathf.PI * 214f * t);
                data[i] = Mathf.Clamp((groan * 0.55f + lp * 0.9f) * mod * 0.5f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("Procedural_StructuralCreak", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateFractureSnapClip()
        {
            const float duration = 0.36f;
            int samples = (int)(SampleRate * duration);
            float[] data = new float[samples];
            var rng = new System.Random(1024);

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float sharpEnv = Mathf.Exp(-t * 28f);
                float bodyEnv = Mathf.Exp(-t * 11f);
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(115f, 36f, t * 3f) * t);
                float crack = Mathf.Sin(2f * Mathf.PI * 680f * t) * Mathf.Exp(-t * 45f);
                data[i] = Mathf.Clamp((noise * sharpEnv * 0.85f + thud * bodyEnv * 0.65f + crack * 0.45f), -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("Procedural_FractureSnap", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateBeepClip(float freqA, float freqB)
        {
            const float duration = 0.16f;
            int samples = (int)(SampleRate * duration);
            float[] data = new float[samples];

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float freq = t < duration * 0.5f ? freqA : freqB;
                float localT = t < duration * 0.5f ? t : (t - duration * 0.5f);
                float env = Mathf.Clamp01(localT / 0.008f) * Mathf.Exp(-localT * 22f);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.5f;
            }

            AudioClip clip = AudioClip.Create($"Procedural_Beep_{freqA}", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
