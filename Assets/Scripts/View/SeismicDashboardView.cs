using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using SeismicSimulator.Model;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Vista principal del Laboratorio de Ingeniería Sísmica (uGUI Dark Theme).
    /// Estrictamente desacoplada de Simulation, Persistence y Controller:
    /// emite únicamente eventos C# y consume DTOs puros de Model.
    /// </summary>
    public class SeismicDashboardView : MonoBehaviour
    {
        private static readonly Color TabActiveColor = new Color(0.06f, 0.45f, 0.56f, 1f);
        private static readonly Color TabInactiveColor = new Color(0.11f, 0.16f, 0.27f, 0.95f);
        private static readonly Color PillActiveColor = new Color(0.08f, 0.56f, 0.68f, 1f);
        private static readonly Color PillInactiveColor = new Color(0.13f, 0.18f, 0.29f, 0.95f);
        private static readonly Color CyanAccent = new Color(0.13f, 0.83f, 0.93f, 1f);
        private static readonly Color MutedTextColor = new Color(0.70f, 0.78f, 0.88f, 1f);

        [Header("Paneles Colapsables")]
        [SerializeField] private Button collapseLeftPanelBtn;
        [SerializeField] private Text collapseLeftPanelText;
        [SerializeField] private GameObject leftPanelBodyRoot;
        [SerializeField] private Button collapseRightPanelBtn;
        [SerializeField] private Text collapseRightPanelText;
        [SerializeField] private GameObject rightPanelBodyRoot;

        [Header("Pestañas Panel Izquierdo")]
        [SerializeField] private Button tabSeismicBtn;
        [SerializeField] private Button tabStructureBtn;
        [SerializeField] private Button tabDamperBtn;
        [SerializeField] private GameObject tabSeismicContent;
        [SerializeField] private GameObject tabStructureContent;
        [SerializeField] private GameObject tabDamperContent;
        [SerializeField] private Image tabSeismicBg;
        [SerializeField] private Image tabStructureBg;
        [SerializeField] private Image tabDamperBg;

        [Header("Pestaña 1 — Excitación Sísmica")]
        [SerializeField] private Button[] waveTypeButtons;
        [SerializeField] private Image[] waveTypeButtonBgs;
        [SerializeField] private Slider amplitudeSlider;
        [SerializeField] private Text amplitudeValueText;
        [SerializeField] private Slider frequencySlider;
        [SerializeField] private Text frequencyValueText;
        [SerializeField] private Slider transverseZSlider;
        [SerializeField] private Text transverseZValueText;

        [Header("Pestaña 2 — Estructura y Modo Gemelas")]
        [SerializeField] private Slider floorCountSlider;
        [SerializeField] private Text floorCountValueText;
        [SerializeField] private Slider breakForceSlider;
        [SerializeField] private Text breakForceValueText;
        [SerializeField] private Toggle crossBracingToggle;
        [SerializeField] private Text crossBracingStatusText;
        [SerializeField] private Toggle baseIsolationToggle;
        [SerializeField] private Text baseIsolationStatusText;
        [SerializeField] private Toggle twinTowerToggle;
        [SerializeField] private Text twinTowerStatusText;

        [Header("Pestaña 3 — Control TMD y Sintonización")]
        [SerializeField] private Button[] damperModeButtons;
        [SerializeField] private Image[] damperModeButtonBgs;
        [SerializeField] private Slider tmdMassSlider;
        [SerializeField] private Text tmdMassValueText;
        [SerializeField] private Slider tmdStiffnessSlider;
        [SerializeField] private Text tmdStiffnessValueText;
        [SerializeField] private Slider tmdDampingSlider;
        [SerializeField] private Text tmdDampingValueText;
        [SerializeField] private Button autoTuneButton;
        [SerializeField] private Text tuningHealthText;
        [SerializeField] private Image tuningHealthBadge;
        [SerializeField] private Text phaseDifferenceText;

        [Header("Opciones Visuales 3D y Botones de Acción")]
        [SerializeField] private Toggle trailsToggle;
        [SerializeField] private Toggle vectorsToggle;
        [SerializeField] private Toggle microShakeToggle;
        [SerializeField] private Button startButton;
        [SerializeField] private Button resetButton;
        [SerializeField] private Button historyButton;

        [Header("Barra Superior — Presets, Slow Motion y Audio")]
        [SerializeField] private Button[] examPresetButtons;
        [SerializeField] private Button[] timeScaleButtons;
        [SerializeField] private Image[] timeScaleButtonBgs;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Text pauseButtonText;
        [SerializeField] private Image pauseButtonBg;
        [SerializeField] private Button muteButton;
        [SerializeField] private Text muteButtonText;
        [SerializeField] private Image muteButtonBg;

        [Header("Barra Inferior — Presets de Cámara")]
        [SerializeField] private Button[] cameraPresetButtons;
        [SerializeField] private Image[] cameraPresetButtonBgs;

        [Header("Panel Derecho — Estado y Telemetría")]
        [SerializeField] private Text fsmStateText;
        [SerializeField] private Image fsmStateBadgeImage;
        [SerializeField] private Text structuralStateText;
        [SerializeField] private Image structuralStateCardImage;
        [SerializeField] private GameObject twinComparisonRow;
        [SerializeField] private Text twinComparisonText;
        [SerializeField] private Text elapsedTimeText;
        [SerializeField] private Text pgaValueText;
        [SerializeField] private Text maxDisplacementText;
        [SerializeField] private Text maxDriftText;
        [SerializeField] private Text fracturedJointsText;
        [SerializeField] private Text survivalTimeText;

        [Header("Panel Derecho — Pestañas de Instrumentación")]
        [SerializeField] private Button tabInstrumentsBtn;
        [SerializeField] private Button tabEnergyMatrixBtn;
        [SerializeField] private Image tabInstrumentsBg;
        [SerializeField] private Image tabEnergyMatrixBg;
        [SerializeField] private GameObject tabInstrumentsContent;
        [SerializeField] private GameObject tabEnergyMatrixContent;

        [Header("Instrumentos Científicos Vectoriales")]
        [SerializeField] private ProceduralWaveformGraph liveWaveformGraph;
        [SerializeField] private Text oscilloscopeScaleText;
        [SerializeField] private ProceduralDriftChart liveDriftChart;
        [SerializeField] private ProceduralSpectrumGraph liveSpectrumGraph;
        [SerializeField] private Text dominantFreqText;

        [Header("Balance Energético y Matriz de Integridad")]
        [SerializeField] private Text kineticEnergyText;
        [SerializeField] private Text tmdEnergyText;
        [SerializeField] private Text actuatorMetricsText;
        [SerializeField] private Text maxStressText;
        [SerializeField] private GameObject[] matrixFloorRows;
        [SerializeField] private Image[] matrixColumnCells;

        [Header("Notificaciones Toast")]
        [SerializeField] private GameObject toastRoot;
        [SerializeField] private Text toastText;

        [Header("Modal Historial, Comparador A/B y CSV")]
        [SerializeField] private GameObject historyModalRoot;
        [SerializeField] private Transform historyContentContainer;
        [SerializeField] private Button closeHistoryButton;
        [SerializeField] private Button exportAllHistoryCsvButton;
        [SerializeField] private Button exportSelectedCsvButton;
        [SerializeField] private Text historyFooterText;
        [SerializeField] private Text selectedRecordDetailText;
        [SerializeField] private ProceduralWaveformGraph historyPreviewGraph;
        [SerializeField] private Text abComparisonHeaderText;
        [SerializeField] private Text abComparisonMetricsText;
        [SerializeField] private Font uiFont;

        private bool suppressNotify;
        private SeismicParameters cachedParameters = SeismicParameters.CreateDefault();
        private float toastTimer;
        private bool isLeftCollapsed;
        private bool isRightCollapsed;

        private List<SimulationRecord> cachedHistory = new List<SimulationRecord>();
        private string cachedStoragePath = string.Empty;
        private SimulationRecord selectedRecord;
        private SimulationRecord compareRecordA;
        private SimulationRecord compareRecordB;

        private readonly float[] timeScaleValues = { 0.1f, 0.25f, 0.5f, 1.0f };

        public event Action<SeismicParameters> OnParametersChanged;
        public event Action OnStartRequested;
        public event Action OnResetRequested;
        public event Action OnHistoryRequested;
        public event Action OnAutoTuneRequested;
        public event Action<int> OnPresetSelected;
        public event Action<float> OnTimeScaleSelected;
        public event Action OnPauseToggleRequested;
        public event Action<int> OnCameraPresetRequested;
        public event Action OnMuteToggleRequested;
        public event Action<bool, bool, bool> OnVisualOptionsChanged;
        public event Action<SimulationRecord> OnExportSelectedCsvRequested;
        public event Action OnExportAllHistoryCsvRequested;

        public bool IsHistoryVisible => historyModalRoot != null && historyModalRoot.activeSelf;

        private void Awake()
        {
            if (uiFont == null)
            {
                uiFont = ResolveSafeFont();
            }

            ConfigureSliderBounds();
            BindControlListeners();
            SelectLeftTab(0);
            SelectRightTab(0);
            SetTimeScaleDisplay(1.0f, paused: false);
            SetCameraPresetHighlight(0);
            SetMuteDisplay(false);
            if (toastRoot != null) toastRoot.SetActive(false);
            HideHistory();
        }

        private void Update()
        {
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                if (toastTimer <= 0f && toastRoot != null)
                {
                    toastRoot.SetActive(false);
                }
            }
        }

        private void OnDestroy()
        {
            UnbindControlListeners();
        }

        public void SetParameters(SeismicParameters parameters)
        {
            if (parameters == null)
            {
                return;
            }

            cachedParameters = parameters.Clone();
            cachedParameters.Clamp();

            suppressNotify = true;
            try
            {
                if (amplitudeSlider != null) amplitudeSlider.value = cachedParameters.amplitude;
                if (frequencySlider != null) frequencySlider.value = cachedParameters.frequencyHz;
                if (transverseZSlider != null) transverseZSlider.value = cachedParameters.transverseZRatio * 100f;
                if (floorCountSlider != null) floorCountSlider.value = cachedParameters.floorCount;
                if (breakForceSlider != null) breakForceSlider.value = cachedParameters.structuralBreakForce;
                if (crossBracingToggle != null) crossBracingToggle.isOn = cachedParameters.crossBracingEnabled;
                if (baseIsolationToggle != null) baseIsolationToggle.isOn = cachedParameters.baseIsolationEnabled;
                if (twinTowerToggle != null) twinTowerToggle.isOn = cachedParameters.twinTowerMode;
                if (tmdMassSlider != null) tmdMassSlider.value = cachedParameters.tmdMass;
                if (tmdStiffnessSlider != null) tmdStiffnessSlider.value = cachedParameters.tmdStiffness;
                if (tmdDampingSlider != null) tmdDampingSlider.value = cachedParameters.tmdDamping;

                RefreshParameterLabels(cachedParameters);
                RefreshModeButtons(cachedParameters);
            }
            finally
            {
                suppressNotify = false;
            }
        }

        public void SetSimulationStateDisplay(string stateLabel, Color badgeColor, bool canStart, bool canReset, bool allowStructuralChanges)
        {
            if (fsmStateText != null) fsmStateText.text = stateLabel;
            if (fsmStateBadgeImage != null) fsmStateBadgeImage.color = badgeColor;
            if (startButton != null) startButton.interactable = canStart;
            if (resetButton != null) resetButton.interactable = canReset;
            if (floorCountSlider != null) floorCountSlider.interactable = allowStructuralChanges;
            if (twinTowerToggle != null) twinTowerToggle.interactable = allowStructuralChanges;
        }

        public void SetTimeScaleDisplay(float scale, bool paused)
        {
            if (timeScaleButtonBgs != null)
            {
                for (int i = 0; i < timeScaleButtonBgs.Length && i < timeScaleValues.Length; i++)
                {
                    if (timeScaleButtonBgs[i] != null)
                    {
                        bool active = !paused && Mathf.Abs(scale - timeScaleValues[i]) < 0.04f;
                        timeScaleButtonBgs[i].color = active ? PillActiveColor : PillInactiveColor;
                    }
                }
            }

            if (pauseButtonText != null) pauseButtonText.text = paused ? "REANUDAR" : "PAUSA";
            if (pauseButtonBg != null) pauseButtonBg.color = paused ? new Color(0.82f, 0.38f, 0.10f, 1f) : PillInactiveColor;
        }

        public void SetCameraPresetHighlight(int presetIndex)
        {
            if (cameraPresetButtonBgs == null)
            {
                return;
            }

            for (int i = 0; i < cameraPresetButtonBgs.Length; i++)
            {
                if (cameraPresetButtonBgs[i] != null)
                {
                    cameraPresetButtonBgs[i].color = (i == presetIndex) ? PillActiveColor : PillInactiveColor;
                }
            }
        }

        public void SetMuteDisplay(bool muted)
        {
            if (muteButtonText != null) muteButtonText.text = muted ? "AUDIO: OFF" : "AUDIO: ON";
            if (muteButtonBg != null) muteButtonBg.color = muted ? new Color(0.45f, 0.18f, 0.22f, 1f) : PillInactiveColor;
        }

        public void ShowToast(string message, float durationSeconds = 4.0f)
        {
            if (toastRoot == null || toastText == null)
            {
                return;
            }

            toastText.text = message;
            toastRoot.SetActive(true);
            toastTimer = Mathf.Max(1.0f, durationSeconds);
        }

        public void ClearLiveInstruments(int floorCount)
        {
            if (liveWaveformGraph != null) liveWaveformGraph.ClearGraph();
            if (liveDriftChart != null)
            {
                liveDriftChart.ClearChart();
                liveDriftChart.UpdateDrifts(null, floorCount);
            }
            if (liveSpectrumGraph != null) liveSpectrumGraph.ClearSpectrum();
            if (oscilloscopeScaleText != null) oscilloscopeScaleText.text = "Escala: ±0.25 m";
            if (dominantFreqText != null) dominantFreqText.text = "Frec. Dominante: -- Hz";
        }

        public void PushLiveWaveformSample(float tableX, float roofX, float tmdX, float controlRoofX, bool isTwinMode)
        {
            if (liveWaveformGraph == null)
            {
                return;
            }

            liveWaveformGraph.PushSample(tableX, roofX, tmdX, controlRoofX, isTwinMode);
            if (oscilloscopeScaleText != null)
            {
                oscilloscopeScaleText.text = string.Format(
                    CultureInfo.InvariantCulture,
                    "Escala: ±{0:0.00} m",
                    liveWaveformGraph.CurrentScaleMaxMeters);
            }
        }

        public void UpdateTelemetry(StructuralTelemetryFrame frame)
        {
            if (frame == null || frame.results == null)
            {
                return;
            }

            CultureInfo inv = CultureInfo.InvariantCulture;
            SeismicResults r = frame.results;

            if (elapsedTimeText != null)
                elapsedTimeText.text = string.Format(inv, "{0:0.0} / {1:0.0} s", frame.elapsedTime, frame.totalDuration);

            if (pgaValueText != null)
                pgaValueText.text = string.Format(inv, "{0:0.00} g (máx {1:0.00} g)", frame.livePgaG, r.maxPgaG);

            if (maxDisplacementText != null)
                maxDisplacementText.text = string.Format(inv, "{0:0.00} m (act {1:0.00})", r.maxRoofDisplacement, frame.liveRoofDispX);

            if (maxDriftText != null)
                maxDriftText.text = string.Format(inv, "{0:0.00}%", r.maxInterStoryDriftPct);

            int totalPossibleJoints = Mathf.Max(1, frame.floorCount * 4);
            if (fracturedJointsText != null)
                fracturedJointsText.text = string.Format(inv, "{0}/{1}  (Pisos: {2}/{3})", r.fracturedJointsCount, totalPossibleJoints, r.collapsedFloorsCount, frame.floorCount);

            if (survivalTimeText != null)
                survivalTimeText.text = string.Format(inv, "{0:0.00} s", r.survivalTime);

            if (structuralStateText != null)
            {
                string state = string.IsNullOrEmpty(r.finalStructuralState) ? SeismicResults.StateStable : r.finalStructuralState;
                structuralStateText.text = state.ToUpperInvariant();
                Color stateAccent = GetStructuralStateColor(state);
                structuralStateText.color = stateAccent;
                if (structuralStateCardImage != null)
                {
                    structuralStateCardImage.color = new Color(stateAccent.r * 0.22f, stateAccent.g * 0.22f, stateAccent.b * 0.22f, 0.94f);
                }
            }

            if (twinComparisonRow != null)
            {
                twinComparisonRow.SetActive(frame.isTwinMode);
                if (frame.isTwinMode && twinComparisonText != null)
                {
                    twinComparisonText.text = string.Format(
                        inv,
                        "DUAL A vs B | Testigo: {0:0.00}m ({1} rot.) | Protegida: {2:0.00}m ({3} rot.) | Reducción: {4:0.0}%",
                        r.controlMaxRoofDisplacement,
                        r.controlFracturedJointsCount,
                        r.maxRoofDisplacement,
                        r.fracturedJointsCount,
                        r.peakReductionPercent);
                }
            }

            // Tuning badge & phase
            if (tuningHealthText != null)
            {
                string optTag = cachedParameters.damperMode == DamperMode.None
                    ? "TMD DESACTIVADO"
                    : (frame.isTmdOptimal ? "SINTONÍA ÓPTIMA" : "DESINTONIZADO");
                tuningHealthText.text = string.Format(inv, "{0} (f\u2081={1:0.00}Hz | f_d={2:0.00}Hz)", optTag, frame.towerNaturalFreqHz, frame.tmdFreqHz);
            }

            if (tuningHealthBadge != null)
            {
                tuningHealthBadge.color = cachedParameters.damperMode == DamperMode.None
                    ? new Color(0.28f, 0.32f, 0.40f, 0.9f)
                    : (frame.isTmdOptimal ? new Color(0.08f, 0.48f, 0.38f, 0.95f) : new Color(0.62f, 0.36f, 0.10f, 0.95f));
            }

            if (phaseDifferenceText != null)
            {
                phaseDifferenceText.text = cachedParameters.damperMode == DamperMode.None
                    ? "Desfase Azotea–TMD: --"
                    : string.Format(inv, "Desfase Azotea–TMD: {0:0.0}°", frame.phaseDifferenceDeg);
            }

            // Drift Chart & Spectrum
            if (liveDriftChart != null && frame.floorDriftPercent != null)
            {
                liveDriftChart.UpdateDrifts(frame.floorDriftPercent, frame.floorCount);
            }

            if (liveSpectrumGraph != null && frame.spectrumBins != null)
            {
                liveSpectrumGraph.UpdateSpectrum(frame.spectrumBins, frame.spectrumMinHz, frame.spectrumMaxHz, frame.dominantFrequencyHz);
            }

            if (dominantFreqText != null)
            {
                dominantFreqText.text = frame.dominantFrequencyHz > 0.1f
                    ? string.Format(inv, "Frec. Dominante: {0:0.00} Hz", frame.dominantFrequencyHz)
                    : "Frec. Dominante: -- Hz";
            }

            // Energy & Integrity Matrix
            if (kineticEnergyText != null)
                kineticEnergyText.text = string.Format(inv, "{0:0.0} J", frame.towerKineticEnergyJ);

            if (tmdEnergyText != null)
                tmdEnergyText.text = string.Format(inv, "{0:0.0} J", frame.tmdEnergyDissipatedJ);

            if (actuatorMetricsText != null)
                actuatorMetricsText.text = string.Format(inv, "{0:0.0} N  /  {1:0.0} J", frame.actuatorForceN, frame.actuatorEnergyJ);

            if (maxStressText != null)
                maxStressText.text = string.Format(inv, "{0:0}%", frame.maxStressPercent);

            UpdateIntegrityMatrix(frame.floorCount, frame.columnStressMatrix, frame.columnBrokenMatrix);
        }

        public void ShowHistory(List<SimulationRecord> records, string storageInfo)
        {
            if (historyModalRoot != null)
            {
                historyModalRoot.SetActive(true);
            }

            cachedHistory = records ?? new List<SimulationRecord>();
            cachedStoragePath = storageInfo ?? string.Empty;
            PopulateHistoryRows();
        }

        public void RefreshHistoryIfVisible(List<SimulationRecord> records, string storageInfo)
        {
            if (!IsHistoryVisible)
            {
                return;
            }

            cachedHistory = records ?? new List<SimulationRecord>();
            cachedStoragePath = storageInfo ?? string.Empty;
            PopulateHistoryRows();
        }

        public void HideHistory()
        {
            if (historyModalRoot != null)
            {
                historyModalRoot.SetActive(false);
            }
        }

        private void UpdateIntegrityMatrix(int floorCount, float[] stressMatrix, bool[] brokenMatrix)
        {
            if (matrixFloorRows == null || matrixColumnCells == null || stressMatrix == null || brokenMatrix == null)
            {
                return;
            }

            for (int f = 0; f < matrixFloorRows.Length; f++)
            {
                bool active = f < floorCount;
                if (matrixFloorRows[f] != null && matrixFloorRows[f].activeSelf != active)
                {
                    matrixFloorRows[f].SetActive(active);
                }

                if (!active)
                {
                    continue;
                }

                for (int c = 0; c < 4; c++)
                {
                    int idx = f * 4 + c;
                    if (idx >= matrixColumnCells.Length || idx >= stressMatrix.Length || idx >= brokenMatrix.Length)
                    {
                        break;
                    }

                    Image cell = matrixColumnCells[idx];
                    if (cell == null)
                    {
                        continue;
                    }

                    if (brokenMatrix[idx])
                    {
                        cell.color = new Color(0.82f, 0.10f, 0.14f, 1f);
                    }
                    else
                    {
                        float s = Mathf.Clamp01(stressMatrix[idx]);
                        cell.color = s <= 0.45f
                            ? Color.Lerp(new Color(0.08f, 0.72f, 0.65f, 1f), new Color(0.98f, 0.80f, 0.08f, 1f), s / 0.45f)
                            : Color.Lerp(new Color(0.98f, 0.80f, 0.08f, 1f), new Color(0.94f, 0.24f, 0.24f, 1f), (s - 0.45f) / 0.55f);
                    }
                }
            }
        }

        private void SelectLeftTab(int idx)
        {
            if (tabSeismicContent != null) tabSeismicContent.SetActive(idx == 0);
            if (tabStructureContent != null) tabStructureContent.SetActive(idx == 1);
            if (tabDamperContent != null) tabDamperContent.SetActive(idx == 2);

            if (tabSeismicBg != null) tabSeismicBg.color = idx == 0 ? TabActiveColor : TabInactiveColor;
            if (tabStructureBg != null) tabStructureBg.color = idx == 1 ? TabActiveColor : TabInactiveColor;
            if (tabDamperBg != null) tabDamperBg.color = idx == 2 ? TabActiveColor : TabInactiveColor;
        }

        private void SelectRightTab(int idx)
        {
            if (tabInstrumentsContent != null) tabInstrumentsContent.SetActive(idx == 0);
            if (tabEnergyMatrixContent != null) tabEnergyMatrixContent.SetActive(idx == 1);

            if (tabInstrumentsBg != null) tabInstrumentsBg.color = idx == 0 ? TabActiveColor : TabInactiveColor;
            if (tabEnergyMatrixBg != null) tabEnergyMatrixBg.color = idx == 1 ? TabActiveColor : TabInactiveColor;
        }

        private void ConfigureSliderBounds()
        {
            if (amplitudeSlider != null) { amplitudeSlider.minValue = SeismicParameters.MinAmplitude; amplitudeSlider.maxValue = SeismicParameters.MaxAmplitude; }
            if (frequencySlider != null) { frequencySlider.minValue = SeismicParameters.MinFrequencyHz; frequencySlider.maxValue = SeismicParameters.MaxFrequencyHz; }
            if (transverseZSlider != null) { transverseZSlider.minValue = 0f; transverseZSlider.maxValue = 100f; }
            if (floorCountSlider != null) { floorCountSlider.minValue = SeismicParameters.MinFloorCount; floorCountSlider.maxValue = SeismicParameters.MaxFloorCount; floorCountSlider.wholeNumbers = true; }
            if (breakForceSlider != null) { breakForceSlider.minValue = SeismicParameters.MinStructuralBreakForce; breakForceSlider.maxValue = SeismicParameters.MaxStructuralBreakForce; }
            if (tmdMassSlider != null) { tmdMassSlider.minValue = SeismicParameters.MinTmdMass; tmdMassSlider.maxValue = SeismicParameters.MaxTmdMass; }
            if (tmdStiffnessSlider != null) { tmdStiffnessSlider.minValue = SeismicParameters.MinTmdStiffness; tmdStiffnessSlider.maxValue = SeismicParameters.MaxTmdStiffness; }
            if (tmdDampingSlider != null) { tmdDampingSlider.minValue = SeismicParameters.MinTmdDamping; tmdDampingSlider.maxValue = SeismicParameters.MaxTmdDamping; }
        }

        private void BindControlListeners()
        {
            if (collapseLeftPanelBtn != null) collapseLeftPanelBtn.onClick.AddListener(HandleToggleLeftPanelCollapse);
            if (collapseRightPanelBtn != null) collapseRightPanelBtn.onClick.AddListener(HandleToggleRightPanelCollapse);

            if (tabSeismicBtn != null) tabSeismicBtn.onClick.AddListener(HandleTabSeismicClicked);
            if (tabStructureBtn != null) tabStructureBtn.onClick.AddListener(HandleTabStructureClicked);
            if (tabDamperBtn != null) tabDamperBtn.onClick.AddListener(HandleTabDamperClicked);
            if (tabInstrumentsBtn != null) tabInstrumentsBtn.onClick.AddListener(HandleTabInstrumentsClicked);
            if (tabEnergyMatrixBtn != null) tabEnergyMatrixBtn.onClick.AddListener(HandleTabEnergyClicked);

            if (amplitudeSlider != null) amplitudeSlider.onValueChanged.AddListener(HandleFloatControlChanged);
            if (frequencySlider != null) frequencySlider.onValueChanged.AddListener(HandleFloatControlChanged);
            if (transverseZSlider != null) transverseZSlider.onValueChanged.AddListener(HandleFloatControlChanged);
            if (floorCountSlider != null) floorCountSlider.onValueChanged.AddListener(HandleFloatControlChanged);
            if (breakForceSlider != null) breakForceSlider.onValueChanged.AddListener(HandleFloatControlChanged);
            if (tmdMassSlider != null) tmdMassSlider.onValueChanged.AddListener(HandleFloatControlChanged);
            if (tmdStiffnessSlider != null) tmdStiffnessSlider.onValueChanged.AddListener(HandleFloatControlChanged);
            if (tmdDampingSlider != null) tmdDampingSlider.onValueChanged.AddListener(HandleFloatControlChanged);

            if (crossBracingToggle != null) crossBracingToggle.onValueChanged.AddListener(HandleToggleControlChanged);
            if (baseIsolationToggle != null) baseIsolationToggle.onValueChanged.AddListener(HandleToggleControlChanged);
            if (twinTowerToggle != null) twinTowerToggle.onValueChanged.AddListener(HandleToggleControlChanged);

            if (trailsToggle != null) trailsToggle.onValueChanged.AddListener(HandleVisualOptionChanged);
            if (vectorsToggle != null) vectorsToggle.onValueChanged.AddListener(HandleVisualOptionChanged);
            if (microShakeToggle != null) microShakeToggle.onValueChanged.AddListener(HandleVisualOptionChanged);

            if (autoTuneButton != null) autoTuneButton.onClick.AddListener(HandleAutoTuneClicked);
            if (startButton != null) startButton.onClick.AddListener(HandleStartClicked);
            if (resetButton != null) resetButton.onClick.AddListener(HandleResetClicked);
            if (historyButton != null) historyButton.onClick.AddListener(HandleHistoryClicked);

            if (pauseButton != null) pauseButton.onClick.AddListener(HandlePauseClicked);
            if (muteButton != null) muteButton.onClick.AddListener(HandleMuteClicked);

            if (closeHistoryButton != null) closeHistoryButton.onClick.AddListener(HideHistory);
            if (exportAllHistoryCsvButton != null) exportAllHistoryCsvButton.onClick.AddListener(HandleExportAllCsvClicked);
            if (exportSelectedCsvButton != null) exportSelectedCsvButton.onClick.AddListener(HandleExportSelectedCsvClicked);

            BindIndexedButtonArray(waveTypeButtons, HandleWaveTypeClicked);
            BindIndexedButtonArray(damperModeButtons, HandleDamperModeClicked);
            BindIndexedButtonArray(examPresetButtons, HandleExamPresetClicked);
            BindIndexedButtonArray(timeScaleButtons, HandleTimeScaleClicked);
            BindIndexedButtonArray(cameraPresetButtons, HandleCameraPresetClicked);
        }

        private void UnbindControlListeners()
        {
            if (collapseLeftPanelBtn != null) collapseLeftPanelBtn.onClick.RemoveListener(HandleToggleLeftPanelCollapse);
            if (collapseRightPanelBtn != null) collapseRightPanelBtn.onClick.RemoveListener(HandleToggleRightPanelCollapse);

            if (tabSeismicBtn != null) tabSeismicBtn.onClick.RemoveListener(HandleTabSeismicClicked);
            if (tabStructureBtn != null) tabStructureBtn.onClick.RemoveListener(HandleTabStructureClicked);
            if (tabDamperBtn != null) tabDamperBtn.onClick.RemoveListener(HandleTabDamperClicked);
            if (tabInstrumentsBtn != null) tabInstrumentsBtn.onClick.RemoveListener(HandleTabInstrumentsClicked);
            if (tabEnergyMatrixBtn != null) tabEnergyMatrixBtn.onClick.RemoveListener(HandleTabEnergyClicked);

            if (amplitudeSlider != null) amplitudeSlider.onValueChanged.RemoveListener(HandleFloatControlChanged);
            if (frequencySlider != null) frequencySlider.onValueChanged.RemoveListener(HandleFloatControlChanged);
            if (transverseZSlider != null) transverseZSlider.onValueChanged.RemoveListener(HandleFloatControlChanged);
            if (floorCountSlider != null) floorCountSlider.onValueChanged.RemoveListener(HandleFloatControlChanged);
            if (breakForceSlider != null) breakForceSlider.onValueChanged.RemoveListener(HandleFloatControlChanged);
            if (tmdMassSlider != null) tmdMassSlider.onValueChanged.RemoveListener(HandleFloatControlChanged);
            if (tmdStiffnessSlider != null) tmdStiffnessSlider.onValueChanged.RemoveListener(HandleFloatControlChanged);
            if (tmdDampingSlider != null) tmdDampingSlider.onValueChanged.RemoveListener(HandleFloatControlChanged);

            if (crossBracingToggle != null) crossBracingToggle.onValueChanged.RemoveListener(HandleToggleControlChanged);
            if (baseIsolationToggle != null) baseIsolationToggle.onValueChanged.RemoveListener(HandleToggleControlChanged);
            if (twinTowerToggle != null) twinTowerToggle.onValueChanged.RemoveListener(HandleToggleControlChanged);

            if (trailsToggle != null) trailsToggle.onValueChanged.RemoveListener(HandleVisualOptionChanged);
            if (vectorsToggle != null) vectorsToggle.onValueChanged.RemoveListener(HandleVisualOptionChanged);
            if (microShakeToggle != null) microShakeToggle.onValueChanged.RemoveListener(HandleVisualOptionChanged);

            if (autoTuneButton != null) autoTuneButton.onClick.RemoveListener(HandleAutoTuneClicked);
            if (startButton != null) startButton.onClick.RemoveListener(HandleStartClicked);
            if (resetButton != null) resetButton.onClick.RemoveListener(HandleResetClicked);
            if (historyButton != null) historyButton.onClick.RemoveListener(HandleHistoryClicked);

            if (pauseButton != null) pauseButton.onClick.RemoveListener(HandlePauseClicked);
            if (muteButton != null) muteButton.onClick.RemoveListener(HandleMuteClicked);

            if (closeHistoryButton != null) closeHistoryButton.onClick.RemoveListener(HideHistory);
            if (exportAllHistoryCsvButton != null) exportAllHistoryCsvButton.onClick.RemoveListener(HandleExportAllCsvClicked);
            if (exportSelectedCsvButton != null) exportSelectedCsvButton.onClick.RemoveListener(HandleExportSelectedCsvClicked);

            UnbindButtonArray(waveTypeButtons);
            UnbindButtonArray(damperModeButtons);
            UnbindButtonArray(examPresetButtons);
            UnbindButtonArray(timeScaleButtons);
            UnbindButtonArray(cameraPresetButtons);
        }

        private static void BindIndexedButtonArray(Button[] buttons, Action<int> handler)
        {
            if (buttons == null) return;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] == null) continue;
                int captured = i;
                buttons[i].onClick.AddListener(() => handler(captured));
            }
        }

        private static void UnbindButtonArray(Button[] buttons)
        {
            if (buttons == null) return;
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null) buttons[i].onClick.RemoveAllListeners();
            }
        }

        private void HandleToggleLeftPanelCollapse()
        {
            isLeftCollapsed = !isLeftCollapsed;
            if (leftPanelBodyRoot != null) leftPanelBodyRoot.SetActive(!isLeftCollapsed);
            if (collapseLeftPanelText != null) collapseLeftPanelText.text = isLeftCollapsed ? "+" : "–";
        }

        private void HandleToggleRightPanelCollapse()
        {
            isRightCollapsed = !isRightCollapsed;
            if (rightPanelBodyRoot != null) rightPanelBodyRoot.SetActive(!isRightCollapsed);
            if (collapseRightPanelText != null) collapseRightPanelText.text = isRightCollapsed ? "+" : "–";
        }

        private void HandleTabSeismicClicked() => SelectLeftTab(0);
        private void HandleTabStructureClicked() => SelectLeftTab(1);
        private void HandleTabDamperClicked() => SelectLeftTab(2);
        private void HandleTabInstrumentsClicked() => SelectRightTab(0);
        private void HandleTabEnergyClicked() => SelectRightTab(1);

        private void HandleWaveTypeClicked(int index)
        {
            cachedParameters.waveType = (SeismicWaveType)Mathf.Clamp(index, 0, 4);
            cachedParameters.experimentLabel = $"Onda {cachedParameters.waveType}";
            RefreshModeButtons(cachedParameters);
            if (!suppressNotify) OnParametersChanged?.Invoke(cachedParameters.Clone());
        }

        private void HandleDamperModeClicked(int index)
        {
            cachedParameters.damperMode = (DamperMode)Mathf.Clamp(index, 0, 3);
            cachedParameters.SyncDamperEnabledFlag();
            RefreshModeButtons(cachedParameters);
            if (!suppressNotify) OnParametersChanged?.Invoke(cachedParameters.Clone());
        }

        private void HandleExamPresetClicked(int index) => OnPresetSelected?.Invoke(index);
        private void HandleTimeScaleClicked(int index)
        {
            if (index >= 0 && index < timeScaleValues.Length)
            {
                OnTimeScaleSelected?.Invoke(timeScaleValues[index]);
            }
        }
        private void HandleCameraPresetClicked(int index) => OnCameraPresetRequested?.Invoke(index);

        private void HandleFloatControlChanged(float _) => EmitCurrentParameters();
        private void HandleToggleControlChanged(bool _) => EmitCurrentParameters();
        private void HandleAutoTuneClicked() => OnAutoTuneRequested?.Invoke();
        private void HandleStartClicked() => OnStartRequested?.Invoke();
        private void HandleResetClicked() => OnResetRequested?.Invoke();
        private void HandlePauseClicked() => OnPauseToggleRequested?.Invoke();
        private void HandleMuteClicked() => OnMuteToggleRequested?.Invoke();
        private void HandleExportAllCsvClicked() => OnExportAllHistoryCsvRequested?.Invoke();
        private void HandleExportSelectedCsvClicked() => OnExportSelectedCsvRequested?.Invoke(selectedRecord);

        private void HandleHistoryClicked()
        {
            if (IsHistoryVisible) HideHistory();
            else OnHistoryRequested?.Invoke();
        }

        private void HandleVisualOptionChanged(bool _)
        {
            bool trails = trailsToggle != null && trailsToggle.isOn;
            bool vectors = vectorsToggle != null && vectorsToggle.isOn;
            bool shake = microShakeToggle != null && microShakeToggle.isOn;
            OnVisualOptionsChanged?.Invoke(trails, vectors, shake);
        }

        private void EmitCurrentParameters()
        {
            cachedParameters.amplitude = amplitudeSlider != null ? amplitudeSlider.value : SeismicParameters.DefaultAmplitude;
            cachedParameters.frequencyHz = frequencySlider != null ? frequencySlider.value : SeismicParameters.DefaultFrequencyHz;
            cachedParameters.transverseZRatio = transverseZSlider != null ? transverseZSlider.value * 0.01f : 0f;
            cachedParameters.floorCount = floorCountSlider != null ? Mathf.RoundToInt(floorCountSlider.value) : SeismicParameters.DefaultFloorCount;
            cachedParameters.structuralBreakForce = breakForceSlider != null ? breakForceSlider.value : SeismicParameters.DefaultStructuralBreakForce;
            cachedParameters.crossBracingEnabled = crossBracingToggle != null && crossBracingToggle.isOn;
            cachedParameters.baseIsolationEnabled = baseIsolationToggle != null && baseIsolationToggle.isOn;
            cachedParameters.twinTowerMode = twinTowerToggle != null && twinTowerToggle.isOn;
            cachedParameters.tmdMass = tmdMassSlider != null ? tmdMassSlider.value : SeismicParameters.DefaultTmdMass;
            cachedParameters.tmdStiffness = tmdStiffnessSlider != null ? tmdStiffnessSlider.value : SeismicParameters.DefaultTmdStiffness;
            cachedParameters.tmdDamping = tmdDampingSlider != null ? tmdDampingSlider.value : SeismicParameters.DefaultTmdDamping;
            cachedParameters.Clamp();

            RefreshParameterLabels(cachedParameters);
            RefreshModeButtons(cachedParameters);

            if (!suppressNotify)
            {
                OnParametersChanged?.Invoke(cachedParameters.Clone());
            }
        }

        private void RefreshParameterLabels(SeismicParameters p)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (amplitudeValueText != null) amplitudeValueText.text = string.Format(inv, "{0:0.00} m", p.amplitude);
            if (frequencyValueText != null) frequencyValueText.text = string.Format(inv, "{0:0.00} Hz", p.frequencyHz);
            if (transverseZValueText != null) transverseZValueText.text = string.Format(inv, "{0:0}%", p.transverseZRatio * 100f);
            if (floorCountValueText != null) floorCountValueText.text = string.Format(inv, "{0} pisos", p.floorCount);
            if (breakForceValueText != null) breakForceValueText.text = string.Format(inv, "{0:0} N", p.structuralBreakForce);
            if (tmdMassValueText != null) tmdMassValueText.text = string.Format(inv, "{0:0.0} kg", p.tmdMass);
            if (tmdStiffnessValueText != null) tmdStiffnessValueText.text = string.Format(inv, "{0:0.0} N/m", p.tmdStiffness);
            if (tmdDampingValueText != null) tmdDampingValueText.text = string.Format(inv, "{0:0.0} Ns/m", p.tmdDamping);

            UpdateStatusLabel(crossBracingStatusText, p.crossBracingEnabled);
            UpdateStatusLabel(baseIsolationStatusText, p.baseIsolationEnabled);
            UpdateStatusLabel(twinTowerStatusText, p.twinTowerMode);
        }

        private static void UpdateStatusLabel(Text label, bool active)
        {
            if (label == null) return;
            label.text = active ? "ACTIVO" : "OFF";
            label.color = active ? CyanAccent : MutedTextColor;
        }

        private void RefreshModeButtons(SeismicParameters p)
        {
            if (waveTypeButtonBgs != null)
            {
                int waveIdx = (int)p.waveType;
                for (int i = 0; i < waveTypeButtonBgs.Length; i++)
                {
                    if (waveTypeButtonBgs[i] != null)
                    {
                        waveTypeButtonBgs[i].color = (i == waveIdx) ? PillActiveColor : PillInactiveColor;
                    }
                }
            }

            if (damperModeButtonBgs != null)
            {
                int damperIdx = (int)p.damperMode;
                for (int i = 0; i < damperModeButtonBgs.Length; i++)
                {
                    if (damperModeButtonBgs[i] != null)
                    {
                        damperModeButtonBgs[i].color = (i == damperIdx) ? PillActiveColor : PillInactiveColor;
                    }
                }
            }
        }

        private void PopulateHistoryRows()
        {
            if (historyContentContainer == null)
            {
                return;
            }

            for (int i = historyContentContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(historyContentContainer.GetChild(i).gameObject);
            }

            if (historyFooterText != null)
            {
                historyFooterText.text = $"Total registros: {cachedHistory.Count}  |  Archivo JSON: {cachedStoragePath}";
            }

            if (cachedHistory.Count == 0)
            {
                CreateEmptyHistoryRow();
                if (selectedRecordDetailText != null) selectedRecordDetailText.text = "Seleccione una corrida para inspeccionar su serie temporal.";
                if (abComparisonHeaderText != null) abComparisonHeaderText.text = "COMPARADOR A vs. B: Marque dos ensayos [A] y [B]";
                if (abComparisonMetricsText != null) abComparisonMetricsText.text = "-";
                if (historyPreviewGraph != null) historyPreviewGraph.ClearGraph();
                return;
            }

            if (selectedRecord == null)
            {
                selectedRecord = cachedHistory[cachedHistory.Count - 1];
            }

            for (int i = cachedHistory.Count - 1; i >= 0; i--)
            {
                SimulationRecord rec = cachedHistory[i];
                if (rec != null)
                {
                    CreateHistoryRecordRow(rec, (cachedHistory.Count - 1 - i) % 2 == 0);
                }
            }

            RefreshHistoryComparisonPanel();
        }

        private void CreateEmptyHistoryRow()
        {
            GameObject row = new GameObject("EmptyRow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(historyContentContainer, false);
            row.GetComponent<Image>().color = new Color(0.08f, 0.12f, 0.22f, 0.78f);
            row.GetComponent<LayoutElement>().preferredHeight = 64f;

            var txtGo = new GameObject("Message", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(row.transform, false);
            RectTransform rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12f, 6f); rt.offsetMax = new Vector2(-12f, -6f);

            Text txt = txtGo.GetComponent<Text>();
            txt.font = uiFont != null ? uiFont : ResolveSafeFont();
            txt.fontSize = 15;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = MutedTextColor;
            txt.text = "Aún no hay ensayos registrados. Ejecute un sismo o use un preset para guardar el primer registro.";
        }

        private void CreateHistoryRecordRow(SimulationRecord rec, bool altShade)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            SeismicParameters p = rec.parameters ?? SeismicParameters.CreateDefault();
            SeismicResults r = rec.results ?? new SeismicResults();

            bool isSelected = selectedRecord != null && selectedRecord.id == rec.id;
            bool isA = compareRecordA != null && compareRecordA.id == rec.id;
            bool isB = compareRecordB != null && compareRecordB.id == rec.id;

            var row = new GameObject("HistoryRow", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(historyContentContainer, false);
            row.GetComponent<Image>().color = isSelected
                ? new Color(0.08f, 0.26f, 0.36f, 0.96f)
                : (altShade ? new Color(0.10f, 0.15f, 0.26f, 0.92f) : new Color(0.07f, 0.11f, 0.20f, 0.92f));
            row.GetComponent<LayoutElement>().preferredHeight = 44f;

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 4, 4);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            string label = !string.IsNullOrWhiteSpace(rec.experimentLabel) ? rec.experimentLabel : p.experimentLabel;
            if (label.Length > 22) label = label.Substring(0, 22) + "..";

            AddRowCell(row.transform, FormatTimestampShort(rec.timestamp), 112f, MutedTextColor, TextAnchor.MiddleLeft, FontStyle.Normal);
            AddRowCell(row.transform, label, 155f, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            AddRowCell(row.transform, p.damperMode.ToString(), 96f, p.tmdEnabled ? CyanAccent : MutedTextColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            AddRowCell(row.transform, string.Format(inv, "{0:0.00}m", r.maxRoofDisplacement), 62f, CyanAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
            AddRowCell(row.transform, string.Format(inv, "{0:0.0}%", r.maxInterStoryDriftPct), 56f, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            AddRowCell(row.transform, r.fracturedJointsCount.ToString(inv), 44f, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);

            string st = string.IsNullOrEmpty(r.finalStructuralState) ? SeismicResults.StateStable : r.finalStructuralState;
            AddRowCell(row.transform, st.ToUpperInvariant(), 86f, GetStructuralStateColor(st), TextAnchor.MiddleCenter, FontStyle.Bold);

            CreateInlineRowButton(row.transform, "Ver", 44f, isSelected ? PillActiveColor : PillInactiveColor, () =>
            {
                selectedRecord = rec;
                PopulateHistoryRows();
            });

            CreateInlineRowButton(row.transform, "A", 34f, isA ? new Color(0.82f, 0.62f, 0.08f, 1f) : PillInactiveColor, () =>
            {
                compareRecordA = (compareRecordA != null && compareRecordA.id == rec.id) ? null : rec;
                selectedRecord = rec;
                PopulateHistoryRows();
            });

            CreateInlineRowButton(row.transform, "B", 34f, isB ? new Color(0.78f, 0.22f, 0.24f, 1f) : PillInactiveColor, () =>
            {
                compareRecordB = (compareRecordB != null && compareRecordB.id == rec.id) ? null : rec;
                selectedRecord = rec;
                PopulateHistoryRows();
            });
        }

        private void RefreshHistoryComparisonPanel()
        {
            CultureInfo inv = CultureInfo.InvariantCulture;

            if (selectedRecord != null && selectedRecordDetailText != null)
            {
                SeismicParameters p = selectedRecord.parameters ?? SeismicParameters.CreateDefault();
                SeismicResults r = selectedRecord.results ?? new SeismicResults();
                string lbl = !string.IsNullOrWhiteSpace(selectedRecord.experimentLabel) ? selectedRecord.experimentLabel : p.experimentLabel;

                selectedRecordDetailText.text = string.Format(
                    inv,
                    "<b>{0}</b> ({1})\nOnda: {2} | A={3:0.00}m | f={4:0.00}Hz | Z={5:0}% | Pisos={6} | X-Brace={7} | Aisl={8}\nTMD: {9} (m={10:0.0}kg, k={11:0.0}, c={12:0.0}) | PGA={13:0.00}g | E_TMD={14:0.0}J | F_dom={15:0.00}Hz",
                    lbl,
                    FormatTimestampShort(selectedRecord.timestamp),
                    p.waveType,
                    p.amplitude,
                    p.frequencyHz,
                    p.transverseZRatio * 100f,
                    p.floorCount,
                    p.crossBracingEnabled ? "ON" : "OFF",
                    p.baseIsolationEnabled ? "ON" : "OFF",
                    p.damperMode,
                    p.tmdMass,
                    p.tmdStiffness,
                    p.tmdDamping,
                    r.maxPgaG,
                    r.tmdEnergyDissipatedJ,
                    r.dominantFrequencyHz);
            }

            if (historyPreviewGraph != null)
            {
                if (compareRecordA != null && compareRecordB != null)
                {
                    historyPreviewGraph.LoadStaticSeries(compareRecordA.samples, compareRecordB.samples);
                }
                else if (selectedRecord != null)
                {
                    historyPreviewGraph.LoadStaticSeries(selectedRecord.samples, null);
                }
                else
                {
                    historyPreviewGraph.ClearGraph();
                }
            }

            if (abComparisonHeaderText != null && abComparisonMetricsText != null)
            {
                if (compareRecordA == null || compareRecordB == null)
                {
                    abComparisonHeaderText.text = "COMPARADOR A vs. B: Marque dos corridas con [A] y [B]";
                    abComparisonMetricsText.text = "Seleccione [A] (amarillo) y [B] (rojo) para calcular deltas absolutos, reducción porcentual y superponer sus sismogramas.";
                }
                else
                {
                    SeismicResults ra = compareRecordA.results ?? new SeismicResults();
                    SeismicResults rb = compareRecordB.results ?? new SeismicResults();
                    string la = !string.IsNullOrWhiteSpace(compareRecordA.experimentLabel) ? compareRecordA.experimentLabel : "Ensayo A";
                    string lb = !string.IsNullOrWhiteSpace(compareRecordB.experimentLabel) ? compareRecordB.experimentLabel : "Ensayo B";

                    abComparisonHeaderText.text = $"COMPARACIÓN A ({la}) -> B ({lb})";

                    float dispDeltaPct = ra.maxRoofDisplacement > 0.001f
                        ? ((rb.maxRoofDisplacement - ra.maxRoofDisplacement) / ra.maxRoofDisplacement) * 100f
                        : 0f;
                    float driftDeltaPct = ra.maxInterStoryDriftPct > 0.001f
                        ? ((rb.maxInterStoryDriftPct - ra.maxInterStoryDriftPct) / ra.maxInterStoryDriftPct) * 100f
                        : 0f;
                    int fracDelta = rb.fracturedJointsCount - ra.fracturedJointsCount;

                    abComparisonMetricsText.text = string.Format(
                        inv,
                        "• Desp. Máx Azotea: {0:0.00} m -> {1:0.00} m ({2:+0.0;-0.0;0.0}%)\n" +
                        "• Deriva Máx Entrepiso: {3:0.00}% -> {4:0.00}% ({5:+0.0;-0.0;0.0}%)\n" +
                        "• Uniones Fracturadas: {6} -> {7} (Δ {8:+0;-0;0}) | Pisos Colapsados: {9} -> {10}\n" +
                        "• Energía Disipada TMD: {11:0.0} J -> {12:0.0} J | Estado: {13} -> {14}",
                        ra.maxRoofDisplacement, rb.maxRoofDisplacement, dispDeltaPct,
                        ra.maxInterStoryDriftPct, rb.maxInterStoryDriftPct, driftDeltaPct,
                        ra.fracturedJointsCount, rb.fracturedJointsCount, fracDelta,
                        ra.collapsedFloorsCount, rb.collapsedFloorsCount,
                        ra.tmdEnergyDissipatedJ, rb.tmdEnergyDissipatedJ,
                        ra.finalStructuralState, rb.finalStructuralState);
                }
            }
        }

        private void AddRowCell(Transform parent, string content, float width, Color color, TextAnchor alignment, FontStyle style)
        {
            var cell = new GameObject("Cell", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
            cell.transform.SetParent(parent, false);
            LayoutElement le = cell.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;

            Text txt = cell.GetComponent<Text>();
            txt.font = uiFont != null ? uiFont : ResolveSafeFont();
            txt.fontSize = 12;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.text = content;
        }

        private void CreateInlineRowButton(Transform parent, string text, float width, Color bgColor, Action onClick)
        {
            var btnGo = new GameObject($"Btn_{text}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGo.transform.SetParent(parent, false);
            LayoutElement le = btnGo.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            le.preferredHeight = 30f;

            Image img = btnGo.GetComponent<Image>();
            img.color = bgColor;

            Button btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var lblGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(btnGo.transform, false);
            RectTransform rt = lblGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            Text txt = lblGo.GetComponent<Text>();
            txt.font = uiFont != null ? uiFont : ResolveSafeFont();
            txt.fontSize = 12;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = text;
        }

        private static string FormatTimestampShort(string isoTimestamp)
        {
            if (DateTime.TryParse(isoTimestamp, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsed))
            {
                return parsed.ToLocalTime().ToString("dd/MM HH:mm:ss", CultureInfo.InvariantCulture);
            }

            return string.IsNullOrEmpty(isoTimestamp) ? "-" : isoTimestamp;
        }

        private static Color GetStructuralStateColor(string state)
        {
            if (string.Equals(state, SeismicResults.StateCollapsed, StringComparison.OrdinalIgnoreCase))
                return new Color(0.97f, 0.34f, 0.34f, 1f);
            if (string.Equals(state, SeismicResults.StateDamaged, StringComparison.OrdinalIgnoreCase))
                return new Color(0.98f, 0.78f, 0.16f, 1f);
            return new Color(0.16f, 0.88f, 0.62f, 1f);
        }

        private static Font ResolveSafeFont()
        {
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin != null) return builtin;
            return Font.CreateDynamicFontFromOSFont("Segoe UI", 16);
        }
    }
}
