using UnityEngine;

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
    
    // Empezamos en Tercera Persona por defecto (modo 2)
    private int currentMode = 2; // 0 = First, 1 = Shoulder, 2 = Third

    private void Start()
    {
        input = GetComponentInParent<PlayerInputHandler>();
        ApplyMode();
    }

    private void Update()
    {
        // 1. Teclas del teclado numérico (1, 2, 3)
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.digit1Key.wasPressedThisFrame && currentMode != 0) { currentMode = 0; ApplyMode(); }
            else if (kb.digit2Key.wasPressedThisFrame && currentMode != 1) { currentMode = 1; ApplyMode(); }
            else if (kb.digit3Key.wasPressedThisFrame && currentMode != 2) { currentMode = 2; ApplyMode(); }
        }

        // 2. Rueda del ratón (scroll)
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0f || scroll < 0f)
            {
                CycleMode();
            }
        }

        // 3. Fallbacks del antiguo PlayerInputHandler (útil para gamepads si estaban en las InputActions)
        if (input != null)
        {
            if (input.CamCyclePressed) CycleMode();
            else if (input.CamFirstPressed && currentMode != 0) { currentMode = 0; ApplyMode(); }
            else if (input.CamShoulderPressed && currentMode != 1) { currentMode = 1; ApplyMode(); }
            else if (input.CamThirdPressed && currentMode != 2) { currentMode = 2; ApplyMode(); }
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
