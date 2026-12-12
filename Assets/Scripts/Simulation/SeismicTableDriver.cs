using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Simulation
{
    /// <summary>
    /// Controla la plataforma kinemática multieje (X + Z opcional) de la mesa sísmica.
    /// Regla física inquebrantable: mueve la mesa EXCLUSIVAMENTE mediante Rigidbody.MovePosition()
    /// dentro de FixedUpdate(), calculando además velocidad, aceleración y PGA en unidades g.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class SeismicTableDriver : MonoBehaviour
    {
        [SerializeField] private Rigidbody tableRigidbody;
        [SerializeField] private Vector3 originPosition;
        [SerializeField] private bool hasRecordedOrigin;
        [SerializeField] private float rampInDuration = 0.85f;
        [SerializeField] private float amplitudeSlewRate = 3.0f;

        private readonly SeismicWaveGenerator waveGenerator = new SeismicWaveGenerator();

        private bool isDriving;
        private bool isStopping;

        private SeismicWaveType activeWaveType = SeismicWaveType.Sinusoidal;
        private float targetAmplitude;
        private float currentAmplitude;
        private float targetFrequencyHz = SeismicParameters.DefaultFrequencyHz;
        private float targetTransverseZRatio;
        private float targetDuration = SeismicParameters.DefaultSimulationDuration;

        private float driveElapsed;
        private float envelope;
        private float stopDuration = 0.75f;
        private float stopElapsed;
        private Vector2 stopStartOffsetXZ;
        private Vector2 currentOffsetXZ;

        private Vector3 prevSampledPos;
        private Vector3 prevSampledVel;
        private int physicsStepSampleCount;

        public Rigidbody TableRigidbody => tableRigidbody;
        public Vector3 OriginPosition => originPosition;
        public Vector3 CurrentPosition => tableRigidbody != null ? tableRigidbody.position : transform.position;

        public float CurrentDisplacementX => CurrentPosition.x - originPosition.x;
        public float CurrentDisplacementZ => CurrentPosition.z - originPosition.z;
        public Vector3 CurrentVelocity { get; private set; }
        public Vector3 CurrentAcceleration { get; private set; }
        public float CurrentPgaG { get; private set; }
        public float MaxPgaG { get; private set; }
        public float CurrentDriveFrequencyHz => waveGenerator.CurrentEffectiveFrequencyHz;

        public bool IsDriving => isDriving;
        public bool IsStopping => isStopping;
        public bool IsStoppedAtOrigin => !isDriving && !isStopping && currentOffsetXZ.sqrMagnitude < 0.000025f;

        private void Awake()
        {
            EnsureRigidbodyConfigured();
            if (!hasRecordedOrigin)
            {
                originPosition = transform.position;
                hasRecordedOrigin = true;
            }

            prevSampledPos = originPosition;
        }

        public void EnsureRigidbodyConfigured()
        {
            if (tableRigidbody == null)
            {
                tableRigidbody = GetComponent<Rigidbody>();
            }

            if (tableRigidbody != null)
            {
                tableRigidbody.isKinematic = true;
                tableRigidbody.useGravity = false;
                tableRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
                tableRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
        }

        public void ConfigureOrigin(Vector3 origin)
        {
            originPosition = origin;
            hasRecordedOrigin = true;
        }

        public void ConfigureParameters(SeismicParameters parameters)
        {
            if (parameters == null)
            {
                return;
            }

            activeWaveType = parameters.waveType;
            targetAmplitude = Mathf.Max(0f, parameters.amplitude);
            targetFrequencyHz = Mathf.Max(0.1f, parameters.frequencyHz);
            targetTransverseZRatio = Mathf.Clamp01(parameters.transverseZRatio);
            targetDuration = Mathf.Max(1f, parameters.simulationDuration);
        }

        public void ConfigureParameters(float amplitude, float frequencyHz)
        {
            targetAmplitude = Mathf.Max(0f, amplitude);
            targetFrequencyHz = Mathf.Max(0.1f, frequencyHz);
        }

        public void StartOscillation(SeismicParameters parameters)
        {
            EnsureRigidbodyConfigured();
            ConfigureParameters(parameters);

            waveGenerator.Reset();
            currentAmplitude = targetAmplitude;
            driveElapsed = 0f;
            envelope = 0f;
            isStopping = false;
            isDriving = true;

            CurrentVelocity = Vector3.zero;
            CurrentAcceleration = Vector3.zero;
            CurrentPgaG = 0f;
            MaxPgaG = 0f;
            prevSampledPos = CurrentPosition;
            prevSampledVel = Vector3.zero;
            physicsStepSampleCount = 0;
        }

        public void BeginGracefulStop(float durationSeconds = 0.75f)
        {
            if (!isDriving && !isStopping)
            {
                return;
            }

            isDriving = false;
            isStopping = true;
            stopDuration = Mathf.Max(0.15f, durationSeconds);
            stopElapsed = 0f;
            stopStartOffsetXZ = currentOffsetXZ;
        }

        public void ResetToOriginImmediate()
        {
            EnsureRigidbodyConfigured();
            if (!hasRecordedOrigin)
            {
                originPosition = transform.position;
                hasRecordedOrigin = true;
            }

            isDriving = false;
            isStopping = false;
            waveGenerator.Reset();

            driveElapsed = 0f;
            envelope = 0f;
            currentOffsetXZ = Vector2.zero;
            currentAmplitude = 0f;
            stopElapsed = 0f;
            stopStartOffsetXZ = Vector2.zero;

            CurrentVelocity = Vector3.zero;
            CurrentAcceleration = Vector3.zero;
            CurrentPgaG = 0f;
            MaxPgaG = 0f;
            prevSampledPos = originPosition;
            prevSampledVel = Vector3.zero;
            physicsStepSampleCount = 0;

            transform.position = originPosition;
            transform.rotation = Quaternion.identity;

            if (tableRigidbody != null)
            {
                tableRigidbody.position = originPosition;
                tableRigidbody.rotation = Quaternion.identity;
                tableRigidbody.MovePosition(originPosition);
            }
        }

        private void FixedUpdate()
        {
            if (tableRigidbody == null)
            {
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (dt <= 0.00001f)
            {
                return;
            }

            Vector3 targetPos = originPosition;

            if (isDriving)
            {
                driveElapsed += dt;
                currentAmplitude = Mathf.MoveTowards(currentAmplitude, targetAmplitude, amplitudeSlewRate * dt);

                if (rampInDuration > 0.001f)
                {
                    envelope = Mathf.MoveTowards(envelope, 1f, dt / rampInDuration);
                }
                else
                {
                    envelope = 1f;
                }

                currentOffsetXZ = waveGenerator.EvaluateDisplacementXZ(
                    dt,
                    driveElapsed,
                    targetDuration,
                    activeWaveType,
                    currentAmplitude,
                    targetFrequencyHz,
                    targetTransverseZRatio,
                    envelope);

                targetPos = originPosition + new Vector3(currentOffsetXZ.x, 0f, currentOffsetXZ.y);
                tableRigidbody.MovePosition(targetPos);
                UpdateKinematics(targetPos, dt);
            }
            else if (isStopping)
            {
                stopElapsed += dt;
                float t = Mathf.Clamp01(stopElapsed / stopDuration);
                float ease = 1f - (t * t * (3f - 2f * t));
                currentOffsetXZ = stopStartOffsetXZ * ease;

                targetPos = originPosition + new Vector3(currentOffsetXZ.x, 0f, currentOffsetXZ.y);
                tableRigidbody.MovePosition(targetPos);
                UpdateKinematics(targetPos, dt);

                if (t >= 1f)
                {
                    currentOffsetXZ = Vector2.zero;
                    isStopping = false;
                    CurrentVelocity = Vector3.zero;
                    CurrentAcceleration = Vector3.zero;
                    CurrentPgaG = 0f;
                    tableRigidbody.MovePosition(originPosition);
                }
            }
            else
            {
                CurrentVelocity = Vector3.zero;
                CurrentAcceleration = Vector3.zero;
                CurrentPgaG = 0f;
                prevSampledPos = CurrentPosition;
                prevSampledVel = Vector3.zero;
                physicsStepSampleCount = 0;
            }
        }

        private void UpdateKinematics(Vector3 targetPos, float dt)
        {
            Vector3 velocity = (targetPos - prevSampledPos) / dt;
            if (physicsStepSampleCount >= 2)
            {
                Vector3 accel = (velocity - prevSampledVel) / dt;
                CurrentAcceleration = accel;
                float pgaG = accel.magnitude / 9.81f;
                CurrentPgaG = pgaG;
                if (pgaG > MaxPgaG)
                {
                    MaxPgaG = pgaG;
                }
            }
            else
            {
                CurrentAcceleration = Vector3.zero;
                CurrentPgaG = 0f;
            }

            CurrentVelocity = velocity;
            prevSampledPos = targetPos;
            prevSampledVel = velocity;
            physicsStepSampleCount++;
        }
    }
}
