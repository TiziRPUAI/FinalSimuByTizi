using System;
using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Simulation
{
    /// <summary>
    /// Representa un piso estructural completo: losa superior rígida sostenida por 4 columnas
    /// perimetrales individuales, con soporte para arriostramiento diagonal (Cross-Bracing)
    /// y aisladores elastoméricos basales en planta baja.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BuildingFloorNode : MonoBehaviour
    {
        public const float BaseColumnStiffness = 764.2f;
        public const float BaseColumnDamper = 5.675f;
        public const float ColumnBreakForceRatio = 0.52f;

        [Header("Identificación y Componentes del Piso")]
        [SerializeField] private int floorIndex;
        [SerializeField] private Rigidbody slabRigidbody;
        [SerializeField] private Renderer slabRenderer;
        [SerializeField] private StructuralColumnNode[] columns;
        [SerializeField] private GameObject crossBracingVisualRoot;
        [SerializeField] private GameObject baseIsolatorsVisualRoot;

        [Header("Parámetros de Masa y Geometría")]
        [SerializeField] private float slabMass = 0.48f;
        [SerializeField] private float storyHeight = 1.15f;

        [Header("Pose Inicial Serializada")]
        [SerializeField] private Vector3 initialSlabWorldPosition;
        [SerializeField] private Quaternion initialSlabWorldRotation = Quaternion.identity;
        [SerializeField] private bool hasInitialPose;

        private bool activeCrossBracing;
        private bool activeBaseIsolation;

        public event Action<BuildingFloorNode, StructuralColumnNode, Vector3, float> OnColumnBroken;

        public int FloorIndex => floorIndex;
        public Rigidbody SlabRigidbody => slabRigidbody;
        public Renderer SlabRenderer => slabRenderer;
        public StructuralColumnNode[] Columns => columns;
        public int ColumnCount => columns != null ? columns.Length : 0;

        public bool HasAnyBrokenColumn
        {
            get
            {
                if (columns == null)
                {
                    return false;
                }

                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i] != null && columns[i].IsBroken)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public int BrokenColumnsCount
        {
            get
            {
                if (columns == null)
                {
                    return 0;
                }

                int count = 0;
                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i] != null && columns[i].IsBroken)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public float MaxColumnNormalizedStress
        {
            get
            {
                if (columns == null || columns.Length == 0)
                {
                    return 0f;
                }

                float maxVal = 0f;
                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i] != null && columns[i].NormalizedStress > maxVal)
                    {
                        maxVal = columns[i].NormalizedStress;
                    }
                }

                return maxVal;
            }
        }

        private void Awake()
        {
            if (slabRigidbody == null)
            {
                slabRigidbody = GetComponent<Rigidbody>();
            }

            if (!hasInitialPose)
            {
                RecordCurrentAsInitialPose();
            }

            StructuralColumnNode.ApplySolverPrecision(slabRigidbody, slabMass, useGravity: true);
        }

        private void OnEnable()
        {
            SubscribeColumnEvents();
        }

        private void OnDisable()
        {
            UnsubscribeColumnEvents();
        }

        public void InitializeRuntime(
            int index,
            Rigidbody slabRb,
            Renderer slabVisualRenderer,
            StructuralColumnNode[] floorColumns,
            GameObject crossBracingRoot,
            GameObject baseIsolatorsRoot,
            float mass,
            float height,
            Vector3 worldPos)
        {
            UnsubscribeColumnEvents();

            floorIndex = index;
            slabRigidbody = slabRb;
            slabRenderer = slabVisualRenderer;
            columns = floorColumns;
            crossBracingVisualRoot = crossBracingRoot;
            baseIsolatorsVisualRoot = baseIsolatorsRoot;
            slabMass = mass;
            storyHeight = height;
            initialSlabWorldPosition = worldPos;
            initialSlabWorldRotation = Quaternion.identity;
            hasInitialPose = true;

            SubscribeColumnEvents();
        }

        public void RecordCurrentAsInitialPose()
        {
            initialSlabWorldPosition = transform.position;
            initialSlabWorldRotation = transform.rotation;
            hasInitialPose = true;

            if (columns != null)
            {
                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i] != null)
                    {
                        columns[i].RecordCurrentAsInitialPose();
                    }
                }
            }
        }

        public void ResetTransformsAndVelocities()
        {
            if (slabRigidbody != null)
            {
                StructuralColumnNode.ApplySolverPrecision(slabRigidbody, slabMass, useGravity: true);
                transform.position = initialSlabWorldPosition;
                transform.rotation = initialSlabWorldRotation;
                slabRigidbody.position = initialSlabWorldPosition;
                slabRigidbody.rotation = initialSlabWorldRotation;
                slabRigidbody.linearVelocity = Vector3.zero;
                slabRigidbody.angularVelocity = Vector3.zero;
            }

            if (columns != null)
            {
                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i] != null)
                    {
                        columns[i].ResetTransformAndVelocity();
                    }
                }
            }
        }

        public void RebuildJointsInSafeMode(Rigidbody lowerBody, bool crossBracing, bool baseIsolation)
        {
            activeCrossBracing = crossBracing;
            activeBaseIsolation = baseIsolation;
            ComputeEffectiveSpring(out float kCol, out float cCol);
            UpdateStructuralVisualModifiers();

            if (columns == null)
            {
                return;
            }

            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] != null)
                {
                    columns[i].RebuildJointsInSafeMode(lowerBody, slabRigidbody, kCol, cCol);
                }
            }
        }

        public void ApplyStiffnessModifiers(bool crossBracing, bool baseIsolation)
        {
            activeCrossBracing = crossBracing;
            activeBaseIsolation = baseIsolation;
            ComputeEffectiveSpring(out float kCol, out float cCol);
            UpdateStructuralVisualModifiers();

            if (columns == null)
            {
                return;
            }

            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] != null)
                {
                    columns[i].UpdateShearSpringStiffness(kCol, cCol);
                }
            }
        }

        public void SetSafeArmingMode()
        {
            if (columns == null)
            {
                return;
            }

            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] != null)
                {
                    columns[i].SetSafeArmingMode();
                }
            }
        }

        public void SetOperationalBreakForce(float storyBreakForce)
        {
            if (columns == null)
            {
                return;
            }

            float perColumnBreakForce = Mathf.Max(1f, storyBreakForce * ColumnBreakForceRatio);
            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] != null)
                {
                    columns[i].SetOperationalBreakForce(perColumnBreakForce);
                }
            }
        }

        public bool IsPhysicallySettled(float linearThreshold, float angularThreshold)
        {
            float linSqr = linearThreshold * linearThreshold;
            float angSqr = angularThreshold * angularThreshold;
            if (slabRigidbody != null)
            {
                if (slabRigidbody.linearVelocity.sqrMagnitude > linSqr ||
                    slabRigidbody.angularVelocity.sqrMagnitude > angSqr)
                {
                    return false;
                }
            }

            if (columns != null)
            {
                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i] != null && !columns[i].IsPhysicallySettled(linearThreshold, angularThreshold))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public float EvaluateInterStoryDriftPercent(Vector3 lowerReferencePos)
        {
            Vector3 slabPos = slabRigidbody != null ? slabRigidbody.position : transform.position;
            float dx = slabPos.x - lowerReferencePos.x;
            float dz = slabPos.z - lowerReferencePos.z;
            float lateralDelta = Mathf.Sqrt(dx * dx + dz * dz);
            return (lateralDelta / Mathf.Max(0.25f, storyHeight)) * 100f;
        }

        public float EvaluateKineticEnergyJ()
        {
            float energy = 0f;
            if (slabRigidbody != null)
            {
                energy += 0.5f * slabRigidbody.mass * slabRigidbody.linearVelocity.sqrMagnitude;
            }

            if (columns != null)
            {
                for (int i = 0; i < columns.Length; i++)
                {
                    if (columns[i] != null)
                    {
                        energy += columns[i].EvaluateKineticEnergy();
                    }
                }
            }

            return energy;
        }

        public bool EvaluateCollapsed(Vector3 tableCurrentPosition, Vector3 tableOriginPosition)
        {
            Vector3 currentPos = slabRigidbody != null ? slabRigidbody.position : transform.position;
            Quaternion currentRot = slabRigidbody != null ? slabRigidbody.rotation : transform.rotation;

            float initialHeightAboveTable = initialSlabWorldPosition.y - tableOriginPosition.y;
            float currentHeightAboveTable = currentPos.y - tableCurrentPosition.y;
            float verticalDrop = initialHeightAboveTable - currentHeightAboveTable;
            float tiltDegrees = Vector3.Angle(currentRot * Vector3.up, Vector3.up);
            int brokenCount = BrokenColumnsCount;

            if (brokenCount >= 4)
            {
                return true;
            }

            if (brokenCount >= 2 && (verticalDrop > 0.25f || tiltDegrees > 18f))
            {
                return true;
            }

            return verticalDrop > 0.55f || tiltDegrees > 28f || currentPos.y < tableOriginPosition.y + 0.30f;
        }

        public void FillColumnStress(float[] stressDest, bool[] brokenDest, int offset)
        {
            if (columns == null)
            {
                return;
            }

            for (int i = 0; i < columns.Length; i++)
            {
                int idx = offset + i;
                if (idx >= stressDest.Length || idx >= brokenDest.Length)
                {
                    break;
                }

                if (columns[i] != null)
                {
                    stressDest[idx] = columns[i].NormalizedStress;
                    brokenDest[idx] = columns[i].IsBroken;
                }
                else
                {
                    stressDest[idx] = 0f;
                    brokenDest[idx] = false;
                }
            }
        }

        private void ComputeEffectiveSpring(out float kCol, out float cCol)
        {
            kCol = BaseColumnStiffness;
            cCol = BaseColumnDamper;

            if (floorIndex == 0 && activeBaseIsolation)
            {
                // Flexible elastomeric base isolators with high inherent damping decouple base shear
                kCol = BaseColumnStiffness * SeismicParameters.BaseIsolationStiffnessRatio;
                cCol = 16.0f;
            }
            else if (activeCrossBracing)
            {
                kCol *= SeismicParameters.CrossBracingStiffnessMultiplier;
                cCol *= 1.25f;
            }
        }

        private void UpdateStructuralVisualModifiers()
        {
            if (crossBracingVisualRoot != null)
            {
                bool showBracing = activeCrossBracing && !(floorIndex == 0 && activeBaseIsolation);
                crossBracingVisualRoot.SetActive(showBracing);
            }

            if (baseIsolatorsVisualRoot != null)
            {
                baseIsolatorsVisualRoot.SetActive(floorIndex == 0 && activeBaseIsolation);
            }
        }

        private void SubscribeColumnEvents()
        {
            if (columns == null)
            {
                return;
            }

            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] != null)
                {
                    columns[i].OnColumnJointBroken -= HandleColumnBroken;
                    columns[i].OnColumnJointBroken += HandleColumnBroken;
                }
            }
        }

        private void UnsubscribeColumnEvents()
        {
            if (columns == null)
            {
                return;
            }

            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] != null)
                {
                    columns[i].OnColumnJointBroken -= HandleColumnBroken;
                }
            }
        }

        private void HandleColumnBroken(StructuralColumnNode columnNode, Vector3 breakWorldPos, float breakForce)
        {
            OnColumnBroken?.Invoke(this, columnNode, breakWorldPos, breakForce);
        }
    }
}
