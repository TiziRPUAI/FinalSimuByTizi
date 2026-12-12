# Simulador de Mesa Sísmica y Amortiguador de Masa Sintonizada (TMD) — Unity 6

Laboratorio interactivo de dinámica estructural y control de vibraciones desarrollado en **Unity 6 (`6000.x`, URP, C# 9.0+)** con arquitectura **MVC estricta + Patrón Repository**, ejecución **100% offline/procedural** y generación de escena **Editor-First (1 clic)**.

---

## 1. Resumen Ejecutivo y Requisitos Académicos Cumplidos

El proyecto modela una mesa vibratoria biaxial (ejes X y Z) sobre la cual se ensayan torres estructurales modulares de **4 a 8 pisos** (losa + 4 columnas perimetrales fracturables por nivel), permitiendo comparar en tiempo real el comportamiento estructural sin protección frente a distintos sistemas de mitigación sísmica (**TMD Pasivo Deslizante**, **TMD Pendular estilo Taipei 101**, **ATMD Activo con controlador PID**, **Arriostramiento Diagonal X-Bracing** y **Aisladores Sísmicos Basales**).

| Requisito Académico | Implementación Verificada |
| :--- | :--- |
| **Motor físico real (Unity 6 PhysX)** | Mesa kinemática movida exclusivamente mediante `Rigidbody.MovePosition` en `FixedUpdate()`, `FixedJoint` individuales por columna con detección real `OnJointBreak(float)`, solver de alta precisión (`solverIterations = 24`, `solverVelocityIterations = 12`, `maxDepenetrationVelocity = 1.0f`, `ContinuousDynamic`). |
| **Interacción en tiempo real** | Modificación en vivo de amplitud, frecuencia, componente transversal Z, resistencia estructural (`breakForce`), masa/rigidez/amortiguamiento del TMD, escala de tiempo (*Slow Motion* `0.1x`–`1.0x`), pausa, cámaras orbitales y presets de demostración. |
| **Persistencia 100% offline** | Patrón Repository desacoplado (`SimulationRepository` -> `LocalJsonSimulationRepository`) con I/O asincrónico en `Application.persistentDataPath/seismic_simulation_history.json`, más exportación científica a **CSV** (`SimulationCsvExporter`). |
| **Arquitectura MVC estricta** | Separación total entre `Model/` (C# puro sin `MonoBehaviour`), `View/` (solo UI, gráficos vectoriales, VFX, cámara y audio sintetizado), `Controller/` (orquestador + FSM), `Simulation/` (física pura) y `Persistence/`. |
| **Estrategia Editor-First (1 clic)** | `SeismicSimulatorBuilder` genera texturas procedurales, materiales URP persistentes, iluminación de 3 puntos, escena 3D completa, Dashboard Dark Theme y cablea las 134 referencias `[SerializeField]` con auditoría automática de 0 nulos. |

---

## 2. Características Principales

### Excitación Sísmica Multieje (`SeismicWaveType`)
- **`Sinusoidal`**: Onda armónica con integración continua de fase (sin saltos al ajustar frecuencia en vivo) y rampa suave *smoothstep*.
- **`FrequencySweep`**: Barrido *Chirp* lineal de `0.5 Hz` a `5.0 Hz` para cruzar y visualizar el pico exacto de resonancia estructural.
- **`NearFaultPulse`**: Ondícula de Ricker de alta energía para ensayos de pulso de falla cercana y amortiguamiento de respuesta libre.
- **`SyntheticElCentro` y `SyntheticKobe`**: Sismos sintéticos determinísticos offline (semillas fijas `1940` y `1995`) con 24 armónicos ponderados tipo Kanai-Tajimi ($1/f^{1.5}$), limitación suave `tanh` y envolvente de Jennings.
- **Excitación Biaxial (X + Z)** configurable (`0%–100%`) con cálculo numérico de **PGA en unidades $g$**.

### Estructura Modular y Modo "Torres Gemelas"
- Cada piso (`BuildingFloorNode`) consta de una **losa estructural** (`0.48 kg`) sostenida por **4 columnas perimetrales** (`StructuralColumnNode`, `0.38 kg` c/u), cada una con su propio `ConfigurableJoint` elástico basal y `FixedJoint` superior fracturable (`OnJointBreak`), reproduciendo torsión, pandeo asimétrico y colapso progresivo.
- **Altura configurable (`4` a `8` pisos)** reconstruida limpiamente al reiniciar.
- **Arriostramiento Diagonal (`Cross-Bracing`)** (+60% rigidez lateral) y **Aisladores Sísmicos Basales** (apoyos elastoméricos de alta amortiguación en planta baja).
- **Modo Comparativo Dual (`TwinTowerMode`)**: Torre A (Control, sin TMD) y Torre B (Protegida, con TMD) montadas en paralelo sobre la misma mesa vibratoria con cálculo en vivo del **% de reducción de desplazamiento de azotea**.

### Sistemas de Control Sísmico (`DamperMode`) y Auto-Sintonización Den Hartog
- **`None`**: Sin amortiguador (cero masa residual).
- **`SlidingTMD`**: Masa deslizante sobre rieles superiores con resortes/pistones visuales animados y rigidez/amortiguamiento editables (`k`, `c`, `m`).
- **`PendulumTMD`**: Esfera metálica suspendida dentro de un pórtico superior mediante 4 cables `LineRenderer` animados.
- **`ActiveTMD_PID`**: Actuador activo con controlador PID en `FixedUpdate()` (pares acción-reacción conservativos sobre desplazamiento/velocidad relativa de azotea, anti-windup y limitación de fuerza máxima).
- **Botón Auto-Sintonizar (Den Hartog)** + indicador de sintonía (`SINTONÍA ÓPTIMA` / `DESINTONIZADO`) y medidor de **desfase Azotea–TMD en grados**.

### Instrumentación Científica, VFX y Audio 100% Procedural
- **Osciloscopio vectorial multi-traza** (`ProceduralWaveformGraph : MaskableGraphic`): grilla milimetrada, auto-escala y 4 trazas (Mesa, Azotea, TMD y Torre Testigo A / Comparativa B).
- **Perfil de Deriva de Entrepiso** (`ProceduralDriftChart : MaskableGraphic`): barras por piso frente a umbrales normativos (`0.7%` Ocupación Inmediata, `2.0%` Riesgo de Colapso).
- **Analizador Espectral DFT en vivo** (`ProceduralSpectrumGraph : MaskableGraphic`): ventana deslizante de `128` muestras a `25 Hz` con ventana de Hann (`0.5–6.0 Hz`) resaltando la frecuencia dominante.
- **Balance energético y matriz `N×4` de integridad** por piso y columna.
- **Laboratorio 3D procedural**: pistones hidráulicos X/Z animados (`HydraulicActuatorVisual`), reglas métricas graduadas 3D, 4 balizas de seguridad (`SafetyBeaconVisual`), partículas de polvo y chispas en cada fractura (`FractureVfxController`), trazadores `TrailRenderer`, vectores 3D de fuerza y **audio 100% sintetizado** con `AudioClip.Create` (`ProceduralSeismicAudio`).
- **Historial + Comparador A/B + Exportación CSV**: re-inspección de sismogramas guardados a `10 Hz`, comparación lado a lado con deltas porcentuales y exportación directa a `.csv`.

---

## 3. Arquitectura de Software (MVC Estricto + Repository)

### Flujo Unidireccional de Datos

```mermaid
flowchart LR
    View["View<br/>SeismicDashboardView<br/>Gráficos MaskableGraphic<br/>VFX / Cámara / Audio"]
    Controller["Controller<br/>SeismicSimulationController<br/>FSM + DFT + Presets"]
    Model["Model (C# Puro)<br/>SeismicParameters / Results<br/>SimulationRecord / DTOs"]
    Simulation["Simulation (PhysX)<br/>BuildingRig / BuildingTower<br/>SeismicTableDriver / TMD"]
    Persistence["Persistence (Repository)<br/>LocalJsonSimulationRepository<br/>SimulationCsvExporter"]

    View -- "Eventos C#" --> Controller
    Controller -- "Actualiza / Clona" --> Model
    Controller -- "Comandos Físicos" --> Simulation
    Simulation -- "Telemetría + OnJointBreak" --> Controller
    Controller -- "SaveAsync / LoadHistoryAsync" --> Persistence
    Persistence -- "SimulationRecord / CSV" --> Controller
    Controller -- "StructuralTelemetryFrame" --> View
```

### Máquina de Estados Finitos (`SimulationState`)

```mermaid
stateDiagram-v2
    [*] --> Initializing
    Initializing --> Ready : armDelay (0.75s) y velocidades estabilizadas\n(breakForce = Infinity -> breakForce real)
    Ready --> Running : Botón "Iniciar Sismo"
    Running --> Settling : Fin de duración o colapso mayoritario
    Settling --> Finished : 1.5s asentamiento + registro daño residual\n(Persistencia JSON automática)
    Finished --> Initializing : Botón "Reiniciar" o cambio de Preset
    Running --> Initializing : Botón "Reiniciar"
    Settling --> Initializing : Botón "Reiniciar"
```

### Estructura de Carpetas y Clases Reales

| Carpeta | Clases Principales | Responsabilidad |
| :--- | :--- | :--- |
| `Assets/Scripts/Model/` | `SeismicParameters`, `SeismicResults`, `SimulationRecord`, `SimulationHistoryWrapper`, `TelemetrySample`, `StructuralTelemetryFrame`, `SeismicWaveType`, `DamperMode` | Modelo de datos C# puro (`[Serializable]`, copias profundas `Clone()`, cálculos analíticos Den Hartog). **Cero dependencias de Unity o UI.** |
| `Assets/Scripts/Simulation/` | `SeismicTableDriver`, `SeismicWaveGenerator`, `BuildingRig`, `BuildingTower`, `BuildingFloorNode`, `StructuralColumnNode`, `TunedMassDamperUnit` | Motor físico PhysX puro: excitación biaxial `MovePosition`, columnas fracturables, rigideces y los 3 modos de TMD + PID. |
| `Assets/Scripts/Persistence/` | `SimulationRepository`, `LocalJsonSimulationRepository`, `SimulationCsvExporter` | Contrato abstracto de repositorio, almacenamiento asincrónico JSON offline y exportador CSV UTF-8. |
| `Assets/Scripts/Controller/` | `SimulationState`, `SeismicSimulationController` | Orquestación MVC, FSM, muestreo 10 Hz, DFT 25 Hz, Slow Motion, presets de examen y despacho de eventos a VFX/Audio/Cámara. |
| `Assets/Scripts/View/` | `SeismicDashboardView`, `StructuralStressVisualizer`, `ProceduralWaveformGraph`, `ProceduralDriftChart`, `ProceduralSpectrumGraph`, `HydraulicActuatorVisual`, `SafetyBeaconVisual`, `FractureVfxController`, `LaboratoryCameraRig`, `ProceduralSeismicAudio` | Interfaz Dark Theme colapsable, gráficos vectoriales `MaskableGraphic`, mapa de calor `MaterialPropertyBlock`, VFX, cámara orbital y audio sintetizado. |
| `Assets/Editor/` | `SeismicSimulatorBuilder` | Menú `TP Final/Generar Simulador Sísmico` para construir, cablear y auditar la escena completa en 1 clic. |

---

## 4. Fundamento Físico y Matemático

1. **Excitación de la Mesa Sísmica (`SeismicTableDriver`):**
   - La plataforma kinemática se actualiza exclusivamente en `FixedUpdate()` invocando `tableRigidbody.MovePosition(origin + new Vector3(offsetX, 0f, offsetZ))`, transfiriendo inercia y aceleración reales a las columnas basales.
   - En modo senoidal, se integra la fase de forma continua ($\phi_{k+1} = \phi_k + 2\pi f \Delta t$) modulada por una rampa *smoothstep* $E(t)$:
     $$x(t) = x_0 + E(t) \cdot A \cdot \sin(\phi(t))$$
2. **Dinámica Modal de la Torre de $N$ Pisos (`SeismicParameters.ComputeDenHartogOptimal`):**
   - Para la torre estándar de $N = 6$ pisos ($m_{\text{piso}} = 2.0\,\text{kg}$, $K_{\text{piso}} = 3056.8\,\text{N/m}$), el primer autovalor de corte es $\lambda_1 = 4\sin^2\!\left(\frac{\pi}{2(2N+1)}\right)$, resultando una frecuencia natural fundamental exacta de **$f_1 = 1.50\,\text{Hz}$** y masa modal efectiva $M_{\text{eff}} \approx 0.85 \cdot N \cdot m_{\text{piso}} = 10.2\,\text{kg}$.
3. **Sintonización Óptima de Den Hartog:**
   - Dada la relación de masas $\mu = m_d / M_{\text{eff}}$, el botón **Auto-Sintonizar** calcula:
     $$f_{\text{opt}} = \frac{f_1}{1 + \mu}, \qquad \zeta_{\text{opt}} = \sqrt{\frac{3\mu}{8(1 + \mu)}}, \qquad k_d = m_d (2\pi f_{\text{opt}})^2, \qquad c_d = 2 \zeta_{\text{opt}} m_d (2\pi f_{\text{opt}})$$
4. **Estabilidad Inicial Garantizada (`Initializing -> Ready`):**
   - Todas las uniones `FixedJoint` nacen con `breakForce = Mathf.Infinity` y `breakTorque = Mathf.Infinity` durante `armDelaySeconds = 0.75 s`.
   - Recién cuando `linearVelocity.sqrMagnitude` y `angularVelocity.sqrMagnitude` de todas las losas, columnas y el TMD se encuentran por debajo del umbral de quietud se arma el `breakForce` operativo (`structuralBreakForce * 0.52f` por columna).

---

## 5. Instalación y Ejecución en 1 Clic

1. **Clonar el repositorio** y abrir la carpeta raíz en **Unity 6** (desarrollado en `6000.0.48f1` / compatible con `6000.4.1f1`).
2. En la barra superior del Editor, ejecutar el menú:
   ```text
   TP Final -> Generar Simulador Sísmico
   ```
   Esto genera y guarda automáticamente `Assets/Scenes/SeismicSimulatorScene.unity`, los materiales URP en `Assets/Generated/Materials/`, las texturas procedurales en `Assets/Generated/Textures/` y verifica en Consola `Auditoría: 0 referencias nulas`.
3. Presionar **Play**, aguardar ~0.75 s hasta que el estado pase a **`LISTO (UNIONES ARMADAS)`** y probar los **4 Presets** de la barra superior:
   - **`1: Resonancia`** — Sismo senoidal $0.25\,\text{m}$ a $1.50\,\text{Hz}$ sin TMD (`Colapsado`).
   - **`2: Den Hartog`** — Mismo sismo con `SlidingTMD` óptimo (`Estable`, 0 fracturas).
   - **`3: Gemelas`** — Duelo simultáneo Torre A (sin TMD) vs. Torre B (con TMD).
   - **`4: El Centro+PID`** — Sismo sintético biaxial (X + 30% Z) controlado por `ActiveTMD_PID` (`Estable`).

---

## 6. Persistencia JSON Offline y Exportación CSV

Los ensayos se guardan automáticamente al finalizar en `Application.persistentDataPath/seismic_simulation_history.json` (ruta impresa en Console por `LocalJsonSimulationRepository`):

```json
{
  "records": [
    {
      "id": "a4f9c2e81b704e1da92f3e6b8c1d0a42",
      "timestamp": "2026-12-11T23:45:12.4180000Z",
      "experimentLabel": "2. Rescate Den Hartog (Con TMD)",
      "parameters": {
        "amplitude": 0.25,
        "frequencyHz": 1.5,
        "structuralBreakForce": 950.0,
        "tmdMass": 6.0,
        "tmdEnabled": true,
        "simulationDuration": 12.0,
        "waveType": 0,
        "transverseZRatio": 0.0,
        "floorCount": 6,
        "crossBracingEnabled": false,
        "baseIsolationEnabled": false,
        "twinTowerMode": false,
        "damperMode": 1,
        "tmdStiffness": 211.28,
        "tmdDamping": 26.54
      },
      "results": {
        "maxRoofDisplacement": 0.46,
        "fracturedJointsCount": 0,
        "collapsedFloorsCount": 0,
        "survivalTime": 12.0,
        "finalStructuralState": "Estable",
        "maxPgaG": 2.47,
        "maxInterStoryDriftPct": 0.92,
        "tmdEnergyDissipatedJ": 3422.0,
        "dominantFrequencyHz": 1.5
      },
      "samples": [
        { "time": 0.1, "tableDispX": 0.012, "tableAccelG": 0.45, "roofDispX": 0.015, "controlRoofDispX": 0.0, "tmdDispX": -0.008, "maxStressRatio": 0.12 }
      ]
    }
  ]
}
```

Desde el modal **Historial, A/B y CSV**, los botones **Exportar Ensayo CSV** y **Exportar Todo CSV** generan archivos `.csv` en `Application.persistentDataPath` con cabecera paramétrica completa y serie temporal muestreada a `10 Hz` (`time_s,table_disp_x_m,table_accel_g,roof_disp_x_m,control_roof_disp_x_m,tmd_disp_x_m,max_stress_ratio`).

---

## 7. Controles de Cámara, Paneles y Atajos

| Control / Atajo | Acción |
| :--- | :--- |
| **Clic Derecho + Arrastrar** | Orbitar cámara alrededor del laboratorio (bloqueado automáticamente sobre la UI) |
| **Rueda del Mouse** | Zoom suave (`4.5 m` – `34.0 m`) |
| **Clic Medio + Arrastrar** | Paneo libre del punto de mira |
| **Teclas `1` – `5`** (o barra inferior) | `[1]` Vista Laboratorio · `[2]` Primer Plano TMD · `[3]` Perfil Ortogonal (deriva) · `[4]` Cenital X/Z · `[5]` Encuadre Torres Gemelas |
| **Barra Superior (`0.1x` `0.25x` `0.5x` `1.0x` / `PAUSA`)** | Slow Motion físico (`fixedDeltaTime` escalado proporcionalmente) y pausa sin bloquear la cámara orbital |
| **Botones `[–]` / `[+]`** en paneles laterales | Colapsar o expandir los paneles de control y telemetría para despejar la escena 3D |
