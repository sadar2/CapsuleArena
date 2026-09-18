/*
====================================================================================================
NOTA HISTÃ“RICA / ARQUITECTURA PREVIA:
El bloque comentado inferior contiene la primera iteraciÃ³n del controlador de entrada antes de la
unificaciÃ³n del pipeline multiplataforma (Fase 13.2 / 13.3). Se conserva como referencia histÃ³rica
del proyecto sin alterar su contenido original.
====================================================================================================
*/
/*using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    // --- Dash (double tap) ---
    [SerializeField] private float doubleTapWindow = 0.28f;   // ventana de tiempo ajustable
    [SerializeField] private float tapThreshold = 0.75f;      // -1/+1 teclado, stick requiere umbral
    [SerializeField] private float neutralThreshold = 0.2f;   // para exigir volver a "neutral" entre taps

    public bool DashLeftPressed { get; private set; }
    public bool DashRightPressed { get; private set; }

    private float lastLeftTapTime = -999f;
    private float lastRightTapTime = -999f;
    private bool wasNeutral = true;
    private float prevX = 0f;

    //--- BASIC MOVES ---- walk, run, jump, attacks

    public Vector2 Move { get; private set; }
    public Vector2 Look { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool HitLightPressed { get; private set; }
    public bool HitStrongPressed { get; private set; }
    public bool JumpPressed { get; private set; }

    //--- CONTROL CAMERA MODES ----
    public bool CamFirstPressed { get; private set; }
    public bool CamShoulderPressed { get; private set; }
    public bool CamThirdPressed { get; private set; }
    public bool CamCyclePressed { get; private set; }

    private InputAction camFirstAction, camShoulderAction, camThirdAction, camCycleAction;

    private PlayerInput playerInput;

    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction sprintAction;
    private InputAction jumpAction;
    private InputAction hitLightAction;
    private InputAction hitStrongAction;

    private void OnEnable()
    {
        playerInput = GetComponent<PlayerInput>();
        if (playerInput?.actions != null)
        {
            // Busca acciones por nombre; ajusta los nombres si tu asset usa otros
            moveAction = playerInput.actions.FindAction("Move", false);
            lookAction = playerInput.actions.FindAction("Look", false);
            sprintAction = playerInput.actions.FindAction("Sprint", false);
            jumpAction = playerInput.actions.FindAction("Jump", false);
            hitLightAction = playerInput.actions.FindAction("HitLight", false);
            hitStrongAction = playerInput.actions.FindAction("HitStrong", false);

            camFirstAction = playerInput.actions.FindAction("CamFirst", false);
            camShoulderAction = playerInput.actions.FindAction("CamShoulder", false);
            camThirdAction = playerInput.actions.FindAction("CamThird", false);
            camCycleAction = playerInput.actions.FindAction("CamCycle", false);

            if (moveAction != null)
            {
                moveAction.performed += OnMovePerformed;
                moveAction.canceled += OnMoveCanceled;
            }

            if (lookAction != null)
            {
                lookAction.performed += OnLookPerformed;
                lookAction.canceled += OnLookCanceled;
            }

            if (sprintAction != null)
            {
                sprintAction.performed += OnSprintPerformed;
                sprintAction.canceled += OnSprintCanceled;
            }

            if (jumpAction != null)
            {
                jumpAction.performed += OnJumpPerformed;
            }

            if (hitLightAction != null)
            {
                hitLightAction.performed += OnHitLightPerformed;
            }

            if (hitStrongAction != null)
            {
                hitStrongAction.performed += OnHitStrongPerformed;
            }

            // ? Forma correcta: NO usar lambdas para poder desuscribir correctamente en OnDisable
            if (camFirstAction != null) camFirstAction.performed += OnCamFirstPerformed;
            if (camShoulderAction != null) camShoulderAction.performed += OnCamShoulderPerformed;
            if (camThirdAction != null) camThirdAction.performed += OnCamThirdPerformed;
            if (camCycleAction != null) camCycleAction.performed += OnCamCyclePerformed;
        }
    }

    private void OnDisable()
    {
        if (moveAction != null)
        {
            moveAction.performed -= OnMovePerformed;
            moveAction.canceled -= OnMoveCanceled;
        }

        if (lookAction != null)
        {
            lookAction.performed -= OnLookPerformed;
            lookAction.canceled -= OnLookCanceled;
        }

        if (sprintAction != null)
        {
            sprintAction.performed -= OnSprintPerformed;
            sprintAction.canceled -= OnSprintCanceled;
        }

        if (jumpAction != null)
            jumpAction.performed -= OnJumpPerformed;

        if (hitLightAction != null)
            hitLightAction.performed -= OnHitLightPerformed;

        if (hitStrongAction != null)
            hitStrongAction.performed -= OnHitStrongPerformed;

        // ? Desuscripcin correcta de cmara
        if (camFirstAction != null) camFirstAction.performed -= OnCamFirstPerformed;
        if (camShoulderAction != null) camShoulderAction.performed -= OnCamShoulderPerformed;
        if (camThirdAction != null) camThirdAction.performed -= OnCamThirdPerformed;
        if (camCycleAction != null) camCycleAction.performed -= OnCamCyclePerformed;
    }

    private void DetectDashDoubleTap(float x)
    {
        // Consideramos "neutral" cuando el eje est casi a 0
        bool isNeutralNow = Mathf.Abs(x) < neutralThreshold;

        // Solo permitimos un "tap" cuando venimos de neutral (evita que mantener A cuente como taps)
        if (isNeutralNow)
        {
            wasNeutral = true;
            prevX = x;
            return;
        }

        // Si no venimos de neutral, no es un "nuevo toque"
        if (!wasNeutral)
        {
            prevX = x;
            return;
        }

        // Aqu: venamos de neutral y ahora estamos fuera -> es un tap
        float now = Time.time;

        if (x <= -tapThreshold) // tap a la izquierda
        {
            if (now - lastLeftTapTime <= doubleTapWindow)
            {
                DashLeftPressed = true;
                lastLeftTapTime = -999f; // resetea para no encadenar triples
            }
            else
            {
                lastLeftTapTime = now;
            }
            wasNeutral = false;
        }
        else if (x >= tapThreshold) // tap a la derecha
        {
            if (now - lastRightTapTime <= doubleTapWindow)
            {
                DashRightPressed = true;
                lastRightTapTime = -999f;
            }
            else
            {
                lastRightTapTime = now;
            }
            wasNeutral = false;
        }

        prevX = x;
    }

    // ----- Callbacks para InputAction (nuevo Input System) -----
    //private void OnMovePerformed(InputAction.CallbackContext ctx) => Move = ctx.ReadValue<Vector2>();
    private void OnMovePerformed(InputAction.CallbackContext ctx)
    {
        Move = ctx.ReadValue<Vector2>();
        DetectDashDoubleTap(Move.x);
    }
    //private void OnMoveCanceled(InputAction.CallbackContext ctx) => Move = Vector2.zero;
    private void OnMoveCanceled(InputAction.CallbackContext ctx)
    {
        Move = Vector2.zero;
        DetectDashDoubleTap(0f);
    }

    private void OnLookPerformed(InputAction.CallbackContext ctx) => Look = ctx.ReadValue<Vector2>();
    private void OnLookCanceled(InputAction.CallbackContext ctx) => Look = Vector2.zero;

    private void OnSprintPerformed(InputAction.CallbackContext ctx) => SprintHeld = ctx.ReadValueAsButton();
    private void OnSprintCanceled(InputAction.CallbackContext ctx) => SprintHeld = false;

    private void OnJumpPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            JumpPressed = true;
    }

    private void OnHitLightPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            HitLightPressed = true;
    }

    private void OnHitStrongPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            HitStrongPressed = true;
    }

    // ? Callbacks de cmara (para evitar lambdas)
    private void OnCamFirstPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            CamFirstPressed = true;
    }

    private void OnCamShoulderPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            CamShoulderPressed = true;
    }

    private void OnCamThirdPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            CamThirdPressed = true;
    }

    private void OnCamCyclePerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            CamCyclePressed = true;
    }

    // ----- Handlers para SendMessage (Invoke/Send Messages) -----
    public void OnMove(InputValue value) => Move = value.Get<Vector2>();
    public void OnLook(InputValue value) => Look = value.Get<Vector2>();
    public void OnSprint(InputValue value) => SprintHeld = value.isPressed;
    public void OnJump(InputValue value) { if (value.isPressed) JumpPressed = true; }
    public void OnHitLight(InputValue value) { if (value.isPressed) HitLightPressed = true; }
    public void OnHitStrong(InputValue value) { if (value.isPressed) HitStrongPressed = true; }

    private void LateUpdate()
    {
        // Reset botones que se usan como "pulsacin" (no mantienen)
        HitLightPressed = false;
        HitStrongPressed = false;
        JumpPressed = false;
        DashLeftPressed = false;
        DashRightPressed = false;

        // ? Reset de cmara (pulsacin)
        CamFirstPressed = false;
        CamShoulderPressed = false;
        CamThirdPressed = false;
        CamCyclePressed = false;

        // Move/Look se mantienen para que otros sistemas los lean cada frame
    }
}*/
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// PROPÃ“SITO:
/// Concentrador y distribuidor unificado de entradas (Input Stream) para el jugador en CapsuleArena.
/// ActÃºa como puente canÃ³nico entre los dispositivos fÃ­sicos (Teclado/RatÃ³n, Mando mediante el
/// nuevo Unity Input System) o controles tÃ¡ctiles virtuales (<see cref="MobileTouchControls"/>)
/// y los consumidores de lÃ³gica de gameplay (<see cref="PlayerMotor"/>, <see cref="PlayerJump"/>,
/// <see cref="PlayerCombatAvanzado"/>, <see cref="PlayerBallCarry"/> y <see cref="CameraController"/>).
///
/// ORDEN DE EJECUCIÃ“N CRÃTICO (-100):
/// Posee <c>[DefaultExecutionOrder(-100)]</c> para garantizar que las seÃ±ales de entrada se lean,
/// procesen y normalicen ANTES de que los sistemas de movimiento, salto y combate evalÃºen sus estados en el frame.
/// Cadena de ejecuciÃ³n canÃ³nica:
/// <c>PlayerInputHandler (-100) -> MobileTouchControls (-50) -> CameraController / Motor (0)</c>.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto al GameObject raÃ­z del jugador (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
/// Debe coexistir con el componente <see cref="PlayerInput"/> de Unity.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="PlayerInput"/>: Componente nativo de Unity configurado con el asset de Input Actions.
/// - InyecciÃ³n tÃ¡ctil: MÃ©todos pÃºblicos (<see cref="SetTouchMove"/>, <see cref="AddTouchLook"/>, etc.)
///   invocados desde los gestores UI mÃ³viles.
/// </summary>
[DefaultExecutionOrder(-100)]
public class PlayerInputHandler : MonoBehaviour
{
    // --- DetecciÃ³n de doble pulsaciÃ³n para Dash lateral ---
    [Tooltip("Ventana temporal mÃ¡xima en segundos entre dos toques para considerar una doble pulsaciÃ³n (Dash).")]
    [SerializeField] private float doubleTapWindow = 0.28f;

    [Tooltip("Umbral de deflexiÃ³n del eje horizontal para registrar un 'tap' de direcciÃ³n.")]
    [SerializeField] private float tapThreshold = 0.75f;

    [Tooltip("Umbral de retorno al centro (zona muerta) para permitir el siguiente toque del doble tap.")]
    [SerializeField] private float neutralThreshold = 0.2f;

    /// <summary>Bandera de impulso de esquiva / dash hacia la izquierda en este frame.</summary>
    public bool DashLeftPressed { get; private set; }

    /// <summary>Bandera de impulso de esquiva / dash hacia la derecha en este frame.</summary>
    public bool DashRightPressed { get; private set; }

    private float lastLeftTapTime = -999f;
    private float lastRightTapTime = -999f;
    private bool wasNeutral = true;

    // --- ACCIONES BÃSICAS DE MOVIMIENTO Y ACCIÃ“N ---
    /// <summary>Vector 2D de movimiento (X = horizontal/strafe, Y = vertical/avance).</summary>
    public Vector2 Move { get; private set; }

    /// <summary>Vector 2D de rotaciÃ³n / mirada de la cÃ¡mara (delta de ratÃ³n, stick analÃ³gico o arrastre tÃ¡ctil).</summary>
    public Vector2 Look { get; private set; }

    /// <summary>Indica si el botÃ³n de esprintar / correr estÃ¡ siendo sostenido continuamente.</summary>
    public bool SprintHeld { get; private set; }

    /// <summary>Pulso de un Ãºnico frame para disparo de golpe rÃ¡pido / ligero.</summary>
    public bool HitLightPressed { get; private set; }

    /// <summary>Pulso de un Ãºnico frame para disparo de golpe fuerte / cargado.</summary>
    public bool HitStrongPressed { get; private set; }

    /// <summary>Mantenimiento continuo del botÃ³n de golpe rÃ¡pido (crucial para la mecÃ¡nica Hold-to-Catch).</summary>
    public bool HitLightHeld { get; private set; }

    /// <summary>Mantenimiento continuo del botÃ³n de golpe fuerte.</summary>
    public bool HitStrongHeld { get; private set; }

    /// <summary>Pulso de un Ãºnico frame para solicitud de salto.</summary>
    public bool JumpPressed { get; private set; }

    // --- SELECCIÃ“N Y CICLO DE MODOS DE CÃMARA ---
    /// <summary>Solicitud de cambio a cÃ¡mara en primera persona.</summary>
    public bool CamFirstPressed { get; private set; }

    /// <summary>Solicitud de cambio a cÃ¡mara sobre el hombro.</summary>
    public bool CamShoulderPressed { get; private set; }

    /// <summary>Solicitud de cambio a cÃ¡mara en tercera persona.</summary>
    public bool CamThirdPressed { get; private set; }

    /// <summary>Solicitud de rotaciÃ³n secuencial entre los 3 modos de cÃ¡mara (1Âª -> hombro -> 3Âª).</summary>
    public bool CamCyclePressed { get; private set; }

    private PlayerInput playerInput;

    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction sprintAction;
    private InputAction jumpAction;
    private InputAction hitLightAction;
    private InputAction hitStrongAction;

    private InputAction camFirstAction;
    private InputAction camShoulderAction;
    private InputAction camThirdAction;
    private InputAction camCycleAction;

    private bool subscribed;

    private Vector2 _touchMove;
    private bool _hasTouchMove;
    private bool _hasTouchLook;
    private bool _touchHitLightHeld;
    private bool _touchHitStrongHeld;
    private bool _touchSprintHeld;
    private bool _actionSprintHeld;

    /// <summary>
    /// Localiza el componente <see cref="PlayerInput"/> en el mismo GameObject.
    /// </summary>
    private void Awake()
    {
        playerInput = GetComponent<PlayerInput>();
    }

    /// <summary>
    /// Suscribe los callbacks a las acciones del Input System al activarse el objeto.
    /// </summary>
    private void OnEnable()
    {
        BindActionsAndSubscribe();
    }

    /// <summary>
    /// Desuscribe rigurosamente todos los eventos de InputAction para evitar memory leaks o callbacks huÃ©rfanos.
    /// </summary>
    private void OnDisable()
    {
        Unsubscribe();
    }

    /// <summary>
    /// Vincula las acciones del asset de Input Actions por nombre a los manejadores de eventos.
    /// Emplea mÃ©todos con nombre (en lugar de lambdas) para permitir desuscripciÃ³n segura en <see cref="Unsubscribe"/>.
    /// </summary>
    private void BindActionsAndSubscribe()
    {
        if (playerInput == null)
            playerInput = GetComponent<PlayerInput>();

        if (playerInput == null || playerInput.actions == null) return;

        // Evita doble suscripción si Unity reactiva el componente sin pasar por OnDisable
        if (subscribed) return;

        moveAction = playerInput.actions.FindAction("Move", false);
        lookAction = playerInput.actions.FindAction("Look", false);
        sprintAction = playerInput.actions.FindAction("Sprint", false);
        jumpAction = playerInput.actions.FindAction("Jump", false);
        hitLightAction = playerInput.actions.FindAction("HitLight", false);
        hitStrongAction = playerInput.actions.FindAction("HitStrong", false);

        camFirstAction = playerInput.actions.FindAction("CamFirst", false);
        camShoulderAction = playerInput.actions.FindAction("CamShoulder", false);
        camThirdAction = playerInput.actions.FindAction("CamThird", false);
        camCycleAction = playerInput.actions.FindAction("CamCycle", false);

        if (moveAction != null)
        {
            moveAction.performed += OnMovePerformed;
            moveAction.canceled += OnMoveCanceled;
        }

        if (lookAction != null)
        {
            lookAction.performed += OnLookPerformed;
            lookAction.canceled += OnLookCanceled;
        }

        if (sprintAction != null)
        {
            sprintAction.performed += OnSprintPerformed;
            sprintAction.canceled += OnSprintCanceled;
        }

        if (jumpAction != null) jumpAction.performed += OnJumpPerformed;
        if (hitLightAction != null) hitLightAction.performed += OnHitLightPerformed;
        if (hitStrongAction != null) hitStrongAction.performed += OnHitStrongPerformed;

        if (camFirstAction != null) camFirstAction.performed += OnCamFirstPerformed;
        if (camShoulderAction != null) camShoulderAction.performed += OnCamShoulderPerformed;
        if (camThirdAction != null) camThirdAction.performed += OnCamThirdPerformed;
        if (camCycleAction != null) camCycleAction.performed += OnCamCyclePerformed;

        subscribed = true;
    }

    /// <summary>
    /// Libera todas las suscripciones a eventos de <see cref="InputAction"/>.
    /// </summary>
    private void Unsubscribe()
    {
        if (!subscribed) return;

        if (moveAction != null)
        {
            moveAction.performed -= OnMovePerformed;
            moveAction.canceled -= OnMoveCanceled;
        }

        if (lookAction != null)
        {
            lookAction.performed -= OnLookPerformed;
            lookAction.canceled -= OnLookCanceled;
        }

        if (sprintAction != null)
        {
            sprintAction.performed -= OnSprintPerformed;
            sprintAction.canceled -= OnSprintCanceled;
        }

        if (jumpAction != null) jumpAction.performed -= OnJumpPerformed;
        if (hitLightAction != null) hitLightAction.performed -= OnHitLightPerformed;
        if (hitStrongAction != null) hitStrongAction.performed -= OnHitStrongPerformed;

        if (camFirstAction != null) camFirstAction.performed -= OnCamFirstPerformed;
        if (camShoulderAction != null) camShoulderAction.performed -= OnCamShoulderPerformed;
        if (camThirdAction != null) camThirdAction.performed -= OnCamThirdPerformed;
        if (camCycleAction != null) camCycleAction.performed -= OnCamCyclePerformed;

        subscribed = false;
    }

    // ---------------- DetecciÃ³n de doble toque (Dash) ----------------

    /// <summary>
    /// MÃ¡quina de estados para reconocer pulsaciones dobles rÃ¡pidas en los extremos del eje horizontal.
    /// Exige que el eje regrese a la zona neutral (<see cref="neutralThreshold"/>) entre toques para
    /// evitar que mantener la tecla o stick pulsado se interprete como rÃ¡fagas continuas de esquiva.
    /// </summary>
    /// <param name="x">Valor instantÃ¡neo del eje horizontal (-1..+1).</param>
    private void DetectDashDoubleTap(float x)
    {
        bool isNeutralNow = Mathf.Abs(x) < neutralThreshold;

        if (isNeutralNow)
        {
            wasNeutral = true;
            return;
        }

        if (!wasNeutral)
            return;

        float now = Time.time;

        if (x <= -tapThreshold)
        {
            if (now - lastLeftTapTime <= doubleTapWindow)
            {
                DashLeftPressed = true;
                lastLeftTapTime = -999f;
            }
            else
            {
                lastLeftTapTime = now;
            }
            wasNeutral = false;
        }
        else if (x >= tapThreshold)
        {
            if (now - lastRightTapTime <= doubleTapWindow)
            {
                DashRightPressed = true;
                lastRightTapTime = -999f;
            }
            else
            {
                lastRightTapTime = now;
            }
            wasNeutral = false;
        }
    }

    // ---------------- Callbacks de Unity InputAction ----------------

    private void OnMovePerformed(InputAction.CallbackContext ctx)
    {
        Move = ctx.ReadValue<Vector2>();
        DetectDashDoubleTap(Move.x);
    }

    private void OnMoveCanceled(InputAction.CallbackContext ctx)
    {
        Move = Vector2.zero;
        DetectDashDoubleTap(0f);
    }

    private void OnLookPerformed(InputAction.CallbackContext ctx) => Look = ctx.ReadValue<Vector2>();
    private void OnLookCanceled(InputAction.CallbackContext ctx) => Look = Vector2.zero;

    /// <summary>
    /// Limpia el vector de mirada residual acumulado (Look). Ãštil tras eventos de respawn o reinicios de cÃ¡mara.
    /// </summary>
    public void ClearLook()
    {
        Look = Vector2.zero;
        _hasTouchLook = false;
    }

    // ---------------- InyecciÃ³n de controles mÃ³viles / tÃ¡ctiles (Fase 13.2 / 13.3) ----------------

    /// <summary>
    /// Inyecta el vector de direcciÃ³n analÃ³gico proveniente del joystick virtual tÃ¡ctil.
    /// </summary>
    /// <param name="move">Vector 2D acotado a magnitud unitaria mÃ¡xima.</param>
    public void SetTouchMove(Vector2 move)
    {
        _touchMove = Vector2.ClampMagnitude(move, 1f);
        _hasTouchMove = true;
        Move = _touchMove;
        DetectDashDoubleTap(Move.x);
    }

    /// <summary>
    /// Restablece el vector de movimiento tÃ¡ctil a cero cuando se suelta el joystick virtual.
    /// </summary>
    public void ClearTouchMove()
    {
        if (!_hasTouchMove)
            return;
        _hasTouchMove = false;
        _touchMove = Vector2.zero;
        Move = Vector2.zero;
        DetectDashDoubleTap(0f);
    }

    /// <summary>
    /// Inyecta el delta en pÃ­xeles registrado por el panel o dedo tÃ¡ctil de giro de cÃ¡mara.
    /// </summary>
    /// <param name="pixelDelta">Desplazamiento angular/pixel en X y Y.</param>
    public void AddTouchLook(Vector2 pixelDelta)
    {
        Look = pixelDelta;
        _hasTouchLook = true;
    }

    /// <summary>Notifica pulso tÃ¡ctil de salto desde el botÃ³n virtual.</summary>
    public void NotifyTouchJump() => JumpPressed = true;

    /// <summary>Notifica pulso tÃ¡ctil de golpe ligero desde el botÃ³n virtual.</summary>
    public void NotifyTouchHitLight() => HitLightPressed = true;

    /// <summary>Notifica pulso tÃ¡ctil de golpe fuerte desde el botÃ³n virtual.</summary>
    public void NotifyTouchHitStrong() => HitStrongPressed = true;

    /// <summary>Notifica solicitud de dash izquierdo disparado por doble tap tÃ¡ctil.</summary>
    public void NotifyTouchDashLeft() => DashLeftPressed = true;

    /// <summary>Notifica solicitud de dash derecho disparado por doble tap tÃ¡ctil.</summary>
    public void NotifyTouchDashRight() => DashRightPressed = true;

    /// <summary>Sustenta o cancela el estado de carrera/sprint continuo en móvil.</summary>
    public void SetTouchSprint(bool sprint)
    {
        _touchSprintHeld = sprint;
        SprintHeld = _touchSprintHeld || EvaluatePhysicalSprint();
    }

    /// <summary>
    /// Controla el estado sostenido de golpe ligero en móvil para la retención física del balón (Hold-to-Catch).
    /// </summary>
    /// <param name="held">Verdadero mientras el usuario mantenga el botón pulsado.</param>
    public void SetTouchHitLightHeld(bool held)
    {
        _touchHitLightHeld = held;
        HitLightHeld = _touchHitLightHeld || (hitLightAction != null && hitLightAction.IsPressed());
    }

    /// <summary>
    /// Controla el estado sostenido de golpe fuerte en móvil.
    /// </summary>
    /// <param name="held">Verdadero mientras el usuario mantenga el botón pulsado.</param>
    public void SetTouchHitStrongHeld(bool held)
    {
        _touchHitStrongHeld = held;
        HitStrongHeld = _touchHitStrongHeld || (hitStrongAction != null && hitStrongAction.IsPressed());
    }

    /// <summary>
    /// Evalúa de forma resiliente si el botón de sprint está sostenido activamente
    /// en la acción del Input System, eventos o dispositivos físicos asignados/globales.
    /// </summary>
    public bool EvaluatePhysicalSprint()
    {
        if (sprintAction != null)
        {
            try
            {
                if (sprintAction.IsPressed() || sprintAction.ReadValue<float>() > 0.5f)
                    return true;
            }
            catch { }
        }

        if (_actionSprintHeld)
            return true;

        // Fallback directo comprobando solo los dispositivos asignados a este jugador (evita interferencias en pantalla dividida)
        if (playerInput != null && playerInput.user.valid && playerInput.user.pairedDevices.Count > 0)
        {
            var devices = playerInput.user.pairedDevices;
            for (int i = 0; i < devices.Count; i++)
            {
                var dev = devices[i];
                if (dev is Keyboard kb && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed))
                    return true;
                if (dev is Gamepad gp && (gp.leftStickButton.isPressed || gp.rightShoulder.isPressed || gp.leftShoulder.isPressed || gp.buttonEast.isPressed))
                    return true;
            }
            return false;
        }

        // Fallback global cuando no hay InputUser explícito o en partidas individuales / red local
        var currentKb = Keyboard.current;
        if (currentKb != null && (currentKb.leftShiftKey.isPressed || currentKb.rightShiftKey.isPressed))
            return true;

        var currentGp = Gamepad.current;
        if (currentGp != null && (currentGp.leftStickButton.isPressed || currentGp.rightShoulder.isPressed || currentGp.leftShoulder.isPressed || currentGp.buttonEast.isPressed))
            return true;

        return false;
    }

    /// <summary>
    /// Evaluación frame a frame de la mirada y estados sostenidos.
    /// </summary>
    private void Update()
    {
        if (!subscribed)
        {
            BindActionsAndSubscribe();
        }

        if (_hasTouchLook)
        {
            _hasTouchLook = false;
            Look = Vector2.zero;
        }
        else if (lookAction != null && lookAction.enabled)
        {
            Look = lookAction.ReadValue<Vector2>();
        }
        else
        {
            Look = Vector2.zero;
        }

        if (_hasTouchMove)
            Move = _touchMove;

        HitLightHeld = _touchHitLightHeld || (hitLightAction != null && hitLightAction.IsPressed());
        HitStrongHeld = _touchHitStrongHeld || (hitStrongAction != null && hitStrongAction.IsPressed());

        SprintHeld = _touchSprintHeld || EvaluatePhysicalSprint();
    }

    private void OnSprintPerformed(InputAction.CallbackContext ctx)
    {
        _actionSprintHeld = ctx.ReadValueAsButton();
        SprintHeld = _touchSprintHeld || _actionSprintHeld || EvaluatePhysicalSprint();
    }

    private void OnSprintCanceled(InputAction.CallbackContext ctx)
    {
        _actionSprintHeld = false;
        SprintHeld = _touchSprintHeld || EvaluatePhysicalSprint();
    }

    private void OnJumpPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            JumpPressed = true;
    }

    private void OnHitLightPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            HitLightPressed = true;
    }

    private void OnHitStrongPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            HitStrongPressed = true;
    }

    private void OnCamFirstPerformed(InputAction.CallbackContext ctx) { if (ctx.ReadValueAsButton()) CamFirstPressed = true; }
    private void OnCamShoulderPerformed(InputAction.CallbackContext ctx) { if (ctx.ReadValueAsButton()) CamShoulderPressed = true; }
    private void OnCamThirdPerformed(InputAction.CallbackContext ctx) { if (ctx.ReadValueAsButton()) CamThirdPressed = true; }
    private void OnCamCyclePerformed(InputAction.CallbackContext ctx) { if (ctx.ReadValueAsButton()) CamCyclePressed = true; }

    /// <summary>
    /// Limpieza de pulsos mono-frame en la fase tardÃ­a del frame (LateUpdate).
    /// Garantiza que todas las clases de lÃ³gica que lean en Update hayan podido capturar los eventos
    /// de pulsaciÃ³n instantÃ¡nea antes de ser reseteados a falso.
    /// </summary>
    private void LateUpdate()
    {
        HitLightPressed = false;
        HitStrongPressed = false;
        JumpPressed = false;
        DashLeftPressed = false;
        DashRightPressed = false;

        CamFirstPressed = false;
        CamShoulderPressed = false;
        CamThirdPressed = false;
        CamCyclePressed = false;
    }
}