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

    private const float MouseDeltaScale = 0.02f;
    private const float StickReferenceFps = 60f;
    private const float StickPitchMultiplier = 0.75f;

    private PlayerInputHandler inputHandler;
    private float yaw;
    private float pitch;
    private float targetYaw;
    private float targetPitch;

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
            targetYaw = yaw;
            targetPitch = pitch;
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
        bool isMouse = !isStick;

        // Clampeo de seguridad para evitar saltos bruscos de ratón (lock/alt-tab)
        if (isMouse)
        {
            raw.x = Mathf.Clamp(raw.x, -maxMouseDelta, maxMouseDelta);
            raw.y = Mathf.Clamp(raw.y, -maxMouseDelta, maxMouseDelta);
        }

        float pitchMultiplier = isStick ? StickPitchMultiplier : 1f;
        float my = (invertY ? -raw.y : raw.y) * pitchMultiplier;
        float speedMultiplier = CameraSettingsStore.SensitivityMultiplier;

        // Ratón: desplazamiento ya es delta por frame (sin Time.deltaTime).
        // Stick / táctil: velocidad normalizada escalada por Time.deltaTime con 60 FPS de referencia.
        float scale = isMouse
            ? mouseSensitivity * speedMultiplier * MouseDeltaScale
            : mouseSensitivity * speedMultiplier * (Time.deltaTime * StickReferenceFps);

        targetYaw += raw.x * scale;
        targetPitch = Mathf.Clamp(targetPitch - my * scale, pitchMin, pitchMax);

        // Suavizado exponencial sobre el ángulo objetivo (conserva el desplazamiento total sin depender de FPS)
        if (smoothing > 0f)
        {
            float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);
            yaw = Mathf.Lerp(yaw, targetYaw, t);
            pitch = Mathf.Lerp(pitch, targetPitch, t);
        }
        else
        {
            yaw = targetYaw;
            pitch = targetPitch;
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
        targetYaw = yaw;
        targetPitch = pitch;

        if (cameraTargets != null)
        {
            cameraTargets.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
