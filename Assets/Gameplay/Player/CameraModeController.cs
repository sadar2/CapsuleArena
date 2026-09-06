using UnityEngine;

/// <summary>
/// PROPÃ“SITO:
/// Gestor de puntos de vista y perspectivas de cÃ¡mara para el jugador.
/// Soporta 3 modos canÃ³nicos:
/// 1. Primera persona (<see cref="CamMode.First"/>): Centrada en los ojos de la cÃ¡psula.
/// 2. Vista sobre el hombro (<see cref="CamMode.Shoulder"/>): Perspectiva cerrada para mayor precisiÃ³n en disparos.
/// 3. Tercera persona (<see cref="CamMode.Third"/>): Vista panorÃ¡mica clÃ¡sica con seguimiento amortiguado.
/// Permite ciclar de modo mediante comandos de entrada (teclado/mando/HUD mÃ³vil) o haciendo clic/tap
/// tÃ¡ctil directamente sobre el cuerpo de la cÃ¡psula del jugador.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto al objeto del rig de cÃ¡mara (<c>Cameras</c>) dentro del prefab del jugador
/// (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="rig"/>: Transform del contenedor que se traslada siguiendo al objetivo.
/// - <see cref="firstTarget"/>, <see cref="shoulderTarget"/>, <see cref="thirdTarget"/>:
///   Puntos de referencia (Transforms hijos de la cÃ¡psula) que definen la posiciÃ³n local de cada modo.
/// - <see cref="PlayerInputHandler"/>: Localizado en el padre para responder a pulsaciones de cambio de cÃ¡mara.
/// - <see cref="Unity.Netcode.NetworkObject"/>: Verificado para asegurar que solo el cliente propietario
///   pueda alternar su perspectiva local.
/// </summary>
public class CameraModeController : MonoBehaviour
{
    /// <summary>Modos de perspectiva de cÃ¡mara disponibles.</summary>
    public enum CamMode
    {
        /// <summary>Vista en primera persona situada a la altura de los ojos.</summary>
        First = 0,
        /// <summary>Vista en tercera persona cercana / hombro.</summary>
        Shoulder = 1,
        /// <summary>Vista en tercera persona panorÃ¡mica orbital.</summary>
        Third = 2
    }

    [Header("References")]
    [Tooltip("Controlador de entradas para leer comandos de cambio de modo.")]
    [SerializeField] private PlayerInputHandler input;

    [Tooltip("Transform del rig contenedor de la cÃ¡mara (pivot que se traslada).")]
    [SerializeField] private Transform rig;

    [Tooltip("Transform que marca la posiciÃ³n de la cÃ¡mara en primera persona.")]
    [SerializeField] private Transform firstTarget;

    [Tooltip("Transform que marca la posiciÃ³n de la cÃ¡mara sobre el hombro.")]
    [SerializeField] private Transform shoulderTarget;

    [Tooltip("Transform que marca la posiciÃ³n de la cÃ¡mara en tercera persona.")]
    [SerializeField] private Transform thirdTarget;

    [Header("Smoothing")]
    [Tooltip("Velocidad de suavizado de traslaciÃ³n hacia el transform objetivo.")]
    [SerializeField] private float positionSmooth = 12f;

    [Header("Mode")]
    [Tooltip("Modo de cÃ¡mara actualmente seleccionado.")]
    [SerializeField] private CamMode currentMode = CamMode.Third;

    /// <summary>Obtiene el Transform destino correspondiente al modo actual.</summary>
    private Transform CurrentTarget =>
        currentMode == CamMode.First ? firstTarget :
        currentMode == CamMode.Shoulder ? shoulderTarget :
        thirdTarget;

    private void Reset()
    {
        rig = transform;
    }

    /// <summary>
    /// Resuelve las referencias al InputHandler en el padre y al propio Transform del rig.
    /// </summary>
    private void Awake()
    {
        if (input == null)
            input = GetComponentInParent<PlayerInputHandler>();
        if (rig == null)
            rig = transform;
    }

    /// <summary>
    /// Teletransporta instantÃ¡neamente el rig al destino actual al iniciar el partido.
    /// </summary>
    private void Start()
    {
        SnapToCurrentTarget();
    }

    /// <summary>
    /// Asegura el reposicionamiento inmediato al reactivarse el rig (evita deslices visuales tras respawn).
    /// </summary>
    private void OnEnable()
    {
        SnapToCurrentTarget();
    }

    /// <summary>
    /// Posiciona inmediatamente el rig en las coordenadas del objetivo activo sin amortiguaciÃ³n temporal.
    /// Preserva la rotaciÃ³n angular gestionada de forma independiente por <see cref="CameraController"/>.
    /// </summary>
    public void SnapToCurrentTarget()
    {
        var target = CurrentTarget;
        if (target == null || rig == null) return;
        rig.position = target.position;
    }

    /// <summary>Modo de cÃ¡mara activo en este momento.</summary>
    public CamMode CurrentMode => currentMode;

    /// <summary>
    /// Avanza de manera circular al siguiente modo de perspectiva (First -> Shoulder -> Third -> First).
    /// </summary>
    public void CycleMode()
    {
        currentMode = (CamMode)(((int)currentMode + 1) % 3);
    }

    /// <summary>
    /// EvalÃºa la entrada de selecciÃ³n directa, ciclo por botÃ³n y toques tÃ¡ctiles/clics sobre el cuerpo del jugador.
    /// </summary>
    private void Update()
    {
        if (input == null) return;

        // SelecciÃ³n directa por atajos de teclado (1, 2, 3)
        if (input.CamFirstPressed) currentMode = CamMode.First;
        if (input.CamShoulderPressed) currentMode = CamMode.Shoulder;
        if (input.CamThirdPressed) currentMode = CamMode.Third;

        // Ciclo secuencial por botÃ³n de mando o HUD tÃ¡ctil (CameraButton)
        if (input.CamCyclePressed)
        {
            CycleMode();
        }

        DetectCapsuleClick();
    }

    /// <summary>
    /// Detecta clics de ratÃ³n o toques en pantalla tÃ¡ctil sobre la cÃ¡psula fÃ­sica del jugador
    /// para permitir alternar la cÃ¡mara de forma intuitiva e inmersiva.
    /// 
    /// FLUJO Y POR QUÃ‰:
    /// 1. Solo opera cuando el cursor estÃ¡ desbloqueado (mÃ³vil, simulador o pruebas en editor).
    /// 2. Filtra propiedad en red: solo el jugador local puede cambiar su propia perspectiva.
    /// 3. Ignora toques que caigan sobre elementos interactivos de la interfaz grÃ¡fica de usuario.
    /// 4. Lanza un Raycast desde la cÃ¡mara activa hacia los colliders de la cÃ¡psula. Si impacta,
    ///    invoca <see cref="CycleMode"/>.
    /// 5. Si ya estÃ¡ en primera persona y los colliders quedan por detrÃ¡s de la cÃ¡mara, detecta toques
    ///    en la regiÃ³n inferior-central de la pantalla simulando tocar el torso propio.
    /// </summary>
    private void DetectCapsuleClick()
    {
        if (Cursor.lockState == CursorLockMode.Locked)
            return;

        var net = GetComponentInParent<Unity.Netcode.NetworkObject>();
        if (net != null && net.IsSpawned && !net.IsOwner)
            return;

        bool clickBegan = false;
        Vector2 screenPos = Vector2.zero;

        // 1. Toque en pantalla tÃ¡ctil mÃ³vil (Android / Device Simulator)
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

        // 2. Clic con el botÃ³n izquierdo del ratÃ³n en PC / Editor
        if (!clickBegan && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
        {
            clickBegan = true;
            screenPos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
        }

        if (!clickBegan)
            return;

        // Si el toque/clic cayÃ³ sobre UI interactiva de Unity EventSystem, descartar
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

        for (int i = 0; i < colliders.Length; i++)
        {
            var col = colliders[i];
            if (col != null && !col.isTrigger && col.Raycast(ray, out _, 50f))
            {
                CycleMode();
                return;
            }
        }

        // En primera persona, la cÃ¡mara estÃ¡ en el interior de la cÃ¡psula; tocar el tercio inferior-central cicla
        if (currentMode == CamMode.First && colliders.Length > 0 && colliders[0] != null)
        {
            if (screenPos.y < Screen.height * 0.45f && Mathf.Abs(screenPos.x - Screen.width * 0.5f) < Screen.width * 0.35f)
            {
                CycleMode();
            }
        }
    }

    /// <summary>
    /// Interpola la posiciÃ³n del rig hacia la del objetivo seleccionado mediante suavizado exponencial.
    /// Ejecuta en LateUpdate para garantizar que el movimiento del jugador en FixedUpdate/Update ya concluyÃ³.
    /// </summary>
    private void LateUpdate()
    {
        var target = CurrentTarget;
        if (target == null || rig == null) return;

        float posT = 1f - Mathf.Exp(-positionSmooth * Time.deltaTime);
        rig.position = Vector3.Lerp(rig.position, target.position, posT);
    }
}