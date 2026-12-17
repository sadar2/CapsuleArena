using Gameplay.Match.Hazards;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PROPÓSITO:
/// Controlador orbital de cámara (Yaw y Pitch) para la perspectiva del jugador.
/// Gestiona la rotación horizontal (Yaw sobre el pivot de la cámara) y vertical (Pitch sobre el transform
/// de la cámara física), suavizado con amortiguación exponencial (smoothing), protección contra picos
/// de cursor (lock/alt-tab) y efectos de sacudida sísmica (<see cref="ApplyEarthquakeShake"/>) durante
/// eventos de terremoto en la arena.
///
/// DÓNDE SE COLOCA (UNITY):
/// Adjunto al objeto pivot orbital de la cámara (comúnmente llamado <c>Cameras</c> o <c>CameraPivot</c>)
/// situado en la jerarquía del prefab del jugador (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
/// El transform de la cámara real (<c>MainCamera</c>) debe asignarse en el campo <see cref="cameraTransform"/>.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="cameraTransform"/>: Transform de la cámara real hija que recibe la inclinación vertical (Pitch).
/// - <see cref="PlayerInputHandler"/>: Localizado automáticamente en el padre para leer la entrada de mirada (<c>Look</c>).
/// - <see cref="ArenaHazardRuntime"/>: Consulta el estado global del peligro ambiental para aplicar el efecto de terremoto.
/// - <see cref="CapsuleArena.Core.Platform.MobilePlay.IsTouchPlay"/>: Ajusta el bloqueo y visibilidad del cursor según plataforma.
/// </summary>
public class CameraController : MonoBehaviour
{
    [Tooltip("Transform de la cámara real (MainCamera) que rota en el eje Pitch (X local).")]
    [SerializeField] private Transform cameraTransform;

    [Tooltip("Sensibilidad multiplicadora de la rotación de cámara.")]
    [SerializeField] private float mouseSensitivity = 2f;

    [Tooltip("Límite inferior de inclinación vertical en grados (mirar hacia abajo).")]
    [SerializeField] private float pitchMin = -60f;

    [Tooltip("Límite superior de inclinación vertical en grados (mirar hacia arriba).")]
    [SerializeField] private float pitchMax = 80f;

    [Tooltip("Suavizado aplicado a la entrada de cámara; valores más pequeños implican mayor reactividad.")]
    [SerializeField] private float smoothing = 8f;

    [Tooltip("Invertir el eje vertical (mirada arriba/abajo).")]
    [SerializeField] private bool invertY = false;

    [Header("Earthquake Shake")]
    [Tooltip("Amplitud máxima del temblor de cámara durante el peligro de terremoto de arena.")]
    [SerializeField] private float earthquakeShakeIntensity = 0.045f;

    [Tooltip("Frecuencia temporal del ruido Perlin aplicado a la sacudida de pantalla.")]
    [SerializeField] private float earthquakeShakeFrequency = 32f;

    [Header("Safety")]
    [Tooltip("Umbral máximo de delta para evitar giros descontrolados al capturar el cursor o cambiar de ventana.")]
    [SerializeField] private float maxMouseDelta = 80f;

    [Tooltip("Zona muerta para descartar micro-movimientos espurios.")]
    [SerializeField] private float lookDeadzone = 0.001f;

    private float yaw;
    private float pitch;

    /// <summary>Rotación horizontal (Yaw) de la cámara en el mundo.</summary>
    public Quaternion YawRotation => Quaternion.Euler(0f, yaw, 0f);

    /// <summary>Ángulo horizontal Yaw actual en grados.</summary>
    public float CurrentYaw => yaw;

    /// <summary>Ángulo vertical Pitch actual en grados.</summary>
    public float CurrentPitch => pitch;

    // Buffer de entrada suavizada mediante amortiguación exponencial
    private Vector2 smoothDelta = Vector2.zero;

    // Entrada puntual recibida vía OnLook (SendMessage / PlayerInput Invoke)
    private Vector2 lookInput;

    // Referencia al PlayerInputHandler del jugador para lectura directa
    private PlayerInputHandler inputHandler;

    /// <summary>
    /// Configura el estado inicial del cursor según la plataforma (móvil vs escritorio)
    /// y sincroniza los ángulos iniciales de Yaw y Pitch con la orientación actual del rig.
    /// </summary>
    private void Start()
    {
        if (CapsuleArena.Core.Platform.MobilePlay.IsTouchPlay)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        SyncYawPitchFromTransforms();
        inputHandler = GetComponentInParent<PlayerInputHandler>();
    }

    /// <summary>
    /// Sincroniza la orientación de la cámara con la rotación del cuerpo del jugador al activarse
    /// (por ejemplo, tras el spawn de red para evitar desorientación instantánea).
    /// </summary>
    private void OnEnable()
    {
        var body = GetComponentInParent<PlayerMotor>();
        if (body != null)
            ResetLookToSpawn(body.transform.rotation);
        else
            SyncYawPitchFromTransforms();
    }

    /// <summary>
    /// Restablece el Yaw y Pitch a una rotación de spawn dada y limpia los deltas acumulados.
    /// </summary>
    /// <param name="spawnRotation">Rotación autoritativa de spawn del jugador.</param>
    public void ResetLookToSpawn(Quaternion spawnRotation)
    {
        yaw = spawnRotation.eulerAngles.y;
        pitch = 0f;
        smoothDelta = Vector2.zero;
        lookInput = Vector2.zero;

        if (inputHandler == null)
            inputHandler = GetComponentInParent<PlayerInputHandler>();
        inputHandler?.ClearLook();

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    /// <summary>
    /// Extrae los valores iniciales de rotación Euler de los componentes de escena.
    /// </summary>
    private void SyncYawPitchFromTransforms()
    {
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        if (cameraTransform != null)
        {
            pitch = cameraTransform.localEulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
        }
    }

    /// <summary>
    /// Procesa la entrada acumulada, aplica escalado de píxeles/stick, clamping de seguridad,
    /// suavizado exponencial y rota los transforms respectivos de Yaw y Pitch.
    /// 
    /// FLUJO Y POR QUÃ‰:
    /// - Prioriza <see cref="lookInput"/> (disparado por callback de Input System) y como respaldo
    ///   consulta <see cref="PlayerInputHandler.Look"/>.
    /// - Si la magnitud excede 1, se trata de un delta de ratón/táctil en píxeles y se aplica
    ///   un factor de escala atenuado (0.02) y un clamp de seguridad (<see cref="maxMouseDelta"/>).
    /// - Aplica suavizado exponencial mediante <c>Vector2.Lerp</c> con decaimiento temporal.
    /// - Actualiza <see cref="yaw"/> sobre este transform y <see cref="pitch"/> sobre <see cref="cameraTransform"/>.
    /// </summary>
    private void Update()
    {
        if (inputHandler == null)
            inputHandler = GetComponentInParent<PlayerInputHandler>();

        Vector2 raw = Vector2.zero;
        if (inputHandler != null && inputHandler.Look.sqrMagnitude > lookDeadzone * lookDeadzone)
        {
            raw = inputHandler.Look;
        }
        else if (lookInput.sqrMagnitude > lookDeadzone * lookDeadzone)
        {
            raw = lookInput;
        }

        bool isStick = (inputHandler != null && inputHandler.IsLookFromStick);
        bool isMouseDelta = !isStick && (Mathf.Abs(raw.x) > 1f || Mathf.Abs(raw.y) > 1f);

        // Unconditional debug to check if CameraController is alive and linked
        if (raw.sqrMagnitude > 0.001f || isStick || (Time.frameCount % 60 == 0)) 
        {
            Debug.Log($"[CameraDebug] Cam:{gameObject.name} HasHandler:{inputHandler != null} raw:{raw} stick:{isStick} lookInp:{lookInput}");
        }

        if (isMouseDelta)
        {
            raw.x = Mathf.Clamp(raw.x, -maxMouseDelta, maxMouseDelta);
            raw.y = Mathf.Clamp(raw.y, -maxMouseDelta, maxMouseDelta);
        }

        float pitchMultiplier = isStick ? 0.75f : 1f;
        float my = (invertY ? -raw.y : raw.y) * pitchMultiplier;
        float speedMultiplier = CapsuleArena.Core.Settings.CameraSettingsStore.SensitivityMultiplier;

        // Escalado canónico de Fase 11:
        // - Para ratón o panel táctil (magnitud > 1): delta en píxeles por frame -> deltaScale = 0.02f
        // - Para joystick analógico de Gamepad (magnitud <= 1 o isStick): valor normalizado [-1, 1] -> deltaScale = 1.0f (exacto como en Fase 11)
        float deltaScale = isMouseDelta ? 0.02f : 1f;
        Vector2 targetDelta = new Vector2(raw.x, my) * (mouseSensitivity * speedMultiplier) * deltaScale;

        if (targetDelta.sqrMagnitude < 1e-8f)
        {
            smoothDelta = Vector2.MoveTowards(smoothDelta, Vector2.zero, 40f * Time.deltaTime);
            if (smoothDelta.sqrMagnitude < 1e-6f)
                smoothDelta = Vector2.zero;
        }
        else
        {
            smoothDelta = Vector2.Lerp(smoothDelta, targetDelta, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
        }

        if (smoothDelta.sqrMagnitude > 1e-8f)
        {
            yaw += smoothDelta.x;
            pitch -= smoothDelta.y;
            pitch = Mathf.Clamp(pitch, pitchMin, pitchMax);
        }

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        lookInput = Vector2.zero;
    }

    /// <summary>
    /// Manejador de eventos para esquemas que emplean SendMessage o Invoke desde PlayerInput.
    /// </summary>
    /// <param name="value">Valor del delta de mirada.</param>
    public void OnLook(InputValue value)
    {
        lookInput = value.Get<Vector2>();
    }

    /// <summary>
    /// En la fase tardía del frame, evalúa y aplica efectos de vibración o sacudida ambiental.
    /// </summary>
    private void LateUpdate()
    {
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        ApplyEarthquakeShake();
    }

    /// <summary>
    /// Aplica un desplazamiento rápido en los ejes locales X e Y de la cámara simulando una sacudida
    /// de terremoto sísmico cuando la arena activa desata el peligro de rocas/terremoto.
    /// 
    /// FLUJO Y POR QUÃ‰:
    /// - Comprueba si <see cref="ArenaHazardRuntime.Unique"/> corresponde a <see cref="UniqueScenarioHazard.Rocks"/>
    ///   y si la fase de aviso previo ha concluido (<c>!ArenaHazardRuntime.UniqueWarning</c>).
    /// - Utiliza <see cref="Mathf.PerlinNoise"/> con muestras no correlacionadas para generar un desplazamiento
    ///   orgánico y continuo a alta frecuencia.
    /// - Si el peligro concluye, restaura <c>cameraTransform.localPosition</c> a <see cref="Vector3.zero"/>.
    /// </summary>
    private void ApplyEarthquakeShake()
    {
        if (cameraTransform == null)
            return;

        bool isEarthquake = ArenaHazardRuntime.Unique == UniqueScenarioHazard.Rocks
                            && !ArenaHazardRuntime.UniqueWarning;

        if (isEarthquake)
        {
            float t = Time.time * earthquakeShakeFrequency;
            float offsetX = (Mathf.PerlinNoise(t, 0.25f) - 0.5f) * 2f * earthquakeShakeIntensity;
            float offsetY = (Mathf.PerlinNoise(0.75f, t) - 0.5f) * 2f * earthquakeShakeIntensity;
            cameraTransform.localPosition = new Vector3(offsetX, offsetY, 0f);
        }
        else if (cameraTransform.localPosition != Vector3.zero)
        {
            cameraTransform.localPosition = Vector3.zero;
        }
    }
}