using System;
using UnityEngine;

namespace SeismicSimulator.Simulation
{
    /// <summary>
    /// Columna estructural perimetral individual de un piso.
    /// Posee resorte lateral elástico en su base (ConfigurableJoint) y unión rígida fracturable
    /// en su capitel superior (FixedJoint) con detección de rotura por OnJointBreak(float).
    /// Permite simular pandeo asimétrico, torsión biaxial y colapso progresivo columna por columna.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class StructuralColumnNode : MonoBehaviour
    {
        public const int RequiredSolverIterations = 24;
        public const int RequiredSolverVelocityIterations = 12;
        public const float RequiredMaxDepenetrationVelocity = 1.0f;

        [Header("Identificación y Física")]
        [SerializeField] private int floorIndex;
        [SerializeField] private int columnIndex;
        [SerializeField] private Rigidbody columnRigidbody;
        [SerializeField] private BoxCollider columnCollider;
        [SerializeField] private ConfigurableJoint lowerShearJoint;
        [SerializeField] private FixedJoint upperFixedJoint;
        [SerializeField] private Renderer columnRenderer;

        [Header("Geometría y Rigidez Calibrada")]
        [SerializeField] private float columnMass = 0.38f;
        [SerializeField] private float columnHalfHeight = 0.465f;
        [SerializeField] private float baseSpringStiffness = 764.2f;
        [SerializeField] private float baseSpringDamper = 5.675f;

        [Header("Pose Inicial Serializada")]
        [SerializeField] private Vector3 initialWorldPosition;
        [SerializeField] private Quaternion initialWorldRotation = Quaternion.identity;
        [SerializeField] private Vector3 lowerConnectedAnchor;
        [SerializeField] private Vector3 upperConnectedAnchor;
        [SerializeField] private bool hasInitialPose;

        private bool isBroken;
        private float armedBreakForce = Mathf.Infinity;
        private float instantaneousStress;
        private float smoothedStress;

        public event Action<StructuralColumnNode, Vector3, float> OnColumnJointBroken;

        public int FloorIndex => floorIndex;
        public int ColumnIndex => columnIndex;
        public Rigidbody ColumnRigidbody => columnRigidbody;
        public Renderer ColumnRenderer => columnRenderer;
        public bool IsBroken => isBroken;
        public float InstantaneousStress => instantaneousStress;
        public float NormalizedStress => isBroken ? 1f : smoothedStress;
        public float CurrentForceMagnitude => !isBroken && upperFixedJoint != null ? upperFixedJoint.currentForce.magnitude : 0f;

        private void Awake()
        {
            if (columnRigidbody == null)
            {
                columnRigidbody = GetComponent<Rigidbody>();
            }

            if (columnCollider == null)
            {
                columnCollider = GetComponent<BoxCollider>();
            }

            if (upperFixedJoint == null)
            {
                upperFixedJoint = GetComponent<FixedJoint>();
            }

            if (lowerShearJoint == null)
            {
                lowerShearJoint = GetComponent<ConfigurableJoint>();
            }

            if (!hasInitialPose)
            {
                RecordCurrentAsInitialPose();
            }

            ApplySolverPrecision(columnRigidbody, columnMass, useGravity: false);
            if (columnCollider != null)
            {
                columnCollider.enabled = false;
            }

            SetSafeArmingMode();
        }

        private void FixedUpdate()
        {
            if (isBroken || upperFixedJoint == null)
            {
                instantaneousStress = isBroken ? 1f : 0f;
                smoothedStress = isBroken ? 1f : 0f;
                return;
            }

            if (float.IsInfinity(armedBreakForce) || armedBreakForce <= 0.01f)
            {
                instantaneousStress = 0f;
                smoothedStress = Mathf.Lerp(smoothedStress, 0f, Mathf.Clamp01(10f * Time.fixedDeltaTime));
                return;
            }

            float force = upperFixedJoint.currentForce.magnitude;
            instantaneousStress = Mathf.Clamp01(force / armedBreakForce);
            float rate = instantaneousStress >= smoothedStress ? 20f : 4f;
            smoothedStress = Mathf.Lerp(smoothedStress, instantaneousStress, Mathf.Clamp01(rate * Time.fixedDeltaTime));
        }

        private void OnJointBreak(float breakForce)
        {
            if (isBroken)
            {
                return;
            }

            isBroken = true;
            upperFixedJoint = null;
            instantaneousStress = 1f;
            smoothedStress = 1f;

            // Neutralize base shear joint without Destroy() to avoid same-frame reset races,
            // and restore gravity + collider so the broken column physically tumbles.
            if (lowerShearJoint != null)
            {
                lowerShearJoint.connectedBody = null;
                lowerShearJoint.xMotion = ConfigurableJointMotion.Free;
                lowerShearJoint.yMotion = ConfigurableJointMotion.Free;
                lowerShearJoint.zMotion = ConfigurableJointMotion.Free;
                lowerShearJoint.angularXMotion = ConfigurableJointMotion.Free;
                lowerShearJoint.angularYMotion = ConfigurableJointMotion.Free;
                lowerShearJoint.angularZMotion = ConfigurableJointMotion.Free;
                var zeroDrive = new JointDrive { positionSpring = 0f, positionDamper = 0f, maximumForce = 0f };
                lowerShearJoint.xDrive = zeroDrive;
                lowerShearJoint.zDrive = zeroDrive;
            }

            if (columnRigidbody != null)
            {
                columnRigidbody.useGravity = true;
            }

            if (columnCollider != null)
            {
                columnCollider.enabled = true;
            }

            Vector3 fractureWorldPos = transform.position + transform.up * columnHalfHeight;
            OnColumnJointBroken?.Invoke(this, fractureWorldPos, breakForce);
        }

        public void InitializeRuntime(
            int floorIdx,
            int colIdx,
            Rigidbody rb,
            BoxCollider col,
            ConfigurableJoint shearJoint,
            FixedJoint fixedJoint,
            Renderer visualRenderer,
            float mass,
            float halfHeight,
            float stiffness,
            float damper,
            Vector3 worldPos,
            Vector3 lowerAnchor,
            Vector3 upperAnchor)
        {
            floorIndex = floorIdx;
            columnIndex = colIdx;
            columnRigidbody = rb;
            columnCollider = col;
            lowerShearJoint = shearJoint;
            upperFixedJoint = fixedJoint;
            columnRenderer = visualRenderer;
            columnMass = mass;
            columnHalfHeight = halfHeight;
            baseSpringStiffness = stiffness;
            baseSpringDamper = damper;
            initialWorldPosition = worldPos;
            initialWorldRotation = Quaternion.identity;
            lowerConnectedAnchor = lowerAnchor;
            upperConnectedAnchor = upperAnchor;
            hasInitialPose = true;
        }

        public void RecordCurrentAsInitialPose()
        {
            initialWorldPosition = transform.position;
            initialWorldRotation = transform.rotation;
            hasInitialPose = true;
        }

        public void ResetTransformAndVelocity()
        {
            isBroken = false;
            armedBreakForce = Mathf.Infinity;
            instantaneousStress = 0f;
            smoothedStress = 0f;

            if (upperFixedJoint != null)
            {
                upperFixedJoint.breakForce = Mathf.Infinity;
                upperFixedJoint.breakTorque = Mathf.Infinity;
                upperFixedJoint.connectedBody = null;
            }

            if (lowerShearJoint != null)
            {
                lowerShearJoint.connectedBody = null;
            }

            if (columnCollider != null)
            {
                columnCollider.enabled = false;
            }

            if (columnRigidbody != null)
            {
                ApplySolverPrecision(columnRigidbody, columnMass, useGravity: false);
                transform.position = initialWorldPosition;
                transform.rotation = initialWorldRotation;
                columnRigidbody.position = initialWorldPosition;
                columnRigidbody.rotation = initialWorldRotation;
                columnRigidbody.linearVelocity = Vector3.zero;
                columnRigidbody.angularVelocity = Vector3.zero;
            }
        }

        public void RebuildJointsInSafeMode(
            Rigidbody lowerBody,
            Rigidbody upperSlabBody,
            float springStiffness,
            float springDamper)
        {
            baseSpringStiffness = springStiffness;
            baseSpringDamper = springDamper;

            if (lowerShearJoint == null)
            {
                lowerShearJoint = GetComponent<ConfigurableJoint>();
                if (lowerShearJoint == null)
                {
                    lowerShearJoint = gameObject.AddComponent<ConfigurableJoint>();
                }
            }

            ConfigureShearJoint(
                lowerShearJoint,
                lowerBody,
                new Vector3(0f, -columnHalfHeight, 0f),
                lowerConnectedAnchor,
                springStiffness,
                springDamper);

            if (upperFixedJoint == null)
            {
                upperFixedJoint = GetComponent<FixedJoint>();
                if (upperFixedJoint == null)
                {
                    upperFixedJoint = gameObject.AddComponent<FixedJoint>();
                }
            }

            ConfigureTopFixedJoint(
                upperFixedJoint,
                upperSlabBody,
                new Vector3(0f, columnHalfHeight, 0f),
                upperConnectedAnchor);

            SetSafeArmingMode();
        }

        public void UpdateShearSpringStiffness(float springStiffness, float springDamper)
        {
            baseSpringStiffness = springStiffness;
            baseSpringDamper = springDamper;

            if (isBroken || lowerShearJoint == null)
            {
                return;
            }

            var drive = new JointDrive
            {
                positionSpring = springStiffness,
                positionDamper = springDamper,
                maximumForce = float.MaxValue
            };
            lowerShearJoint.xDrive = drive;
            lowerShearJoint.zDrive = drive;
        }

        public void SetSafeArmingMode()
        {
            armedBreakForce = Mathf.Infinity;
            if (upperFixedJoint != null)
            {
                upperFixedJoint.breakForce = Mathf.Infinity;
                upperFixedJoint.breakTorque = Mathf.Infinity;
            }
        }

        public void SetOperationalBreakForce(float columnBreakForce)
        {
            float safeBreakForce = Mathf.Max(1f, columnBreakForce);
            armedBreakForce = safeBreakForce;

            if (!isBroken && upperFixedJoint != null)
            {
                upperFixedJoint.breakForce = safeBreakForce;
                upperFixedJoint.breakTorque = Mathf.Infinity;
            }
        }

        public bool IsPhysicallySettled(float linearThreshold, float angularThreshold)
        {
            if (columnRigidbody == null)
            {
                return true;
            }

            float linSqr = linearThreshold * linearThreshold;
            float angSqr = angularThreshold * angularThreshold;
            return columnRigidbody.linearVelocity.sqrMagnitude <= linSqr &&
                   columnRigidbody.angularVelocity.sqrMagnitude <= angSqr;
        }

        public float EvaluateKineticEnergy()
        {
            if (columnRigidbody == null)
            {
                return 0f;
            }

            float v2 = columnRigidbody.linearVelocity.sqrMagnitude;
            return 0.5f * columnRigidbody.mass * v2;
        }

        public static void ApplySolverPrecision(Rigidbody rb, float mass, bool useGravity)
        {
            if (rb == null)
            {
                return;
            }

            rb.mass = Mathf.Max(0.05f, mass);
            rb.useGravity = useGravity;
            rb.isKinematic = false;
            rb.linearDamping = 0.02f;
            rb.angularDamping = 0.05f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations = RequiredSolverIterations;
            rb.solverVelocityIterations = RequiredSolverVelocityIterations;
            rb.maxDepenetrationVelocity = RequiredMaxDepenetrationVelocity;
        }

        public static void ConfigureShearJoint(
            ConfigurableJoint joint,
            Rigidbody lowerBody,
            Vector3 localAnchor,
            Vector3 connectedAnchor,
            float springStiffness,
            float springDamper)
        {
            if (joint == null)
            {
                return;
            }

            joint.connectedBody = lowerBody;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = localAnchor;
            joint.connectedAnchor = connectedAnchor;
            joint.axis = Vector3.right;
            joint.secondaryAxis = Vector3.up;

            joint.xMotion = ConfigurableJointMotion.Free;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Free;
            joint.angularXMotion = ConfigurableJointMotion.Free;
            joint.angularYMotion = ConfigurableJointMotion.Free;
            joint.angularZMotion = ConfigurableJointMotion.Free;

            joint.targetPosition = Vector3.zero;
            joint.targetVelocity = Vector3.zero;

            var drive = new JointDrive
            {
                positionSpring = springStiffness,
                positionDamper = springDamper,
                maximumForce = float.MaxValue
            };
            joint.xDrive = drive;
            joint.zDrive = drive;

            joint.breakForce = Mathf.Infinity;
            joint.breakTorque = Mathf.Infinity;
            joint.enableCollision = false;
            joint.enablePreprocessing = true;
        }

        public static void ConfigureTopFixedJoint(
            FixedJoint joint,
            Rigidbody upperSlabBody,
            Vector3 localAnchor,
            Vector3 connectedAnchor)
        {
            if (joint == null)
            {
                return;
            }

            joint.connectedBody = upperSlabBody;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = localAnchor;
            joint.connectedAnchor = connectedAnchor;
            joint.breakForce = Mathf.Infinity;
            joint.breakTorque = Mathf.Infinity;
            joint.enableCollision = false;
            joint.enablePreprocessing = true;
        }
    }
}
