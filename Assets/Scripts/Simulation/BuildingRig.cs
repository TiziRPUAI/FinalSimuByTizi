using System;
using UnityEngine;
using SeismicSimulator.Model;

namespace SeismicSimulator.Simulation
{
    /// <summary>
    /// Fachada física del laboratorio sísmico completo:
    /// Mesa vibratoria biaxial + Torre Protegida + Torre Control opcional (Modo Torres Gemelas).
    /// No depende de UI ni persistencia; coordina Reset, Armado, Parámetros en vivo y Telemetría física.
    /// </summary>
    public class BuildingRig : MonoBehaviour
    {
        public const float TableHeight = 0.45f;
        public const float TwinTowerSpacingOffsetX = 2.35f;

        [SerializeField] private SeismicTableDriver tableDriver;
        [SerializeField] private BuildingTower protectedTower;
        [SerializeField] private BuildingTower controlTower;

        private bool isTwinModeActive;

        public event Action<bool, int, int, Vector3, float> OnAnyColumnJointBroken;
        public event Action OnTowersRebuilt;

        public SeismicTableDriver TableDriver => tableDriver;
        public BuildingTower ProtectedTower => protectedTower;
        public BuildingTower ControlTower => controlTower;
        public TunedMassDamperUnit TmdUnit => protectedTower != null ? protectedTower.TmdUnit : null;

        public int FloorCount => protectedTower != null ? protectedTower.FloorCount : 0;
        public bool IsTwinModeActive => isTwinModeActive;

        private void OnEnable()
        {
            SubscribeTowerEvents();
        }

        private void OnDisable()
        {
            UnsubscribeTowerEvents();
        }

        public void ResetRig(SeismicParameters parameters, bool useEditModeDestroy = false)
        {
            SeismicParameters safe = parameters ?? SeismicParameters.CreateDefault();
            isTwinModeActive = safe.twinTowerMode;

            if (tableDriver != null)
            {
                tableDriver.ResetToOriginImmediate();
            }

            Rigidbody tableRb = tableDriver != null ? tableDriver.TableRigidbody : null;
            Vector3 tableCenter = tableDriver != null ? tableDriver.OriginPosition : new Vector3(0f, 0.65f, 0f);
            bool anyRebuilt = false;

            if (protectedTower != null)
            {
                protectedTower.gameObject.SetActive(true);
                protectedTower.SetTowerIdentity(controlTower: false, baseOffsetX: isTwinModeActive ? TwinTowerSpacingOffsetX : 0f);
                if (protectedTower.EnsureStructureAndReset(safe, tableRb, tableCenter, TableHeight, useEditModeDestroy, tableDriver))
                {
                    anyRebuilt = true;
                }
            }

            if (controlTower != null)
            {
                if (isTwinModeActive)
                {
                    controlTower.gameObject.SetActive(true);
                    controlTower.SetTowerIdentity(controlTower: true, baseOffsetX: -TwinTowerSpacingOffsetX);
                    if (controlTower.EnsureStructureAndReset(safe, tableRb, tableCenter, TableHeight, useEditModeDestroy, tableDriver))
                    {
                        anyRebuilt = true;
                    }
                }
                else
                {
                    controlTower.gameObject.SetActive(false);
                }
            }

            if (anyRebuilt)
            {
                OnTowersRebuilt?.Invoke();
            }
        }

        public void ArmJoints(float storyBreakForce)
        {
            if (protectedTower != null)
            {
                protectedTower.ArmJoints(storyBreakForce);
            }

            if (isTwinModeActive && controlTower != null && controlTower.gameObject.activeSelf)
            {
                controlTower.ArmJoints(storyBreakForce);
            }
        }

        public void ApplyRuntimeParameters(SeismicParameters parameters)
        {
            if (parameters == null)
            {
                return;
            }

            if (tableDriver != null)
            {
                tableDriver.ConfigureParameters(parameters);
            }

            if (protectedTower != null)
            {
                protectedTower.ApplyRuntimeParameters(parameters);
            }

            if (isTwinModeActive && controlTower != null && controlTower.gameObject.activeSelf)
            {
                controlTower.ApplyRuntimeParameters(parameters);
            }
        }

        public void StartEarthquake(SeismicParameters parameters)
        {
            SeismicParameters safe = parameters ?? SeismicParameters.CreateDefault();
            ApplyRuntimeParameters(safe);

            if (tableDriver != null)
            {
                tableDriver.StartOscillation(safe);
            }
        }

        public void BeginSettling(float stopDuration = 0.75f)
        {
            if (tableDriver != null)
            {
                tableDriver.BeginGracefulStop(stopDuration);
            }
        }

        public bool AreAllBodiesSettled(float linearThreshold = 0.08f, float angularThreshold = 0.08f)
        {
            if (protectedTower != null && !protectedTower.AreAllBodiesSettled(linearThreshold, angularThreshold))
            {
                return false;
            }

            if (isTwinModeActive && controlTower != null && controlTower.gameObject.activeSelf &&
                !controlTower.AreAllBodiesSettled(linearThreshold, angularThreshold))
            {
                return false;
            }

            return true;
        }

        public float GetCurrentTableDispX() => tableDriver != null ? tableDriver.CurrentDisplacementX : 0f;
        public float GetCurrentPgaG() => tableDriver != null ? tableDriver.CurrentPgaG : 0f;
        public float GetMaxPgaG() => tableDriver != null ? tableDriver.MaxPgaG : 0f;
        public float GetTableSpeed() => tableDriver != null ? tableDriver.CurrentVelocity.magnitude : 0f;

        public float GetProtectedRoofSignedDispX()
        {
            if (protectedTower == null || tableDriver == null)
            {
                return 0f;
            }

            return protectedTower.GetRoofSignedDisplacementX(tableDriver.CurrentPosition);
        }

        public float GetProtectedRoofAbsDispX()
        {
            return Mathf.Abs(GetProtectedRoofSignedDispX());
        }

        public float GetControlRoofSignedDispX()
        {
            if (!isTwinModeActive || controlTower == null || !controlTower.gameObject.activeSelf || tableDriver == null)
            {
                return 0f;
            }

            return controlTower.GetRoofSignedDisplacementX(tableDriver.CurrentPosition);
        }

        public float GetControlRoofAbsDispX()
        {
            return Mathf.Abs(GetControlRoofSignedDispX());
        }

        public float GetTmdRelativeStrokeX()
        {
            return TmdUnit != null ? TmdUnit.CurrentRelativeStrokeX : 0f;
        }

        public int GetProtectedCollapsedFloorsCount()
        {
            if (protectedTower == null || tableDriver == null)
            {
                return 0;
            }

            return protectedTower.GetCollapsedFloorsCount(tableDriver.CurrentPosition, tableDriver.OriginPosition);
        }

        public int GetControlCollapsedFloorsCount()
        {
            if (!isTwinModeActive || controlTower == null || !controlTower.gameObject.activeSelf || tableDriver == null)
            {
                return 0;
            }

            return controlTower.GetCollapsedFloorsCount(tableDriver.CurrentPosition, tableDriver.OriginPosition);
        }

        public bool IsProtectedTowerTotalCollapse()
        {
            if (protectedTower == null || tableDriver == null)
            {
                return false;
            }

            return protectedTower.IsTotalCollapse(tableDriver.CurrentPosition, tableDriver.OriginPosition);
        }

        public bool IsSimulationTotalCollapse()
        {
            bool protectedCollapsed = IsProtectedTowerTotalCollapse();
            if (!isTwinModeActive)
            {
                return protectedCollapsed;
            }

            // In twin mode, keep running until the protected tower ALSO collapses or quake finishes
            // so the user witnesses the protected tower surviving while the control tower collapses!
            return protectedCollapsed;
        }

        public float GetProtectedKineticEnergyJ()
        {
            return protectedTower != null ? protectedTower.GetTotalKineticEnergyJ() : 0f;
        }

        public float FillProtectedInterStoryDrifts(float[] buffer)
        {
            if (protectedTower == null || tableDriver == null)
            {
                return 0f;
            }

            return protectedTower.FillInterStoryDrifts(tableDriver.CurrentPosition, buffer);
        }

        public float FillProtectedColumnStressMatrix(float[] stressDest, bool[] brokenDest)
        {
            return protectedTower != null ? protectedTower.FillColumnStressMatrix(stressDest, brokenDest) : 0f;
        }

        public float FillControlColumnStressMatrix(float[] stressDest, bool[] brokenDest)
        {
            if (!isTwinModeActive || controlTower == null || !controlTower.gameObject.activeSelf)
            {
                return 0f;
            }

            return controlTower.FillColumnStressMatrix(stressDest, brokenDest);
        }

        private void SubscribeTowerEvents()
        {
            if (protectedTower != null)
            {
                protectedTower.OnTowerColumnJointBroken -= HandleTowerColumnBroken;
                protectedTower.OnTowerColumnJointBroken += HandleTowerColumnBroken;
            }

            if (controlTower != null)
            {
                controlTower.OnTowerColumnJointBroken -= HandleTowerColumnBroken;
                controlTower.OnTowerColumnJointBroken += HandleTowerColumnBroken;
            }
        }

        private void UnsubscribeTowerEvents()
        {
            if (protectedTower != null)
            {
                protectedTower.OnTowerColumnJointBroken -= HandleTowerColumnBroken;
            }

            if (controlTower != null)
            {
                controlTower.OnTowerColumnJointBroken -= HandleTowerColumnBroken;
            }
        }

        private void HandleTowerColumnBroken(BuildingTower tower, int floorIndex, int columnIndex, Vector3 worldPos, float breakForce)
        {
            bool isControl = tower != null && tower.IsControlTower;
            OnAnyColumnJointBroken?.Invoke(isControl, floorIndex, columnIndex, worldPos, breakForce);
        }
    }
}
