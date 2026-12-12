using System;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SeismicSimulator.View
{
    /// <summary>
    /// Cámara orbital de ingeniería con suavizado exponencial, bloqueo automático sobre UI,
    /// micro-shake opcional ante fracturas y 5 presets rápidos (teclas 1..5 o botones UI).
    /// Compatible con Unity 6 Input System y Legacy Input.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class LaboratoryCameraRig : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private float orbitSensitivity = 0.24f;
        [SerializeField] private float panSensitivity = 0.015f;
        [SerializeField] private float zoomSensitivity = 1.6f;
        [SerializeField] private float minDistance = 4.5f;
        [SerializeField] private float maxDistance = 34.0f;
        [SerializeField] private float smoothSpeed = 10.0f;

        private float targetYaw = -14f;
        private float targetPitch = 14f;
        private float targetDistance = 17.5f;
        private float targetFov = 36f;
        private Vector3 targetPivot = new Vector3(0f, 4.1f, 0f);

        private float currentYaw;
        private float currentPitch;
        private float currentDistance;
        private float currentFov;
        private Vector3 currentPivot;

        private int activePresetIndex;
        private float dynamicRoofFocusY = 7.5f;
        private bool microShakeEnabled = true;
        private float shakeMagnitude;

        public event Action<int> OnPresetChangedByHotkey;

        public int ActivePresetIndex => activePresetIndex;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
            }

            ApplyPreset(0, immediate: true);
        }

        private void Update()
        {
            HandleKeyboardShortcuts();
            HandleMouseOrbitPanZoom();
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            float t = 1f - Mathf.Exp(-smoothSpeed * dt);

            if (activePresetIndex == 1)
            {
                targetPivot.y = dynamicRoofFocusY;
            }

            currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, t);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, t);
            currentDistance = Mathf.Lerp(currentDistance, targetDistance, t);
            currentFov = Mathf.Lerp(currentFov, targetFov, t);
            currentPivot = Vector3.Lerp(currentPivot, targetPivot, t);

            Quaternion rot = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 desiredPos = currentPivot - (rot * Vector3.forward) * currentDistance;

            if (shakeMagnitude > 0.001f)
            {
                float sx = (Mathf.PerlinNoise(Time.unscaledTime * 42f, 0f) - 0.5f) * 2f;
                float sy = (Mathf.PerlinNoise(0f, Time.unscaledTime * 42f) - 0.5f) * 2f;
                desiredPos += new Vector3(sx, sy, 0f) * shakeMagnitude;
                shakeMagnitude = Mathf.MoveTowards(shakeMagnitude, 0f, dt * 0.85f);
            }

            transform.position = desiredPos;
            transform.rotation = rot;

            if (targetCamera != null)
            {
                targetCamera.fieldOfView = currentFov;
            }
        }

        public void SetRoofFocusY(float roofWorldY)
        {
            dynamicRoofFocusY = roofWorldY + 0.55f;
        }

        public void SetMicroShakeEnabled(bool enabled)
        {
            microShakeEnabled = enabled;
            if (!enabled)
            {
                shakeMagnitude = 0f;
            }
        }

        public void TriggerMicroShake(float intensity = 0.16f)
        {
            if (!microShakeEnabled)
            {
                return;
            }

            shakeMagnitude = Mathf.Clamp(Mathf.Max(shakeMagnitude, intensity), 0f, 0.35f);
        }

        public void ApplyPreset(int presetIndex, bool immediate = false)
        {
            activePresetIndex = Mathf.Clamp(presetIndex, 0, 4);

            switch (activePresetIndex)
            {
                case 0: // [1] Vista Laboratorio
                    targetYaw = -14f;
                    targetPitch = 14f;
                    targetDistance = 17.5f;
                    targetPivot = new Vector3(0f, 4.1f, 0f);
                    targetFov = 36f;
                    break;

                case 1: // [2] Primer Plano TMD
                    targetYaw = -18f;
                    targetPitch = 15f;
                    targetDistance = 6.2f;
                    targetPivot = new Vector3(0f, dynamicRoofFocusY, 0f);
                    targetFov = 34f;
                    break;

                case 2: // [3] Perfil Ortogonal (Lectura de Deriva)
                    targetYaw = 0f;
                    targetPitch = 1.5f;
                    targetDistance = 24.5f;
                    targetPivot = new Vector3(0f, 4.2f, 0f);
                    targetFov = 22f;
                    break;

                case 3: // [4] Cenital (Torsión X/Z)
                    targetYaw = 0f;
                    targetPitch = 78f;
                    targetDistance = 15.0f;
                    targetPivot = new Vector3(0f, 4.0f, 0f);
                    targetFov = 38f;
                    break;

                case 4: // [5] Encuadre Torres Gemelas
                    targetYaw = 0f;
                    targetPitch = 11f;
                    targetDistance = 21.0f;
                    targetPivot = new Vector3(0f, 4.3f, 0f);
                    targetFov = 38f;
                    break;
            }

            if (immediate)
            {
                currentYaw = targetYaw;
                currentPitch = targetPitch;
                currentDistance = targetDistance;
                currentPivot = targetPivot;
                currentFov = targetFov;

                Quaternion rot = Quaternion.Euler(currentPitch, currentYaw, 0f);
                transform.position = currentPivot - (rot * Vector3.forward) * currentDistance;
                transform.rotation = rot;
                if (targetCamera != null)
                {
                    targetCamera.fieldOfView = currentFov;
                }
            }
        }

        private void HandleKeyboardShortcuts()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame) TriggerHotkeyPreset(0);
            else if (kb.digit2Key.wasPressedThisFrame) TriggerHotkeyPreset(1);
            else if (kb.digit3Key.wasPressedThisFrame) TriggerHotkeyPreset(2);
            else if (kb.digit4Key.wasPressedThisFrame) TriggerHotkeyPreset(3);
            else if (kb.digit5Key.wasPressedThisFrame) TriggerHotkeyPreset(4);
#else
            if (Input.GetKeyDown(KeyCode.Alpha1)) TriggerHotkeyPreset(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) TriggerHotkeyPreset(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) TriggerHotkeyPreset(2);
            else if (Input.GetKeyDown(KeyCode.Alpha4)) TriggerHotkeyPreset(3);
            else if (Input.GetKeyDown(KeyCode.Alpha5)) TriggerHotkeyPreset(4);
#endif
        }

        private void TriggerHotkeyPreset(int index)
        {
            ApplyPreset(index);
            OnPresetChangedByHotkey?.Invoke(index);
        }

        private void HandleMouseOrbitPanZoom()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 delta = mouse.delta.ReadValue();
            float scrollY = mouse.scroll.ReadValue().y * 0.01f;

            if (mouse.rightButton.isPressed)
            {
                targetYaw += delta.x * orbitSensitivity;
                targetPitch = Mathf.Clamp(targetPitch - delta.y * orbitSensitivity, -10f, 86f);
            }

            if (mouse.middleButton.isPressed)
            {
                Quaternion rot = Quaternion.Euler(currentPitch, currentYaw, 0f);
                Vector3 right = rot * Vector3.right;
                Vector3 up = rot * Vector3.up;
                targetPivot -= (right * delta.x + up * delta.y) * panSensitivity;
                targetPivot.y = Mathf.Clamp(targetPivot.y, 0.5f, 12.0f);
            }

            if (Mathf.Abs(scrollY) > 0.001f)
            {
                targetDistance = Mathf.Clamp(targetDistance - scrollY * zoomSensitivity, minDistance, maxDistance);
            }
#else
            if (Input.GetMouseButton(1))
            {
                targetYaw += Input.GetAxis("Mouse X") * (orbitSensitivity * 18f);
                targetPitch = Mathf.Clamp(targetPitch - Input.GetAxis("Mouse Y") * (orbitSensitivity * 18f), -10f, 86f);
            }

            if (Input.GetMouseButton(2))
            {
                Quaternion rot = Quaternion.Euler(currentPitch, currentYaw, 0f);
                Vector3 right = rot * Vector3.right;
                Vector3 up = rot * Vector3.up;
                targetPivot -= (right * Input.GetAxis("Mouse X") + up * Input.GetAxis("Mouse Y")) * (panSensitivity * 22f);
                targetPivot.y = Mathf.Clamp(targetPivot.y, 0.5f, 12.0f);
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.001f)
            {
                targetDistance = Mathf.Clamp(targetDistance - scroll * (zoomSensitivity * 6f), minDistance, maxDistance);
            }
#endif
        }
    }
}
