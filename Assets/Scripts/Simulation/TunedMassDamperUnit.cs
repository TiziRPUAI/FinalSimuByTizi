using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Simulation
{
    /// <summary>
    /// Sistema de Control Sísmico sobre azotea compatible con 4 modos:
    /// - None: sin amortiguador (cero masa residual).
    /// - SlidingTMD: bloque deslizante sobre rieles con resortes laterales animados.
    /// - PendulumTMD: esfera pendular suspendida dentro de pórtico superior con 4 cables LineRenderer.
    /// - ActiveTMD_PID: bloque deslizante + actuador PID activo en FixedUpdate (pares acción-reacción).
    /// </summary>
    public class TunedMassDamperUnit : MonoBehaviour
    {
        [Header("Cuerpo Físico Principal")]
        [SerializeField] private GameObject tmdBodyObject;
        [SerializeField] private Rigidbody tmdRigidbody;
        [SerializeField] private ConfigurableJoint tmdJoint;
        [SerializeField] private Rigidbody roofRigidbody;

        [Header("Visuales Sliding & Active PID")]
        [SerializeField] private GameObject slidingVisualGroup;
        [SerializeField] private GameObject activeActuatorRing;
        [SerializeField] private Transform leftSpringVisual;
        [SerializeField] private Transform rightSpringVisual;
        [SerializeField] private Transform leftRailMount;
        [SerializeField] private Transform rightRailMount;

        [Header("Visuales Pendulum TMD (estilo Taipei 101)")]
        [SerializeField] private GameObject pendulumVisualGroup;
        [SerializeField] private Transform pendulumSphereTransform;
        [SerializeField] private GameObject roofGantryRoot;
        [SerializeField] private Transform[] gantryCableTopAnchors;
        [SerializeField] private LineRenderer[] cableLineRenderers;
        [SerializeField] private float pendulumEffectiveLength = 1.15f;

        [Header("Parámetros Geométricos y Calibración")]
        [SerializeField] private float blockHalfWidth = 0.425f;
        [SerializeField] private Vector3 slidingMountLocalOffset = new Vector3(0f, 0.48f, 0f);
        [SerializeField] private Vector3 pendulumMountLocalOffset = new Vector3(0f, 0.78f, 0f);
        [SerializeField] private float maxStrokeLimit = 1.05f;
        [SerializeField] private float springVisualRadius = 0.052f;

        [Header("Controlador PID Activo (ATMD)")]
        [SerializeField] private float pidKp = 85f;
        [SerializeField] private float pidKi = 10f;
        [SerializeField] private float pidKd = 50f;
        [SerializeField] private float maxActuatorForceN = 220f;
        [SerializeField] private float pidIntegralLimit = 0.30f;

        private SeismicTableDriver referenceTableDriver;
        private float referenceTowerOffsetX;
        private DamperMode activeMode = DamperMode.SlidingTMD;
        private bool roofCompromised;
        private float currentMassKg = SeismicParameters.DefaultTmdMass;
        private float currentStiffness = SeismicParameters.DefaultTmdStiffness;
        private float currentDamping = SeismicParameters.DefaultTmdDamping;

        private Vector3 prevRoofPos;
        private bool hasPrevRoofPos;
        private float pidIntegralX;
        private float pidIntegralZ;

        // Analizador de fase en cuadratura (hilbert/quadrature demodulator)
        private float roofCosAcc;
        private float roofSinAcc;
        private float tmdCosAcc;
        private float tmdSinAcc;
        private float quadratureClock;
        private float referenceFreqHz = 1.50f;

        public DamperMode ActiveMode => activeMode;
        public bool IsTmdEnabled => activeMode != DamperMode.None;
        public float CurrentMassKg => currentMassKg;
        public float CurrentStiffness => currentStiffness;
        public float CurrentDamping => currentDamping;

        public float EnergyDissipatedJ { get; private set; }
        public float ActuatorEnergyJ { get; private set; }
        public float CurrentActuatorForceN { get; private set; }
        public Vector3 CurrentReactiveForceWorld { get; private set; }
        public float PhaseDifferenceDeg { get; private set; }
        public bool IsOptimalTuning { get; private set; }
        public float NaturalFrequencyHz => currentMassKg > 0.01f
            ? Mathf.Sqrt(currentStiffness / currentMassKg) / (2f * Mathf.PI)
            : 0f;

        public Transform ActiveMassTransform =>
            IsTmdEnabled && tmdBodyObject != null && tmdBodyObject.activeSelf ? tmdBodyObject.transform : null;

        public float CurrentRelativeStrokeX
        {
            get
            {
                if (!IsTmdEnabled || tmdRigidbody == null || roofRigidbody == null)
                {
                    return 0f;
                }

                Vector3 mountPos = roofRigidbody.transform.TransformPoint(GetCurrentMountOffset());
                Vector3 delta = tmdRigidbody.position - mountPos;
                return Vector3.Dot(delta, roofRigidbody.transform.right);
            }
        }

        private void Awake()
        {
            ConfigureRigidbodyPrecision(currentMassKg, useGravity: false);
        }

        private void FixedUpdate()
        {
            if (!IsTmdEnabled || tmdRigidbody == null || roofRigidbody == null || tmdBodyObject == null || !tmdBodyObject.activeSelf)
            {
                CurrentActuatorForceN = 0f;
                CurrentReactiveForceWorld = Vector3.zero;
                return;
            }

            float dt = Time.fixedDeltaTime;
            if (dt <= 0.00001f)
            {
                return;
            }

            Vector3 relVel = tmdRigidbody.linearVelocity - roofRigidbody.linearVelocity;
            float relVelX = Vector3.Dot(relVel, roofRigidbody.transform.right);
            float relVelZ = Vector3.Dot(relVel, roofRigidbody.transform.forward);
            float relStrokeX = CurrentRelativeStrokeX;

            // Energía disipada por el amortiguador viscoso: P = c * v_rel^2
            float damperPower = currentDamping * (relVelX * relVelX + relVelZ * relVelZ);
            if (IsFinite(damperPower))
            {
                EnergyDissipatedJ += damperPower * dt;
            }

            // Fuerza reactiva pasiva transmitida sobre la azotea
            Vector3 reactivePassive = roofRigidbody.transform.right * (currentStiffness * relStrokeX + currentDamping * relVelX);

            // Actuador PID activo (aplica par acción-reacción conservativo de momento lineal)
            CurrentActuatorForceN = 0f;
            Vector3 actuatorForceWorld = Vector3.zero;

            if (activeMode == DamperMode.ActiveTMD_PID && !roofCompromised)
            {
                Vector3 baseRefPos = GetTowerBaseCenterLive();
                Vector3 baseRefVel = referenceTableDriver != null ? referenceTableDriver.CurrentVelocity : Vector3.zero;

                Vector3 relRoofDisp = roofRigidbody.position - baseRefPos;
                Vector3 relRoofVel = roofRigidbody.linearVelocity - baseRefVel;

                float roofDispX = IsFinite(relRoofDisp.x) ? relRoofDisp.x : 0f;
                float roofVelX = IsFinite(relRoofVel.x) ? relRoofVel.x : 0f;
                float roofDispZ = IsFinite(relRoofDisp.z) ? relRoofDisp.z : 0f;
                float roofVelZ = IsFinite(relRoofVel.z) ? relRoofVel.z : 0f;

                pidIntegralX = Mathf.Clamp(pidIntegralX + roofDispX * dt, -pidIntegralLimit, pidIntegralLimit);
                pidIntegralZ = Mathf.Clamp(pidIntegralZ + roofDispZ * dt, -pidIntegralLimit, pidIntegralLimit);

                float rawActX = pidKp * roofDispX + pidKi * pidIntegralX + pidKd * roofVelX;
                float rawActZ = (pidKp * roofDispZ + pidKi * pidIntegralZ + pidKd * roofVelZ) * 0.75f;

                if (!IsFinite(rawActX)) rawActX = 0f;
                if (!IsFinite(rawActZ)) rawActZ = 0f;

                Vector3 rawForce = new Vector3(rawActX, 0f, rawActZ);
                if (rawForce.magnitude > maxActuatorForceN)
                {
                    rawForce = rawForce.normalized * maxActuatorForceN;
                }

                if (IsFiniteVector(rawForce))
                {
                    CurrentActuatorForceN = rawForce.x;
                    actuatorForceWorld = rawForce;
                    tmdRigidbody.AddForce(actuatorForceWorld, ForceMode.Force);
                    roofRigidbody.AddForce(-actuatorForceWorld, ForceMode.Force);

                    float actPower = Mathf.Abs(Vector3.Dot(actuatorForceWorld, relVel));
                    if (IsFinite(actPower))
                    {
                        ActuatorEnergyJ += actPower * dt;
                    }
                }
            }

            Vector3 totalReactive = reactivePassive - actuatorForceWorld;
            CurrentReactiveForceWorld = IsFiniteVector(totalReactive) ? totalReactive : Vector3.zero;

            // Estimación online de desfase entre movimiento de azotea y desplazamiento relativo del TMD
            UpdatePhaseEstimate(dt, relStrokeX);
        }

        private void LateUpdate()
        {
            UpdateModeVisuals();
        }

        public void AttachToRoof(
            Rigidbody newRoofRigidbody,
            Transform newLeftMount,
            Transform newRightMount,
            GameObject newGantryRoot,
            Transform[] newCableTopAnchors)
        {
            roofRigidbody = newRoofRigidbody;
            leftRailMount = newLeftMount;
            rightRailMount = newRightMount;
            roofGantryRoot = newGantryRoot;
            gantryCableTopAnchors = newCableTopAnchors;
            hasPrevRoofPos = false;
        }

        public void SetReferenceTable(SeismicTableDriver tableDriver, float towerLocalOffsetX)
        {
            referenceTableDriver = tableDriver;
            referenceTowerOffsetX = towerLocalOffsetX;
        }

        public void ResetDamper(SeismicParameters parameters)
        {
            SeismicParameters safe = parameters ?? SeismicParameters.CreateDefault();
            roofCompromised = false;
            EnergyDissipatedJ = 0f;
            ActuatorEnergyJ = 0f;
            CurrentActuatorForceN = 0f;
            CurrentReactiveForceWorld = Vector3.zero;
            pidIntegralX = 0f;
            pidIntegralZ = 0f;
            roofCosAcc = 0f;
            roofSinAcc = 0f;
            tmdCosAcc = 0f;
            tmdSinAcc = 0f;
            quadratureClock = 0f;
            PhaseDifferenceDeg = 0f;

            activeMode = safe.damperMode;
            currentMassKg = Mathf.Clamp(safe.tmdMass, SeismicParameters.MinTmdMass, SeismicParameters.MaxTmdMass);
            currentStiffness = Mathf.Clamp(safe.tmdStiffness, SeismicParameters.MinTmdStiffness, SeismicParameters.MaxTmdStiffness);
            currentDamping = Mathf.Clamp(safe.tmdDamping, SeismicParameters.MinTmdDamping, SeismicParameters.MaxTmdDamping);

            EvaluateTuningHealth(safe);

            if (tmdBodyObject == null || tmdRigidbody == null || roofRigidbody == null)
            {
                return;
            }

            if (tmdJoint != null)
            {
                tmdJoint.connectedBody = null;
            }

            prevRoofPos = roofRigidbody.position;
            hasPrevRoofPos = true;

            if (!IsTmdEnabled)
            {
                DetachAndHideDamper();
                return;
            }

            Vector3 targetPos = roofRigidbody.transform.TransformPoint(GetCurrentMountOffset());
            Quaternion targetRot = roofRigidbody.rotation;

            tmdBodyObject.SetActive(true);
            tmdBodyObject.transform.position = targetPos;
            tmdBodyObject.transform.rotation = targetRot;
            tmdRigidbody.position = targetPos;
            tmdRigidbody.rotation = targetRot;
            tmdRigidbody.linearVelocity = Vector3.zero;
            tmdRigidbody.angularVelocity = Vector3.zero;
            ConfigureRigidbodyPrecision(currentMassKg, useGravity: false);

            EnsureAndConfigureJoint();
            ApplyJointTuning();
            ToggleVisualGroups();
            UpdateModeVisuals();
        }

        public void ApplyRuntimeConfiguration(SeismicParameters parameters)
        {
            if (parameters == null)
            {
                return;
            }

            DamperMode nextMode = parameters.damperMode;
            bool wasEnabled = IsTmdEnabled;
            bool modeChanged = nextMode != activeMode;

            activeMode = nextMode;
            currentMassKg = Mathf.Clamp(parameters.tmdMass, SeismicParameters.MinTmdMass, SeismicParameters.MaxTmdMass);
            currentStiffness = Mathf.Clamp(parameters.tmdStiffness, SeismicParameters.MinTmdStiffness, SeismicParameters.MaxTmdStiffness);
            currentDamping = Mathf.Clamp(parameters.tmdDamping, SeismicParameters.MinTmdDamping, SeismicParameters.MaxTmdDamping);

            EvaluateTuningHealth(parameters);

            if (tmdBodyObject == null || tmdRigidbody == null || roofRigidbody == null)
            {
                return;
            }

            if (!IsTmdEnabled)
            {
                DetachAndHideDamper();
                return;
            }

            if (!wasEnabled || modeChanged || !tmdBodyObject.activeSelf)
            {
                Vector3 targetPos = roofRigidbody.transform.TransformPoint(GetCurrentMountOffset());
                Quaternion targetRot = roofRigidbody.rotation;

                tmdBodyObject.SetActive(true);
                tmdBodyObject.transform.position = targetPos;
                tmdBodyObject.transform.rotation = targetRot;
                tmdRigidbody.position = targetPos;
                tmdRigidbody.rotation = targetRot;
                tmdRigidbody.linearVelocity = roofRigidbody.linearVelocity;
                tmdRigidbody.angularVelocity = roofRigidbody.angularVelocity;
                ConfigureRigidbodyPrecision(currentMassKg, roofCompromised);

                EnsureAndConfigureJoint();
                ToggleVisualGroups();
            }

            ApplyJointTuning();
            UpdateModeVisuals();
        }

        public void HandleRoofCompromised()
        {
            if (roofCompromised || !IsTmdEnabled || tmdRigidbody == null)
            {
                return;
            }

            roofCompromised = true;
            tmdRigidbody.useGravity = true;
        }

        public bool IsPhysicallySettled(float linearThreshold, float angularThreshold)
        {
            if (!IsTmdEnabled || tmdBodyObject == null || !tmdBodyObject.activeSelf || tmdRigidbody == null)
            {
                return true;
            }

            float linSqr = linearThreshold * linearThreshold;
            float angSqr = angularThreshold * angularThreshold;
            return tmdRigidbody.linearVelocity.sqrMagnitude <= linSqr &&
                   tmdRigidbody.angularVelocity.sqrMagnitude <= angSqr;
        }

        private void EvaluateTuningHealth(SeismicParameters parameters)
        {
            SeismicParameters.ComputeDenHartogOptimal(
                parameters.floorCount,
                parameters.crossBracingEnabled,
                parameters.baseIsolationEnabled,
                currentMassKg,
                out float natFreq,
                out _,
                out float optK,
                out float optC);

            referenceFreqHz = natFreq;
            float kRatio = Mathf.Abs(currentStiffness - optK) / Mathf.Max(1f, optK);
            float cRatio = Mathf.Abs(currentDamping - optC) / Mathf.Max(1f, optC);
            IsOptimalTuning = IsTmdEnabled && kRatio <= 0.14f && cRatio <= 0.25f;
        }

        private Vector3 GetCurrentMountOffset()
        {
            return activeMode == DamperMode.PendulumTMD ? pendulumMountLocalOffset : slidingMountLocalOffset;
        }

        private Vector3 GetTowerBaseCenterLive()
        {
            if (referenceTableDriver != null)
            {
                Vector3 tp = referenceTableDriver.CurrentPosition;
                return new Vector3(tp.x + referenceTowerOffsetX, tp.y, tp.z);
            }

            if (!hasPrevRoofPos && roofRigidbody != null)
            {
                prevRoofPos = roofRigidbody.position;
                hasPrevRoofPos = true;
            }

            return new Vector3(prevRoofPos.x, 0f, prevRoofPos.z);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFiniteVector(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private void DetachAndHideDamper()
        {
            if (tmdJoint != null)
            {
                tmdJoint.connectedBody = null;
            }

            if (tmdRigidbody != null && tmdBodyObject != null && tmdBodyObject.activeInHierarchy)
            {
                tmdRigidbody.linearVelocity = Vector3.zero;
                tmdRigidbody.angularVelocity = Vector3.zero;
            }

            if (tmdBodyObject != null)
            {
                tmdBodyObject.SetActive(false);
            }

            if (leftSpringVisual != null) leftSpringVisual.gameObject.SetActive(false);
            if (rightSpringVisual != null) rightSpringVisual.gameObject.SetActive(false);
            if (roofGantryRoot != null) roofGantryRoot.SetActive(false);
            SetCablesActive(false);
        }

        private void ToggleVisualGroups()
        {
            bool isPendulum = activeMode == DamperMode.PendulumTMD;
            bool isActive = activeMode == DamperMode.ActiveTMD_PID;

            if (slidingVisualGroup != null) slidingVisualGroup.SetActive(!isPendulum);
            if (pendulumVisualGroup != null) pendulumVisualGroup.SetActive(isPendulum);
            if (activeActuatorRing != null) activeActuatorRing.SetActive(isActive);
            if (roofGantryRoot != null) roofGantryRoot.SetActive(isPendulum);
            if (leftSpringVisual != null) leftSpringVisual.gameObject.SetActive(!isPendulum);
            if (rightSpringVisual != null) rightSpringVisual.gameObject.SetActive(!isPendulum);
            SetCablesActive(isPendulum);

            if (!isPendulum && pendulumSphereTransform != null)
            {
                pendulumSphereTransform.localPosition = Vector3.zero;
            }
        }

        private void SetCablesActive(bool active)
        {
            if (cableLineRenderers == null)
            {
                return;
            }

            for (int i = 0; i < cableLineRenderers.Length; i++)
            {
                if (cableLineRenderers[i] != null)
                {
                    cableLineRenderers[i].gameObject.SetActive(active);
                }
            }
        }

        private void EnsureAndConfigureJoint()
        {
            if (tmdJoint == null && tmdBodyObject != null)
            {
                tmdJoint = tmdBodyObject.GetComponent<ConfigurableJoint>();
                if (tmdJoint == null)
                {
                    tmdJoint = tmdBodyObject.AddComponent<ConfigurableJoint>();
                }
            }

            if (tmdJoint == null)
            {
                return;
            }

            float strokeLimit = activeMode == DamperMode.PendulumTMD ? 0.92f : maxStrokeLimit;

            tmdJoint.connectedBody = roofRigidbody;
            tmdJoint.autoConfigureConnectedAnchor = false;
            tmdJoint.anchor = Vector3.zero;
            tmdJoint.connectedAnchor = GetCurrentMountOffset();
            tmdJoint.axis = Vector3.right;
            tmdJoint.secondaryAxis = Vector3.up;

            tmdJoint.xMotion = ConfigurableJointMotion.Limited;
            tmdJoint.yMotion = ConfigurableJointMotion.Locked;
            tmdJoint.zMotion = ConfigurableJointMotion.Limited;
            tmdJoint.angularXMotion = ConfigurableJointMotion.Locked;
            tmdJoint.angularYMotion = ConfigurableJointMotion.Locked;
            tmdJoint.angularZMotion = ConfigurableJointMotion.Locked;

            tmdJoint.linearLimit = new SoftJointLimit
            {
                limit = strokeLimit,
                bounciness = 0.04f,
                contactDistance = 0.02f
            };

            tmdJoint.linearLimitSpring = new SoftJointLimitSpring
            {
                spring = 1800f,
                damper = 120f
            };

            tmdJoint.targetPosition = Vector3.zero;
            tmdJoint.targetVelocity = Vector3.zero;
            tmdJoint.breakForce = Mathf.Infinity;
            tmdJoint.breakTorque = Mathf.Infinity;
            tmdJoint.enableCollision = false;
            tmdJoint.enablePreprocessing = true;
        }

        private void ApplyJointTuning()
        {
            if (tmdRigidbody == null || tmdJoint == null)
            {
                return;
            }

            tmdRigidbody.mass = currentMassKg;

            var drive = new JointDrive
            {
                positionSpring = currentStiffness,
                positionDamper = currentDamping,
                maximumForce = float.MaxValue
            };

            tmdJoint.xDrive = drive;
            tmdJoint.zDrive = drive;
        }

        private void ConfigureRigidbodyPrecision(float massKg, bool useGravity)
        {
            if (tmdRigidbody == null)
            {
                return;
            }

            tmdRigidbody.mass = Mathf.Clamp(massKg, SeismicParameters.MinTmdMass, SeismicParameters.MaxTmdMass);
            tmdRigidbody.useGravity = useGravity;
            tmdRigidbody.isKinematic = false;
            tmdRigidbody.linearDamping = 0.01f;
            tmdRigidbody.angularDamping = 0.05f;
            tmdRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            tmdRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            tmdRigidbody.solverIterations = StructuralColumnNode.RequiredSolverIterations;
            tmdRigidbody.solverVelocityIterations = StructuralColumnNode.RequiredSolverVelocityIterations;
            tmdRigidbody.maxDepenetrationVelocity = StructuralColumnNode.RequiredMaxDepenetrationVelocity;
        }

        private void UpdatePhaseEstimate(float dt, float relStrokeX)
        {
            float roofVelX = Vector3.Dot(roofRigidbody.linearVelocity, Vector3.right);
            float tmdVelX = Vector3.Dot(tmdRigidbody.linearVelocity, Vector3.right) - roofVelX;

            if (Mathf.Abs(roofVelX) < 0.015f && Mathf.Abs(tmdVelX) < 0.015f)
            {
                return;
            }

            quadratureClock += dt;
            float w = 2f * Mathf.PI * Mathf.Max(0.4f, referenceFreqHz);
            float cosW = Mathf.Cos(w * quadratureClock);
            float sinW = Mathf.Sin(w * quadratureClock);
            float decay = Mathf.Exp(-dt * 2.2f);

            roofCosAcc = roofCosAcc * decay + roofVelX * cosW * dt;
            roofSinAcc = roofSinAcc * decay + roofVelX * sinW * dt;
            tmdCosAcc = tmdCosAcc * decay + relStrokeX * w * cosW * dt;
            tmdSinAcc = tmdSinAcc * decay + relStrokeX * w * sinW * dt;

            float roofMag = roofCosAcc * roofCosAcc + roofSinAcc * roofSinAcc;
            float tmdMag = tmdCosAcc * tmdCosAcc + tmdSinAcc * tmdSinAcc;
            if (roofMag > 1e-6f && tmdMag > 1e-6f)
            {
                float dot = (roofCosAcc * tmdCosAcc + roofSinAcc * tmdSinAcc) / Mathf.Sqrt(roofMag * tmdMag);
                PhaseDifferenceDeg = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) * Mathf.Rad2Deg;
            }
        }

        private void UpdateModeVisuals()
        {
            if (!IsTmdEnabled || tmdBodyObject == null || !tmdBodyObject.activeSelf)
            {
                return;
            }

            if (activeMode == DamperMode.PendulumTMD)
            {
                UpdatePendulumVisuals();
            }
            else
            {
                UpdateSlidingSprings();
            }
        }

        private void UpdateSlidingSprings()
        {
            Transform blockTransform = tmdBodyObject.transform;
            Vector3 rightAxis = blockTransform.right;
            Vector3 leftAttach = blockTransform.position - rightAxis * blockHalfWidth;
            Vector3 rightAttach = blockTransform.position + rightAxis * blockHalfWidth;

            UpdateSingleSpring(leftSpringVisual, leftRailMount != null ? leftRailMount.position : leftAttach, leftAttach);
            UpdateSingleSpring(rightSpringVisual, rightAttach, rightRailMount != null ? rightRailMount.position : rightAttach);
        }

        private void UpdatePendulumVisuals()
        {
            if (pendulumSphereTransform != null && roofRigidbody != null)
            {
                Vector3 mountPos = roofRigidbody.transform.TransformPoint(pendulumMountLocalOffset);
                Vector3 lateral = tmdBodyObject.transform.position - mountPos;
                float r2 = Mathf.Min(pendulumEffectiveLength * pendulumEffectiveLength * 0.72f, lateral.x * lateral.x + lateral.z * lateral.z);
                float liftY = pendulumEffectiveLength - Mathf.Sqrt(Mathf.Max(0.04f, pendulumEffectiveLength * pendulumEffectiveLength - r2));
                pendulumSphereTransform.localPosition = new Vector3(0f, liftY, 0f);
            }

            if (cableLineRenderers == null || gantryCableTopAnchors == null)
            {
                return;
            }

            Vector3 sphereCenter = pendulumSphereTransform != null ? pendulumSphereTransform.position : tmdBodyObject.transform.position;
            Vector3 sphereTop = sphereCenter + Vector3.up * 0.24f;
            int cableCount = Mathf.Min(cableLineRenderers.Length, gantryCableTopAnchors.Length);

            for (int i = 0; i < cableCount; i++)
            {
                LineRenderer lr = cableLineRenderers[i];
                Transform topAnchor = gantryCableTopAnchors[i];
                if (lr == null || topAnchor == null)
                {
                    continue;
                }

                lr.positionCount = 2;
                lr.SetPosition(0, topAnchor.position);
                lr.SetPosition(1, sphereTop);
            }
        }

        private void UpdateSingleSpring(Transform springTransform, Vector3 startPoint, Vector3 endPoint)
        {
            if (springTransform == null)
            {
                return;
            }

            Vector3 span = endPoint - startPoint;
            float length = span.magnitude;
            if (length < 0.01f)
            {
                springTransform.localScale = new Vector3(springVisualRadius * 2f, 0.005f, springVisualRadius * 2f);
                return;
            }

            springTransform.position = (startPoint + endPoint) * 0.5f;
            springTransform.rotation = Quaternion.FromToRotation(Vector3.up, span / length);
            springTransform.localScale = new Vector3(springVisualRadius * 2f, length * 0.5f, springVisualRadius * 2f);
        }
    }
}
