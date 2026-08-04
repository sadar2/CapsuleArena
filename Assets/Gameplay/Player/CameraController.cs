using UnityEngine;
using UnityEngine.InputSystem;

// Mouse look compatible con el nuevo Input System.
// A�ade este script al pivot de la c�mara (objeto que rota en yaw) y asigna la MainCamera a cameraTransform.
public class CameraController : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform; // la c�mara real (MainCamera)
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float pitchMin = -60f;
    [SerializeField] private float pitchMax = 80f;
    [SerializeField]
    [Tooltip("Suavizado aplicado a la entrada de c�mara; valores peque�os = m�s reactivo")]
    private float smoothing = 8f;
    [SerializeField] private bool invertY = false;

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
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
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
        if (lookInput != Vector2.zero)
        {
            raw = lookInput;
        }
        else if (inputHandler != null && inputHandler.Look != Vector2.zero)
        {
            raw = inputHandler.Look;
        }
        else
        {
            // Sin entrada: no hacemos nada (evita llamar a Input.GetAxis que lanza excepciones)
            raw = Vector2.zero;
        }

        // Detectar si proviene del rat�n (valores de delta suelen ser mayores que 1)
        bool isMouseDelta = Mathf.Abs(raw.x) > 1f || Mathf.Abs(raw.y) > 1f;

        // Ajuste de escala: los valores de mouse.delta del Input System suelen ser grandes (p�xels/frame)
        float deltaScale = isMouseDelta ? 0.02f : 1f;

        float my = invertY ? raw.y : raw.y;
        Vector2 targetDelta = new Vector2(raw.x, my) * mouseSensitivity * deltaScale;
        smoothDelta = Vector2.Lerp(smoothDelta, targetDelta, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

        yaw += smoothDelta.x;
        pitch -= smoothDelta.y;
        pitch = Mathf.Clamp(pitch, pitchMin, pitchMax);

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        if (cameraTransform != null)
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

        // Limpiar la entrada puntual recibida por OnLook para evitar acumulaci�n
        lookInput = Vector2.zero;
    }

    // Handler para el nuevo Input System si enlazas la acci�n Look al GameObject con este componente
    public void OnLook(InputValue value)
    {
        lookInput = value.Get<Vector2>();
    }
}