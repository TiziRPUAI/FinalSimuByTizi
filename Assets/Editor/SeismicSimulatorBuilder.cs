using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using SeismicSimulator.Controller;
using SeismicSimulator.Model;
using SeismicSimulator.Persistence;
using SeismicSimulator.Simulation;
using SeismicSimulator.View;

namespace SeismicSimulator.Editor
{
    /// <summary>
    /// Generador Editor-First (1 clic) del Laboratorio de Ingeniería Sísmica completo.
    /// Construye materiales URP/Standard, texturas procedurales, escena 3D con torres multi-columna,
    /// actuadores hidráulicos, balizas, TMD (Deslizante / Péndulo / ATMD PID), audio sintetizado,
    /// VFX, cámara orbital y el Dashboard Científico UI completo, cableando 100% de referencias sin nulos.
    /// </summary>
    public static class SeismicSimulatorBuilder
    {
        private const string ScenePath = "Assets/Scenes/SeismicSimulatorScene.unity";
        private const string GeneratedRoot = "Assets/Generated";
        private const string MaterialsFolder = "Assets/Generated/Materials";
        private const string TexturesFolder = "Assets/Generated/Textures";

        private const float TableCenterY = 0.65f;
        private const float TableHeight = BuildingRig.TableHeight;
        private const float TableWidth = 9.4f;
        private const float TableDepth = 4.0f;

        private const float TmdBlockWidth = 0.84f;
        private const float TmdBlockHeight = 0.56f;
        private const float TmdBlockDepth = 1.05f;
        private const float SlidingMountY = 0.50f;
        private const float PendulumMountY = 0.80f;

        private static readonly Color PanelBgColor = new Color(15f / 255f, 23f / 255f, 42f / 255f, 0.90f);
        private static readonly Color PanelSubBgColor = new Color(22f / 255f, 33f / 255f, 56f / 255f, 0.94f);
        private static readonly Color BorderColor = new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.30f);
        private static readonly Color CyanAccent = new Color(34f / 255f, 211f / 255f, 238f / 255f, 1f);
        private static readonly Color PrimaryBtnColor = new Color(14f / 255f, 165f / 255f, 233f / 255f, 1f);
        private static readonly Color SecondaryBtnColor = new Color(51f / 255f, 65f / 255f, 85f / 255f, 1f);
        private static readonly Color HistoryBtnColor = new Color(30f / 255f, 58f / 255f, 95f / 255f, 1f);
        private static readonly Color MutedTextColor = new Color(190f / 255f, 205f / 255f, 224f / 255f, 1f);

        private struct MaterialPalette
        {
            public Material LabFloor;
            public Material GraduatedRuler;
            public Material RailBed;
            public Material SteelChrome;
            public Material TableDeck;
            public Material TableTrimCyan;
            public Material FloorStructure;
            public Material FloorTrimDark;
            public Material CrossBraceSteel;
            public Material BaseIsolatorRubber;
            public Material TmdAmber;
            public Material TmdGoldSphere;
            public Material TmdAccentDark;
            public Material SpringCoil;
            public Material ActuatorCylinder;
            public Material ActuatorRingCyan;
            public Material SafetyBeacon;
            public Material CableSteel;
        }

        private struct RigBuildOutput
        {
            public BuildingRig Rig;
            public BuildingTower ProtectedTower;
            public BuildingTower ControlTower;
            public TunedMassDamperUnit TmdUnit;
            public HydraulicActuatorVisual ActuatorVisual;
            public SafetyBeaconVisual BeaconVisual;
        }

        [MenuItem("TP Final/Generar Simulador Sísmico")]
        public static void GenerateSeismicSimulatorScene()
        {
            EnsureFoldersExist();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            MaterialPalette palette = CreateOrUpdateMaterials();
            Font uiFont = ResolveSafeFont();

            Transform[] actuatorAnchors = SetupLightingAndEnvironment(palette);
            LaboratoryCameraRig cameraRig = SetupCamera();

            RigBuildOutput rigOut = BuildSeismicRig(palette, actuatorAnchors);

            GameObject systemsRoot = new GameObject("SimulationSystems");
            LocalJsonSimulationRepository repository = systemsRoot.AddComponent<LocalJsonSimulationRepository>();
            ProceduralSeismicAudio seismicAudio = systemsRoot.AddComponent<ProceduralSeismicAudio>();
            FractureVfxController vfxController = systemsRoot.AddComponent<FractureVfxController>();
            StructuralStressVisualizer stressVisualizer = systemsRoot.AddComponent<StructuralStressVisualizer>();
            SeismicSimulationController controller = systemsRoot.AddComponent<SeismicSimulationController>();

            // Bind initial Edit-mode floor renderers on StructuralStressVisualizer so zero nulls exist
            BindInitialStressVisuals(stressVisualizer, rigOut.ProtectedTower, rigOut.ControlTower);

            SeismicDashboardView dashboardView = BuildDashboardUI(uiFont);
            EnsureEventSystem();

            WireController(
                controller,
                rigOut.Rig,
                repository,
                dashboardView,
                stressVisualizer,
                rigOut.BeaconVisual,
                vfxController,
                cameraRig,
                seismicAudio);

            MarkHierarchyDirty(rigOut.Rig.gameObject);

            int nullCount = AuditSerializedReferences(
                controller,
                dashboardView,
                stressVisualizer,
                rigOut.Rig,
                rigOut.Rig.TableDriver,
                rigOut.ProtectedTower,
                rigOut.ControlTower,
                rigOut.TmdUnit,
                rigOut.ActuatorVisual,
                rigOut.BeaconVisual,
                cameraRig);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (saved && nullCount == 0)
            {
                Debug.Log($"[SeismicSimulatorBuilder] Laboratorio Sísmico generado con éxito en '{ScenePath}'. Auditoría: 0 referencias nulas.");
            }
            else
            {
                Debug.LogWarning($"[SeismicSimulatorBuilder] Escena guardada={saved}, referencias nulas={nullCount}. Revise la consola.");
            }
        }

        private static void EnsureFoldersExist()
        {
            CreateAssetFolderIfNeeded("Assets", "Scenes");
            CreateAssetFolderIfNeeded("Assets", "Generated");
            CreateAssetFolderIfNeeded(GeneratedRoot, "Materials");
            CreateAssetFolderIfNeeded(GeneratedRoot, "Textures");
        }

        private static void CreateAssetFolderIfNeeded(string parent, string folderName)
        {
            string fullPath = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(fullPath))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static MaterialPalette CreateOrUpdateMaterials()
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlitShader == null) unlitShader = litShader;

            Texture2D labGridTex = CreateOrLoadLabGridTexture();
            Texture2D rulerTex = CreateOrLoadGraduatedRulerTexture();

            return new MaterialPalette
            {
                LabFloor = SaveMaterial("Mat_LabFloor", litShader, new Color(0.11f, 0.14f, 0.20f, 1f), 0.10f, 0.30f, Color.black, labGridTex, new Vector2(20f, 16f)),
                GraduatedRuler = SaveMaterial("Mat_GraduatedRuler", litShader, Color.white, 0.15f, 0.35f, new Color(0.05f, 0.10f, 0.14f, 1f), rulerTex, new Vector2(1f, 9f)),
                RailBed = SaveMaterial("Mat_RailBed", litShader, new Color(0.14f, 0.17f, 0.23f, 1f), 0.55f, 0.45f, Color.black),
                SteelChrome = SaveMaterial("Mat_SteelChrome", litShader, new Color(0.70f, 0.76f, 0.84f, 1f), 0.85f, 0.74f, Color.black),
                TableDeck = SaveMaterial("Mat_TableDeck", litShader, new Color(0.22f, 0.27f, 0.35f, 1f), 0.60f, 0.50f, Color.black),
                TableTrimCyan = SaveMaterial("Mat_TableTrimCyan", litShader, CyanAccent, 0.25f, 0.65f, CyanAccent * 0.40f),
                FloorStructure = SaveMaterial("Mat_FloorStructure", litShader, new Color(0.08f, 0.72f, 0.65f, 1f), 0.28f, 0.52f, Color.black),
                FloorTrimDark = SaveMaterial("Mat_FloorTrimDark", litShader, new Color(0.15f, 0.20f, 0.28f, 1f), 0.55f, 0.48f, Color.black),
                CrossBraceSteel = SaveMaterial("Mat_CrossBraceSteel", litShader, new Color(0.86f, 0.64f, 0.18f, 1f), 0.75f, 0.60f, new Color(0.10f, 0.06f, 0.01f, 1f)),
                BaseIsolatorRubber = SaveMaterial("Mat_BaseIsolatorRubber", litShader, new Color(0.08f, 0.09f, 0.12f, 1f), 0.15f, 0.25f, new Color(0.02f, 0.12f, 0.15f, 1f)),
                TmdAmber = SaveMaterial("Mat_TmdAmber", litShader, new Color(0.96f, 0.55f, 0.08f, 1f), 0.74f, 0.66f, new Color(0.24f, 0.11f, 0.01f, 1f)),
                TmdGoldSphere = SaveMaterial("Mat_TmdGoldSphere", litShader, new Color(0.98f, 0.78f, 0.22f, 1f), 0.88f, 0.78f, new Color(0.22f, 0.15f, 0.02f, 1f)),
                TmdAccentDark = SaveMaterial("Mat_TmdAccentDark", litShader, new Color(0.18f, 0.21f, 0.27f, 1f), 0.75f, 0.55f, Color.black),
                SpringCoil = SaveMaterial("Mat_SpringCoil", litShader, new Color(0.24f, 0.84f, 0.96f, 1f), 0.60f, 0.70f, new Color(0.04f, 0.20f, 0.28f, 1f)),
                ActuatorCylinder = SaveMaterial("Mat_ActuatorCylinder", litShader, new Color(0.16f, 0.34f, 0.52f, 1f), 0.72f, 0.62f, Color.black),
                ActuatorRingCyan = SaveMaterial("Mat_ActuatorRingCyan", litShader, CyanAccent, 0.40f, 0.75f, CyanAccent * 0.85f),
                SafetyBeacon = SaveMaterial("Mat_SafetyBeacon", litShader, new Color(0.10f, 0.72f, 0.82f, 1f), 0.20f, 0.80f, new Color(0.08f, 0.45f, 0.55f, 1f)),
                CableSteel = SaveMaterial("Mat_CableSteel", unlitShader, new Color(0.84f, 0.90f, 0.96f, 1f), 0.5f, 0.5f, Color.black)
            };
        }

        private static Texture2D CreateOrLoadLabGridTexture()
        {
            string texAssetPath = $"{TexturesFolder}/LabFloorGrid.png";
            string diskPath = Path.Combine(Directory.GetCurrentDirectory(), texAssetPath);

            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color baseCol = new Color(0.09f, 0.12f, 0.18f, 1f);
            Color minorLine = new Color(0.15f, 0.21f, 0.31f, 1f);
            Color majorLine = new Color(0.16f, 0.42f, 0.55f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isMajor = x < 3 || y < 3;
                    bool isMinor = !isMajor && ((x % 64) < 2 || (y % 64) < 2);
                    tex.SetPixel(x, y, isMajor ? majorLine : (isMinor ? minorLine : baseCol));
                }
            }

            tex.Apply();
            File.WriteAllBytes(diskPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texAssetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texAssetPath) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
        }

        private static Texture2D CreateOrLoadGraduatedRulerTexture()
        {
            string texAssetPath = $"{TexturesFolder}/GraduatedRuler.png";
            string diskPath = Path.Combine(Directory.GetCurrentDirectory(), texAssetPath);

            const int w = 64;
            const int h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color bg = new Color(0.10f, 0.14f, 0.22f, 1f);
            Color minorTick = new Color(0.55f, 0.65f, 0.78f, 1f);
            Color majorTick = CyanAccent;

            for (int y = 0; y < h; y++)
            {
                bool isMajor = (y % 128) < 5;
                bool isMid = !isMajor && (y % 64) < 3;
                bool isMinor = !isMajor && !isMid && (y % 16) < 2;

                for (int x = 0; x < w; x++)
                {
                    Color c = bg;
                    if (isMajor && x < 46) c = majorTick;
                    else if (isMid && x < 34) c = Color.white;
                    else if (isMinor && x < 20) c = minorTick;
                    tex.SetPixel(x, y, c);
                }
            }

            tex.Apply();
            File.WriteAllBytes(diskPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texAssetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(texAssetPath) is TextureImporter importer)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(texAssetPath);
        }

        private static Material SaveMaterial(
            string matName,
            Shader shader,
            Color baseColor,
            float metallic,
            float smoothness,
            Color emissionColor,
            Texture2D mainTex = null,
            Vector2? tiling = null)
        {
            string matPath = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", mainTex); if (tiling.HasValue) mat.SetTextureScale("_BaseMap", tiling.Value); }
                if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", mainTex); if (tiling.HasValue) mat.SetTextureScale("_MainTex", tiling.Value); }
            }

            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Transform[] SetupLightingAndEnvironment(MaterialPalette palette)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.22f, 0.29f, 0.40f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.16f, 0.24f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.07f, 0.11f, 1f);

            var envRoot = new GameObject("Environment_Laboratory");

            // 3-Point Studio Lighting
            CreateDirectionalLight("KeyLight_Warm", envRoot.transform, Quaternion.Euler(44f, -34f, 0f), new Color(1.0f, 0.97f, 0.92f, 1f), 1.45f, LightShadows.Soft);
            CreateDirectionalLight("RimLight_Cool", envRoot.transform, Quaternion.Euler(20f, 146f, 0f), new Color(0.55f, 0.78f, 1.0f, 1f), 0.65f, LightShadows.None);
            CreateDirectionalLight("FillLight_Front", envRoot.transform, Quaternion.Euler(14f, 22f, 0f), new Color(0.68f, 0.80f, 0.96f, 1f), 0.32f, LightShadows.None);

            // Gridded Laboratory Floor
            GameObject labFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            labFloor.name = "LaboratoryFloor";
            labFloor.transform.SetParent(envRoot.transform, false);
            labFloor.transform.position = new Vector3(0f, -0.25f, 0f);
            labFloor.transform.localScale = new Vector3(52f, 0.5f, 40f);
            labFloor.isStatic = true;
            labFloor.GetComponent<Renderer>().sharedMaterial = palette.LabFloor;

            // Widened Rail Foundation for Single + Twin Tower operation
            var railBed = new GameObject("SeismicRailFoundation");
            railBed.transform.SetParent(envRoot.transform, false);

            CreateVisualBox("BasePlate", railBed.transform, new Vector3(0f, 0.08f, 0f), new Vector3(13.8f, 0.16f, 5.4f), palette.RailBed);
            CreateVisualBox("GuideRail_Front", railBed.transform, new Vector3(0f, 0.25f, -1.65f), new Vector3(12.2f, 0.14f, 0.18f), palette.SteelChrome);
            CreateVisualBox("GuideRail_Back", railBed.transform, new Vector3(0f, 0.25f, 1.65f), new Vector3(12.2f, 0.14f, 0.18f), palette.SteelChrome);
            CreateVisualBox("EndStop_Left", railBed.transform, new Vector3(-6.4f, 0.45f, 0f), new Vector3(0.42f, 0.72f, 4.4f), palette.RailBed);
            CreateVisualBox("EndStop_Right", railBed.transform, new Vector3(6.4f, 0.45f, 0f), new Vector3(0.42f, 0.72f, 4.4f), palette.RailBed);
            CreateVisualBox("OriginMarker", railBed.transform, new Vector3(0f, 0.17f, -2.30f), new Vector3(0.14f, 0.04f, 0.42f), palette.TableTrimCyan);

            // Graduated 3D Metric Rulers flanking the towers for real-time visual drift reading
            CreateVisualBox("GraduatedRuler_Left", railBed.transform, new Vector3(-5.25f, 4.85f, 1.85f), new Vector3(0.28f, 9.6f, 0.08f), palette.GraduatedRuler);
            CreateVisualBox("GraduatedRuler_Right", railBed.transform, new Vector3(5.25f, 4.85f, 1.85f), new Vector3(0.28f, 9.6f, 0.08f), palette.GraduatedRuler);

            // Fixed Hydraulic Actuator Anchor Pedestals (Left X, Right X, Rear Z)
            Transform leftAnchor = CreateAnchorPedestal("HydraulicAnchor_LeftX", railBed.transform, new Vector3(-6.45f, TableCenterY, 0f), palette.RailBed);
            Transform rightAnchor = CreateAnchorPedestal("HydraulicAnchor_RightX", railBed.transform, new Vector3(6.45f, TableCenterY, 0f), palette.RailBed);
            Transform rearAnchor = CreateAnchorPedestal("HydraulicAnchor_RearZ", railBed.transform, new Vector3(0f, TableCenterY, 3.65f), palette.RailBed);

            return new[] { leftAnchor, rightAnchor, rearAnchor };
        }

        private static void CreateDirectionalLight(string name, Transform parent, Quaternion rot, Color color, float intensity, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = rot;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = shadows;
            l.shadowStrength = 0.72f;
        }

        private static Transform CreateAnchorPedestal(string name, Transform parent, Vector3 worldPos, Material mat)
        {
            var anchorGo = new GameObject(name);
            anchorGo.transform.SetParent(parent, false);
            anchorGo.transform.position = worldPos;
            CreateVisualBox("PedestalMesh", anchorGo.transform, new Vector3(0f, -0.25f, 0f), new Vector3(0.55f, 0.55f, 0.55f), mat);
            return anchorGo.transform;
        }

        private static LaboratoryCameraRig SetupCamera()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 140f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(11f / 255f, 17f / 255f, 32f / 255f, 1f);
            camGo.AddComponent<AudioListener>();

            LaboratoryCameraRig rig = camGo.AddComponent<LaboratoryCameraRig>();
            SerializedObject camSo = new SerializedObject(rig);
            camSo.FindProperty("targetCamera").objectReferenceValue = cam;
            camSo.ApplyModifiedPropertiesWithoutUndo();
            rig.ApplyPreset(0, immediate: true);
            return rig;
        }

        private static RigBuildOutput BuildSeismicRig(MaterialPalette palette, Transform[] fixedActuatorAnchors)
        {
            var rigRoot = new GameObject("SeismicRig");
            BuildingRig buildingRig = rigRoot.AddComponent<BuildingRig>();

            // 1. Widened Kinematic Shake Table Platform (localScale = Vector3.one)
            var tableGo = new GameObject("SeismicTable");
            tableGo.transform.SetParent(rigRoot.transform, false);
            tableGo.transform.position = new Vector3(0f, TableCenterY, 0f);
            tableGo.transform.localScale = Vector3.one;

            BoxCollider tableCol = tableGo.AddComponent<BoxCollider>();
            tableCol.size = new Vector3(TableWidth, TableHeight, TableDepth);
            tableCol.center = Vector3.zero;

            Rigidbody tableRb = tableGo.AddComponent<Rigidbody>();
            tableRb.isKinematic = true;
            tableRb.useGravity = false;
            tableRb.interpolation = RigidbodyInterpolation.Interpolate;
            tableRb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            SeismicTableDriver tableDriver = tableGo.AddComponent<SeismicTableDriver>();
            tableDriver.ConfigureOrigin(tableGo.transform.position);

            CreateVisualBox("DeckMesh", tableGo.transform, Vector3.zero, new Vector3(TableWidth, TableHeight, TableDepth), palette.TableDeck);
            CreateVisualBox("TrimFront", tableGo.transform, new Vector3(0f, 0.08f, -TableDepth * 0.5f - 0.01f), new Vector3(TableWidth, 0.08f, 0.04f), palette.TableTrimCyan);
            CreateVisualBox("TrimBack", tableGo.transform, new Vector3(0f, 0.08f, TableDepth * 0.5f + 0.01f), new Vector3(TableWidth, 0.08f, 0.04f), palette.TableTrimCyan);

            // Table mount anchors for hydraulic pistons
            Transform leftTableMount = CreateMountPoint("PistonMount_LeftX", tableGo.transform, new Vector3(-TableWidth * 0.5f, 0f, 0f));
            Transform rightTableMount = CreateMountPoint("PistonMount_RightX", tableGo.transform, new Vector3(TableWidth * 0.5f, 0f, 0f));
            Transform rearTableMount = CreateMountPoint("PistonMount_RearZ", tableGo.transform, new Vector3(0f, 0f, TableDepth * 0.5f));

            // 4 Corner Safety Beacon Domes
            SafetyBeaconVisual beaconVisual = tableGo.AddComponent<SafetyBeaconVisual>();
            Vector3[] beaconCoords =
            {
                new Vector3(-TableWidth * 0.5f + 0.25f, TableHeight * 0.5f + 0.09f, -TableDepth * 0.5f + 0.25f),
                new Vector3( TableWidth * 0.5f - 0.25f, TableHeight * 0.5f + 0.09f, -TableDepth * 0.5f + 0.25f),
                new Vector3(-TableWidth * 0.5f + 0.25f, TableHeight * 0.5f + 0.09f,  TableDepth * 0.5f - 0.25f),
                new Vector3( TableWidth * 0.5f - 0.25f, TableHeight * 0.5f + 0.09f,  TableDepth * 0.5f - 0.25f)
            };
            Renderer[] beaconRenderers = new Renderer[4];
            for (int b = 0; b < 4; b++)
            {
                GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dome.name = $"SafetyBeacon_{b + 1}";
                dome.transform.SetParent(tableGo.transform, false);
                dome.transform.localPosition = beaconCoords[b];
                dome.transform.localScale = new Vector3(0.20f, 0.18f, 0.20f);
                UnityEngine.Object.DestroyImmediate(dome.GetComponent<Collider>());
                beaconRenderers[b] = dome.GetComponent<Renderer>();
                beaconRenderers[b].sharedMaterial = palette.SafetyBeacon;
            }

            SerializedObject beaconSo = new SerializedObject(beaconVisual);
            SerializedProperty beaconsProp = beaconSo.FindProperty("beaconRenderers");
            beaconsProp.arraySize = 4;
            for (int b = 0; b < 4; b++) beaconsProp.GetArrayElementAtIndex(b).objectReferenceValue = beaconRenderers[b];
            beaconSo.ApplyModifiedPropertiesWithoutUndo();

            // Hydraulic Actuators Visual System
            var actuatorsRoot = new GameObject("HydraulicActuators");
            actuatorsRoot.transform.SetParent(rigRoot.transform, false);
            HydraulicActuatorVisual actuatorVisual = actuatorsRoot.AddComponent<HydraulicActuatorVisual>();
            Transform[] tableMounts = { leftTableMount, rightTableMount, rearTableMount };
            WireHydraulicActuators(actuatorVisual, actuatorsRoot.transform, fixedActuatorAnchors, tableMounts, palette);

            SerializedObject tableSo = new SerializedObject(tableDriver);
            tableSo.FindProperty("tableRigidbody").objectReferenceValue = tableRb;
            tableSo.FindProperty("originPosition").vector3Value = tableGo.transform.position;
            tableSo.FindProperty("hasRecordedOrigin").boolValue = true;
            tableSo.ApplyModifiedPropertiesWithoutUndo();

            // 2. TMD Controller Unit (supports Sliding, Pendulum & Active PID)
            var tmdCtrlGo = new GameObject("TMD_Assembly");
            tmdCtrlGo.transform.SetParent(rigRoot.transform, false);
            TunedMassDamperUnit tmdUnit = BuildTmdAssembly(tmdCtrlGo, palette);

            // 3. Protected Tower (centered X = 0 by default)
            var protTowerGo = new GameObject("Tower_B_Protected");
            protTowerGo.transform.SetParent(rigRoot.transform, false);
            BuildingTower protectedTower = protTowerGo.AddComponent<BuildingTower>();
            protectedTower.SetTowerIdentity(controlTower: false, baseOffsetX: 0f);
            protectedTower.ConfigureMaterials(
                palette.FloorStructure,
                palette.FloorTrimDark,
                palette.CrossBraceSteel,
                palette.BaseIsolatorRubber,
                palette.SteelChrome,
                palette.TmdAccentDark,
                palette.CableSteel);

            SerializedObject protSo = new SerializedObject(protectedTower);
            protSo.FindProperty("tmdUnit").objectReferenceValue = tmdUnit;
            protSo.ApplyModifiedPropertiesWithoutUndo();

            SeismicParameters defaultParams = SeismicParameters.CreateDefault();
            protectedTower.EnsureStructureAndReset(defaultParams, tableRb, tableGo.transform.position, TableHeight, useEditModeDestroy: true, referenceTableDriver: tableDriver);

            // 4. Control Tower (Twin Mode companion at X = -2.35, inactive by default)
            var ctrlTowerGo = new GameObject("Tower_A_Control");
            ctrlTowerGo.transform.SetParent(rigRoot.transform, false);
            BuildingTower controlTower = ctrlTowerGo.AddComponent<BuildingTower>();
            controlTower.SetTowerIdentity(controlTower: true, baseOffsetX: -BuildingRig.TwinTowerSpacingOffsetX);
            controlTower.ConfigureMaterials(
                palette.FloorStructure,
                palette.FloorTrimDark,
                palette.CrossBraceSteel,
                palette.BaseIsolatorRubber,
                palette.SteelChrome,
                palette.TmdAccentDark,
                palette.CableSteel);
            controlTower.EnsureStructureAndReset(defaultParams, tableRb, tableGo.transform.position, TableHeight, useEditModeDestroy: true, referenceTableDriver: tableDriver);
            ctrlTowerGo.SetActive(false);

            // Wire BuildingRig
            SerializedObject rigSo = new SerializedObject(buildingRig);
            rigSo.FindProperty("tableDriver").objectReferenceValue = tableDriver;
            rigSo.FindProperty("protectedTower").objectReferenceValue = protectedTower;
            rigSo.FindProperty("controlTower").objectReferenceValue = controlTower;
            rigSo.ApplyModifiedPropertiesWithoutUndo();

            return new RigBuildOutput
            {
                Rig = buildingRig,
                ProtectedTower = protectedTower,
                ControlTower = controlTower,
                TmdUnit = tmdUnit,
                ActuatorVisual = actuatorVisual,
                BeaconVisual = beaconVisual
            };
        }

        private static TunedMassDamperUnit BuildTmdAssembly(GameObject container, MaterialPalette palette)
        {
            TunedMassDamperUnit tmdUnit = container.AddComponent<TunedMassDamperUnit>();

            var bodyGo = new GameObject("TMD_MassBlock");
            bodyGo.transform.SetParent(container.transform, false);
            bodyGo.transform.localScale = Vector3.one;

            BoxCollider col = bodyGo.AddComponent<BoxCollider>();
            col.size = new Vector3(TmdBlockWidth, TmdBlockHeight, TmdBlockDepth);

            Rigidbody rb = bodyGo.AddComponent<Rigidbody>();
            rb.mass = SeismicParameters.DefaultTmdMass;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations = StructuralColumnNode.RequiredSolverIterations;
            rb.solverVelocityIterations = StructuralColumnNode.RequiredSolverVelocityIterations;
            rb.maxDepenetrationVelocity = StructuralColumnNode.RequiredMaxDepenetrationVelocity;

            ConfigurableJoint joint = bodyGo.AddComponent<ConfigurableJoint>();

            // Sliding & Active PID Visual Group
            var slidingGroup = new GameObject("SlidingVisualGroup");
            slidingGroup.transform.SetParent(bodyGo.transform, false);
            CreateVisualBox("TMD_AmberCore", slidingGroup.transform, Vector3.zero, new Vector3(TmdBlockWidth, TmdBlockHeight, TmdBlockDepth), palette.TmdAmber);
            CreateVisualBox("TMD_TopCap", slidingGroup.transform, new Vector3(0f, TmdBlockHeight * 0.5f + 0.02f, 0f), new Vector3(TmdBlockWidth * 0.84f, 0.04f, TmdBlockDepth * 0.84f), palette.TmdAccentDark);
            CreateVisualBox("TMD_FrontBadge", slidingGroup.transform, new Vector3(0f, 0f, -TmdBlockDepth * 0.5f - 0.01f), new Vector3(TmdBlockWidth * 0.55f, 0.12f, 0.03f), palette.TmdAccentDark);

            var actuatorRing = new GameObject("ActiveActuatorRing");
            actuatorRing.transform.SetParent(slidingGroup.transform, false);
            CreateVisualBox("RingTop", actuatorRing.transform, new Vector3(0f, TmdBlockHeight * 0.5f + 0.05f, 0f), new Vector3(TmdBlockWidth + 0.06f, 0.04f, TmdBlockDepth + 0.06f), palette.ActuatorRingCyan);
            actuatorRing.SetActive(false);

            // Pendulum Visual Group (metallic gold sphere style Taipei 101)
            var pendulumGroup = new GameObject("PendulumVisualGroup");
            pendulumGroup.transform.SetParent(bodyGo.transform, false);
            GameObject sphereGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphereGo.name = "PendulumGoldSphere";
            sphereGo.transform.SetParent(pendulumGroup.transform, false);
            sphereGo.transform.localScale = new Vector3(0.66f, 0.66f, 0.66f);
            UnityEngine.Object.DestroyImmediate(sphereGo.GetComponent<Collider>());
            sphereGo.GetComponent<Renderer>().sharedMaterial = palette.TmdGoldSphere;
            pendulumGroup.SetActive(false);

            // Spring coil struts
            Transform leftSpring = CreateVisualCylinder("TMD_LeftSpringStrut", container.transform, palette.SpringCoil);
            Transform rightSpring = CreateVisualCylinder("TMD_RightSpringStrut", container.transform, palette.SpringCoil);

            // 4 Pendulum steel cables
            LineRenderer[] cables = new LineRenderer[4];
            for (int c = 0; c < 4; c++)
            {
                var cableGo = new GameObject($"TMD_Cable_{c + 1}");
                cableGo.transform.SetParent(container.transform, false);
                LineRenderer lr = cableGo.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.025f;
                lr.endWidth = 0.025f;
                lr.sharedMaterial = palette.CableSteel;
                lr.useWorldSpace = true;
                cableGo.SetActive(false);
                cables[c] = lr;
            }

            SerializedObject tmdSo = new SerializedObject(tmdUnit);
            tmdSo.FindProperty("tmdBodyObject").objectReferenceValue = bodyGo;
            tmdSo.FindProperty("tmdRigidbody").objectReferenceValue = rb;
            tmdSo.FindProperty("tmdJoint").objectReferenceValue = joint;
            tmdSo.FindProperty("slidingVisualGroup").objectReferenceValue = slidingGroup;
            tmdSo.FindProperty("activeActuatorRing").objectReferenceValue = actuatorRing;
            tmdSo.FindProperty("leftSpringVisual").objectReferenceValue = leftSpring;
            tmdSo.FindProperty("rightSpringVisual").objectReferenceValue = rightSpring;
            tmdSo.FindProperty("pendulumVisualGroup").objectReferenceValue = pendulumGroup;
            tmdSo.FindProperty("pendulumSphereTransform").objectReferenceValue = sphereGo.transform;

            SerializedProperty cablesProp = tmdSo.FindProperty("cableLineRenderers");
            cablesProp.arraySize = 4;
            for (int c = 0; c < 4; c++) cablesProp.GetArrayElementAtIndex(c).objectReferenceValue = cables[c];

            tmdSo.FindProperty("blockHalfWidth").floatValue = TmdBlockWidth * 0.5f;
            tmdSo.FindProperty("slidingMountLocalOffset").vector3Value = new Vector3(0f, SlidingMountY, 0f);
            tmdSo.FindProperty("pendulumMountLocalOffset").vector3Value = new Vector3(0f, PendulumMountY, 0f);
            tmdSo.ApplyModifiedPropertiesWithoutUndo();

            return tmdUnit;
        }

        private static void WireHydraulicActuators(
            HydraulicActuatorVisual actuatorVisual,
            Transform root,
            Transform[] fixedAnchors,
            Transform[] tableMounts,
            MaterialPalette palette)
        {
            SerializedObject so = new SerializedObject(actuatorVisual);
            SerializedProperty arrProp = so.FindProperty("actuators");
            arrProp.arraySize = 3;

            for (int i = 0; i < 3; i++)
            {
                Transform barrel = CreateVisualCylinder($"ActuatorBarrel_{i + 1}", root, palette.ActuatorCylinder);
                barrel.localScale = new Vector3(0.24f, 0.72f, 0.24f);

                Transform rod = CreateVisualCylinder($"ActuatorRod_{i + 1}", root, palette.SteelChrome);
                rod.localScale = new Vector3(0.12f, 0.65f, 0.12f);

                // Initial edit-mode pose
                Vector3 basePos = fixedAnchors[i].position;
                Vector3 mountPos = tableMounts[i].position;
                Vector3 dir = (mountPos - basePos).normalized;
                Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir);
                barrel.position = basePos + dir * 0.72f;
                barrel.rotation = rot;
                Vector3 rodStart = basePos + dir * 0.45f;
                float rodLen = Mathf.Max(0.2f, Vector3.Distance(rodStart, mountPos));
                rod.position = (rodStart + mountPos) * 0.5f;
                rod.rotation = rot;
                rod.localScale = new Vector3(0.12f, rodLen * 0.5f, 0.12f);

                SerializedProperty elem = arrProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("fixedBaseAnchor").objectReferenceValue = fixedAnchors[i];
                elem.FindPropertyRelative("tableMountAnchor").objectReferenceValue = tableMounts[i];
                elem.FindPropertyRelative("barrelCylinder").objectReferenceValue = barrel;
                elem.FindPropertyRelative("pistonRodCylinder").objectReferenceValue = rod;
                elem.FindPropertyRelative("barrelHalfLength").floatValue = 0.72f;
                elem.FindPropertyRelative("rodRadius").floatValue = 0.06f;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindInitialStressVisuals(StructuralStressVisualizer visualizer, BuildingTower protTower, BuildingTower ctrlTower)
        {
            SerializedObject so = new SerializedObject(visualizer);
            WriteTowerVisualGroupProperty(so.FindProperty("protectedFloors"), protTower.Floors);
            WriteTowerVisualGroupProperty(so.FindProperty("controlFloors"), ctrlTower.Floors);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WriteTowerVisualGroupProperty(SerializedProperty prop, BuildingFloorNode[] floors)
        {
            if (floors == null)
            {
                prop.arraySize = 0;
                return;
            }

            prop.arraySize = floors.Length;
            for (int f = 0; f < floors.Length; f++)
            {
                SerializedProperty elem = prop.GetArrayElementAtIndex(f);
                elem.FindPropertyRelative("slabRenderer").objectReferenceValue = floors[f].SlabRenderer;
                SerializedProperty colsProp = elem.FindPropertyRelative("columnRenderers");
                colsProp.arraySize = floors[f].ColumnCount;
                for (int c = 0; c < floors[f].ColumnCount; c++)
                {
                    colsProp.GetArrayElementAtIndex(c).objectReferenceValue = floors[f].Columns[c].ColumnRenderer;
                }
            }
        }

        private static SeismicDashboardView BuildDashboardUI(Font uiFont)
        {
            GameObject canvasGo = new GameObject("DashboardCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            SeismicDashboardView view = canvasGo.AddComponent<SeismicDashboardView>();

            // =========================================================================
            // 1. TOP BAR: Exam Presets + Slow Motion + Pause + Mute (Width 1036 centered in gap)
            // =========================================================================
            GameObject topBar = CreatePanel("TopLabBar", canvasGo.transform, PanelBgColor, BorderColor);
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.5f, 1f);
            topRt.anchorMax = new Vector2(0.5f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = new Vector2(-14f, -12f);
            topRt.sizeDelta = new Vector2(1036f, 60f);

            HorizontalLayoutGroup topHlg = topBar.AddComponent<HorizontalLayoutGroup>();
            topHlg.padding = new RectOffset(10, 10, 8, 8);
            topHlg.spacing = 6f;
            topHlg.childAlignment = TextAnchor.MiddleCenter;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;

            string[] presetLabels = { "1: Resonancia", "2: Den Hartog", "3: Gemelas", "4: El Centro+PID" };
            Button[] examPresetBtns = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                float btnW = i == 3 ? 132f : 118f;
                examPresetBtns[i] = CreateCompactButton($"Preset_{i + 1}", topBar.transform, presetLabels[i], uiFont, 12, new Color(0.08f, 0.25f, 0.42f, 1f), btnW, 38f);
            }

            CreateVerticalSeparator(topBar.transform);

            string[] slowLabels = { "0.1x", "0.25x", "0.5x", "1.0x" };
            Button[] timeScaleBtns = new Button[4];
            Image[] timeScaleBgs = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                timeScaleBtns[i] = CreateCompactButton($"TimeScale_{slowLabels[i]}", topBar.transform, slowLabels[i], uiFont, 12, SecondaryBtnColor, 54f, 38f);
                timeScaleBgs[i] = timeScaleBtns[i].GetComponent<Image>();
            }

            Button pauseBtn = CreateCompactButton("Btn_Pause", topBar.transform, "PAUSA", uiFont, 12, SecondaryBtnColor, 80f, 38f, out Text pauseTxt);
            Image pauseBg = pauseBtn.GetComponent<Image>();

            CreateVerticalSeparator(topBar.transform);

            Button muteBtn = CreateCompactButton("Btn_Mute", topBar.transform, "AUDIO: ON", uiFont, 12, SecondaryBtnColor, 92f, 38f, out Text muteTxt);
            Image muteBg = muteBtn.GetComponent<Image>();

            // =========================================================================
            // 2. LEFT PANEL: Collapsible Tabbed Controls (Width 378)
            // =========================================================================
            GameObject leftPanel = CreatePanel("ControlPanel", canvasGo.transform, PanelBgColor, BorderColor);
            RectTransform leftRt = leftPanel.GetComponent<RectTransform>();
            leftRt.anchorMin = new Vector2(0f, 1f);
            leftRt.anchorMax = new Vector2(0f, 1f);
            leftRt.pivot = new Vector2(0f, 1f);
            leftRt.anchoredPosition = new Vector2(16f, -12f);
            leftRt.sizeDelta = new Vector2(378f, 0f);

            VerticalLayoutGroup leftVlg = leftPanel.AddComponent<VerticalLayoutGroup>();
            leftVlg.padding = new RectOffset(14, 14, 12, 12);
            leftVlg.spacing = 8f;
            leftVlg.childControlWidth = true;
            leftVlg.childControlHeight = true;
            leftVlg.childForceExpandHeight = false;
            leftPanel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject leftHeaderRow = CreateHorizontalRow("LeftHeaderRow", leftPanel.transform, 28f, 6f);
            CreateStyledText("ControlsTitle", leftHeaderRow.transform, "LABORATORIO SÍSMICO", uiFont, 15, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Button collapseLeftBtn = CreateCompactButton("Btn_CollapseLeft", leftHeaderRow.transform, "–", uiFont, 15, SecondaryBtnColor, 30f, 26f, out Text collapseLeftTxt);

            GameObject leftBodyRoot = CreateTabContainer("LeftPanelBody", leftPanel.transform, 10f);

            // Left Tabs Row
            GameObject leftTabsRow = CreateHorizontalRow("LeftTabs", leftBodyRoot.transform, 34f, 6f);
            Button tabSeismicBtn = CreateCompactButton("Tab_Sismo", leftTabsRow.transform, "SISMO", uiFont, 12, TabColorPlaceholder(), 0f, 32f, flexible: true);
            Button tabStructureBtn = CreateCompactButton("Tab_Estructura", leftTabsRow.transform, "ESTRUCTURA", uiFont, 12, TabColorPlaceholder(), 0f, 32f, flexible: true);
            Button tabDamperBtn = CreateCompactButton("Tab_TMD", leftTabsRow.transform, "CONTROL TMD", uiFont, 12, TabColorPlaceholder(), 0f, 32f, flexible: true);

            // Tab 1: Seismic Content
            GameObject tabSeismicContent = CreateTabContainer("TabContent_Seismic", leftBodyRoot.transform, 10f);
            CreateStyledText("WaveCaption", tabSeismicContent.transform, "Perfil de Excitación Sísmica", uiFont, 13, FontStyle.Bold, MutedTextColor, TextAnchor.MiddleLeft, false);

            GameObject waveRow1 = CreateHorizontalRow("WaveRow1", tabSeismicContent.transform, 32f, 5f);
            GameObject waveRow2 = CreateHorizontalRow("WaveRow2", tabSeismicContent.transform, 32f, 5f);
            Button[] waveBtns = new Button[5];
            Image[] waveBgs = new Image[5];
            string[] waveNames = { "Sinusoidal", "Sweep Chirp", "Pulso Ricker", "El Centro", "Kobe 1995" };
            for (int i = 0; i < 5; i++)
            {
                Transform rowParent = i < 3 ? waveRow1.transform : waveRow2.transform;
                waveBtns[i] = CreateCompactButton($"Wave_{i}", rowParent, waveNames[i], uiFont, 12, SecondaryBtnColor, 0f, 30f, flexible: true);
                waveBgs[i] = waveBtns[i].GetComponent<Image>();
            }

            CreateSliderControl(tabSeismicContent.transform, "Amplitud Sísmica (m)", uiFont, SeismicParameters.MinAmplitude, SeismicParameters.MaxAmplitude, SeismicParameters.DefaultAmplitude, out Slider ampSlider, out Text ampValText);
            CreateSliderControl(tabSeismicContent.transform, "Frecuencia Base (Hz)", uiFont, SeismicParameters.MinFrequencyHz, SeismicParameters.MaxFrequencyHz, SeismicParameters.DefaultFrequencyHz, out Slider freqSlider, out Text freqValText);
            CreateSliderControl(tabSeismicContent.transform, "Componente Transversal Z (%)", uiFont, 0f, 100f, 0f, out Slider zSlider, out Text zValText);

            // Tab 2: Structure Content
            GameObject tabStructureContent = CreateTabContainer("TabContent_Structure", leftBodyRoot.transform, 10f);
            CreateSliderControl(tabStructureContent.transform, "Altura Torre (Pisos 4–8)", uiFont, SeismicParameters.MinFloorCount, SeismicParameters.MaxFloorCount, SeismicParameters.DefaultFloorCount, out Slider floorSlider, out Text floorValText, wholeNumbers: true);
            CreateSliderControl(tabStructureContent.transform, "Resistencia Estructural (N)", uiFont, SeismicParameters.MinStructuralBreakForce, SeismicParameters.MaxStructuralBreakForce, SeismicParameters.DefaultStructuralBreakForce, out Slider breakSlider, out Text breakValText);
            CreateToggleRow(tabStructureContent.transform, "Arriostramiento X-Bracing", uiFont, false, out Toggle crossBracingToggle, out Text crossBracingStatus);
            CreateToggleRow(tabStructureContent.transform, "Aisladores Sísmicos Basales", uiFont, false, out Toggle baseIsoToggle, out Text baseIsoStatus);
            CreateToggleRow(tabStructureContent.transform, "Modo Torres Gemelas (A vs B)", uiFont, false, out Toggle twinToggle, out Text twinStatus);

            // Tab 3: Control TMD Content
            GameObject tabDamperContent = CreateTabContainer("TabContent_Damper", leftBodyRoot.transform, 9f);
            CreateStyledText("DamperCaption", tabDamperContent.transform, "Tecnología de Amortiguamiento", uiFont, 13, FontStyle.Bold, MutedTextColor, TextAnchor.MiddleLeft, false);

            GameObject damperRow = CreateHorizontalRow("DamperModeRow", tabDamperContent.transform, 32f, 4f);
            Button[] damperBtns = new Button[4];
            Image[] damperBgs = new Image[4];
            string[] damperNames = { "Ninguno", "Deslizante", "Péndulo", "ATMD PID" };
            for (int i = 0; i < 4; i++)
            {
                damperBtns[i] = CreateCompactButton($"Damper_{i}", damperRow.transform, damperNames[i], uiFont, 12, SecondaryBtnColor, 0f, 30f, flexible: true);
                damperBgs[i] = damperBtns[i].GetComponent<Image>();
            }

            CreateSliderControl(tabDamperContent.transform, "Masa TMD (kg)", uiFont, SeismicParameters.MinTmdMass, SeismicParameters.MaxTmdMass, SeismicParameters.DefaultTmdMass, out Slider tmdMassSlider, out Text tmdMassValText);
            CreateSliderControl(tabDamperContent.transform, "Rigidez TMD k (N/m)", uiFont, SeismicParameters.MinTmdStiffness, SeismicParameters.MaxTmdStiffness, SeismicParameters.DefaultTmdStiffness, out Slider tmdKSlider, out Text tmdKValText);
            CreateSliderControl(tabDamperContent.transform, "Amortiguamiento c (Ns/m)", uiFont, SeismicParameters.MinTmdDamping, SeismicParameters.MaxTmdDamping, SeismicParameters.DefaultTmdDamping, out Slider tmdCSlider, out Text tmdCValText);

            Button autoTuneBtn = CreateActionButton("Btn_AutoTune", tabDamperContent.transform, "AUTO-SINTONIZAR (DEN HARTOG)", uiFont, new Color(0.08f, 0.50f, 0.42f, 1f), 36f);

            GameObject tuningBadge = CreatePanel("TuningHealthBadge", tabDamperContent.transform, new Color(0.08f, 0.48f, 0.38f, 0.95f), BorderColor);
            tuningBadge.AddComponent<LayoutElement>().preferredHeight = 28f;
            Text tuningHealthTxt = CreateFullStretchText("TuningHealthText", tuningBadge.transform, "SINTONÍA ÓPTIMA", uiFont, 12, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, true);
            Text phaseDiffTxt = CreateStyledText("PhaseDiffText", tabDamperContent.transform, "Desfase Azotea–TMD: --", uiFont, 13, FontStyle.Bold, CyanAccent, TextAnchor.MiddleCenter, false);

            CreateDivider(leftBodyRoot.transform);

            // Visual Options Strip
            GameObject visStrip = CreateHorizontalRow("VisualOptionsStrip", leftBodyRoot.transform, 30f, 6f);
            Toggle trailsToggle = CreateMiniCheckToggle(visStrip.transform, "Trazas", uiFont, false);
            Toggle vectorsToggle = CreateMiniCheckToggle(visStrip.transform, "Vectores", uiFont, false);
            Toggle microShakeToggle = CreateMiniCheckToggle(visStrip.transform, "Shake", uiFont, true);

            CreateDivider(leftBodyRoot.transform);

            // Main Action Buttons
            Button startBtn = CreateActionButton("Btn_IniciarSismo", leftBodyRoot.transform, "INICIAR SISMO", uiFont, PrimaryBtnColor, 44f);
            Button resetBtn = CreateActionButton("Btn_Reiniciar", leftBodyRoot.transform, "REINICIAR ESTRUCTURA", uiFont, SecondaryBtnColor, 38f);
            Button historyBtn = CreateActionButton("Btn_Historial", leftBodyRoot.transform, "HISTORIAL, A/B Y CSV", uiFont, HistoryBtnColor, 38f);

            // =========================================================================
            // 3. RIGHT PANEL: Collapsible Telemetry + Tabbed Lab Instruments (Width 406)
            // =========================================================================
            GameObject rightPanel = CreatePanel("TelemetryPanel", canvasGo.transform, PanelBgColor, BorderColor);
            RectTransform rightRt = rightPanel.GetComponent<RectTransform>();
            rightRt.anchorMin = new Vector2(1f, 1f);
            rightRt.anchorMax = new Vector2(1f, 1f);
            rightRt.pivot = new Vector2(1f, 1f);
            rightRt.anchoredPosition = new Vector2(-16f, -12f);
            rightRt.sizeDelta = new Vector2(406f, 0f);

            VerticalLayoutGroup rightVlg = rightPanel.AddComponent<VerticalLayoutGroup>();
            rightVlg.padding = new RectOffset(14, 14, 12, 12);
            rightVlg.spacing = 8f;
            rightVlg.childControlWidth = true;
            rightVlg.childControlHeight = true;
            rightVlg.childForceExpandHeight = false;
            rightPanel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject rightHeaderRow = CreateHorizontalRow("RightHeaderRow", rightPanel.transform, 28f, 6f);
            CreateStyledText("TelemetryTitle", rightHeaderRow.transform, "TELEMETRÍA E INSTRUMENTACIÓN", uiFont, 15, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Button collapseRightBtn = CreateCompactButton("Btn_CollapseRight", rightHeaderRow.transform, "–", uiFont, 15, SecondaryBtnColor, 30f, 26f, out Text collapseRightTxt);

            GameObject rightBodyRoot = CreateTabContainer("RightPanelBody", rightPanel.transform, 8f);

            // FSM + Structural State Header Strip
            GameObject stateRow = CreateHorizontalRow("StateBannerRow", rightBodyRoot.transform, 42f, 8f);
            GameObject fsmBadgeGo = CreatePanel("FsmBadge", stateRow.transform, new Color(0.06f, 0.45f, 0.56f, 0.95f), BorderColor);
            LayoutElement fsmLe = fsmBadgeGo.AddComponent<LayoutElement>();
            fsmLe.flexibleWidth = 1.25f;
            fsmLe.preferredHeight = 40f;
            Text fsmStateTxt = CreateFullStretchText("FsmText", fsmBadgeGo.transform, "INICIALIZANDO...", uiFont, 12, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, true);

            GameObject structCardGo = CreatePanel("StructuralStateCard", stateRow.transform, new Color(0.05f, 0.24f, 0.18f, 0.94f), BorderColor);
            LayoutElement structLe = structCardGo.AddComponent<LayoutElement>();
            structLe.flexibleWidth = 0.75f;
            structLe.preferredHeight = 40f;
            Text structStateTxt = CreateFullStretchText("StructStateText", structCardGo.transform, "ESTABLE", uiFont, 15, FontStyle.Bold, new Color(0.16f, 0.88f, 0.62f, 1f), TextAnchor.MiddleCenter, true);

            // Twin Mode Comparison Strip
            GameObject twinCompRow = CreatePanel("TwinComparisonStrip", rightBodyRoot.transform, new Color(0.06f, 0.22f, 0.34f, 0.95f), CyanAccent * 0.6f);
            twinCompRow.AddComponent<LayoutElement>().preferredHeight = 32f;
            Text twinCompTxt = CreateFullStretchText("TwinCompText", twinCompRow.transform, "DUAL A vs B", uiFont, 11, FontStyle.Bold, CyanAccent, TextAnchor.MiddleCenter, false);
            twinCompTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            twinCompRow.SetActive(false);

            // Compact Live Metrics Readouts
            Text elapsedTxt = CreateTelemetryRow(rightBodyRoot.transform, "Tiempo", "0.0 / 12.0 s", uiFont);
            Text pgaTxt = CreateTelemetryRow(rightBodyRoot.transform, "Aceleración PGA", "0.00 g", uiFont);
            Text maxDispTxt = CreateTelemetryRow(rightBodyRoot.transform, "Desp. Azotea", "0.00 m", uiFont);
            Text maxDriftTxt = CreateTelemetryRow(rightBodyRoot.transform, "Deriva Máx", "0.00%", uiFont);
            Text fracTxt = CreateTelemetryRow(rightBodyRoot.transform, "Fract. / Colap.", "0/24 (0/6)", uiFont);
            Text survivalTxt = CreateTelemetryRow(rightBodyRoot.transform, "Supervivencia", "0.00 s", uiFont);

            CreateDivider(rightBodyRoot.transform);

            // Right Tabs: Instrumentos vs Energía & Matriz
            GameObject rightTabsRow = CreateHorizontalRow("RightTabs", rightBodyRoot.transform, 32f, 6f);
            Button tabInstBtn = CreateCompactButton("Tab_Instruments", rightTabsRow.transform, "OSCILOSCOPIO / DFT", uiFont, 12, TabColorPlaceholder(), 0f, 30f, flexible: true);
            Button tabEnergyBtn = CreateCompactButton("Tab_EnergyMatrix", rightTabsRow.transform, "ENERGÍA Y MATRIZ", uiFont, 12, TabColorPlaceholder(), 0f, 30f, flexible: true);

            // Tab A: Scientific Vector Instruments
            GameObject tabInstContent = CreateTabContainer("TabContent_Instruments", rightBodyRoot.transform, 6f);

            GameObject oscHeader = CreateHorizontalRow("OscHeader", tabInstContent.transform, 19f, 4f);
            CreateStyledText("OscTitle", oscHeader.transform, "SISMOGRAMA EN VIVO", uiFont, 12, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, false).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Text oscScaleTxt = CreateStyledText("OscScale", oscHeader.transform, "Escala: ±0.25 m", uiFont, 12, FontStyle.Normal, MutedTextColor, TextAnchor.MiddleRight, false);
            oscScaleTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 130f;

            ProceduralWaveformGraph liveWaveform = CreateVectorChart<ProceduralWaveformGraph>("LiveWaveformGraph", tabInstContent.transform, 134f);
            CreateStyledText("OscLegend", tabInstContent.transform, "<color=#22D3EE>■ Mesa</color>  <color=#FACC15>■ Azotea</color>  <color=#FB923C>■ TMD</color>  <color=#F87171>┈ Testigo A</color>", uiFont, 12, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, false);

            GameObject driftHeader = CreateHorizontalRow("DriftHeader", tabInstContent.transform, 19f, 4f);
            CreateStyledText("DriftTitle", driftHeader.transform, "DERIVA ENTREPISO (%)", uiFont, 12, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, false).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            CreateStyledText("DriftThresh", driftHeader.transform, "0.7% IO | 2.0% Col.", uiFont, 11, FontStyle.Normal, MutedTextColor, TextAnchor.MiddleRight, false).gameObject.AddComponent<LayoutElement>().preferredWidth = 140f;

            ProceduralDriftChart liveDrift = CreateVectorChart<ProceduralDriftChart>("LiveDriftChart", tabInstContent.transform, 108f);

            GameObject specHeader = CreateHorizontalRow("SpecHeader", tabInstContent.transform, 19f, 4f);
            CreateStyledText("SpecTitle", specHeader.transform, "ESPECTRO DFT (0.5–6 Hz)", uiFont, 12, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, false).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Text domFreqTxt = CreateStyledText("DomFreqText", specHeader.transform, "Frec. Dom: -- Hz", uiFont, 12, FontStyle.Bold, new Color(0.98f, 0.56f, 0.12f, 1f), TextAnchor.MiddleRight, false);
            domFreqTxt.gameObject.AddComponent<LayoutElement>().preferredWidth = 158f;

            ProceduralSpectrumGraph liveSpectrum = CreateVectorChart<ProceduralSpectrumGraph>("LiveSpectrumGraph", tabInstContent.transform, 90f);

            // Tab B: Energy Balance & N x 4 Integrity Matrix
            GameObject tabEnergyContent = CreateTabContainer("TabContent_EnergyMatrix", rightBodyRoot.transform, 8f);
            Text kinEnergyTxt = CreateTelemetryRow(tabEnergyContent.transform, "Energía Cinética Torre", "0.0 J", uiFont);
            Text tmdEnergyTxt = CreateTelemetryRow(tabEnergyContent.transform, "Energía Disipada TMD", "0.0 J", uiFont);
            Text actMetricsTxt = CreateTelemetryRow(tabEnergyContent.transform, "Actuador ATMD PID", "0.0 N / 0.0 J", uiFont);
            Text maxStressTxt = CreateTelemetryRow(tabEnergyContent.transform, "Estrés Máximo Uniones", "0%", uiFont);

            CreateDivider(tabEnergyContent.transform);
            CreateStyledText("MatrixTitle", tabEnergyContent.transform, "MATRIZ DE INTEGRIDAD (PISOS × COLUMNAS C1–C4)", uiFont, 11, FontStyle.Bold, CyanAccent, TextAnchor.MiddleCenter, false);

            GameObject[] matrixRows = new GameObject[SeismicParameters.MaxFloorCount];
            Image[] matrixCells = new Image[SeismicParameters.MaxFloorCount * 4];
            for (int f = SeismicParameters.MaxFloorCount - 1; f >= 0; f--)
            {
                GameObject mRow = CreateHorizontalRow($"MatrixFloor_{f + 1}", tabEnergyContent.transform, 22f, 6f);
                matrixRows[f] = mRow;

                Text rowLbl = CreateStyledText("Lbl", mRow.transform, $"P{f + 1}", uiFont, 11, FontStyle.Bold, MutedTextColor, TextAnchor.MiddleLeft, false);
                rowLbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 30f;

                for (int c = 0; c < 4; c++)
                {
                    GameObject cellGo = new GameObject($"C{c + 1}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                    cellGo.transform.SetParent(mRow.transform, false);
                    LayoutElement cLe = cellGo.GetComponent<LayoutElement>();
                    cLe.flexibleWidth = 1f;
                    cLe.preferredHeight = 18f;
                    Image cellImg = cellGo.GetComponent<Image>();
                    cellImg.color = new Color(0.08f, 0.72f, 0.65f, 1f);
                    matrixCells[f * 4 + c] = cellImg;
                }
            }

            // =========================================================================
            // 4. BOTTOM CAMERA BAR (Width 940 centered)
            // =========================================================================
            GameObject camBar = CreatePanel("BottomCameraBar", canvasGo.transform, PanelBgColor, BorderColor);
            RectTransform camRt = camBar.GetComponent<RectTransform>();
            camRt.anchorMin = new Vector2(0.5f, 0f);
            camRt.anchorMax = new Vector2(0.5f, 0f);
            camRt.pivot = new Vector2(0.5f, 0f);
            camRt.anchoredPosition = new Vector2(0f, 12f);
            camRt.sizeDelta = new Vector2(960f, 44f);

            HorizontalLayoutGroup camHlg = camBar.AddComponent<HorizontalLayoutGroup>();
            camHlg.padding = new RectOffset(10, 10, 6, 6);
            camHlg.spacing = 6f;
            camHlg.childAlignment = TextAnchor.MiddleCenter;
            camHlg.childControlWidth = true;
            camHlg.childControlHeight = true;
            camHlg.childForceExpandWidth = false;

            string[] camLabels = { "[1] Laboratorio", "[2] Primer Plano TMD", "[3] Perfil Deriva", "[4] Cenital X/Z", "[5] Torres Gemelas" };
            Button[] camBtns = new Button[5];
            Image[] camBgs = new Image[5];
            for (int i = 0; i < 5; i++)
            {
                camBtns[i] = CreateCompactButton($"CamPreset_{i + 1}", camBar.transform, camLabels[i], uiFont, 12, SecondaryBtnColor, 145f, 30f);
                camBgs[i] = camBtns[i].GetComponent<Image>();
            }

            CreateStyledText("CamHint", camBar.transform, "Clic Der: Orbitar | Rueda: Zoom", uiFont, 11, FontStyle.Normal, MutedTextColor, TextAnchor.MiddleRight, false).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            // =========================================================================
            // 5. TOAST NOTIFICATION BANNER
            // =========================================================================
            GameObject toastGo = CreatePanel("ToastBanner", canvasGo.transform, new Color(0.06f, 0.34f, 0.44f, 0.96f), CyanAccent);
            RectTransform toastRt = toastGo.GetComponent<RectTransform>();
            toastRt.anchorMin = new Vector2(0.5f, 0f);
            toastRt.anchorMax = new Vector2(0.5f, 0f);
            toastRt.pivot = new Vector2(0.5f, 0f);
            toastRt.anchoredPosition = new Vector2(0f, 64f);
            toastRt.sizeDelta = new Vector2(820f, 40f);
            Text toastTxt = CreateFullStretchText("ToastText", toastGo.transform, "", uiFont, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, true);
            toastGo.SetActive(false);

            // =========================================================================
            // 6. HISTORY + A/B COMPARATOR + CSV MODAL OVERLAY
            // =========================================================================
            BuildHistoryAndComparatorModal(
                canvasGo.transform,
                uiFont,
                out GameObject historyModalRoot,
                out Transform historyContentContainer,
                out Button closeHistoryBtn,
                out Button exportAllCsvBtn,
                out Button exportSelectedCsvBtn,
                out Text historyFooterText,
                out Text selectedRecordDetailText,
                out ProceduralWaveformGraph historyPreviewGraph,
                out Text abHeaderText,
                out Text abMetricsText);

            // =========================================================================
            // 7. WIRE ALL SERIALIZED FIELDS ON SeismicDashboardView
            // =========================================================================
            SerializedObject viewSo = new SerializedObject(view);
            viewSo.FindProperty("collapseLeftPanelBtn").objectReferenceValue = collapseLeftBtn;
            viewSo.FindProperty("collapseLeftPanelText").objectReferenceValue = collapseLeftTxt;
            viewSo.FindProperty("leftPanelBodyRoot").objectReferenceValue = leftBodyRoot;
            viewSo.FindProperty("collapseRightPanelBtn").objectReferenceValue = collapseRightBtn;
            viewSo.FindProperty("collapseRightPanelText").objectReferenceValue = collapseRightTxt;
            viewSo.FindProperty("rightPanelBodyRoot").objectReferenceValue = rightBodyRoot;

            viewSo.FindProperty("tabSeismicBtn").objectReferenceValue = tabSeismicBtn;
            viewSo.FindProperty("tabStructureBtn").objectReferenceValue = tabStructureBtn;
            viewSo.FindProperty("tabDamperBtn").objectReferenceValue = tabDamperBtn;
            viewSo.FindProperty("tabSeismicContent").objectReferenceValue = tabSeismicContent;
            viewSo.FindProperty("tabStructureContent").objectReferenceValue = tabStructureContent;
            viewSo.FindProperty("tabDamperContent").objectReferenceValue = tabDamperContent;
            viewSo.FindProperty("tabSeismicBg").objectReferenceValue = tabSeismicBtn.GetComponent<Image>();
            viewSo.FindProperty("tabStructureBg").objectReferenceValue = tabStructureBtn.GetComponent<Image>();
            viewSo.FindProperty("tabDamperBg").objectReferenceValue = tabDamperBtn.GetComponent<Image>();

            WriteObjectArray(viewSo.FindProperty("waveTypeButtons"), waveBtns);
            WriteObjectArray(viewSo.FindProperty("waveTypeButtonBgs"), waveBgs);
            viewSo.FindProperty("amplitudeSlider").objectReferenceValue = ampSlider;
            viewSo.FindProperty("amplitudeValueText").objectReferenceValue = ampValText;
            viewSo.FindProperty("frequencySlider").objectReferenceValue = freqSlider;
            viewSo.FindProperty("frequencyValueText").objectReferenceValue = freqValText;
            viewSo.FindProperty("transverseZSlider").objectReferenceValue = zSlider;
            viewSo.FindProperty("transverseZValueText").objectReferenceValue = zValText;

            viewSo.FindProperty("floorCountSlider").objectReferenceValue = floorSlider;
            viewSo.FindProperty("floorCountValueText").objectReferenceValue = floorValText;
            viewSo.FindProperty("breakForceSlider").objectReferenceValue = breakSlider;
            viewSo.FindProperty("breakForceValueText").objectReferenceValue = breakValText;
            viewSo.FindProperty("crossBracingToggle").objectReferenceValue = crossBracingToggle;
            viewSo.FindProperty("crossBracingStatusText").objectReferenceValue = crossBracingStatus;
            viewSo.FindProperty("baseIsolationToggle").objectReferenceValue = baseIsoToggle;
            viewSo.FindProperty("baseIsolationStatusText").objectReferenceValue = baseIsoStatus;
            viewSo.FindProperty("twinTowerToggle").objectReferenceValue = twinToggle;
            viewSo.FindProperty("twinTowerStatusText").objectReferenceValue = twinStatus;

            WriteObjectArray(viewSo.FindProperty("damperModeButtons"), damperBtns);
            WriteObjectArray(viewSo.FindProperty("damperModeButtonBgs"), damperBgs);
            viewSo.FindProperty("tmdMassSlider").objectReferenceValue = tmdMassSlider;
            viewSo.FindProperty("tmdMassValueText").objectReferenceValue = tmdMassValText;
            viewSo.FindProperty("tmdStiffnessSlider").objectReferenceValue = tmdKSlider;
            viewSo.FindProperty("tmdStiffnessValueText").objectReferenceValue = tmdKValText;
            viewSo.FindProperty("tmdDampingSlider").objectReferenceValue = tmdCSlider;
            viewSo.FindProperty("tmdDampingValueText").objectReferenceValue = tmdCValText;
            viewSo.FindProperty("autoTuneButton").objectReferenceValue = autoTuneBtn;
            viewSo.FindProperty("tuningHealthText").objectReferenceValue = tuningHealthTxt;
            viewSo.FindProperty("tuningHealthBadge").objectReferenceValue = tuningBadge.GetComponent<Image>();
            viewSo.FindProperty("phaseDifferenceText").objectReferenceValue = phaseDiffTxt;

            viewSo.FindProperty("trailsToggle").objectReferenceValue = trailsToggle;
            viewSo.FindProperty("vectorsToggle").objectReferenceValue = vectorsToggle;
            viewSo.FindProperty("microShakeToggle").objectReferenceValue = microShakeToggle;
            viewSo.FindProperty("startButton").objectReferenceValue = startBtn;
            viewSo.FindProperty("resetButton").objectReferenceValue = resetBtn;
            viewSo.FindProperty("historyButton").objectReferenceValue = historyBtn;

            WriteObjectArray(viewSo.FindProperty("examPresetButtons"), examPresetBtns);
            WriteObjectArray(viewSo.FindProperty("timeScaleButtons"), timeScaleBtns);
            WriteObjectArray(viewSo.FindProperty("timeScaleButtonBgs"), timeScaleBgs);
            viewSo.FindProperty("pauseButton").objectReferenceValue = pauseBtn;
            viewSo.FindProperty("pauseButtonText").objectReferenceValue = pauseTxt;
            viewSo.FindProperty("pauseButtonBg").objectReferenceValue = pauseBg;
            viewSo.FindProperty("muteButton").objectReferenceValue = muteBtn;
            viewSo.FindProperty("muteButtonText").objectReferenceValue = muteTxt;
            viewSo.FindProperty("muteButtonBg").objectReferenceValue = muteBg;

            WriteObjectArray(viewSo.FindProperty("cameraPresetButtons"), camBtns);
            WriteObjectArray(viewSo.FindProperty("cameraPresetButtonBgs"), camBgs);

            viewSo.FindProperty("fsmStateText").objectReferenceValue = fsmStateTxt;
            viewSo.FindProperty("fsmStateBadgeImage").objectReferenceValue = fsmBadgeGo.GetComponent<Image>();
            viewSo.FindProperty("structuralStateText").objectReferenceValue = structStateTxt;
            viewSo.FindProperty("structuralStateCardImage").objectReferenceValue = structCardGo.GetComponent<Image>();
            viewSo.FindProperty("twinComparisonRow").objectReferenceValue = twinCompRow;
            viewSo.FindProperty("twinComparisonText").objectReferenceValue = twinCompTxt;
            viewSo.FindProperty("elapsedTimeText").objectReferenceValue = elapsedTxt;
            viewSo.FindProperty("pgaValueText").objectReferenceValue = pgaTxt;
            viewSo.FindProperty("maxDisplacementText").objectReferenceValue = maxDispTxt;
            viewSo.FindProperty("maxDriftText").objectReferenceValue = maxDriftTxt;
            viewSo.FindProperty("fracturedJointsText").objectReferenceValue = fracTxt;
            viewSo.FindProperty("survivalTimeText").objectReferenceValue = survivalTxt;

            viewSo.FindProperty("tabInstrumentsBtn").objectReferenceValue = tabInstBtn;
            viewSo.FindProperty("tabEnergyMatrixBtn").objectReferenceValue = tabEnergyBtn;
            viewSo.FindProperty("tabInstrumentsBg").objectReferenceValue = tabInstBtn.GetComponent<Image>();
            viewSo.FindProperty("tabEnergyMatrixBg").objectReferenceValue = tabEnergyBtn.GetComponent<Image>();
            viewSo.FindProperty("tabInstrumentsContent").objectReferenceValue = tabInstContent;
            viewSo.FindProperty("tabEnergyMatrixContent").objectReferenceValue = tabEnergyContent;

            viewSo.FindProperty("liveWaveformGraph").objectReferenceValue = liveWaveform;
            viewSo.FindProperty("oscilloscopeScaleText").objectReferenceValue = oscScaleTxt;
            viewSo.FindProperty("liveDriftChart").objectReferenceValue = liveDrift;
            viewSo.FindProperty("liveSpectrumGraph").objectReferenceValue = liveSpectrum;
            viewSo.FindProperty("dominantFreqText").objectReferenceValue = domFreqTxt;

            viewSo.FindProperty("kineticEnergyText").objectReferenceValue = kinEnergyTxt;
            viewSo.FindProperty("tmdEnergyText").objectReferenceValue = tmdEnergyTxt;
            viewSo.FindProperty("actuatorMetricsText").objectReferenceValue = actMetricsTxt;
            viewSo.FindProperty("maxStressText").objectReferenceValue = maxStressTxt;
            WriteObjectArray(viewSo.FindProperty("matrixFloorRows"), matrixRows);
            WriteObjectArray(viewSo.FindProperty("matrixColumnCells"), matrixCells);

            viewSo.FindProperty("toastRoot").objectReferenceValue = toastGo;
            viewSo.FindProperty("toastText").objectReferenceValue = toastTxt;

            viewSo.FindProperty("historyModalRoot").objectReferenceValue = historyModalRoot;
            viewSo.FindProperty("historyContentContainer").objectReferenceValue = historyContentContainer;
            viewSo.FindProperty("closeHistoryButton").objectReferenceValue = closeHistoryBtn;
            viewSo.FindProperty("exportAllHistoryCsvButton").objectReferenceValue = exportAllCsvBtn;
            viewSo.FindProperty("exportSelectedCsvButton").objectReferenceValue = exportSelectedCsvBtn;
            viewSo.FindProperty("historyFooterText").objectReferenceValue = historyFooterText;
            viewSo.FindProperty("selectedRecordDetailText").objectReferenceValue = selectedRecordDetailText;
            viewSo.FindProperty("historyPreviewGraph").objectReferenceValue = historyPreviewGraph;
            viewSo.FindProperty("abComparisonHeaderText").objectReferenceValue = abHeaderText;
            viewSo.FindProperty("abComparisonMetricsText").objectReferenceValue = abMetricsText;
            viewSo.FindProperty("uiFont").objectReferenceValue = uiFont;

            viewSo.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static void BuildHistoryAndComparatorModal(
            Transform canvasParent,
            Font uiFont,
            out GameObject modalRoot,
            out Transform contentContainer,
            out Button closeBtn,
            out Button exportAllBtn,
            out Button exportSelectedBtn,
            out Text footerText,
            out Text selectedDetailText,
            out ProceduralWaveformGraph previewGraph,
            out Text abHeaderText,
            out Text abMetricsText)
        {
            modalRoot = new GameObject("HistoryModalOverlay", typeof(RectTransform), typeof(Image));
            modalRoot.transform.SetParent(canvasParent, false);
            RectTransform backdropRt = modalRoot.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero; backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero; backdropRt.offsetMax = Vector2.zero;
            modalRoot.GetComponent<Image>().color = new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.84f);

            GameObject card = CreatePanel("HistoryModalCard", modalRoot.transform, new Color(11f / 255f, 18f / 255f, 34f / 255f, 0.98f), CyanAccent * 0.7f);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f); cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(1480f, 820f);

            VerticalLayoutGroup cardVlg = card.AddComponent<VerticalLayoutGroup>();
            cardVlg.padding = new RectOffset(20, 20, 16, 16);
            cardVlg.spacing = 10f;
            cardVlg.childControlWidth = true;
            cardVlg.childControlHeight = true;
            cardVlg.childForceExpandHeight = false;

            // Header bar
            GameObject topBar = CreateHorizontalRow("ModalHeader", card.transform, 40f, 10f);
            CreateStyledText("ModalTitle", topBar.transform, "HISTORIAL CIENTÍFICO, COMPARADOR A/B Y EXPORTACIÓN CSV", uiFont, 18, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            exportSelectedBtn = CreateCompactButton("Btn_ExportSelectedCsv", topBar.transform, "EXPORTAR ENSAYO CSV", uiFont, 12, new Color(0.08f, 0.46f, 0.36f, 1f), 175f, 36f);
            exportAllBtn = CreateCompactButton("Btn_ExportAllCsv", topBar.transform, "EXPORTAR TODO CSV", uiFont, 12, PrimaryBtnColor, 165f, 36f);
            closeBtn = CreateCompactButton("Btn_CloseModal", topBar.transform, "CERRAR [X]", uiFont, 12, new Color(0.65f, 0.18f, 0.22f, 1f), 115f, 36f);

            // Main Split Body: Left 60% List, Right 40% Waveform + A/B Comparator
            GameObject bodyRow = new GameObject("BodySplit", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            bodyRow.transform.SetParent(card.transform, false);
            LayoutElement bodyLe = bodyRow.GetComponent<LayoutElement>();
            bodyLe.flexibleHeight = 1f;
            bodyLe.minHeight = 660f;
            HorizontalLayoutGroup bodyHlg = bodyRow.GetComponent<HorizontalLayoutGroup>();
            bodyHlg.spacing = 14f;
            bodyHlg.childControlWidth = true;
            bodyHlg.childControlHeight = true;

            // Left Column: Table
            GameObject leftCol = new GameObject("HistoryTableColumn", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            leftCol.transform.SetParent(bodyRow.transform, false);
            leftCol.GetComponent<LayoutElement>().flexibleWidth = 1.45f;
            VerticalLayoutGroup lcVlg = leftCol.GetComponent<VerticalLayoutGroup>();
            lcVlg.spacing = 6f;
            lcVlg.childControlWidth = true;
            lcVlg.childControlHeight = true;
            lcVlg.childForceExpandHeight = false;

            GameObject colHeader = CreatePanel("ColHeader", leftCol.transform, new Color(0.11f, 0.18f, 0.30f, 1f), BorderColor);
            colHeader.AddComponent<LayoutElement>().preferredHeight = 32f;
            HorizontalLayoutGroup chHlg = colHeader.AddComponent<HorizontalLayoutGroup>();
            chHlg.padding = new RectOffset(8, 24, 4, 4);
            chHlg.spacing = 6f;
            chHlg.childControlWidth = true;
            chHlg.childControlHeight = true;
            chHlg.childForceExpandWidth = false;

            AddModalHeaderCol(colHeader.transform, "FECHA", 112f, uiFont, TextAnchor.MiddleLeft);
            AddModalHeaderCol(colHeader.transform, "ENSAYO", 155f, uiFont, TextAnchor.MiddleLeft);
            AddModalHeaderCol(colHeader.transform, "TMD", 96f, uiFont, TextAnchor.MiddleCenter);
            AddModalHeaderCol(colHeader.transform, "DESP", 62f, uiFont, TextAnchor.MiddleCenter);
            AddModalHeaderCol(colHeader.transform, "DERIVA", 56f, uiFont, TextAnchor.MiddleCenter);
            AddModalHeaderCol(colHeader.transform, "ROT", 44f, uiFont, TextAnchor.MiddleCenter);
            AddModalHeaderCol(colHeader.transform, "ESTADO", 86f, uiFont, TextAnchor.MiddleCenter);
            AddModalHeaderCol(colHeader.transform, "INSPECT", 120f, uiFont, TextAnchor.MiddleCenter);

            // ScrollRect
            GameObject scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(LayoutElement));
            scrollGo.transform.SetParent(leftCol.transform, false);
            scrollGo.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.15f, 0.96f);
            LayoutElement scrollLe = scrollGo.GetComponent<LayoutElement>();
            scrollLe.flexibleHeight = 1f;
            scrollLe.minHeight = 580f;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped; sr.scrollSensitivity = 32f;

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D), typeof(Image));
            vpGo.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero; vpRt.offsetMax = new Vector2(-16f, 0f);
            vpGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            RectTransform cRt = contentGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f); cRt.anchorMax = new Vector2(1f, 1f); cRt.pivot = new Vector2(0.5f, 1f);
            VerticalLayoutGroup cVlg = contentGo.GetComponent<VerticalLayoutGroup>();
            cVlg.padding = new RectOffset(0, 0, 4, 4); cVlg.spacing = 4f;
            cVlg.childControlWidth = true; cVlg.childControlHeight = true; cVlg.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = vpRt;
            sr.content = cRt;
            contentContainer = contentGo.transform;

            // Right Column: Selected Details + Waveform Replay + A/B Delta Box
            GameObject rightCol = CreatePanel("ComparatorColumn", bodyRow.transform, PanelSubBgColor, BorderColor);
            rightCol.AddComponent<LayoutElement>().flexibleWidth = 1.0f;
            VerticalLayoutGroup rcVlg = rightCol.AddComponent<VerticalLayoutGroup>();
            rcVlg.padding = new RectOffset(16, 16, 14, 14);
            rcVlg.spacing = 10f;
            rcVlg.childControlWidth = true;
            rcVlg.childControlHeight = true;
            rcVlg.childForceExpandHeight = false;

            CreateSectionTitle("ReplayTitle", rightCol.transform, "RE-INSPECCIÓN DE SISMOGRAMA (10 Hz)", uiFont, 13);
            selectedDetailText = CreateStyledText("SelectedDetail", rightCol.transform, "Seleccione una corrida para ver su detalle.", uiFont, 12, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, false);
            selectedDetailText.horizontalOverflow = HorizontalWrapMode.Wrap;
            selectedDetailText.gameObject.AddComponent<LayoutElement>().preferredHeight = 70f;

            previewGraph = CreateVectorChart<ProceduralWaveformGraph>("HistoryPreviewGraph", rightCol.transform, 240f);
            CreateStyledText("HistoryGraphLegend", rightCol.transform, "<color=#22D3EE>■ Mesa</color>  <color=#FACC15>■ Azotea / A</color>  <color=#FB923C>■ TMD</color>  <color=#F87171>┈ Testigo / B</color>", uiFont, 11, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, false);

            CreateDivider(rightCol.transform);
            abHeaderText = CreateStyledText("AbHeader", rightCol.transform, "COMPARADOR A vs. B", uiFont, 13, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, true);
            abHeaderText.gameObject.AddComponent<LayoutElement>().preferredHeight = 24f;

            GameObject abBox = CreatePanel("AbDeltaBox", rightCol.transform, new Color(0.06f, 0.10f, 0.19f, 0.96f), BorderColor);
            abBox.AddComponent<LayoutElement>().preferredHeight = 140f;
            abMetricsText = CreateFullStretchText("AbMetrics", abBox.transform, "-", uiFont, 12, FontStyle.Normal, Color.white, TextAnchor.UpperLeft, false);
            abMetricsText.horizontalOverflow = HorizontalWrapMode.Wrap;

            footerText = CreateStyledText("FooterText", card.transform, "Persistencia JSON Offline", uiFont, 12, FontStyle.Normal, MutedTextColor, TextAnchor.MiddleLeft, false);
            footerText.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;

            modalRoot.SetActive(false);
        }

        private static void AddModalHeaderCol(Transform parent, string label, float width, Font font, TextAnchor align)
        {
            Text t = CreateStyledText($"Hdr_{label}", parent, label, font, 11, FontStyle.Bold, CyanAccent, align, false);
            LayoutElement le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.minWidth = width;
        }

        private static T CreateVectorChart<T>(string name, Transform parent, float height) where T : MaskableGraphic
        {
            GameObject bgGo = CreatePanel(name + "_Frame", parent, new Color(0.03f, 0.06f, 0.12f, 0.96f), BorderColor);
            LayoutElement le = bgGo.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var chartGo = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(T));
            chartGo.transform.SetParent(bgGo.transform, false);
            RectTransform rt = chartGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(6f, 6f); rt.offsetMax = new Vector2(-6f, -6f);

            T comp = chartGo.GetComponent<T>();
            comp.color = Color.white;
            return comp;
        }

        private static GameObject CreateTabContainer(string name, Transform parent, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            VerticalLayoutGroup vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;
            return go;
        }

        private static GameObject CreateHorizontalRow(string name, Transform parent, float height, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            HorizontalLayoutGroup hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            return go;
        }

        private static void CreateVerticalSeparator(Transform parent)
        {
            var sep = new GameObject("Sep", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            sep.transform.SetParent(parent, false);
            sep.GetComponent<Image>().color = BorderColor;
            LayoutElement le = sep.GetComponent<LayoutElement>();
            le.preferredWidth = 2f;
            le.preferredHeight = 34f;
        }

        private static Color TabColorPlaceholder() => new Color(0.11f, 0.16f, 0.27f, 0.95f);

        private static Button CreateCompactButton(
            string name, Transform parent, string label, Font font, int fontSize, Color bgColor, float width, float height, bool flexible = false)
        {
            return CreateCompactButton(name, parent, label, font, fontSize, bgColor, width, height, out _, flexible);
        }

        private static Button CreateCompactButton(
            string name, Transform parent, string label, Font font, int fontSize, Color bgColor, float width, float height, out Text labelText, bool flexible = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(Outline));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            if (flexible) le.flexibleWidth = 1f;
            else { le.preferredWidth = width; le.minWidth = width; }

            Image img = go.GetComponent<Image>();
            img.color = bgColor;
            go.GetComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.16f);

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;

            labelText = CreateFullStretchText("Label", go.transform, label, font, fontSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, true);
            return btn;
        }

        private static void CreateSliderControl(
            Transform parent, string title, Font font, float minVal, float maxVal, float defaultVal, out Slider slider, out Text valueText, bool wholeNumbers = false)
        {
            var container = new GameObject($"Ctrl_{title}", typeof(RectTransform), typeof(VerticalLayoutGroup));
            container.transform.SetParent(parent, false);
            VerticalLayoutGroup vlg = container.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4f; vlg.childControlWidth = true; vlg.childControlHeight = true; vlg.childForceExpandHeight = false;

            GameObject headerRow = CreateHorizontalRow("Hdr", container.transform, 19f, 4f);
            Text lbl = CreateStyledText("Lbl", headerRow.transform, title, font, 12, FontStyle.Normal, MutedTextColor, TextAnchor.MiddleLeft, false);
            lbl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            valueText = CreateStyledText("Val", headerRow.transform, defaultVal.ToString("0.00"), font, 13, FontStyle.Bold, CyanAccent, TextAnchor.MiddleRight, true);
            valueText.gameObject.AddComponent<LayoutElement>().preferredWidth = 96f;

            var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            sliderGo.transform.SetParent(container.transform, false);
            sliderGo.GetComponent<LayoutElement>().preferredHeight = 22f;

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.30f); bgRt.anchorMax = new Vector2(1f, 0.70f);
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color(0.18f, 0.24f, 0.36f, 1f);

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.30f); faRt.anchorMax = new Vector2(1f, 0.70f);
            faRt.offsetMin = Vector2.zero; faRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillArea.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().color = CyanAccent;

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero; haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(8f, 0f); haRt.offsetMax = new Vector2(-8f, 0f);

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleArea.transform, false);
            handleGo.GetComponent<RectTransform>().sizeDelta = new Vector2(16f, 20f);
            Image handleImg = handleGo.GetComponent<Image>();
            handleImg.color = Color.white;

            slider = sliderGo.GetComponent<Slider>();
            slider.minValue = minVal; slider.maxValue = maxVal; slider.wholeNumbers = wholeNumbers; slider.value = defaultVal;
            slider.fillRect = fillRt; slider.handleRect = handleGo.GetComponent<RectTransform>(); slider.targetGraphic = handleImg;
        }

        private static void CreateToggleRow(Transform parent, string title, Font font, bool defaultOn, out Toggle toggle, out Text statusLbl)
        {
            GameObject row = CreatePanel($"ToggleRow_{title}", parent, PanelSubBgColor, BorderColor);
            row.AddComponent<LayoutElement>().preferredHeight = 36f;
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(10, 10, 5, 5); hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false;

            toggle = CreateToggleBox(row.transform, defaultOn);
            CreateStyledText("Title", row.transform, title, font, 12, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft, false).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            statusLbl = CreateStyledText("Status", row.transform, defaultOn ? "ACTIVO" : "OFF", font, 11, FontStyle.Bold, defaultOn ? CyanAccent : MutedTextColor, TextAnchor.MiddleRight, false);
            statusLbl.gameObject.AddComponent<LayoutElement>().preferredWidth = 56f;
        }

        private static Toggle CreateMiniCheckToggle(Transform parent, string label, Font font, bool defaultOn)
        {
            var row = new GameObject($"MiniToggle_{label}", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            row.GetComponent<LayoutElement>().flexibleWidth = 1f;
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6f; hlg.childAlignment = TextAnchor.MiddleCenter; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false;

            Toggle t = CreateToggleBox(row.transform, defaultOn);
            CreateStyledText("Lbl", row.transform, label, font, 11, FontStyle.Bold, MutedTextColor, TextAnchor.MiddleLeft, false);
            return t;
        }

        private static Toggle CreateToggleBox(Transform parent, bool defaultOn)
        {
            var toggleGo = new GameObject("ToggleBox", typeof(RectTransform), typeof(Toggle), typeof(LayoutElement));
            toggleGo.transform.SetParent(parent, false);
            LayoutElement le = toggleGo.GetComponent<LayoutElement>();
            le.preferredWidth = 22f; le.minWidth = 22f; le.preferredHeight = 22f; le.minHeight = 22f;

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image), typeof(Outline));
            bgGo.transform.SetParent(toggleGo.transform, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.12f, 0.18f, 0.29f, 1f);
            bgGo.GetComponent<Outline>().effectColor = CyanAccent * 0.7f;

            var checkGo = new GameObject("Check", typeof(RectTransform), typeof(Image));
            checkGo.transform.SetParent(bgGo.transform, false);
            RectTransform cRt = checkGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.18f, 0.18f); cRt.anchorMax = new Vector2(0.82f, 0.82f);
            cRt.offsetMin = Vector2.zero; cRt.offsetMax = Vector2.zero;
            Image cImg = checkGo.GetComponent<Image>();
            cImg.color = CyanAccent;

            Toggle t = toggleGo.GetComponent<Toggle>();
            t.targetGraphic = bgImg; t.graphic = cImg; t.isOn = defaultOn;
            return t;
        }

        private static Button CreateActionButton(string name, Transform parent, string label, Font font, Color normalColor, float height)
        {
            var btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement), typeof(Outline));
            btnGo.transform.SetParent(parent, false);
            LayoutElement le = btnGo.GetComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            Image img = btnGo.GetComponent<Image>(); img.color = normalColor;
            btnGo.GetComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.18f);
            Button btn = btnGo.GetComponent<Button>(); btn.targetGraphic = img;
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.disabledColor = new Color(0.45f, 0.48f, 0.54f, 0.55f);
            btn.colors = colors;
            CreateFullStretchText("Label", btnGo.transform, label, font, 13, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter, true);
            return btn;
        }

        private static Text CreateTelemetryRow(Transform parent, string label, string initialValue, Font font)
        {
            GameObject row = CreateHorizontalRow($"Metric_{label}", parent, 23f, 6f);
            CreateStyledText("Cap", row.transform, label, font, 13, FontStyle.Normal, MutedTextColor, TextAnchor.MiddleLeft, false).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Text val = CreateStyledText("Val", row.transform, initialValue, font, 13, FontStyle.Bold, CyanAccent, TextAnchor.MiddleRight, true);
            val.gameObject.AddComponent<LayoutElement>().preferredWidth = 176f;
            return val;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color bgColor, Color borderColor)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
            panel.transform.SetParent(parent, false);
            panel.GetComponent<Image>().color = bgColor;
            Outline outline = panel.GetComponent<Outline>();
            outline.effectColor = borderColor;
            outline.effectDistance = new Vector2(1.4f, -1.4f);
            return panel;
        }

        private static void CreateSectionTitle(string name, Transform parent, string text, Font font, int fontSize)
        {
            Text t = CreateStyledText(name, parent, text, font, fontSize, FontStyle.Bold, CyanAccent, TextAnchor.MiddleLeft, true);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 22f;
        }

        private static void CreateDivider(Transform parent)
        {
            var div = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            div.transform.SetParent(parent, false);
            div.GetComponent<Image>().color = new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.22f);
            div.GetComponent<LayoutElement>().preferredHeight = 1.5f;
        }

        private static Text CreateStyledText(
            string name, Transform parent, string content, Font font, int fontSize, FontStyle style, Color color, TextAnchor alignment, bool addShadow)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text txt = go.GetComponent<Text>();
            txt.font = font; txt.fontSize = fontSize; txt.fontStyle = style;
            txt.color = color; txt.alignment = alignment;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.supportRichText = true;
            txt.text = content;
            if (addShadow)
            {
                Shadow sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
                sh.effectDistance = new Vector2(1.2f, -1.2f);
            }
            return txt;
        }

        private static Text CreateFullStretchText(
            string name, Transform parent, string content, Font font, int fontSize, FontStyle style, Color color, TextAnchor alignment, bool addShadow)
        {
            Text txt = CreateStyledText(name, parent, content, font, fontSize, style, color, alignment, addShadow);
            RectTransform rt = txt.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(6f, 2f); rt.offsetMax = new Vector2(-6f, -2f);
            return txt;
        }

        private static void EnsureEventSystem()
        {
            EventSystem existing = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (existing != null) return;

            var esGo = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            InputSystemUIInputModule uiModule = esGo.AddComponent<InputSystemUIInputModule>();
            if (uiModule.actionsAsset == null) uiModule.AssignDefaultActions();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif
        }

        private static void WireController(
            SeismicSimulationController controller,
            BuildingRig rig,
            SimulationRepository repository,
            SeismicDashboardView dashboardView,
            StructuralStressVisualizer stressVisualizer,
            SafetyBeaconVisual safetyBeaconVisual,
            FractureVfxController vfxController,
            LaboratoryCameraRig cameraRig,
            ProceduralSeismicAudio seismicAudio)
        {
            SerializedObject ctrlSo = new SerializedObject(controller);
            ctrlSo.FindProperty("buildingRig").objectReferenceValue = rig;
            ctrlSo.FindProperty("repository").objectReferenceValue = repository;
            ctrlSo.FindProperty("dashboardView").objectReferenceValue = dashboardView;
            ctrlSo.FindProperty("stressVisualizer").objectReferenceValue = stressVisualizer;
            ctrlSo.FindProperty("safetyBeaconVisual").objectReferenceValue = safetyBeaconVisual;
            ctrlSo.FindProperty("fractureVfxController").objectReferenceValue = vfxController;
            ctrlSo.FindProperty("cameraRig").objectReferenceValue = cameraRig;
            ctrlSo.FindProperty("seismicAudio").objectReferenceValue = seismicAudio;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WriteObjectArray<T>(SerializedProperty arrayProp, T[] items) where T : UnityEngine.Object
        {
            arrayProp.arraySize = items != null ? items.Length : 0;
            for (int i = 0; i < arrayProp.arraySize; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static Transform CreateMountPoint(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static Renderer CreateVisualBox(string name, Transform parent, Vector3 localPos, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null && material != null) rend.sharedMaterial = material;
            return rend;
        }

        private static Transform CreateVisualCylinder(string name, Transform parent, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            Collider col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            Renderer rend = go.GetComponent<Renderer>();
            if (rend != null && material != null) rend.sharedMaterial = material;
            return go.transform;
        }

        private static Font ResolveSafeFont()
        {
            Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin != null) return builtin;
            return Font.CreateDynamicFontFromOSFont("Segoe UI", 16);
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                if (string.Equals(existing[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    existing[i].enabled = true;
                    EditorBuildSettings.scenes = existing;
                    return;
                }
            }

            var updated = new List<EditorBuildSettingsScene>(existing) { new EditorBuildSettingsScene(scenePath, true) };
            EditorBuildSettings.scenes = updated.ToArray();
        }

        private static int AuditSerializedReferences(params UnityEngine.Object[] targets)
        {
            int nullReferences = 0;
            for (int i = 0; i < targets.Length; i++)
            {
                UnityEngine.Object target = targets[i];
                if (target == null)
                {
                    Debug.LogError($"[SeismicSimulatorBuilder] Auditoría: objeto raíz índice {i} es nulo.");
                    nullReferences++;
                    continue;
                }

                SerializedObject so = new SerializedObject(target);
                SerializedProperty prop = so.GetIterator();
                bool enterChildren = true;
                bool isControlTower = target is BuildingTower tower && tower.IsControlTower;
                while (prop.NextVisible(enterChildren))
                {
                    enterChildren = true;
                    if (prop.propertyType == SerializedPropertyType.ObjectReference &&
                        prop.name != "m_Script" &&
                        prop.objectReferenceValue == null)
                    {
                        if (isControlTower && prop.propertyPath == "tmdUnit")
                        {
                            continue;
                        }

                        Debug.LogError($"[SeismicSimulatorBuilder] Referencia nula detectada en {target.GetType().Name}.{prop.propertyPath}");
                        nullReferences++;
                    }
                }
            }

            return nullReferences;
        }

        private static void MarkHierarchyDirty(GameObject root)
        {
            if (root == null) return;
            Component[] components = root.GetComponentsInChildren<Component>(true);
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] != null)
                {
                    EditorUtility.SetDirty(components[i]);
                }
            }
        }
    }
}
