using Gameplay.Match.Hazards;
using UnityEngine;
using UnityEngine.InputSystem;

// Mouse look compatible con el nuevo Input System.
// Añade este script al pivot de la cámara (objeto que rota en yaw) y asigna la MainCamera a cameraTransform.
public class CameraController : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform; // la cámara real (MainCamera)
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float pitchMin = -60f;
    [SerializeField] private float pitchMax = 80f;
    [SerializeField]
    [Tooltip("Suavizado aplicado a la entrada de cámara; valores pequeños = más reactivo")]
    private float smoothing = 8f;
    [SerializeField] private bool invertY = false;

    [Header("Earthquake Shake")]
    [SerializeField] private float earthquakeShakeIntensity = 0.045f;
    [SerializeField] private float earthquakeShakeFrequency = 32f;

    [Header("Safety")]
    [SerializeField]
    [Tooltip("Evita picos al lockear el cursor (mouse.delta enorme → órbita infinita).")]
    private float maxMouseDelta = 80f;
    [SerializeField] private float lookDeadzone = 0.001f;

    private float yaw;
    private float pitch;

    // buffer de entrada suavizada
    private Vector2 smoothDelta = Vector2.zero;

    // entrada puntual desde OnLook (Input System SendMessage / PlayerInput Invoke)
    private Vector2 lookInput;

    // referencia al PlayerInputHandler si quieres leer Look directamente
    private PlayerInputHandler inputHandler;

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

    private void OnEnable()
    {
        // Cuando la camara se activa tras el spawn de red, alinear yaw al cuerpo.
        var body = GetComponentInParent<PlayerMotor>();
        if (body != null)
            ResetLookToSpawn(body.transform.rotation);
        else
            SyncYawPitchFromTransforms();
    }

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

    private void Update()
    {
        // Recolectar entrada: prioridad OnLook -> PlayerInputHandler.Look -> sin fallback legacy
        Vector2 raw = Vector2.zero;
        if (lookInput.sqrMagnitude > lookDeadzone * lookDeadzone)
        {
            raw = lookInput;
        }
        else if (inputHandler != null && inputHandler.Look.sqrMagnitude > lookDeadzone * lookDeadzone)
        {
            raw = inputHandler.Look;
        }

        // Detectar si proviene del ratón (valores de delta suelen ser mayores que 1)
        bool isMouseDelta = Mathf.Abs(raw.x) > 1f || Mathf.Abs(raw.y) > 1f;

        // Clamp de picos (lock cursor / alt-tab) que dejaban smoothDelta enorme.
        if (isMouseDelta)
        {
            raw.x = Mathf.Clamp(raw.x, -maxMouseDelta, maxMouseDelta);
            raw.y = Mathf.Clamp(raw.y, -maxMouseDelta, maxMouseDelta);
        }

        // Ajuste de escala: los valores de mouse.delta del Input System suelen ser grandes (píxels/frame)
        float deltaScale = isMouseDelta ? 0.02f : 1f;

        float my = invertY ? raw.y : raw.y;
        Vector2 targetDelta = new Vector2(raw.x, my) * mouseSensitivity * deltaScale;

        if (targetDelta.sqrMagnitude < 1e-8f)
        {
            // Decaimiento rápido a cero (evita órbita residual del Lerp).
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

        // Limpiar la entrada puntual recibida por OnLook para evitar acumulación
        lookInput = Vector2.zero;
    }

    // Handler para el nuevo Input System si enlazas la acción Look al GameObject con este componente
    public void OnLook(InputValue value)
    {
        lookInput = value.Get<Vector2>();
    }

    private void LateUpdate()
    {
        ApplyEarthquakeShake();
    }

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
