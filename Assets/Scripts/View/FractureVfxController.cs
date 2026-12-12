using UnityEngine;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Controlador 100% procedural de VFX en escena 3D:
    /// - Partículas de polvo de hormigón y chispas metálicas en el punto exacto de fractura.
    /// - Trazadores de trayectoria (TrailRenderer) opcionales en azoteas y bloque TMD.
    /// - Vectores 3D opcionales de fuerza inercial de azotea y fuerza reactiva del TMD.
    /// </summary>
    public class FractureVfxController : MonoBehaviour
    {
        private ParticleSystem dustParticleSystem;
        private ParticleSystem sparkParticleSystem;
        private Texture2D softParticleTexture;
        private Material particleMaterial;
        private Material inertialArrowMaterial;
        private Material reactiveArrowMaterial;

        private TrailRenderer protectedRoofTrail;
        private TrailRenderer controlRoofTrail;
        private TrailRenderer tmdTrail;

        private Transform inertialArrowRoot;
        private Transform inertialShaft;
        private Transform inertialHead;
        private Transform reactiveArrowRoot;
        private Transform reactiveShaft;
        private Transform reactiveHead;

        private bool trailsEnabled;
        private bool vectorsEnabled;

        private void Awake()
        {
            CreateProceduralParticleSystems();
            CreateProceduralForceArrows();
        }

        private void OnDestroy()
        {
            if (softParticleTexture != null) Destroy(softParticleTexture);
            if (particleMaterial != null) Destroy(particleMaterial);
            if (inertialArrowMaterial != null) Destroy(inertialArrowMaterial);
            if (reactiveArrowMaterial != null) Destroy(reactiveArrowMaterial);
        }

        public void RebindTrailTargets(Transform protectedRoof, Transform controlRoof, Transform tmdMass)
        {
            protectedRoofTrail = EnsureTrailOnTarget(protectedRoof, "Trail_ProtectedRoof", new Color(0.98f, 0.80f, 0.12f, 0.9f), new Color(0.98f, 0.40f, 0.10f, 0f), 0.11f);
            controlRoofTrail = EnsureTrailOnTarget(controlRoof, "Trail_ControlRoof", new Color(0.98f, 0.28f, 0.28f, 0.85f), new Color(0.98f, 0.12f, 0.12f, 0f), 0.11f);
            tmdTrail = EnsureTrailOnTarget(tmdMass, "Trail_TmdMass", new Color(0.13f, 0.83f, 0.93f, 0.9f), new Color(0.13f, 0.83f, 0.93f, 0f), 0.09f);

            ApplyTrailsEnabledState();
        }

        public void SetTrailsEnabled(bool enabled)
        {
            trailsEnabled = enabled;
            ApplyTrailsEnabledState();
            if (!enabled)
            {
                ClearTrails();
            }
        }

        public void ClearTrails()
        {
            if (protectedRoofTrail != null) protectedRoofTrail.Clear();
            if (controlRoofTrail != null) controlRoofTrail.Clear();
            if (tmdTrail != null) tmdTrail.Clear();
        }

        public void ClearAllVfx()
        {
            ClearTrails();
            if (dustParticleSystem != null)
            {
                dustParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (sparkParticleSystem != null)
            {
                sparkParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (inertialArrowRoot != null) inertialArrowRoot.gameObject.SetActive(false);
            if (reactiveArrowRoot != null) reactiveArrowRoot.gameObject.SetActive(false);
        }

        public void SetVectorsEnabled(bool enabled)
        {
            vectorsEnabled = enabled;
            if (!enabled)
            {
                if (inertialArrowRoot != null) inertialArrowRoot.gameObject.SetActive(false);
                if (reactiveArrowRoot != null) reactiveArrowRoot.gameObject.SetActive(false);
            }
        }

        public void UpdateForceVectors(Vector3 roofOrigin, Vector3 roofInertialForce, Vector3 tmdOrigin, Vector3 tmdReactiveForce)
        {
            if (!vectorsEnabled)
            {
                return;
            }

            UpdateArrowTransform(inertialArrowRoot, inertialShaft, inertialHead, roofOrigin + Vector3.up * 0.25f, roofInertialForce * 0.035f);
            UpdateArrowTransform(reactiveArrowRoot, reactiveShaft, reactiveHead, tmdOrigin + Vector3.up * 0.45f, tmdReactiveForce * 0.008f);
        }

        public void EmitFractureBurst(Vector3 worldPos)
        {
            if (dustParticleSystem != null)
            {
                dustParticleSystem.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                dustParticleSystem.transform.position = worldPos;
                dustParticleSystem.Play();
            }

            if (sparkParticleSystem != null)
            {
                sparkParticleSystem.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                sparkParticleSystem.transform.position = worldPos;
                sparkParticleSystem.Play();
            }
        }

        private void ApplyTrailsEnabledState()
        {
            if (protectedRoofTrail != null) protectedRoofTrail.emitting = trailsEnabled;
            if (controlRoofTrail != null) controlRoofTrail.emitting = trailsEnabled;
            if (tmdTrail != null) tmdTrail.emitting = trailsEnabled;
        }

        private TrailRenderer EnsureTrailOnTarget(Transform target, string childName, Color startColor, Color endColor, float width)
        {
            if (target == null)
            {
                return null;
            }

            Transform existing = target.Find(childName);
            GameObject trailGo = existing != null ? existing.gameObject : new GameObject(childName);
            if (existing == null)
            {
                trailGo.transform.SetParent(target, false);
                trailGo.transform.localPosition = Vector3.zero;
            }

            TrailRenderer tr = trailGo.GetComponent<TrailRenderer>();
            if (tr == null)
            {
                tr = trailGo.AddComponent<TrailRenderer>();
            }

            tr.time = 2.4f;
            tr.minVertexDistance = 0.04f;
            tr.startWidth = width;
            tr.endWidth = 0.01f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.sharedMaterial = EnsureParticleMaterial();

            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
                new[] { new GradientAlphaKey(startColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            tr.colorGradient = grad;
            tr.emitting = trailsEnabled;
            return tr;
        }

        private void CreateProceduralParticleSystems()
        {
            Material mat = EnsureParticleMaterial();

            // 1. Concrete dust cloud
            var dustGo = new GameObject("VFX_ConcreteDust");
            dustGo.transform.SetParent(transform, false);
            dustParticleSystem = dustGo.AddComponent<ParticleSystem>();
            dustParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var dMain = dustParticleSystem.main;
            dMain.playOnAwake = false;
            dMain.loop = false;
            dMain.duration = 1f;
            dMain.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            dMain.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
            dMain.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            dMain.startColor = new Color(0.78f, 0.80f, 0.84f, 0.65f);
            dMain.gravityModifier = 0.25f;
            dMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var dEmission = dustParticleSystem.emission;
            dEmission.enabled = true;
            dEmission.rateOverTime = 0f;
            dEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });

            var dShape = dustParticleSystem.shape;
            dShape.shapeType = ParticleSystemShapeType.Sphere;
            dShape.radius = 0.14f;

            var dSize = dustParticleSystem.sizeOverLifetime;
            dSize.enabled = true;
            dSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(1f, 1.6f)));

            var dRend = dustParticleSystem.GetComponent<ParticleSystemRenderer>();
            dRend.sharedMaterial = mat;
            dustParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // 2. Metallic steel shear sparks
            var sparkGo = new GameObject("VFX_SteelSparks");
            sparkGo.transform.SetParent(transform, false);
            sparkParticleSystem = sparkGo.AddComponent<ParticleSystem>();
            sparkParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var sMain = sparkParticleSystem.main;
            sMain.playOnAwake = false;
            sMain.loop = false;
            sMain.duration = 1f;
            sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            sMain.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.5f);
            sMain.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            sMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.30f, 1f), new Color(1f, 0.42f, 0.08f, 1f));
            sMain.gravityModifier = 1.15f;
            sMain.simulationSpace = ParticleSystemSimulationSpace.World;

            var sEmission = sparkParticleSystem.emission;
            sEmission.enabled = true;
            sEmission.rateOverTime = 0f;
            sEmission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

            var sShape = sparkParticleSystem.shape;
            sShape.shapeType = ParticleSystemShapeType.Sphere;
            sShape.radius = 0.08f;

            var sRend = sparkParticleSystem.GetComponent<ParticleSystemRenderer>();
            sRend.sharedMaterial = mat;
            sparkParticleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void CreateProceduralForceArrows()
        {
            inertialArrowMaterial = BuildArrow("Arrow_RoofInertialForce", new Color(0.98f, 0.35f, 0.18f, 1f), out inertialArrowRoot, out inertialShaft, out inertialHead);
            reactiveArrowMaterial = BuildArrow("Arrow_TmdReactiveForce", new Color(0.13f, 0.83f, 0.93f, 1f), out reactiveArrowRoot, out reactiveShaft, out reactiveHead);
            SetVectorsEnabled(false);
        }

        private Material BuildArrow(string name, Color color, out Transform root, out Transform shaft, out Transform head)
        {
            var rootGo = new GameObject(name);
            rootGo.transform.SetParent(transform, false);
            root = rootGo.transform;

            Material unlitMat = EnsureUnlitArrowMaterial(color);

            GameObject shaftGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaftGo.name = "Shaft";
            shaftGo.transform.SetParent(root, false);
            Destroy(shaftGo.GetComponent<Collider>());
            shaftGo.GetComponent<Renderer>().sharedMaterial = unlitMat;
            shaft = shaftGo.transform;

            GameObject headGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            headGo.name = "Head";
            headGo.transform.SetParent(root, false);
            Destroy(headGo.GetComponent<Collider>());
            headGo.GetComponent<Renderer>().sharedMaterial = unlitMat;
            head = headGo.transform;
            return unlitMat;
        }

        private static void UpdateArrowTransform(Transform root, Transform shaft, Transform head, Vector3 origin, Vector3 vector)
        {
            if (root == null || shaft == null || head == null)
            {
                return;
            }

            if (!IsFiniteVector(origin) || !IsFiniteVector(vector))
            {
                root.gameObject.SetActive(false);
                return;
            }

            float rawMag = vector.magnitude;
            if (rawMag < 0.08f)
            {
                root.gameObject.SetActive(false);
                return;
            }

            float mag = Mathf.Min(2.8f, rawMag);
            root.gameObject.SetActive(true);
            Vector3 dir = vector / rawMag;
            root.position = origin;
            root.rotation = Quaternion.FromToRotation(Vector3.up, dir);

            float shaftLen = Mathf.Max(0.06f, mag - 0.18f);
            shaft.localPosition = new Vector3(0f, shaftLen * 0.5f, 0f);
            shaft.localScale = new Vector3(0.065f, shaftLen * 0.5f, 0.065f);

            head.localPosition = new Vector3(0f, shaftLen + 0.09f, 0f);
            head.localRotation = Quaternion.Euler(0f, 45f, 0f);
            head.localScale = new Vector3(0.16f, 0.18f, 0.16f);
        }

        private static bool IsFiniteVector(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
                   !float.IsNaN(v.y) && !float.IsInfinity(v.y) &&
                   !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }

        private Material EnsureParticleMaterial()
        {
            if (particleMaterial != null)
            {
                return particleMaterial;
            }

            if (softParticleTexture == null)
            {
                softParticleTexture = CreateSoftCircleTexture();
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            particleMaterial = new Material(shader);
            if (particleMaterial.HasProperty("_BaseMap")) particleMaterial.SetTexture("_BaseMap", softParticleTexture);
            if (particleMaterial.HasProperty("_MainTex")) particleMaterial.SetTexture("_MainTex", softParticleTexture);
            if (particleMaterial.HasProperty("_Surface")) particleMaterial.SetFloat("_Surface", 1f);
            if (particleMaterial.HasProperty("_Color")) particleMaterial.SetColor("_Color", Color.white);
            if (particleMaterial.HasProperty("_BaseColor")) particleMaterial.SetColor("_BaseColor", Color.white);
            return particleMaterial;
        }

        private static Material EnsureUnlitArrowMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        private static Texture2D CreateSoftCircleTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            float half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            tex.Apply();
            return tex;
        }
    }
}
