using UnityEngine;

namespace SeismicSimulator.View
{
    /// <summary>
    /// Controla las balizas luminosas de seguridad en las esquinas de la mesa sísmica:
    /// cian tenue en espera, ámbar parpadeante durante el sismo y rojo de alarma al detectar fracturas.
    /// </summary>
    public class SafetyBeaconVisual : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Renderer[] beaconRenderers;

        private MaterialPropertyBlock propertyBlock;
        private bool isRunningActive;
        private bool hasFractureAlarm;

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();
            ApplyColor(new Color(0.08f, 0.55f, 0.65f, 1f), new Color(0.05f, 0.35f, 0.45f, 1f));
        }

        private void Update()
        {
            if (beaconRenderers == null || beaconRenderers.Length == 0)
            {
                return;
            }

            if (hasFractureAlarm)
            {
                float flash = Mathf.Sin(Time.unscaledTime * 14f) > 0f ? 1.8f : 0.2f;
                ApplyColor(new Color(0.95f, 0.15f, 0.15f, 1f), new Color(1.0f, 0.10f, 0.08f, 1f) * flash);
            }
            else if (isRunningActive)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
                ApplyColor(new Color(0.98f, 0.62f, 0.08f, 1f), new Color(1.0f, 0.56f, 0.04f, 1f) * (0.4f + 1.3f * pulse));
            }
            else
            {
                ApplyColor(new Color(0.08f, 0.65f, 0.72f, 1f), new Color(0.04f, 0.32f, 0.38f, 1f));
            }
        }

        public void SetBeaconState(bool running, bool fractureAlarm)
        {
            isRunningActive = running;
            hasFractureAlarm = fractureAlarm;
        }

        private void ApplyColor(Color albedo, Color emission)
        {
            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            for (int i = 0; i < beaconRenderers.Length; i++)
            {
                Renderer r = beaconRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, albedo);
                propertyBlock.SetColor(ColorId, albedo);
                propertyBlock.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
