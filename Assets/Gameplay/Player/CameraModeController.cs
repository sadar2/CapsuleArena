using UnityEngine;

public class CameraModeController : MonoBehaviour
{
    public enum CamMode { First = 0, Shoulder = 1, Third = 2 }

    [Header("References")]
    [SerializeField] private PlayerInputHandler input;
    [SerializeField] private Transform rig;              // el objeto "Cameras" (pivot que se mueve)
    [SerializeField] private Transform firstTarget;      // FirstPerson transform
    [SerializeField] private Transform shoulderTarget;   // ShoulderPerson transform
    [SerializeField] private Transform thirdTarget;      // ThirdPerson transform

    [Header("Smoothing")]
    [SerializeField] private float positionSmooth = 12f;

    [Header("Mode")]
    [SerializeField] private CamMode currentMode = CamMode.Third;

    private Transform CurrentTarget =>
        currentMode == CamMode.First ? firstTarget :
        currentMode == CamMode.Shoulder ? shoulderTarget :
        thirdTarget;

    private void Reset()
    {
        rig = transform;
    }

    private void Awake()
    {
        if (input == null)
            input = GetComponentInParent<PlayerInputHandler>();
        if (rig == null)
            rig = transform;
    }

    private void Start() {
        SnapToCurrentTarget();
    }

    private void OnEnable()
    {
        SnapToCurrentTarget();
    }

    public void SnapToCurrentTarget()
    {
        var target = CurrentTarget;
        if (target == null || rig == null) return;
        rig.position = target.position;
        // No pisar yaw del CameraController: solo posicion del follow.
    }

    public CamMode CurrentMode => currentMode;

    public void CycleMode()
    {
        currentMode = (CamMode)(((int)currentMode + 1) % 3);
    }

    private void Update()
    {
        if (input == null) return;

        // Selección directa por teclado
        if (input.CamFirstPressed) currentMode = CamMode.First;
        if (input.CamShoulderPressed) currentMode = CamMode.Shoulder;
        if (input.CamThirdPressed) currentMode = CamMode.Third;

        // Ciclo por gamepad (North)
        if (input.CamCyclePressed)
        {
            CycleMode();
        }

        DetectCapsuleClick();
    }

    private void DetectCapsuleClick()
    {
        // Solo actuar si el cursor no está bloqueado (móvil, simulador, o prueba en editor)
        if (Cursor.lockState == CursorLockMode.Locked)
            return;

        var net = GetComponentInParent<Unity.Netcode.NetworkObject>();
        if (net != null && net.IsSpawned && !net.IsOwner)
            return;

        bool clickBegan = false;
        Vector2 screenPos = Vector2.zero;

        // 1. Toque en pantalla táctil (Android / Device Simulator)
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        if (ts != null)
        {
            foreach (var touch in ts.touches)
            {
                if (touch == null) continue;
                var phase = touch.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.Began || touch.press.wasPressedThisFrame)
                {
                    clickBegan = true;
                    screenPos = touch.position.ReadValue();
                    break;
                }
            }
        }

        // 2. Ratón en Editor / PC
        if (!clickBegan && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
        {
            clickBegan = true;
            screenPos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
        }

        if (!clickBegan)
            return;

        // Si el clic cayó sobre UI interactiva tradicional de Unity EventSystem, ignorar
        if (UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
            return;

        Camera cam = GetComponentInChildren<Camera>();
        if (cam == null)
            cam = Camera.main;
        if (cam == null)
            return;

        Ray ray = cam.ScreenPointToRay(screenPos);
        var rootTransform = transform.root;
        var colliders = rootTransform.GetComponentsInChildren<Collider>();

        // Comprobar si el rayo impacta en la cápsula o colliders del jugador
        for (int i = 0; i < colliders.Length; i++)
        {
            var col = colliders[i];
            if (col != null && !col.isTrigger && col.Raycast(ray, out _, 50f))
            {
                CycleMode();
                return;
            }
        }

        // Si estamos en primera persona (la cámara está dentro de la cápsula y no impacta por fuera),
        // tocar la zona inferior-central (su propio cuerpo) cicla a tercera persona
        if (currentMode == CamMode.First && colliders.Length > 0 && colliders[0] != null)
        {
            if (screenPos.y < Screen.height * 0.45f && Mathf.Abs(screenPos.x - Screen.width * 0.5f) < Screen.width * 0.35f)
            {
                CycleMode();
            }
        }
    }

    private void LateUpdate()
    {
        var target = CurrentTarget;
        if (target == null || rig == null) return;

        float posT = 1f - Mathf.Exp(-positionSmooth * Time.deltaTime);
        rig.position = Vector3.Lerp(rig.position, target.position, posT);

        // NO tocar rotaci�n aqu�, la lleva CameraController
    }
}
