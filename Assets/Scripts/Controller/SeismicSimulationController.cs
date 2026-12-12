using System;
using System.Collections.Generic;
using UnityEngine;
using SeismicSimulator.Model;
using SeismicSimulator.Persistence;
using SeismicSimulator.Simulation;
using SeismicSimulator.View;

namespace SeismicSimulator.Controller
{
    /// <summary>
    /// Orquestador central del Laboratorio de Ingeniería Sísmica (MVC estricto).
    /// Única clase que coordina View, Model, Simulation y Repository/CSV Exporter.
    /// Gestiona la FSM (Initializing -> Ready -> Running -> Settling -> Finished),
    /// analizador espectral DFT en vivo, grabador a 10 Hz, Slow Motion y 4 presets de examen.
    /// </summary>
    public class SeismicSimulationController : MonoBehaviour
    {
        private const int DftBufferSize = 128;
        private const float DftSampleInterval = 0.04f; // 25 Hz
        private const int SpectrumBinCount = 24;
        private const float SpectrumMinHz = 0.5f;
        private const float SpectrumMaxHz = 6.0f;
        private const float RecordSampleInterval = 0.10f; // 10 Hz

        [Header("Capas MVC y Persistencia")]
        [SerializeField] private BuildingRig buildingRig;
        [SerializeField] private SimulationRepository repository;
        [SerializeField] private SeismicDashboardView dashboardView;

        [Header("Instrumentación y Feedback 3D/Audio")]
        [SerializeField] private StructuralStressVisualizer stressVisualizer;
        [SerializeField] private SafetyBeaconVisual safetyBeaconVisual;
        [SerializeField] private FractureVfxController fractureVfxController;
        [SerializeField] private LaboratoryCameraRig cameraRig;
        [SerializeField] private ProceduralSeismicAudio seismicAudio;

        [Header("Parámetros de la Máquina de Estados")]
        [SerializeField] private float armDelaySeconds = 0.75f;
        [SerializeField] private float maxInitializingWaitSeconds = 2.5f;
        [SerializeField] private float settlingDurationSeconds = 1.5f;
        [SerializeField] private float postCollapseGraceSeconds = 0.75f;
        [SerializeField] private float safeDisplacementThresholdMeters = 1.25f;
        [SerializeField] private float settledLinearVelocityThreshold = 0.08f;
        [SerializeField] private float settledAngularVelocityThreshold = 0.08f;

        private SimulationState currentState = SimulationState.Initializing;
        private SeismicParameters currentParameters;
        private SeismicResults currentResults;
        private readonly StructuralTelemetryFrame telemetryFrame = new StructuralTelemetryFrame();

        private float stateTimer;
        private float runElapsedTime;
        private bool collapseDetected;
        private float postCollapseTimer;
        private bool isDestroyed;

        private float defaultFixedDeltaTime = 0.02f;
        private float activeTimeScale = 1.0f;
        private bool isPaused;

        // Buffers pre-alocados para telemetría sin basura en GC
        private readonly float[] floorDriftBuffer = new float[SeismicParameters.MaxFloorCount];
        private readonly float[] protectedStressMatrix = new float[SeismicParameters.MaxFloorCount * 4];
        private readonly bool[] protectedBrokenMatrix = new bool[SeismicParameters.MaxFloorCount * 4];
        private readonly float[] controlStressMatrix = new float[SeismicParameters.MaxFloorCount * 4];
        private readonly bool[] controlBrokenMatrix = new bool[SeismicParameters.MaxFloorCount * 4];

        // Grabador de muestras a 10 Hz + analizador DFT 25 Hz
        private readonly List<TelemetrySample> activeRunSamples = new List<TelemetrySample>(256);
        private float recordSampleTimer;
        private readonly float[] dftRingBuffer = new float[DftBufferSize];
        private readonly float[] dftHannWindow = new float[DftBufferSize];
        private readonly float[] spectrumBins = new float[SpectrumBinCount];
        private int dftWriteIndex;
        private float dftSampleTimer;
        private float currentDominantFreqHz;

        public SimulationState CurrentState => currentState;

        private void Awake()
        {
            defaultFixedDeltaTime = Time.fixedDeltaTime > 0.0001f ? Time.fixedDeltaTime : 0.02f;
            currentParameters = SeismicParameters.CreateDefault();
            currentResults = new SeismicResults();

            for (int i = 0; i < DftBufferSize; i++)
            {
                dftHannWindow[i] = 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * i / (DftBufferSize - 1)));
            }
        }

        private void Start()
        {
            BindEvents();

            if (dashboardView != null)
            {
                dashboardView.SetParameters(currentParameters);
            }

            EnterInitializingState();
        }

        private void OnDestroy()
        {
            isDestroyed = true;
            Time.timeScale = 1.0f;
            Time.fixedDeltaTime = defaultFixedDeltaTime;
            UnbindEvents();
        }

        private void Update()
        {
            if (buildingRig == null)
            {
                return;
            }

            stateTimer += Time.deltaTime;

            switch (currentState)
            {
                case SimulationState.Initializing:
                    TickInitializing();
                    break;

                case SimulationState.Ready:
                    break;

                case SimulationState.Running:
                    TickRunning();
                    break;

                case SimulationState.Settling:
                    TickSettling();
                    break;

                case SimulationState.Finished:
                    break;
            }

            UpdateAudioAndVisualStress();
            PushFullTelemetryFrame();
        }

        private void BindEvents()
        {
            if (dashboardView != null)
            {
                dashboardView.OnParametersChanged -= HandleParametersChanged;
                dashboardView.OnStartRequested -= HandleStartRequested;
                dashboardView.OnResetRequested -= HandleResetRequested;
                dashboardView.OnHistoryRequested -= HandleHistoryRequested;
                dashboardView.OnAutoTuneRequested -= HandleAutoTuneRequested;
                dashboardView.OnPresetSelected -= HandleExamPresetSelected;
                dashboardView.OnTimeScaleSelected -= HandleTimeScaleSelected;
                dashboardView.OnPauseToggleRequested -= HandlePauseToggleRequested;
                dashboardView.OnCameraPresetRequested -= HandleCameraPresetRequested;
                dashboardView.OnMuteToggleRequested -= HandleMuteToggleRequested;
                dashboardView.OnVisualOptionsChanged -= HandleVisualOptionsChanged;
                dashboardView.OnExportSelectedCsvRequested -= HandleExportSelectedCsvRequested;
                dashboardView.OnExportAllHistoryCsvRequested -= HandleExportAllHistoryCsvRequested;

                dashboardView.OnParametersChanged += HandleParametersChanged;
                dashboardView.OnStartRequested += HandleStartRequested;
                dashboardView.OnResetRequested += HandleResetRequested;
                dashboardView.OnHistoryRequested += HandleHistoryRequested;
                dashboardView.OnAutoTuneRequested += HandleAutoTuneRequested;
                dashboardView.OnPresetSelected += HandleExamPresetSelected;
                dashboardView.OnTimeScaleSelected += HandleTimeScaleSelected;
                dashboardView.OnPauseToggleRequested += HandlePauseToggleRequested;
                dashboardView.OnCameraPresetRequested += HandleCameraPresetRequested;
                dashboardView.OnMuteToggleRequested += HandleMuteToggleRequested;
                dashboardView.OnVisualOptionsChanged += HandleVisualOptionsChanged;
                dashboardView.OnExportSelectedCsvRequested += HandleExportSelectedCsvRequested;
                dashboardView.OnExportAllHistoryCsvRequested += HandleExportAllHistoryCsvRequested;
            }

            if (buildingRig != null)
            {
                buildingRig.OnAnyColumnJointBroken -= HandleColumnJointBroken;
                buildingRig.OnTowersRebuilt -= HandleTowersRebuilt;

                buildingRig.OnAnyColumnJointBroken += HandleColumnJointBroken;
                buildingRig.OnTowersRebuilt += HandleTowersRebuilt;
            }

            if (cameraRig != null)
            {
                cameraRig.OnPresetChangedByHotkey -= HandleCameraHotkeyChanged;
                cameraRig.OnPresetChangedByHotkey += HandleCameraHotkeyChanged;
            }
        }

        private void UnbindEvents()
        {
            if (dashboardView != null)
            {
                dashboardView.OnParametersChanged -= HandleParametersChanged;
                dashboardView.OnStartRequested -= HandleStartRequested;
                dashboardView.OnResetRequested -= HandleResetRequested;
                dashboardView.OnHistoryRequested -= HandleHistoryRequested;
                dashboardView.OnAutoTuneRequested -= HandleAutoTuneRequested;
                dashboardView.OnPresetSelected -= HandleExamPresetSelected;
                dashboardView.OnTimeScaleSelected -= HandleTimeScaleSelected;
                dashboardView.OnPauseToggleRequested -= HandlePauseToggleRequested;
                dashboardView.OnCameraPresetRequested -= HandleCameraPresetRequested;
                dashboardView.OnMuteToggleRequested -= HandleMuteToggleRequested;
                dashboardView.OnVisualOptionsChanged -= HandleVisualOptionsChanged;
                dashboardView.OnExportSelectedCsvRequested -= HandleExportSelectedCsvRequested;
                dashboardView.OnExportAllHistoryCsvRequested -= HandleExportAllHistoryCsvRequested;
            }

            if (buildingRig != null)
            {
                buildingRig.OnAnyColumnJointBroken -= HandleColumnJointBroken;
                buildingRig.OnTowersRebuilt -= HandleTowersRebuilt;
            }

            if (cameraRig != null)
            {
                cameraRig.OnPresetChangedByHotkey -= HandleCameraHotkeyChanged;
            }
        }

        private void EnterInitializingState()
        {
            if (isPaused)
            {
                isPaused = false;
                ApplyTimeScaleSettings();
            }

            currentState = SimulationState.Initializing;
            stateTimer = 0f;
            runElapsedTime = 0f;
            collapseDetected = false;
            postCollapseTimer = 0f;
            recordSampleTimer = 0f;
            dftSampleTimer = 0f;
            currentDominantFreqHz = 0f;

            currentResults.Reset();
            activeRunSamples.Clear();
            ClearDftBuffers();

            if (buildingRig != null)
            {
                buildingRig.ResetRig(currentParameters);
            }

            RebindTowerVisualTargets();

            if (stressVisualizer != null)
            {
                stressVisualizer.ResetVisuals();
            }

            if (fractureVfxController != null)
            {
                fractureVfxController.ClearAllVfx();
            }

            if (safetyBeaconVisual != null)
            {
                safetyBeaconVisual.SetBeaconState(running: false, fractureAlarm: false);
            }

            if (dashboardView != null)
            {
                dashboardView.ClearLiveInstruments(currentParameters.floorCount);
            }

            UpdateViewStateBadge();
        }

        private void TickInitializing()
        {
            if (stateTimer < armDelaySeconds)
            {
                return;
            }

            bool settled = buildingRig.AreAllBodiesSettled(
                settledLinearVelocityThreshold,
                settledAngularVelocityThreshold);

            if (settled || stateTimer >= maxInitializingWaitSeconds)
            {
                EnterReadyState();
            }
        }

        private void EnterReadyState()
        {
            currentState = SimulationState.Ready;
            stateTimer = 0f;

            if (buildingRig != null)
            {
                buildingRig.ArmJoints(currentParameters.structuralBreakForce);
                buildingRig.ApplyRuntimeParameters(currentParameters);
            }

            if (seismicAudio != null)
            {
                seismicAudio.PlayStateBeep(isFinished: false);
            }

            UpdateViewStateBadge();
        }

        private void EnterRunningState()
        {
            currentState = SimulationState.Running;
            stateTimer = 0f;
            runElapsedTime = 0f;
            collapseDetected = false;
            postCollapseTimer = 0f;
            recordSampleTimer = 0f;
            dftSampleTimer = 0f;
            currentDominantFreqHz = 0f;

            currentResults.Reset();
            activeRunSamples.Clear();
            ClearDftBuffers();

            if (dashboardView != null)
            {
                dashboardView.ClearLiveInstruments(currentParameters.floorCount);
            }

            if (fractureVfxController != null)
            {
                fractureVfxController.ClearAllVfx();
            }

            if (buildingRig != null)
            {
                buildingRig.ArmJoints(currentParameters.structuralBreakForce);
                buildingRig.StartEarthquake(currentParameters);
            }

            if (safetyBeaconVisual != null)
            {
                safetyBeaconVisual.SetBeaconState(running: true, fractureAlarm: false);
            }

            UpdateViewStateBadge();
        }

        private void TickRunning()
        {
            float dt = Time.deltaTime;
            runElapsedTime += dt;

            SampleLiveStructuralMetrics();
            TickSpectralAndOscilloscopeSampling(dt);

            if (!collapseDetected)
            {
                currentResults.survivalTime = Mathf.Min(runElapsedTime, currentParameters.simulationDuration);

                if (buildingRig.IsSimulationTotalCollapse())
                {
                    collapseDetected = true;
                    currentResults.survivalTime = runElapsedTime;
                    postCollapseTimer = 0f;
                }
            }
            else
            {
                postCollapseTimer += dt;
                if (postCollapseTimer >= postCollapseGraceSeconds)
                {
                    EnterSettlingState();
                    return;
                }
            }

            currentResults.finalStructuralState = EvaluateStructuralState(currentResults);

            if (runElapsedTime >= currentParameters.simulationDuration)
            {
                EnterSettlingState();
            }
        }

        private void EnterSettlingState()
        {
            currentState = SimulationState.Settling;
            stateTimer = 0f;

            if (buildingRig != null)
            {
                buildingRig.BeginSettling(Mathf.Min(0.75f, settlingDurationSeconds * 0.6f));
            }

            UpdateViewStateBadge();
        }

        private void TickSettling()
        {
            float dt = Time.deltaTime;
            SampleLiveStructuralMetrics();
            TickSpectralAndOscilloscopeSampling(dt);

            if (!collapseDetected && buildingRig.IsSimulationTotalCollapse())
            {
                collapseDetected = true;
                currentResults.survivalTime = Mathf.Min(runElapsedTime, currentParameters.simulationDuration);
            }

            currentResults.finalStructuralState = EvaluateStructuralState(currentResults);

            if (stateTimer >= settlingDurationSeconds)
            {
                EnterFinishedState();
            }
        }

        private void EnterFinishedState()
        {
            currentState = SimulationState.Finished;
            stateTimer = 0f;

            SampleLiveStructuralMetrics();
            currentResults.finalStructuralState = EvaluateStructuralState(currentResults);

            if (!collapseDetected)
            {
                currentResults.survivalTime = Mathf.Clamp(runElapsedTime, 0f, currentParameters.simulationDuration);
            }

            if (safetyBeaconVisual != null)
            {
                safetyBeaconVisual.SetBeaconState(running: false, fractureAlarm: currentResults.fracturedJointsCount > 0);
            }

            if (seismicAudio != null)
            {
                seismicAudio.PlayStateBeep(isFinished: true);
            }

            UpdateViewStateBadge();
            PushFullTelemetryFrame();

            var record = new SimulationRecord(currentParameters, currentResults, activeRunSamples, currentParameters.experimentLabel);
            PersistFinishedRecordAsync(record);
        }

        private void SampleLiveStructuralMetrics()
        {
            if (buildingRig == null)
            {
                return;
            }

            float roofDisp = buildingRig.GetProtectedRoofAbsDispX();
            if (roofDisp > currentResults.maxRoofDisplacement)
            {
                currentResults.maxRoofDisplacement = roofDisp;
            }

            float pgaG = buildingRig.GetMaxPgaG();
            if (pgaG > currentResults.maxPgaG)
            {
                currentResults.maxPgaG = pgaG;
            }

            float maxDrift = buildingRig.FillProtectedInterStoryDrifts(floorDriftBuffer);
            if (maxDrift > currentResults.maxInterStoryDriftPct)
            {
                currentResults.maxInterStoryDriftPct = maxDrift;
            }

            int collapsed = buildingRig.GetProtectedCollapsedFloorsCount();
            if (collapsed > currentResults.collapsedFloorsCount)
            {
                currentResults.collapsedFloorsCount = collapsed;
            }

            if (buildingRig.TmdUnit != null)
            {
                currentResults.tmdEnergyDissipatedJ = buildingRig.TmdUnit.EnergyDissipatedJ;
                currentResults.actuatorEnergyJ = buildingRig.TmdUnit.ActuatorEnergyJ;
            }

            if (currentParameters.twinTowerMode)
            {
                float ctrlDisp = buildingRig.GetControlRoofAbsDispX();
                if (ctrlDisp > currentResults.controlMaxRoofDisplacement)
                {
                    currentResults.controlMaxRoofDisplacement = ctrlDisp;
                }

                int ctrlCollapsed = buildingRig.GetControlCollapsedFloorsCount();
                if (ctrlCollapsed > currentResults.controlCollapsedFloorsCount)
                {
                    currentResults.controlCollapsedFloorsCount = ctrlCollapsed;
                }

                if (currentResults.controlMaxRoofDisplacement > 0.005f)
                {
                    float reduction = (1f - currentResults.maxRoofDisplacement / currentResults.controlMaxRoofDisplacement) * 100f;
                    currentResults.peakReductionPercent = Mathf.Clamp(reduction, -200f, 99.9f);
                }
            }

            currentResults.dominantFrequencyHz = currentDominantFreqHz;
        }

        private void TickSpectralAndOscilloscopeSampling(float dt)
        {
            // 1. 25 Hz DFT sliding window sampling
            dftSampleTimer += dt;
            if (dftSampleTimer >= DftSampleInterval)
            {
                dftSampleTimer -= DftSampleInterval;
                float signedRoof = buildingRig.GetProtectedRoofSignedDispX();
                dftRingBuffer[dftWriteIndex] = signedRoof;
                dftWriteIndex = (dftWriteIndex + 1) % DftBufferSize;
                ComputeSlidingDft();
            }

            // 2. 10 Hz Live Oscilloscope & Historical TelemetrySample recorder
            recordSampleTimer += dt;
            if (recordSampleTimer >= RecordSampleInterval)
            {
                recordSampleTimer -= RecordSampleInterval;

                float tableX = buildingRig.GetCurrentTableDispX();
                float roofX = buildingRig.GetProtectedRoofSignedDispX();
                float tmdX = buildingRig.GetTmdRelativeStrokeX();
                float ctrlX = buildingRig.GetControlRoofSignedDispX();
                float pgaG = buildingRig.GetCurrentPgaG();
                float maxStress = buildingRig.FillProtectedColumnStressMatrix(protectedStressMatrix, protectedBrokenMatrix);

                if (dashboardView != null)
                {
                    dashboardView.PushLiveWaveformSample(tableX, roofX, tmdX, ctrlX, currentParameters.twinTowerMode);
                }

                activeRunSamples.Add(new TelemetrySample
                {
                    time = runElapsedTime + (currentState == SimulationState.Settling ? stateTimer : 0f),
                    tableDispX = tableX,
                    tableAccelG = pgaG,
                    roofDispX = roofX,
                    controlRoofDispX = ctrlX,
                    tmdDispX = tmdX,
                    maxStressRatio = maxStress
                });
            }
        }

        private void ComputeSlidingDft()
        {
            float mean = 0f;
            float sumSq = 0f;
            for (int i = 0; i < DftBufferSize; i++)
            {
                float v = dftRingBuffer[i];
                mean += v;
                sumSq += v * v;
            }
            mean /= DftBufferSize;

            float rms = Mathf.Sqrt(sumSq / DftBufferSize);
            if (rms < 0.004f)
            {
                Array.Clear(spectrumBins, 0, spectrumBins.Length);
                currentDominantFreqHz = 0f;
                return;
            }

            float fs = 1f / DftSampleInterval;
            float bestMag = 0f;
            float bestFreq = 0f;

            for (int b = 0; b < SpectrumBinCount; b++)
            {
                float freq = Mathf.Lerp(SpectrumMinHz, SpectrumMaxHz, b / (float)(SpectrumBinCount - 1));
                float omega = 2f * Mathf.PI * freq / fs;
                float re = 0f;
                float im = 0f;

                for (int k = 0; k < DftBufferSize; k++)
                {
                    int ringIdx = (dftWriteIndex + k) % DftBufferSize;
                    float sample = (dftRingBuffer[ringIdx] - mean) * dftHannWindow[k];
                    re += sample * Mathf.Cos(omega * k);
                    im -= sample * Mathf.Sin(omega * k);
                }

                float mag = Mathf.Sqrt(re * re + im * im) / DftBufferSize;
                spectrumBins[b] = mag;
                if (mag > bestMag)
                {
                    bestMag = mag;
                    bestFreq = freq;
                }
            }

            currentDominantFreqHz = bestFreq;
        }

        private void ClearDftBuffers()
        {
            Array.Clear(dftRingBuffer, 0, dftRingBuffer.Length);
            Array.Clear(spectrumBins, 0, spectrumBins.Length);
            dftWriteIndex = 0;
        }

        private string EvaluateStructuralState(SeismicResults results)
        {
            int floors = buildingRig != null ? Mathf.Max(1, buildingRig.FloorCount) : currentParameters.floorCount;
            int collapseMajority = Mathf.CeilToInt(floors * 0.5f);

            if (results.collapsedFloorsCount >= collapseMajority || results.fracturedJointsCount >= floors * 2)
            {
                return SeismicResults.StateCollapsed;
            }

            if (results.fracturedJointsCount > 0 ||
                results.collapsedFloorsCount > 0 ||
                results.maxRoofDisplacement > safeDisplacementThresholdMeters)
            {
                return SeismicResults.StateDamaged;
            }

            return SeismicResults.StateStable;
        }

        private void UpdateAudioAndVisualStress()
        {
            if (buildingRig == null)
            {
                return;
            }

            int floorCount = buildingRig.FloorCount;
            float maxStress = buildingRig.FillProtectedColumnStressMatrix(protectedStressMatrix, protectedBrokenMatrix);

            if (stressVisualizer != null)
            {
                stressVisualizer.UpdateTowerStress(false, protectedStressMatrix, protectedBrokenMatrix, floorCount);

                if (currentParameters.twinTowerMode)
                {
                    float ctrlMax = buildingRig.FillControlColumnStressMatrix(controlStressMatrix, controlBrokenMatrix);
                    if (ctrlMax > maxStress)
                    {
                        maxStress = ctrlMax;
                    }

                    stressVisualizer.UpdateTowerStress(true, controlStressMatrix, controlBrokenMatrix, floorCount);
                }
            }

            if (seismicAudio != null)
            {
                bool active = currentState == SimulationState.Running || currentState == SimulationState.Settling;
                seismicAudio.UpdateContinuousAudio(buildingRig.GetTableSpeed(), maxStress, active);
            }

            if (fractureVfxController != null && buildingRig.ProtectedTower != null)
            {
                BuildingFloorNode roof = buildingRig.ProtectedTower.RoofFloor;
                Vector3 roofPos = roof != null ? roof.transform.position : Vector3.zero;
                Vector3 roofForce = buildingRig.ProtectedTower.GetRoofInertialForceProxy();

                TunedMassDamperUnit tmd = buildingRig.TmdUnit;
                Vector3 tmdPos = tmd != null && tmd.ActiveMassTransform != null ? tmd.ActiveMassTransform.position : roofPos;
                Vector3 tmdForce = tmd != null ? tmd.CurrentReactiveForceWorld : Vector3.zero;

                fractureVfxController.UpdateForceVectors(roofPos, roofForce, tmdPos, tmdForce);
            }

            if (cameraRig != null && buildingRig.ProtectedTower != null && buildingRig.ProtectedTower.RoofFloor != null)
            {
                cameraRig.SetRoofFocusY(buildingRig.ProtectedTower.RoofFloor.transform.position.y);
            }
        }

        private void PushFullTelemetryFrame()
        {
            if (dashboardView == null || buildingRig == null)
            {
                return;
            }

            int floorCount = buildingRig.FloorCount;
            float maxDrift = buildingRig.FillProtectedInterStoryDrifts(floorDriftBuffer);
            if (currentState == SimulationState.Running && maxDrift > currentResults.maxInterStoryDriftPct)
            {
                currentResults.maxInterStoryDriftPct = maxDrift;
            }

            float maxStress = buildingRig.FillProtectedColumnStressMatrix(protectedStressMatrix, protectedBrokenMatrix);

            SeismicParameters.ComputeDenHartogOptimal(
                currentParameters.floorCount,
                currentParameters.crossBracingEnabled,
                currentParameters.baseIsolationEnabled,
                currentParameters.tmdMass,
                out float natFreqHz,
                out _,
                out _,
                out _);

            TunedMassDamperUnit tmd = buildingRig.TmdUnit;

            telemetryFrame.results = currentResults;
            telemetryFrame.elapsedTime = Mathf.Min(runElapsedTime, currentParameters.simulationDuration);
            telemetryFrame.totalDuration = currentParameters.simulationDuration;
            telemetryFrame.liveTableDispX = buildingRig.GetCurrentTableDispX();
            telemetryFrame.livePgaG = buildingRig.GetCurrentPgaG();
            telemetryFrame.liveRoofDispX = currentState == SimulationState.Initializing ? 0f : buildingRig.GetProtectedRoofAbsDispX();
            telemetryFrame.liveControlRoofDispX = currentState == SimulationState.Initializing ? 0f : buildingRig.GetControlRoofAbsDispX();
            telemetryFrame.liveTmdDispX = tmd != null ? tmd.CurrentRelativeStrokeX : 0f;

            telemetryFrame.towerKineticEnergyJ = buildingRig.GetProtectedKineticEnergyJ();
            telemetryFrame.tmdEnergyDissipatedJ = tmd != null ? tmd.EnergyDissipatedJ : 0f;
            telemetryFrame.actuatorForceN = tmd != null ? tmd.CurrentActuatorForceN : 0f;
            telemetryFrame.actuatorEnergyJ = tmd != null ? tmd.ActuatorEnergyJ : 0f;
            telemetryFrame.maxStressPercent = Mathf.Clamp(maxStress * 100f, 0f, 100f);

            telemetryFrame.phaseDifferenceDeg = tmd != null ? tmd.PhaseDifferenceDeg : 0f;
            telemetryFrame.isTmdOptimal = tmd != null && tmd.IsOptimalTuning;
            telemetryFrame.towerNaturalFreqHz = natFreqHz;
            telemetryFrame.tmdFreqHz = tmd != null ? tmd.NaturalFrequencyHz : 0f;

            telemetryFrame.isTwinMode = currentParameters.twinTowerMode;
            telemetryFrame.floorCount = floorCount;
            telemetryFrame.floorDriftPercent = floorDriftBuffer;
            telemetryFrame.columnStressMatrix = protectedStressMatrix;
            telemetryFrame.columnBrokenMatrix = protectedBrokenMatrix;
            telemetryFrame.spectrumBins = spectrumBins;
            telemetryFrame.spectrumMinHz = SpectrumMinHz;
            telemetryFrame.spectrumMaxHz = SpectrumMaxHz;
            telemetryFrame.dominantFrequencyHz = currentDominantFreqHz;

            dashboardView.UpdateTelemetry(telemetryFrame);
        }

        private void RebindTowerVisualTargets()
        {
            if (buildingRig == null)
            {
                return;
            }

            if (stressVisualizer != null)
            {
                if (buildingRig.ProtectedTower != null)
                {
                    stressVisualizer.BindTowerVisuals(false, ExtractFloorVisualData(buildingRig.ProtectedTower));
                }

                if (buildingRig.ControlTower != null && buildingRig.ControlTower.gameObject.activeSelf)
                {
                    stressVisualizer.BindTowerVisuals(true, ExtractFloorVisualData(buildingRig.ControlTower));
                }
            }

            if (fractureVfxController != null)
            {
                Transform protRoof = buildingRig.ProtectedTower != null && buildingRig.ProtectedTower.RoofFloor != null
                    ? buildingRig.ProtectedTower.RoofFloor.transform
                    : null;
                Transform ctrlRoof = currentParameters.twinTowerMode && buildingRig.ControlTower != null && buildingRig.ControlTower.RoofFloor != null
                    ? buildingRig.ControlTower.RoofFloor.transform
                    : null;
                Transform tmdMass = buildingRig.TmdUnit != null ? buildingRig.TmdUnit.ActiveMassTransform : null;

                fractureVfxController.RebindTrailTargets(protRoof, ctrlRoof, tmdMass);
            }
        }

        private static StructuralStressVisualizer.FloorVisualData[] ExtractFloorVisualData(BuildingTower tower)
        {
            BuildingFloorNode[] nodes = tower.Floors;
            if (nodes == null)
            {
                return Array.Empty<StructuralStressVisualizer.FloorVisualData>();
            }

            var data = new StructuralStressVisualizer.FloorVisualData[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                BuildingFloorNode node = nodes[i];
                if (node == null)
                {
                    continue;
                }

                var colRends = new Renderer[node.ColumnCount];
                for (int c = 0; c < node.ColumnCount; c++)
                {
                    colRends[c] = node.Columns[c] != null ? node.Columns[c].ColumnRenderer : null;
                }

                data[i] = new StructuralStressVisualizer.FloorVisualData
                {
                    slabRenderer = node.SlabRenderer,
                    columnRenderers = colRends
                };
            }

            return data;
        }

        private void UpdateViewStateBadge()
        {
            if (dashboardView == null)
            {
                return;
            }

            switch (currentState)
            {
                case SimulationState.Initializing:
                    dashboardView.SetSimulationStateDisplay(
                        "INICIALIZANDO (ESTABILIZANDO)",
                        new Color(0.24f, 0.34f, 0.52f, 0.95f),
                        canStart: false,
                        canReset: false,
                        allowStructuralChanges: false);
                    break;

                case SimulationState.Ready:
                    dashboardView.SetSimulationStateDisplay(
                        "LISTO (UNIONES ARMADAS)",
                        new Color(0.06f, 0.45f, 0.56f, 0.95f),
                        canStart: true,
                        canReset: true,
                        allowStructuralChanges: true);
                    break;

                case SimulationState.Running:
                    dashboardView.SetSimulationStateDisplay(
                        "SISMO EN CURSO",
                        new Color(0.76f, 0.24f, 0.16f, 0.95f),
                        canStart: false,
                        canReset: true,
                        allowStructuralChanges: false);
                    break;

                case SimulationState.Settling:
                    dashboardView.SetSimulationStateDisplay(
                        "ASENTANDO ESTRUCTURA...",
                        new Color(0.68f, 0.48f, 0.10f, 0.95f),
                        canStart: false,
                        canReset: true,
                        allowStructuralChanges: false);
                    break;

                case SimulationState.Finished:
                    dashboardView.SetSimulationStateDisplay(
                        "FINALIZADO (JSON GUARDADO)",
                        new Color(0.11f, 0.48f, 0.34f, 0.95f),
                        canStart: false,
                        canReset: true,
                        allowStructuralChanges: true);
                    break;
            }
        }

        private void HandleParametersChanged(SeismicParameters updatedParameters)
        {
            if (updatedParameters == null)
            {
                return;
            }

            bool needsRigRebuild =
                updatedParameters.floorCount != currentParameters.floorCount ||
                updatedParameters.twinTowerMode != currentParameters.twinTowerMode;

            currentParameters = updatedParameters.Clone();
            currentParameters.Clamp();

            if (needsRigRebuild && (currentState == SimulationState.Ready || currentState == SimulationState.Finished))
            {
                EnterInitializingState();
                return;
            }

            if (buildingRig != null && (currentState == SimulationState.Ready || currentState == SimulationState.Running))
            {
                buildingRig.ApplyRuntimeParameters(currentParameters);
                RebindTowerVisualTargets();
            }
        }

        private void HandleAutoTuneRequested()
        {
            SeismicParameters.ApplyDenHartogTuning(currentParameters);
            if (dashboardView != null)
            {
                dashboardView.SetParameters(currentParameters);
                dashboardView.ShowToast($"Den Hartog aplicado: k = {currentParameters.tmdStiffness:F1} N/m, c = {currentParameters.tmdDamping:F1} Ns/m");
            }

            if (buildingRig != null && (currentState == SimulationState.Ready || currentState == SimulationState.Running))
            {
                buildingRig.ApplyRuntimeParameters(currentParameters);
            }
        }

        private void HandleExamPresetSelected(int presetIndex)
        {
            SeismicParameters p = SeismicParameters.CreateDefault();
            int recommendedCam = 0;

            switch (presetIndex)
            {
                case 0: // 1. Resonancia Crítica (Sin TMD)
                    p.experimentLabel = "1. Resonancia Crítica (Sin TMD)";
                    p.waveType = SeismicWaveType.Sinusoidal;
                    p.amplitude = 0.25f;
                    p.frequencyHz = 1.50f;
                    p.transverseZRatio = 0f;
                    p.structuralBreakForce = 950f;
                    p.floorCount = 6;
                    p.crossBracingEnabled = false;
                    p.baseIsolationEnabled = false;
                    p.twinTowerMode = false;
                    p.damperMode = DamperMode.None;
                    recommendedCam = 0;
                    break;

                case 1: // 2. Rescate Den Hartog (Con TMD)
                    p.experimentLabel = "2. Rescate Den Hartog (Con TMD)";
                    p.waveType = SeismicWaveType.Sinusoidal;
                    p.amplitude = 0.25f;
                    p.frequencyHz = 1.50f;
                    p.transverseZRatio = 0f;
                    p.structuralBreakForce = 950f;
                    p.floorCount = 6;
                    p.crossBracingEnabled = false;
                    p.baseIsolationEnabled = false;
                    p.twinTowerMode = false;
                    p.damperMode = DamperMode.SlidingTMD;
                    p.tmdMass = 6.0f;
                    SeismicParameters.ApplyDenHartogTuning(p);
                    recommendedCam = 0;
                    break;

                case 2: // 3. Duelo Torres Gemelas
                    p.experimentLabel = "3. Duelo Torres Gemelas";
                    p.waveType = SeismicWaveType.Sinusoidal;
                    p.amplitude = 0.25f;
                    p.frequencyHz = 1.50f;
                    p.transverseZRatio = 0f;
                    p.structuralBreakForce = 950f;
                    p.floorCount = 6;
                    p.crossBracingEnabled = false;
                    p.baseIsolationEnabled = false;
                    p.twinTowerMode = true;
                    p.damperMode = DamperMode.SlidingTMD;
                    p.tmdMass = 6.0f;
                    SeismicParameters.ApplyDenHartogTuning(p);
                    recommendedCam = 4;
                    break;

                case 3: // 4. Terremoto El Centro + ATMD PID
                    p.experimentLabel = "4. El Centro + ATMD PID";
                    p.waveType = SeismicWaveType.SyntheticElCentro;
                    p.amplitude = 0.35f;
                    p.frequencyHz = 1.50f;
                    p.transverseZRatio = 0.30f;
                    p.structuralBreakForce = 950f;
                    p.floorCount = 6;
                    p.crossBracingEnabled = false;
                    p.baseIsolationEnabled = false;
                    p.twinTowerMode = false;
                    p.damperMode = DamperMode.ActiveTMD_PID;
                    p.tmdMass = 6.0f;
                    SeismicParameters.ApplyDenHartogTuning(p);
                    recommendedCam = 0;
                    break;
            }

            p.Clamp();
            currentParameters = p;

            if (dashboardView != null)
            {
                dashboardView.SetParameters(currentParameters);
                dashboardView.ShowToast($"Preset cargado: {currentParameters.experimentLabel}");
            }

            HandleCameraPresetRequested(recommendedCam);
            EnterInitializingState();
        }

        private void HandleTimeScaleSelected(float scale)
        {
            isPaused = false;
            activeTimeScale = Mathf.Clamp(scale, 0.1f, 1.0f);
            ApplyTimeScaleSettings();
        }

        private void HandlePauseToggleRequested()
        {
            isPaused = !isPaused;
            ApplyTimeScaleSettings();
        }

        private void ApplyTimeScaleSettings()
        {
            if (isPaused)
            {
                Time.timeScale = 0f;
                Time.fixedDeltaTime = defaultFixedDeltaTime;
            }
            else
            {
                Time.timeScale = activeTimeScale;
                Time.fixedDeltaTime = defaultFixedDeltaTime * activeTimeScale;
            }

            if (dashboardView != null)
            {
                dashboardView.SetTimeScaleDisplay(activeTimeScale, isPaused);
            }
        }

        private void HandleCameraPresetRequested(int presetIndex)
        {
            if (cameraRig != null)
            {
                cameraRig.ApplyPreset(presetIndex);
            }

            if (dashboardView != null)
            {
                dashboardView.SetCameraPresetHighlight(presetIndex);
            }
        }

        private void HandleCameraHotkeyChanged(int presetIndex)
        {
            if (dashboardView != null)
            {
                dashboardView.SetCameraPresetHighlight(presetIndex);
            }
        }

        private void HandleMuteToggleRequested()
        {
            if (seismicAudio == null)
            {
                return;
            }

            bool nextMuted = !seismicAudio.IsMuted;
            seismicAudio.SetMuted(nextMuted);
            if (dashboardView != null)
            {
                dashboardView.SetMuteDisplay(nextMuted);
            }
        }

        private void HandleVisualOptionsChanged(bool trails, bool vectors, bool microShake)
        {
            if (fractureVfxController != null)
            {
                fractureVfxController.SetTrailsEnabled(trails);
                fractureVfxController.SetVectorsEnabled(vectors);
            }

            if (cameraRig != null)
            {
                cameraRig.SetMicroShakeEnabled(microShake);
            }
        }

        private void HandleStartRequested()
        {
            if (currentState != SimulationState.Ready)
            {
                return;
            }

            EnterRunningState();
        }

        private void HandleResetRequested()
        {
            isPaused = false;
            activeTimeScale = 1.0f;
            ApplyTimeScaleSettings();
            EnterInitializingState();
        }

        private void HandleTowersRebuilt()
        {
            RebindTowerVisualTargets();
        }

        private void HandleColumnJointBroken(bool isControlTower, int floorIndex, int columnIndex, Vector3 worldPos, float breakForce)
        {
            if (currentState != SimulationState.Running && currentState != SimulationState.Settling)
            {
                return;
            }

            if (isControlTower)
            {
                currentResults.controlFracturedJointsCount++;
            }
            else
            {
                currentResults.fracturedJointsCount++;
                currentResults.finalStructuralState = EvaluateStructuralState(currentResults);
            }

            if (fractureVfxController != null)
            {
                fractureVfxController.EmitFractureBurst(worldPos);
            }

            if (seismicAudio != null)
            {
                seismicAudio.PlayFractureSnap();
            }

            if (cameraRig != null)
            {
                cameraRig.TriggerMicroShake(0.14f);
            }

            if (safetyBeaconVisual != null)
            {
                safetyBeaconVisual.SetBeaconState(running: true, fractureAlarm: true);
            }

            string towerTag = isControlTower ? "Testigo A" : "Protegida";
            Debug.Log($"[SeismicSimulationController] Fractura ({towerTag}) Piso {floorIndex + 1} Columna {columnIndex + 1} (breakForce: {breakForce:F1} N).");
        }

        private async void HandleHistoryRequested()
        {
            if (repository == null || dashboardView == null)
            {
                return;
            }

            try
            {
                List<SimulationRecord> history = await repository.LoadHistoryAsync();
                if (!isDestroyed && dashboardView != null)
                {
                    dashboardView.ShowHistory(history, repository.StoragePath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SeismicSimulationController] Error al cargar historial: {ex.Message}");
            }
        }

        private async void HandleExportSelectedCsvRequested(SimulationRecord record)
        {
            if (record == null)
            {
                if (dashboardView != null) dashboardView.ShowToast("Seleccione primero un ensayo del historial para exportar.");
                return;
            }

            try
            {
                string path = await SimulationCsvExporter.ExportRecordToCsvAsync(record);
                if (!isDestroyed && dashboardView != null && !string.IsNullOrEmpty(path))
                {
                    dashboardView.ShowToast($"CSV exportado: {path}", 5.0f);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SeismicSimulationController] Error al exportar registro CSV: {ex.Message}");
            }
        }

        private async void HandleExportAllHistoryCsvRequested()
        {
            if (repository == null)
            {
                return;
            }

            try
            {
                List<SimulationRecord> history = await repository.LoadHistoryAsync();
                string path = await SimulationCsvExporter.ExportHistoryToCsvAsync(history);
                if (!isDestroyed && dashboardView != null && !string.IsNullOrEmpty(path))
                {
                    dashboardView.ShowToast($"Historial CSV exportado ({history.Count} corridas): {path}", 5.0f);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SeismicSimulationController] Error al exportar historial CSV: {ex.Message}");
            }
        }

        private async void PersistFinishedRecordAsync(SimulationRecord record)
        {
            if (repository == null || record == null)
            {
                return;
            }

            try
            {
                await repository.AddToHistoryAsync(record);

                if (!isDestroyed && dashboardView != null && dashboardView.IsHistoryVisible)
                {
                    List<SimulationRecord> updatedHistory = await repository.LoadHistoryAsync();
                    if (!isDestroyed && dashboardView != null)
                    {
                        dashboardView.RefreshHistoryIfVisible(updatedHistory, repository.StoragePath);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SeismicSimulationController] Error al persistir registro: {ex.Message}");
            }
        }
    }
}
