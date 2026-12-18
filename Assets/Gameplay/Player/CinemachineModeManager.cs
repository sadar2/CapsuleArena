using Unity.Cinemachine;
using UnityEngine;
using Gameplay.Match.Hazards;

/// <summary>
/// Gestor de modos de cámara para Cinemachine.
/// Enciende y apaga las cámaras virtuales; el CinemachineBrain se encarga 
/// automáticamente de hacer las transiciones suaves (blending) entre ellas.
/// </summary>
public class CinemachineModeManager : MonoBehaviour
{
    [Tooltip("Asigna aquí el GameObject de la cámara de Primera Persona (CM_FirstPerson)")]
    [SerializeField] private GameObject firstPersonCam;
    
    [Tooltip("Asigna aquí el GameObject de la cámara Sobre el Hombro (CM_ShoulderPerson)")]
    [SerializeField] private GameObject shoulderCam;
    
    [Tooltip("Asigna aquí el GameObject de la cámara de Tercera Persona (CM_ThirdPerson)")]
    [SerializeField] private GameObject thirdPersonCam;

    private PlayerInputHandler input;
    private Gameplay.Match.PlayerInputBinder inputBinder;
    private Unity.Netcode.NetworkObject netObj;
    private CinemachineBrain _brain;
    private bool _wasRocksActive;
    private float _earthquakeShakeUntil = -1f;
    private float _earthquakeShakeSeed;
    
    // Empezamos en Tercera Persona por defecto (modo 2)
    private int currentMode = 2; // 0 = First, 1 = Shoulder, 2 = Third

    private void OnEnable()
    {
        if (_brain == null)
            _brain = GetComponentInChildren<CinemachineBrain>(true);
        if (netObj == null)
            netObj = GetComponentInParent<Unity.Netcode.NetworkObject>();
        if (_earthquakeShakeSeed == 0f)
            _earthquakeShakeSeed = (GetInstanceID() & 0xFFFF) * 0.137f;

        ArenaHazardRuntime.OnChanged += HandleHazardChanged;
        CinemachineCore.CameraUpdatedEvent.AddListener(HandleCameraUpdated);
        HandleHazardChanged();
    }

    private void OnDisable()
    {
        ArenaHazardRuntime.OnChanged -= HandleHazardChanged;
        CinemachineCore.CameraUpdatedEvent.RemoveListener(HandleCameraUpdated);
        _wasRocksActive = false;
        _earthquakeShakeUntil = -1f;
    }

    private void Start()
    {
        input = GetComponentInParent<PlayerInputHandler>();
        inputBinder = GetComponentInParent<Gameplay.Match.PlayerInputBinder>();
        netObj = GetComponentInParent<Unity.Netcode.NetworkObject>();
        if (_brain == null)
            _brain = GetComponentInChildren<CinemachineBrain>(true);
        ApplyMode();
    }

    private void HandleHazardChanged()
    {
        bool rocksActive = ArenaHazardGameplay.RocksActive;
        if (rocksActive && !_wasRocksActive)
        {
            var tuning = HazardSettings.ResolveTuning();
            float dur = tuning != null ? Mathf.Max(0f, tuning.earthquakeShakeDuration) : 2f;
            _earthquakeShakeUntil = dur > 0f ? Time.time + dur : -1f;
        }
        else if (!rocksActive)
        {
            _earthquakeShakeUntil = -1f;
        }

        _wasRocksActive = rocksActive;
    }

    private void HandleCameraUpdated(CinemachineBrain brain)
    {
        if (!enabled || _brain == null || brain != _brain)
            return;
        if (netObj != null && netObj.IsSpawned && !netObj.IsOwner)
            return;
        if (!ArenaHazardGameplay.RocksActive || Time.time >= _earthquakeShakeUntil)
            return;
        if (Time.timeScale <= 0f || Gameplay.Match.GameStateManager.IsFrozenNow)
            return;

        var tuning = HazardSettings.ResolveTuning();
        float duration = tuning != null ? Mathf.Max(0.1f, tuning.earthquakeShakeDuration) : 2f;
        float intensity = tuning != null ? Mathf.Max(0f, tuning.earthquakeShakeIntensity) : 0.12f;
        if (intensity <= 0f)
            return;

        float freq = tuning != null ? Mathf.Max(0.1f, tuning.earthquakeShakeFrequency) : 26f;
        float remaining = Mathf.Clamp01((_earthquakeShakeUntil - Time.time) / duration);
        float envelope = Mathf.Min(1f, remaining * 4f);
        float t = Time.time * freq + _earthquakeShakeSeed;
        float offsetX = (Mathf.PerlinNoise(t, 0.25f) - 0.5f) * 2f * intensity * envelope;
        float offsetY = (Mathf.PerlinNoise(0.75f, t) - 0.5f) * 2f * intensity * envelope;

        Transform camT = brain.transform;
        camT.position += camT.rotation * new Vector3(offsetX, offsetY, 0f);
    }

    private bool AllowsKeyboardMouse()
    {
        if (input != null && input.IsDrivenByMobile)
            return false;

        var nm = Unity.Netcode.NetworkManager.Singleton;
        if (nm != null && nm.IsListening)
            return netObj == null || netObj.IsOwner;

        if (inputBinder == null)
            return true;

        return inputBinder.Owner == Gameplay.Match.PlayerInputBinder.InputOwner.KeyboardMouse
            || inputBinder.Owner == Gameplay.Match.PlayerInputBinder.InputOwner.Global;
    }

    private void Update()
    {
        // En online, impedir que un proxy remoto procese entradas de cámara
        if (netObj != null && netObj.IsSpawned && !netObj.IsOwner)
            return;

        // 1. Entradas filtradas por propietario desde PlayerInputHandler (1, 2, 3, Tab, botón Y del mando)
        if (input != null)
        {
            if (input.CamCyclePressed) CycleMode();
            else if (input.CamFirstPressed && currentMode != 0) { currentMode = 0; ApplyMode(); }
            else if (input.CamShoulderPressed && currentMode != 1) { currentMode = 1; ApplyMode(); }
            else if (input.CamThirdPressed && currentMode != 2) { currentMode = 2; ApplyMode(); }
        }

        // 2. Rueda del ratón (y respaldo de teclas 1/2/3 solo si no hay PlayerInputHandler),
        //    restringido exclusivamente al propietario con teclado y ratón
        if (AllowsKeyboardMouse())
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0f || scroll < 0f)
                {
                    CycleMode();
                }
            }

            if (input == null)
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame && currentMode != 0) { currentMode = 0; ApplyMode(); }
                    else if (kb.digit2Key.wasPressedThisFrame && currentMode != 1) { currentMode = 1; ApplyMode(); }
                    else if (kb.digit3Key.wasPressedThisFrame && currentMode != 2) { currentMode = 2; ApplyMode(); }
                }
            }
        }
    }

    /// <summary>
    /// Cambia a la siguiente cámara (usado por el móvil, gamepad y rueda del ratón).
    /// </summary>
    public void CycleMode()
    {
        currentMode = (currentMode + 1) % 3;
        ApplyMode();
    }

    private void ApplyMode()
    {
        Debug.Log($"[CinemachineModeManager] Cambiando a cámara modo: {currentMode}");

        if (firstPersonCam == null || shoulderCam == null || thirdPersonCam == null)
        {
            Debug.LogWarning("[CinemachineModeManager] Faltan cámaras por asignar en el Inspector del objeto 'Cameras'. Arrástralas desde tu jerarquía.");
        }

        // Al encender una cámara y apagar las demás, Cinemachine realiza 
        // la interpolación cinemática (blending) de forma automática.
        if (firstPersonCam != null) firstPersonCam.SetActive(currentMode == 0);
        if (shoulderCam != null) shoulderCam.SetActive(currentMode == 1);
        if (thirdPersonCam != null) thirdPersonCam.SetActive(currentMode == 2);
    }

    /// <summary>
    /// Apaga todas las cámaras (usado en multijugador para desactivar la visión de clones remotos).
    /// </summary>
    public void DisableAllCameras()
    {
        if (firstPersonCam != null) firstPersonCam.SetActive(false);
        if (shoulderCam != null) shoulderCam.SetActive(false);
        if (thirdPersonCam != null) thirdPersonCam.SetActive(false);
    }
}
