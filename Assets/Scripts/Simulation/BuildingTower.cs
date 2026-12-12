using System;
using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Simulation
{
    /// <summary>
    /// Ensambla y administra una torre estructural completa (4 a 8 pisos multi-columna)
    /// y su unidad de amortiguación TMD asociada en la azotea.
    /// Permite reconstrucción limpia en caliente al cambiar cantidad de pisos o modo Torres Gemelas.
    /// </summary>
    public class BuildingTower : MonoBehaviour
    {
        public const float StoryHeight = 1.15f;
        public const float SlabWidth = 2.90f;
        public const float SlabHeight = 0.22f;
        public const float SlabDepth = 2.20f;
        public const float SlabMass = 0.48f;

        public const float ColumnThickness = 0.20f;
        public const float ColumnOffsetX = 1.24f;
        public const float ColumnOffsetZ = 0.88f;
        public const float ColumnMass = 0.38f;

        [Header("Identificación de la Torre")]
        [SerializeField] private bool isControlTower;
        [SerializeField] private float localBaseOffsetX;
        [SerializeField] private Transform floorsContainer;
        [SerializeField] private BuildingFloorNode[] floors;
        [SerializeField] private TunedMassDamperUnit tmdUnit;

        [Header("Paleta de Materiales Persistentes")]
        [SerializeField] private Material floorStructureMaterial;
        [SerializeField] private Material floorTrimMaterial;
        [SerializeField] private Material crossBraceMaterial;
        [SerializeField] private Material baseIsolatorMaterial;
        [SerializeField] private Material steelChromeMaterial;
        [SerializeField] private Material tmdBumperMaterial;
        [SerializeField] private Material cableMaterial;

        [Header("Estado de Construcción Serializado")]
        [SerializeField] private int currentBuiltFloorCount = -1;
        [SerializeField] private float currentBuiltOffsetX = float.NaN;
        private bool isArmed;

        public event Action<BuildingTower, int, int, Vector3, float> OnTowerColumnJointBroken;

        public bool IsControlTower => isControlTower;
        public float LocalBaseOffsetX => localBaseOffsetX;
        public int FloorCount => floors != null ? floors.Length : 0;
        public BuildingFloorNode[] Floors => floors;
        public BuildingFloorNode RoofFloor => floors != null && floors.Length > 0 ? floors[floors.Length - 1] : null;
        public TunedMassDamperUnit TmdUnit => tmdUnit;

        private void OnEnable()
        {
            SubscribeFloorEvents();
        }

        private void OnDisable()
        {
            UnsubscribeFloorEvents();
        }

        public void ConfigureMaterials(
            Material structureMat,
            Material trimMat,
            Material braceMat,
            Material isolatorMat,
            Material chromeMat,
            Material bumperMat,
            Material cableMat)
        {
            floorStructureMaterial = structureMat;
            floorTrimMaterial = trimMat;
            crossBraceMaterial = braceMat;
            baseIsolatorMaterial = isolatorMat;
            steelChromeMaterial = chromeMat;
            tmdBumperMaterial = bumperMat;
            cableMaterial = cableMat;
        }

        public void SetTowerIdentity(bool controlTower, float baseOffsetX)
        {
            isControlTower = controlTower;
            localBaseOffsetX = baseOffsetX;
        }

        /// <summary>
        /// Construye o reconstruye los pisos (4..8) si cambió la altura o el desplazamiento lateral X.
        /// Garantiza escala 1,1,1 en todos los Rigidbodies y acoplamiento exacto del TMD en la nueva azotea.
        /// </summary>
        public bool EnsureStructureAndReset(
            SeismicParameters parameters,
            Rigidbody tableRigidbody,
            Vector3 tableCenterPos,
            float tableHeight,
            bool useEditModeDestroy = false,
            SeismicTableDriver referenceTableDriver = null)
        {
            SeismicParameters safe = parameters ?? SeismicParameters.CreateDefault();
            int targetFloors = Mathf.Clamp(safe.floorCount, SeismicParameters.MinFloorCount, SeismicParameters.MaxFloorCount);
            isArmed = false;

            bool needsRebuild =
                floors == null ||
                floors.Length != targetFloors ||
                currentBuiltFloorCount != targetFloors ||
                !Mathf.Approximately(currentBuiltOffsetX, localBaseOffsetX) ||
                HasMissingFloorObjects();

            if (needsRebuild)
            {
                BuildFloorsInternal(targetFloors, tableRigidbody, tableCenterPos, tableHeight, useEditModeDestroy);
                for (int i = 0; i < floors.Length; i++)
                {
                    if (floors[i] != null)
                    {
                        floors[i].ApplyStiffnessModifiers(safe.crossBracingEnabled, safe.baseIsolationEnabled);
                        floors[i].SetSafeArmingMode();
                    }
                }
            }
            else
            {
                // Pass 1: Teleport slabs and columns cleanly
                for (int i = 0; i < floors.Length; i++)
                {
                    if (floors[i] != null)
                    {
                        floors[i].ResetTransformsAndVelocities();
                    }
                }

                Physics.SyncTransforms();

                // Pass 2: Rebind joints in safe arming mode (breakForce = Infinity)
                Rigidbody lowerBody = tableRigidbody;
                for (int i = 0; i < floors.Length; i++)
                {
                    if (floors[i] != null)
                    {
                        floors[i].RebuildJointsInSafeMode(lowerBody, safe.crossBracingEnabled, safe.baseIsolationEnabled);
                        lowerBody = floors[i].SlabRigidbody;
                    }
                }
            }

            if (tmdUnit != null)
            {
                tmdUnit.SetReferenceTable(referenceTableDriver, localBaseOffsetX);
                SeismicParameters tmdParams = safe.Clone();
                if (isControlTower)
                {
                    tmdParams.damperMode = DamperMode.None;
                    tmdParams.SyncDamperEnabledFlag();
                }

                tmdUnit.ResetDamper(tmdParams);
            }

            Physics.SyncTransforms();
            return needsRebuild;
        }

        public void ArmJoints(float storyBreakForce)
        {
            isArmed = true;
            if (floors == null)
            {
                return;
            }

            for (int i = 0; i < floors.Length; i++)
            {
                if (floors[i] != null)
                {
                    floors[i].SetOperationalBreakForce(storyBreakForce);
                }
            }
        }

        public void ApplyRuntimeParameters(SeismicParameters parameters)
        {
            if (parameters == null)
            {
                return;
            }

            if (floors != null)
            {
                for (int i = 0; i < floors.Length; i++)
                {
                    if (floors[i] == null)
                    {
                        continue;
                    }

                    floors[i].ApplyStiffnessModifiers(parameters.crossBracingEnabled, parameters.baseIsolationEnabled);
                    if (isArmed)
                    {
                        floors[i].SetOperationalBreakForce(parameters.structuralBreakForce);
                    }
                }
            }

            if (tmdUnit != null)
            {
                SeismicParameters tmdParams = parameters.Clone();
                if (isControlTower)
                {
                    tmdParams.damperMode = DamperMode.None;
                    tmdParams.SyncDamperEnabledFlag();
                }

                tmdUnit.ApplyRuntimeConfiguration(tmdParams);
            }
        }

        public bool AreAllBodiesSettled(float linearThreshold, float angularThreshold)
        {
            if (floors != null)
            {
                for (int i = 0; i < floors.Length; i++)
                {
                    if (floors[i] != null && !floors[i].IsPhysicallySettled(linearThreshold, angularThreshold))
                    {
                        return false;
                    }
                }
            }

            if (!isControlTower && tmdUnit != null && !tmdUnit.IsPhysicallySettled(linearThreshold, angularThreshold))
            {
                return false;
            }

            return true;
        }

        public float GetRoofSignedDisplacementX(Vector3 tableCurrentPos)
        {
            BuildingFloorNode roof = RoofFloor;
            if (roof == null)
            {
                return 0f;
            }

            Vector3 roofPos = roof.SlabRigidbody != null ? roof.SlabRigidbody.position : roof.transform.position;
            return roofPos.x - (tableCurrentPos.x + localBaseOffsetX);
        }

        public float GetRoofRelativeDisplacementMagnitude(Vector3 tableCurrentPos)
        {
            return Mathf.Abs(GetRoofSignedDisplacementX(tableCurrentPos));
        }

        public Vector3 GetRoofInertialForceProxy()
        {
            BuildingFloorNode roof = RoofFloor;
            if (roof == null || roof.SlabRigidbody == null)
            {
                return Vector3.zero;
            }

            // Proportional visual vector representing roof lateral inertial momentum/sway
            return roof.SlabRigidbody.linearVelocity * 18f;
        }

        public int GetCollapsedFloorsCount(Vector3 tablePos, Vector3 tableOrigin)
        {
            if (floors == null)
            {
                return 0;
            }

            int collapsed = 0;
            for (int i = 0; i < floors.Length; i++)
            {
                if (floors[i] != null && floors[i].EvaluateCollapsed(tablePos, tableOrigin))
                {
                    collapsed++;
                }
            }

            BuildingFloorNode roof = RoofFloor;
            if (!isControlTower && roof != null && tmdUnit != null &&
                (roof.HasAnyBrokenColumn || roof.EvaluateCollapsed(tablePos, tableOrigin)))
            {
                tmdUnit.HandleRoofCompromised();
            }

            return collapsed;
        }

        public bool IsTotalCollapse(Vector3 tablePos, Vector3 tableOrigin)
        {
            if (FloorCount == 0)
            {
                return false;
            }

            int majorityThreshold = Mathf.CeilToInt(FloorCount * 0.5f);
            return GetCollapsedFloorsCount(tablePos, tableOrigin) >= majorityThreshold;
        }

        public float GetTotalKineticEnergyJ()
        {
            float energy = 0f;
            if (floors != null)
            {
                for (int i = 0; i < floors.Length; i++)
                {
                    if (floors[i] != null)
                    {
                        energy += floors[i].EvaluateKineticEnergyJ();
                    }
                }
            }

            return energy;
        }

        public float FillInterStoryDrifts(Vector3 tablePos, float[] driftBuffer)
        {
            if (floors == null || driftBuffer == null)
            {
                return 0f;
            }

            float maxDrift = 0f;
            Vector3 lowerPos = tablePos + new Vector3(localBaseOffsetX, 0f, 0f);

            int count = Mathf.Min(floors.Length, driftBuffer.Length);
            for (int i = 0; i < count; i++)
            {
                BuildingFloorNode floor = floors[i];
                if (floor == null)
                {
                    driftBuffer[i] = 0f;
                    continue;
                }

                float drift = floor.EvaluateInterStoryDriftPercent(lowerPos);
                driftBuffer[i] = drift;
                if (drift > maxDrift)
                {
                    maxDrift = drift;
                }

                lowerPos = floor.SlabRigidbody != null ? floor.SlabRigidbody.position : floor.transform.position;
            }

            return maxDrift;
        }

        public float FillColumnStressMatrix(float[] stressDest, bool[] brokenDest)
        {
            if (floors == null || stressDest == null || brokenDest == null)
            {
                return 0f;
            }

            for (int i = 0; i < floors.Length; i++)
            {
                if (floors[i] != null)
                {
                    floors[i].FillColumnStress(stressDest, brokenDest, i * 4);
                }
            }

            float maxStress = 0f;
            int totalCells = Mathf.Min(floors.Length * 4, stressDest.Length);
            for (int i = 0; i < totalCells; i++)
            {
                if (stressDest[i] > maxStress)
                {
                    maxStress = stressDest[i];
                }
            }

            return maxStress;
        }

        private void BuildFloorsInternal(
            int targetFloors,
            Rigidbody tableRigidbody,
            Vector3 tableCenterPos,
            float tableHeight,
            bool useEditModeDestroy)
        {
            UnsubscribeFloorEvents();

            if (floorsContainer != null)
            {
                GameObject oldObj = floorsContainer.gameObject;
                oldObj.SetActive(false);
                if (useEditModeDestroy)
                {
                    DestroyImmediate(oldObj);
                }
                else
                {
                    Destroy(oldObj);
                }
            }

            GameObject containerGo = new GameObject("FloorsContainer");
            containerGo.transform.SetParent(transform, false);
            containerGo.transform.localPosition = Vector3.zero;
            containerGo.transform.localRotation = Quaternion.identity;
            containerGo.transform.localScale = Vector3.one;
            floorsContainer = containerGo.transform;

            floors = new BuildingFloorNode[targetFloors];
            float tableTopY = tableCenterPos.y + tableHeight * 0.5f;
            float columnHeight = StoryHeight - SlabHeight;
            float columnHalfHeight = columnHeight * 0.5f;

            Vector3[] colLocalOffsets =
            {
                new Vector3(-ColumnOffsetX, 0f, -ColumnOffsetZ),
                new Vector3( ColumnOffsetX, 0f, -ColumnOffsetZ),
                new Vector3(-ColumnOffsetX, 0f,  ColumnOffsetZ),
                new Vector3( ColumnOffsetX, 0f,  ColumnOffsetZ)
            };

            Rigidbody lowerBody = tableRigidbody;

            for (int i = 0; i < targetFloors; i++)
            {
                float storyBottomY = tableTopY + i * StoryHeight;
                float slabCenterY = storyBottomY + StoryHeight - SlabHeight * 0.5f;
                float colCenterY = storyBottomY + columnHalfHeight;

                GameObject storyGroup = new GameObject($"Story_{i + 1}");
                storyGroup.transform.SetParent(floorsContainer, false);

                // 1. Structural Slab (FloorNode root)
                Vector3 slabWorldPos = new Vector3(tableCenterPos.x + localBaseOffsetX, slabCenterY, tableCenterPos.z);
                GameObject slabGo = new GameObject($"FloorSlab_{i + 1}");
                slabGo.transform.SetParent(storyGroup.transform, false);
                slabGo.transform.position = slabWorldPos;
                slabGo.transform.rotation = Quaternion.identity;
                slabGo.transform.localScale = Vector3.one;

                BoxCollider slabCol = slabGo.AddComponent<BoxCollider>();
                slabCol.size = new Vector3(SlabWidth, SlabHeight, SlabDepth);
                slabCol.center = Vector3.zero;

                Rigidbody slabRb = slabGo.AddComponent<Rigidbody>();
                StructuralColumnNode.ApplySolverPrecision(slabRb, SlabMass, useGravity: true);

                Renderer slabRend = CreatePrimitiveChild(
                    "SlabMesh",
                    slabGo.transform,
                    PrimitiveType.Cube,
                    Vector3.zero,
                    Quaternion.identity,
                    new Vector3(SlabWidth, SlabHeight, SlabDepth),
                    floorStructureMaterial);

                CreatePrimitiveChild(
                    "FasciaFront",
                    slabGo.transform,
                    PrimitiveType.Cube,
                    new Vector3(0f, -0.05f, -SlabDepth * 0.5f - 0.015f),
                    Quaternion.identity,
                    new Vector3(SlabWidth + 0.04f, 0.07f, 0.03f),
                    floorTrimMaterial);

                CreatePrimitiveChild(
                    "FasciaBack",
                    slabGo.transform,
                    PrimitiveType.Cube,
                    new Vector3(0f, -0.05f, SlabDepth * 0.5f + 0.015f),
                    Quaternion.identity,
                    new Vector3(SlabWidth + 0.04f, 0.07f, 0.03f),
                    floorTrimMaterial);

                // 2. Four Perimeter Columns (each with independent lower ConfigurableJoint + upper FixedJoint)
                var colNodes = new StructuralColumnNode[4];
                for (int c = 0; c < 4; c++)
                {
                    Vector3 cornerOffset = colLocalOffsets[c];
                    Vector3 colWorldPos = new Vector3(
                        tableCenterPos.x + localBaseOffsetX + cornerOffset.x,
                        colCenterY,
                        tableCenterPos.z + cornerOffset.z);

                    GameObject colGo = new GameObject($"Column_{i + 1}_{c + 1}");
                    colGo.transform.SetParent(storyGroup.transform, false);
                    colGo.transform.position = colWorldPos;
                    colGo.transform.rotation = Quaternion.identity;
                    colGo.transform.localScale = Vector3.one;

                    BoxCollider colCollider = colGo.AddComponent<BoxCollider>();
                    colCollider.size = new Vector3(ColumnThickness, columnHeight * 0.88f, ColumnThickness);
                    colCollider.center = Vector3.zero;
                    colCollider.enabled = false;

                    Rigidbody colRb = colGo.AddComponent<Rigidbody>();
                    StructuralColumnNode.ApplySolverPrecision(colRb, ColumnMass, useGravity: false);

                    Vector3 lowerAttachLocal = i == 0
                        ? new Vector3(localBaseOffsetX + cornerOffset.x, tableHeight * 0.5f, cornerOffset.z)
                        : new Vector3(cornerOffset.x, SlabHeight * 0.5f, cornerOffset.z);

                    Vector3 upperAttachLocal = new Vector3(cornerOffset.x, -SlabHeight * 0.5f, cornerOffset.z);

                    ConfigurableJoint shearJoint = colGo.AddComponent<ConfigurableJoint>();
                    StructuralColumnNode.ConfigureShearJoint(
                        shearJoint,
                        lowerBody,
                        new Vector3(0f, -columnHalfHeight, 0f),
                        lowerAttachLocal,
                        BuildingFloorNode.BaseColumnStiffness,
                        BuildingFloorNode.BaseColumnDamper);

                    FixedJoint topFixed = colGo.AddComponent<FixedJoint>();
                    StructuralColumnNode.ConfigureTopFixedJoint(
                        topFixed,
                        slabRb,
                        new Vector3(0f, columnHalfHeight, 0f),
                        upperAttachLocal);

                    Renderer colRend = CreatePrimitiveChild(
                        "ColumnMesh",
                        colGo.transform,
                        PrimitiveType.Cube,
                        Vector3.zero,
                        Quaternion.identity,
                        new Vector3(ColumnThickness, columnHeight, ColumnThickness),
                        floorStructureMaterial);

                    // Steel capital and base collars for architectural realism
                    CreatePrimitiveChild(
                        "BasePlate",
                        colGo.transform,
                        PrimitiveType.Cube,
                        new Vector3(0f, -columnHalfHeight + 0.03f, 0f),
                        Quaternion.identity,
                        new Vector3(ColumnThickness + 0.06f, 0.06f, ColumnThickness + 0.06f),
                        floorTrimMaterial);

                    StructuralColumnNode colNode = colGo.AddComponent<StructuralColumnNode>();
                    colNode.InitializeRuntime(
                        i,
                        c,
                        colRb,
                        colCollider,
                        shearJoint,
                        topFixed,
                        colRend,
                        ColumnMass,
                        columnHalfHeight,
                        BuildingFloorNode.BaseColumnStiffness,
                        BuildingFloorNode.BaseColumnDamper,
                        colWorldPos,
                        lowerAttachLocal,
                        upperAttachLocal);

                    colNodes[c] = colNode;
                }

                // 3. Cross-Bracing Diagonal Steel Tension Bars (attached visually to slab)
                GameObject braceRoot = BuildCrossBracingVisuals(slabGo.transform, columnHeight, SlabHeight);
                braceRoot.SetActive(false);

                // 4. Elastomeric Base Isolator Pads (Floor 0 only)
                GameObject isolatorRoot = null;
                if (i == 0)
                {
                    isolatorRoot = BuildBaseIsolatorsVisuals(slabGo.transform, columnHeight, SlabHeight, colLocalOffsets);
                    isolatorRoot.SetActive(false);
                }

                BuildingFloorNode floorNode = slabGo.AddComponent<BuildingFloorNode>();
                floorNode.InitializeRuntime(
                    i,
                    slabRb,
                    slabRend,
                    colNodes,
                    braceRoot,
                    isolatorRoot,
                    SlabMass,
                    StoryHeight,
                    slabWorldPos);

                floors[i] = floorNode;
                lowerBody = slabRb;
            }

            // 5. Roof Hardware (TMD guide rails, bumpers, pendulum gantry) attached to top floor slab
            BuildingFloorNode roofFloor = floors[targetFloors - 1];
            if (!isControlTower && tmdUnit != null && roofFloor != null)
            {
                BuildRoofDamperHardware(roofFloor, out Transform leftMount, out Transform rightMount, out GameObject gantryRoot, out Transform[] cableTopAnchors);
                tmdUnit.AttachToRoof(roofFloor.SlabRigidbody, leftMount, rightMount, gantryRoot, cableTopAnchors);
            }

            currentBuiltFloorCount = targetFloors;
            currentBuiltOffsetX = localBaseOffsetX;
            SubscribeFloorEvents();
        }

        private GameObject BuildCrossBracingVisuals(Transform slabTransform, float colHeight, float slabHeight)
        {
            GameObject root = new GameObject("CrossBracingVisuals");
            root.transform.SetParent(slabTransform, false);

            float verticalCenter = -slabHeight * 0.5f - colHeight * 0.5f;
            float dx = ColumnOffsetX * 2f;
            float dy = colHeight * 0.92f;
            float diagLength = Mathf.Sqrt(dx * dx + dy * dy);
            float angleDeg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;

            float[] zFaces = { -ColumnOffsetZ, ColumnOffsetZ };
            for (int f = 0; f < zFaces.Length; f++)
            {
                CreatePrimitiveChild(
                    $"BraceA_{f}",
                    root.transform,
                    PrimitiveType.Cube,
                    new Vector3(0f, verticalCenter, zFaces[f]),
                    Quaternion.Euler(0f, 0f, angleDeg),
                    new Vector3(diagLength, 0.055f, 0.045f),
                    crossBraceMaterial);

                CreatePrimitiveChild(
                    $"BraceB_{f}",
                    root.transform,
                    PrimitiveType.Cube,
                    new Vector3(0f, verticalCenter, zFaces[f]),
                    Quaternion.Euler(0f, 0f, -angleDeg),
                    new Vector3(diagLength, 0.055f, 0.045f),
                    crossBraceMaterial);
            }

            return root;
        }

        private GameObject BuildBaseIsolatorsVisuals(Transform slabTransform, float colHeight, float slabHeight, Vector3[] cornerOffsets)
        {
            GameObject root = new GameObject("BaseIsolatorsVisuals");
            root.transform.SetParent(slabTransform, false);

            float padHeight = 0.16f;
            float padCenterY = -slabHeight * 0.5f - colHeight + padHeight * 0.5f;

            for (int c = 0; c < cornerOffsets.Length; c++)
            {
                Vector3 pos = new Vector3(cornerOffsets[c].x, padCenterY, cornerOffsets[c].z);
                CreatePrimitiveChild(
                    $"IsolatorPad_{c + 1}",
                    root.transform,
                    PrimitiveType.Cylinder,
                    pos,
                    Quaternion.identity,
                    new Vector3(0.36f, padHeight * 0.5f, 0.36f),
                    baseIsolatorMaterial);
            }

            return root;
        }

        private void BuildRoofDamperHardware(
            BuildingFloorNode roofFloor,
            out Transform leftMount,
            out Transform rightMount,
            out GameObject gantryRoot,
            out Transform[] cableTopAnchors)
        {
            Transform roof = roofFloor.transform;

            // Guide rails + end bumpers for Sliding/Active TMD
            CreatePrimitiveChild("TMD_RailFront", roof, PrimitiveType.Cube, new Vector3(0f, 0.14f, -0.44f), Quaternion.identity, new Vector3(2.85f, 0.06f, 0.06f), steelChromeMaterial);
            CreatePrimitiveChild("TMD_RailBack", roof, PrimitiveType.Cube, new Vector3(0f, 0.14f, 0.44f), Quaternion.identity, new Vector3(2.85f, 0.06f, 0.06f), steelChromeMaterial);
            CreatePrimitiveChild("TMD_BumperLeft", roof, PrimitiveType.Cube, new Vector3(-1.38f, 0.48f, 0f), Quaternion.identity, new Vector3(0.12f, 0.62f, 1.10f), tmdBumperMaterial);
            CreatePrimitiveChild("TMD_BumperRight", roof, PrimitiveType.Cube, new Vector3(1.38f, 0.48f, 0f), Quaternion.identity, new Vector3(0.12f, 0.62f, 1.10f), tmdBumperMaterial);

            var leftMountGo = new GameObject("TMD_LeftSpringMount");
            leftMountGo.transform.SetParent(roof, false);
            leftMountGo.transform.localPosition = new Vector3(-1.32f, 0.50f, 0f);
            leftMount = leftMountGo.transform;

            var rightMountGo = new GameObject("TMD_RightSpringMount");
            rightMountGo.transform.SetParent(roof, false);
            rightMountGo.transform.localPosition = new Vector3(1.32f, 0.50f, 0f);
            rightMount = rightMountGo.transform;

            // Steel Gantry Frame for Pendulum TMD (Taipei 101 style)
            gantryRoot = new GameObject("PendulumGantryFrame");
            gantryRoot.transform.SetParent(roof, false);

            float postH = 1.85f;
            float postY = SlabHeight * 0.5f + postH * 0.5f;
            float gx = 1.24f;
            float gz = 0.78f;

            CreatePrimitiveChild("GantryPost_FL", gantryRoot.transform, PrimitiveType.Cube, new Vector3(-gx, postY, -gz), Quaternion.identity, new Vector3(0.10f, postH, 0.10f), steelChromeMaterial);
            CreatePrimitiveChild("GantryPost_FR", gantryRoot.transform, PrimitiveType.Cube, new Vector3( gx, postY, -gz), Quaternion.identity, new Vector3(0.10f, postH, 0.10f), steelChromeMaterial);
            CreatePrimitiveChild("GantryPost_BL", gantryRoot.transform, PrimitiveType.Cube, new Vector3(-gx, postY,  gz), Quaternion.identity, new Vector3(0.10f, postH, 0.10f), steelChromeMaterial);
            CreatePrimitiveChild("GantryPost_BR", gantryRoot.transform, PrimitiveType.Cube, new Vector3( gx, postY,  gz), Quaternion.identity, new Vector3(0.10f, postH, 0.10f), steelChromeMaterial);

            float topY = SlabHeight * 0.5f + postH;
            CreatePrimitiveChild("GantryBeam_Front", gantryRoot.transform, PrimitiveType.Cube, new Vector3(0f, topY, -gz), Quaternion.identity, new Vector3(gx * 2f + 0.14f, 0.10f, 0.12f), tmdBumperMaterial);
            CreatePrimitiveChild("GantryBeam_Back", gantryRoot.transform, PrimitiveType.Cube, new Vector3(0f, topY,  gz), Quaternion.identity, new Vector3(gx * 2f + 0.14f, 0.10f, 0.12f), tmdBumperMaterial);
            CreatePrimitiveChild("GantryBeam_Left", gantryRoot.transform, PrimitiveType.Cube, new Vector3(-gx, topY, 0f), Quaternion.identity, new Vector3(0.12f, 0.10f, gz * 2f + 0.14f), tmdBumperMaterial);
            CreatePrimitiveChild("GantryBeam_Right", gantryRoot.transform, PrimitiveType.Cube, new Vector3( gx, topY, 0f), Quaternion.identity, new Vector3(0.12f, 0.10f, gz * 2f + 0.14f), tmdBumperMaterial);
            CreatePrimitiveChild("GantryCrossAnchor", gantryRoot.transform, PrimitiveType.Cube, new Vector3(0f, topY, 0f), Quaternion.identity, new Vector3(0.45f, 0.08f, gz * 2f), steelChromeMaterial);

            Vector3[] anchorLocals =
            {
                new Vector3(-0.35f, topY - 0.04f, -0.45f),
                new Vector3( 0.35f, topY - 0.04f, -0.45f),
                new Vector3(-0.35f, topY - 0.04f,  0.45f),
                new Vector3( 0.35f, topY - 0.04f,  0.45f)
            };

            cableTopAnchors = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var anchorGo = new GameObject($"CableTopAnchor_{i + 1}");
                anchorGo.transform.SetParent(gantryRoot.transform, false);
                anchorGo.transform.localPosition = anchorLocals[i];
                cableTopAnchors[i] = anchorGo.transform;
            }
        }

        private bool HasMissingFloorObjects()
        {
            if (floors == null)
            {
                return true;
            }

            for (int i = 0; i < floors.Length; i++)
            {
                if (floors[i] == null)
                {
                    return true;
                }
            }

            return false;
        }

        private void SubscribeFloorEvents()
        {
            if (floors == null)
            {
                return;
            }

            for (int i = 0; i < floors.Length; i++)
            {
                if (floors[i] != null)
                {
                    floors[i].OnColumnBroken -= HandleFloorColumnBroken;
                    floors[i].OnColumnBroken += HandleFloorColumnBroken;
                }
            }
        }

        private void UnsubscribeFloorEvents()
        {
            if (floors == null)
            {
                return;
            }

            for (int i = 0; i < floors.Length; i++)
            {
                if (floors[i] != null)
                {
                    floors[i].OnColumnBroken -= HandleFloorColumnBroken;
                }
            }
        }

        private void HandleFloorColumnBroken(BuildingFloorNode floorNode, StructuralColumnNode columnNode, Vector3 worldPos, float breakForce)
        {
            if (floorNode == null || columnNode == null)
            {
                return;
            }

            if (!isControlTower && floorNode == RoofFloor && tmdUnit != null)
            {
                tmdUnit.HandleRoofCompromised();
            }

            OnTowerColumnJointBroken?.Invoke(this, floorNode.FloorIndex, columnNode.ColumnIndex, worldPos, breakForce);
        }

        private static Renderer CreatePrimitiveChild(
            string name,
            Transform parent,
            PrimitiveType primitiveType,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material material)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(col);
                }
                else
                {
                    DestroyImmediate(col);
                }
            }

            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null && material != null)
            {
                rend.sharedMaterial = material;
            }

            return rend;
        }
    }
}
