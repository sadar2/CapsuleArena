using UnityEngine;
using CapsuleArena.Core.Settings; // Para CameraSettingsStore

/// <summary>
/// Puente entre PlayerInputHandler (ratón/joystick) y Cinemachine 3.
/// Rota el objeto 'CameraTargets' basándose en el Input para que el 
/// 'Third Person Follow' de Cinemachine orbite a su alrededor de forma nativa.
/// </summary>
public class CinemachineInputBridge : MonoBehaviour
{
    [Tooltip("El transform 'CameraTargets' que está asignado a Tracking Target en Cinemachine.")]
    [SerializeField] private Transform cameraTargets;

    [Header("Ajustes de Sensibilidad")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float pitchMin = -60f;
    [SerializeField] private float pitchMax = 80f;
    [SerializeField] private float smoothing = 8f;
    [SerializeField] private bool invertY = false;
    [SerializeField] private float maxMouseDelta = 80f;

    private PlayerInputHandler inputHandler;
    private float yaw;
    private float pitch;
    private Vector2 smoothDelta = Vector2.zero;

    private void Start()
    {
        // Buscamos el PlayerInputHandler en este objeto o en los padres
        inputHandler = GetComponentInParent<PlayerInputHandler>();
        
        if (cameraTargets != null)
        {
            Vector3 angles = cameraTargets.eulerAngles;
            yaw = angles.y;
            pitch = angles.x;
            if (pitch > 180f) pitch -= 360f;
        }

        // Si es nuestro jugador (local) o no estamos en red, bloqueamos el ratón para jugar
        var netObj = GetComponentInParent<Unity.Netcode.NetworkObject>();
        if (netObj == null || netObj.IsOwner)
        {
            CapsuleArena.Core.Platform.MobilePlay.ApplyCursorForGameplay();
        }
    }

    private void Update()
    {
        if (inputHandler == null || cameraTargets == null) return;

        // Leemos el input que viene de PlayerInputHandler (PC o Móvil)
        Vector2 raw = inputHandler.Look;
        bool isStick = inputHandler.IsLookFromStick;
        bool isMouseDelta = !isStick && (Mathf.Abs(raw.x) > 1f || Mathf.Abs(raw.y) > 1f);

        // Clampeo de seguridad para evitar saltos locos de ratón
        if (isMouseDelta)
        {
            raw.x = Mathf.Clamp(raw.x, -maxMouseDelta, maxMouseDelta);
            raw.y = Mathf.Clamp(raw.y, -maxMouseDelta, maxMouseDelta);
        }

        float pitchMultiplier = isStick ? 0.75f : 1f;
        float my = (invertY ? -raw.y : raw.y) * pitchMultiplier;

        float speedMultiplier = CameraSettingsStore.SensitivityMultiplier;
        float deltaScale = isMouseDelta ? 0.02f : 1f;
        
        Vector2 targetDelta = new Vector2(raw.x, my) * (mouseSensitivity * speedMultiplier) * deltaScale;

        if (Time.frameCount % 30 == 0 && (raw.sqrMagnitude > 0.01f || targetDelta.sqrMagnitude > 0.01f))
        {
            Debug.Log($"[CinemachineInputBridge] raw={raw} isStick={isStick} isMouseDelta={isMouseDelta} targetDelta={targetDelta} pitch={pitch} yaw={yaw}");
        }

        // Suavizado (Smoothing)
        if (targetDelta.sqrMagnitude < 1e-8f)
        {
            smoothDelta = Vector2.MoveTowards(smoothDelta, Vector2.zero, 40f * Time.deltaTime);
            if (smoothDelta.sqrMagnitude < 1e-6f) smoothDelta = Vector2.zero;
        }
        else
        {
            smoothDelta = Vector2.Lerp(smoothDelta, targetDelta, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
        }

        // Acumular rotación
        if (smoothDelta.sqrMagnitude > 1e-8f)
        {
            yaw += smoothDelta.x;
            pitch -= smoothDelta.y;
            pitch = Mathf.Clamp(pitch, pitchMin, pitchMax);
        }

        // Aplicamos la rotación matemática pura al CameraTargets.
        // Como Cinemachine ThirdPersonFollow está siguiendo a CameraTargets,
        // al rotarlo nosotros, la cámara orbitará automáticamente.
        cameraTargets.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    /// <summary>
    /// Reinicia la orientación acumulada de la cámara para alinearla con la rotación de aparición (spawn o saque de centro).
    /// </summary>
    /// <param name="spawnFacing">Rotación horizontal del jugador hacia el campo rival.</param>
    public void ResetLookToSpawn(Quaternion spawnFacing)
    {
        yaw = spawnFacing.eulerAngles.y;
        pitch = 0f;
        smoothDelta = Vector2.zero;

        if (cameraTargets != null)
        {
            cameraTargets.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
