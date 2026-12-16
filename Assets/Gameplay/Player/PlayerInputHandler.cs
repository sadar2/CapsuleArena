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
using UnityEngine.InputSystem.Controls;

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

    /// <summary>Pulso de un único frame para solicitud de salto.</summary>
    public bool JumpPressed { get; private set; }

    /// <summary>Estado sostenido del botón de salto (true mientras el usuario mantiene pulsado). Usado para doble salto automático en móvil.</summary>
    public bool JumpHeld { get; private set; }

    /// <summary>Indica si el valor actual de Look proviene de un stick analógico de gamepad en lugar de un ratón/toque.</summary>
    public bool IsLookFromStick { get; private set; }

    /// <summary>
    /// Bandera que indica que este jugador estÃ¡ siendo controlado activamente por la UI mÃ³vil.
    /// Si es true, el sistema de input ignorarÃ¡ completamente los dispositivos fÃ­sicos
    /// (ratÃ³n, teclado, gamepad fÃ­sico) para evitar que los arrastres tÃ¡ctiles sangren hacia
    /// acciones globales fÃ­sicas.
    /// </summary>
    public bool IsDrivenByMobile { get; set; }

    // --- SELECCIÓN Y CICLO DE MODOS DE CÁMARA ---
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
    private Vector2 _touchLookValue; // Almacena el valor inyectado por AddTouchLook para re-aplicar
    private bool _touchHitLightHeld;
    private bool _touchHitStrongHeld;
    private bool _touchJumpHeld;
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
    /// Fuerza la revinculación de las acciones de <see cref="PlayerInput"/> tras clonar o reemparejar
    /// dispositivos por jugador en modo 1vs1 local (<see cref="Gameplay.Match.PlayerInputBinder"/>).
    /// </summary>
    public void RebindActions()
    {
        Unsubscribe();
        BindActionsAndSubscribe();
    }

    /// <summary>
    /// Devuelve el propietario de entrada efectivo de esta cápsula.
    /// En sesiones Online activas o sin <see cref="Gameplay.Match.PlayerInputBinder"/>, retorna siempre <c>Global</c>.
    /// </summary>
    private Gameplay.Match.PlayerInputBinder.InputOwner GetInputOwner()
    {
        var nm = Unity.Netcode.NetworkManager.Singleton;
        if (nm != null && nm.IsListening)
            return Gameplay.Match.PlayerInputBinder.InputOwner.Global;

        var binder = GetComponent<Gameplay.Match.PlayerInputBinder>();
        return binder != null ? binder.Owner : Gameplay.Match.PlayerInputBinder.InputOwner.Global;
    }

    /// <summary>
    /// Resuelve el mando o joystick físico asignado por índice de conexión (0 = Gamepad1, 1 = Gamepad2).
    /// </summary>
    private static InputDevice ResolveAssignedGamepadDevice(int index)
    {
        if (index == 0)
        {
            if (Gamepad.all.Count > 0)
                return Gamepad.all[0];
            if (Gamepad.current != null)
                return Gamepad.current;

            var allDevices = InputSystem.devices;
            for (int i = 0; i < allDevices.Count; i++)
            {
                var d = allDevices[i];
                if (!(d is Keyboard) && !(d is Mouse) && !(d is Touchscreen))
                    return d;
            }
            return null;
        }

        if (index == 1)
        {
            if (Gamepad.all.Count > 1)
                return Gamepad.all[1];

            int devCount = 0;
            var allDevices = InputSystem.devices;
            for (int i = 0; i < allDevices.Count; i++)
            {
                var d = allDevices[i];
                if (d is Keyboard || d is Mouse || d is Touchscreen)
                    continue;

                if (devCount == 1)
                    return d;
                devCount++;
            }
            return null;
        }

        return null;
    }

    /// <summary>
    /// Comprueba si un dispositivo físico de entrada pertenece al esquema exclusivo asignado a este jugador en modo local.
    /// En modo Online (<c>Global</c>) permite todos los dispositivos físicos del jugador local.
    /// </summary>
    private bool IsDeviceAllowedForCurrentOwner(InputDevice device)
    {
        var owner = GetInputOwner();
        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.Global)
            return true;

        if (device == null)
            return false;

        switch (owner)
        {
            case Gameplay.Match.PlayerInputBinder.InputOwner.KeyboardMouse:
                return device is Keyboard || device is Mouse;

            case Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1:
                if (device is Keyboard || device is Mouse || device is Touchscreen)
                    return false;
                var gp1 = ResolveAssignedGamepadDevice(0);
                return gp1 != null && device == gp1;

            case Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad2:
                if (device is Keyboard || device is Mouse || device is Touchscreen)
                    return false;
                var gp2 = ResolveAssignedGamepadDevice(1);
                return gp2 != null && device == gp2;

            default:
                return true;
        }
    }

    /// <summary>
    /// Verifica si la acción indicada fue disparada por un dispositivo permitido para el propietario actual.
    /// </summary>
    private bool IsActionTriggeredByAllowedDevice(InputAction action)
    {
        if (action == null)
            return false;

        if (GetInputOwner() == Gameplay.Match.PlayerInputBinder.InputOwner.Global)
            return true;

        var ctrl = action.activeControl;
        if (ctrl == null)
            return false;

        return IsDeviceAllowedForCurrentOwner(ctrl.device);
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
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        Move = ctx.ReadValue<Vector2>();
        DetectDashDoubleTap(Move.x);
    }

    private void OnMoveCanceled(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        Move = Vector2.zero;
        DetectDashDoubleTap(0f);
    }

    private void OnLookPerformed(InputAction.CallbackContext ctx)
    {
        // Ignorar deltas táctiles globales para evitar que el joystick izquierdo (movimiento) 
        // arrastre la cámara. El joystick derecho ya inyecta su propio Look vía MobileTouchControls.
        if (ctx.control != null)
        {
            if (ctx.control.device is UnityEngine.InputSystem.Touchscreen)
                return;
            if (!IsDeviceAllowedForCurrentOwner(ctx.control.device))
                return;
        }
            
        Look = ctx.ReadValue<Vector2>();
        IsLookFromStick = ctx.control != null && ctx.control.device is UnityEngine.InputSystem.Gamepad;
    }

    private void OnLookCanceled(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        Look = Vector2.zero;
    }

    public void ClearLook()
    {
        _hasTouchLook = false;
        _touchLookValue = Vector2.zero;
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
    }

    private bool _touchJumpPressed;
    private bool _touchHitLightPressed;
    private bool _touchHitStrongPressed;

    /// <summary>
    /// Inyecta el delta en píxeles registrado por el panel o dedo táctil de giro de cámara.
    /// </summary>
    /// <param name="pixelDelta">Desplazamiento angular/pixel en X y Y.</param>
    public void AddTouchLook(Vector2 pixelDelta)
    {
        _touchLookValue = pixelDelta;
        Look = pixelDelta;
        _hasTouchLook = true;
        IsLookFromStick = true; // Fundamental para que CinemachineInputBridge no divida la velocidad x50
    }

    /// <summary>Notifica pulso táctil de salto desde el botón virtual.</summary>
    public void NotifyTouchJump()
    {
        JumpPressed = true;
        _touchJumpPressed = true;
    }

    /// <summary>Notifica pulso táctil de golpe ligero desde el botón virtual.</summary>
    public void NotifyTouchHitLight()
    {
        HitLightPressed = true;
        _touchHitLightPressed = true;
    }

    /// <summary>Notifica pulso táctil de golpe fuerte desde el botón virtual.</summary>
    public void NotifyTouchHitStrong()
    {
        HitStrongPressed = true;
        _touchHitStrongPressed = true;
    }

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
    /// Controla el estado sostenido del botón de salto en móvil para auto-doble salto al mantener pulsado.
    /// </summary>
    /// <param name="held">Verdadero mientras el usuario mantenga pulsado el botón de salto.</param>
    public void SetTouchJumpHeld(bool held)
    {
        _touchJumpHeld = held;
        JumpHeld = _touchJumpHeld || (jumpAction != null && jumpAction.IsPressed());
    }

    /// <summary>
    /// Evalúa de forma resiliente si el botón de sprint está sostenido activamente
    /// en la acción del Input System, eventos o dispositivos físicos asignados/globales.
    /// </summary>
    public bool EvaluatePhysicalSprint()
    {
        var owner = GetInputOwner();

        // --- CASO 1: TECLADO Y RATÓN EXCLUSIVO (1v1 Local) ---
        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.KeyboardMouse)
        {
            if (sprintAction != null)
            {
                try
                {
                    if ((sprintAction.IsPressed() || sprintAction.ReadValue<float>() > 0.5f) &&
                        IsActionTriggeredByAllowedDevice(sprintAction))
                        return true;
                }
                catch { }
            }

            var kb = Keyboard.current;
            return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        }

        // --- CASO 2: GAMEPAD 1 O GAMEPAD 2 EXCLUSIVO (1v1 Local) ---
        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1 ||
            owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad2)
        {
            if (sprintAction != null)
            {
                try
                {
                    if ((sprintAction.IsPressed() || sprintAction.ReadValue<float>() > 0.5f) &&
                        IsActionTriggeredByAllowedDevice(sprintAction))
                        return true;
                }
                catch { }
            }

            int gpIndex = owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1 ? 0 : 1;
            var dev = ResolveAssignedGamepadDevice(gpIndex);
            if (dev is Gamepad gp &&
                (gp.leftStickButton.isPressed || gp.rightShoulder.isPressed || gp.leftShoulder.isPressed || gp.buttonEast.isPressed))
                return true;

            return false;
        }

        // --- CASO 3: MODO GLOBAL (Online / Entrenamiento individual) ---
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
    /// Evalúa de forma resiliente si el botón de salto ha sido presionado en este frame,
    /// respetando rigurosamente los dispositivos asignados a este jugador para evitar que
    /// en partidas locales compartidas (split screen / 1v1 local) ambas cápsulas salten a la vez.
    /// </summary>
    private bool EvaluatePhysicalJumpPressed()
    {
        var owner = GetInputOwner();

        // --- CASO 1: TECLADO Y RATÓN EXCLUSIVO (1v1 Local) ---
        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.KeyboardMouse)
        {
            if (jumpAction != null && jumpAction.WasPressedThisFrame() && IsActionTriggeredByAllowedDevice(jumpAction))
                return true;

            var kb = Keyboard.current;
            return kb != null && kb.spaceKey.wasPressedThisFrame;
        }

        // --- CASO 2: GAMEPAD 1 O GAMEPAD 2 EXCLUSIVO (1v1 Local) ---
        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1 ||
            owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad2)
        {
            if (jumpAction != null && jumpAction.WasPressedThisFrame() && IsActionTriggeredByAllowedDevice(jumpAction))
                return true;

            int gpIndex = owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1 ? 0 : 1;
            var dev = ResolveAssignedGamepadDevice(gpIndex);
            if (dev is Gamepad gp && gp.buttonSouth.wasPressedThisFrame)
                return true;

            return false;
        }

        // --- CASO 3: MODO GLOBAL (Online / Entrenamiento individual) ---
        if (jumpAction != null && jumpAction.WasPressedThisFrame())
            return true;

        // Fallback directo comprobando solo los dispositivos asignados a este jugador (evita interferencias en pantalla dividida)
        if (playerInput != null && playerInput.user.valid && playerInput.user.pairedDevices.Count > 0)
        {
            var devices = playerInput.user.pairedDevices;
            for (int i = 0; i < devices.Count; i++)
            {
                var dev = devices[i];
                if (dev is Keyboard kb && kb.spaceKey.wasPressedThisFrame)
                    return true;
                if (dev is Gamepad gp && gp.buttonSouth.wasPressedThisFrame)
                    return true;
            }
            return false;
        }

        // Fallback global únicamente cuando no hay InputUser explícito o en partidas individuales
        var currentKb = Keyboard.current;
        if (currentKb != null && currentKb.spaceKey.wasPressedThisFrame)
            return true;

        var currentGp = Gamepad.current;
        if (currentGp != null && currentGp.buttonSouth.wasPressedThisFrame)
            return true;

        return false;
    }

    /// <summary>
    /// Evalúa de forma resiliente si el botón de salto está siendo sostenido continuamente,
    /// respetando rigurosamente los dispositivos asignados a este jugador.
    /// </summary>
    private bool EvaluatePhysicalJumpHeld()
    {
        var owner = GetInputOwner();

        // --- CASO 1: TECLADO Y RATÓN EXCLUSIVO (1v1 Local) ---
        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.KeyboardMouse)
        {
            if (jumpAction != null && jumpAction.IsPressed() && IsActionTriggeredByAllowedDevice(jumpAction))
                return true;

            var kb = Keyboard.current;
            return kb != null && kb.spaceKey.isPressed;
        }

        // --- CASO 2: GAMEPAD 1 O GAMEPAD 2 EXCLUSIVO (1v1 Local) ---
        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1 ||
            owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad2)
        {
            if (jumpAction != null && jumpAction.IsPressed() && IsActionTriggeredByAllowedDevice(jumpAction))
                return true;

            int gpIndex = owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1 ? 0 : 1;
            var dev = ResolveAssignedGamepadDevice(gpIndex);
            if (dev is Gamepad gp && gp.buttonSouth.isPressed)
                return true;

            return false;
        }

        // --- CASO 3: MODO GLOBAL (Online / Entrenamiento individual) ---
        if (jumpAction != null && jumpAction.IsPressed())
            return true;

        // Fallback directo comprobando solo los dispositivos asignados a este jugador (evita interferencias en pantalla dividida)
        if (playerInput != null && playerInput.user.valid && playerInput.user.pairedDevices.Count > 0)
        {
            var devices = playerInput.user.pairedDevices;
            for (int i = 0; i < devices.Count; i++)
            {
                var dev = devices[i];
                if (dev is Keyboard kb && kb.spaceKey.isPressed)
                    return true;
                if (dev is Gamepad gp && gp.buttonSouth.isPressed)
                    return true;
            }
            return false;
        }

        // Fallback global únicamente cuando no hay InputUser explícito o en partidas individuales
        var currentKb = Keyboard.current;
        if (currentKb != null && currentKb.spaceKey.isPressed)
            return true;

        var currentGp = Gamepad.current;
        if (currentGp != null && currentGp.buttonSouth.isPressed)
            return true;

        return false;
    }

    /// <summary>
    /// Evalúa de forma resiliente si un botón de golpe (débil o fuerte) se mantiene pulsado,
    /// respetando el aislamiento de dispositivos en partidas locales y la habilitación del mapa de entrada.
    /// </summary>
    private bool EvaluatePhysicalHitHeld(InputAction action, bool isStrong)
    {
        if (action == null || !action.enabled)
            return false;

        if (playerInput != null && (!playerInput.enabled || !playerInput.inputIsActive))
            return false;

        var owner = GetInputOwner();

        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.Global)
            return action.IsPressed();

        if (action.IsPressed() && IsActionTriggeredByAllowedDevice(action))
            return true;

        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.KeyboardMouse)
        {
            var mouse = Mouse.current;
            if (mouse == null)
                return false;
            return isStrong ? mouse.rightButton.isPressed : mouse.leftButton.isPressed;
        }

        if (owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1 ||
            owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad2)
        {
            int gpIndex = owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1 ? 0 : 1;
            if (ResolveAssignedGamepadDevice(gpIndex) is Gamepad gp)
                return isStrong ? gp.leftTrigger.isPressed : gp.rightTrigger.isPressed;
        }

        return false;
    }

    /// <summary>
    /// Aplica una zona muerta radial suave a la entrada de un stick analógico para eliminar derivas residuales.
    /// </summary>
    private static Vector2 ApplyStickDeadzone(Vector2 stick, float deadzone = 0.05f)
    {
        float mag = stick.magnitude;
        if (mag <= deadzone)
            return Vector2.zero;

        float normalizedMag = Mathf.Clamp01((mag - deadzone) / (1f - deadzone));
        return (stick / mag) * normalizedMag;
    }

    /// <summary>
    /// Lee el stick analógico derecho desde un dispositivo de entrada (Gamepad, Joystick o DirectInput).
    /// </summary>
    private static Vector2 ReadRightStickFromDevice(InputDevice dev)
    {
        if (dev == null) return Vector2.zero;

        // 1. Si es Gamepad estándar de Unity
        if (dev is Gamepad gp)
        {
            Vector2 val = gp.rightStick.ReadValue();
            if (val.sqrMagnitude > 0.001f)
                return val;
        }

        // 2. Control Vector2 "rightStick"
        try
        {
            var rightStickControl = dev.TryGetChildControl<Vector2Control>("rightStick");
            if (rightStickControl != null)
            {
                Vector2 val = rightStickControl.ReadValue();
                if (val.sqrMagnitude > 0.001f)
                    return val;
            }
        }
        catch { }

        // 3. Ejes individuales rightStick/x y rightStick/y
        try
        {
            var rx = dev.TryGetChildControl<AxisControl>("rightStick/x");
            var ry = dev.TryGetChildControl<AxisControl>("rightStick/y");
            if (rx != null && ry != null)
            {
                Vector2 val = new Vector2(rx.ReadValue(), ry.ReadValue());
                if (val.sqrMagnitude > 0.001f)
                    return val;
            }
        }
        catch { }

        // 4. Mapeo DirectInput / HID estándar para segundo stick analógico:
        // En DirectInput el stick derecho típicamente corresponde al eje Z (horizontal) y eje Rz (rotación Z / vertical)
        try
        {
            var zAxis = dev.TryGetChildControl<AxisControl>("z");
            var rzAxis = dev.TryGetChildControl<AxisControl>("rz");
            if (zAxis != null && rzAxis != null)
            {
                Vector2 val = new Vector2(zAxis.ReadValue(), -rzAxis.ReadValue());
                if (val.sqrMagnitude > 0.001f)
                    return val;
            }
        }
        catch { }

        // 5. Mapeo alternativo DirectInput con rx/ry
        try
        {
            var rxAxis = dev.TryGetChildControl<AxisControl>("rx");
            var ryAxis = dev.TryGetChildControl<AxisControl>("ry");
            if (rxAxis != null && ryAxis != null)
            {
                Vector2 val = new Vector2(rxAxis.ReadValue(), -ryAxis.ReadValue());
                if (val.sqrMagnitude > 0.001f)
                    return val;
            }
        }
        catch { }

        return Vector2.zero;
    }

    /// <summary>
    /// Lee el stick derecho de cualquier mando o joystick disponible en el sistema.
    /// </summary>
    private static Vector2 ReadRightStickFromAnyGamepad()
    {
        var cur = Gamepad.current;
        if (cur != null)
        {
            Vector2 val = ReadRightStickFromDevice(cur);
            if (val.sqrMagnitude > 0.001f)
                return val;
        }

        var allGamepads = Gamepad.all;
        for (int i = 0; i < allGamepads.Count; i++)
        {
            Vector2 val = ReadRightStickFromDevice(allGamepads[i]);
            if (val.sqrMagnitude > 0.001f)
                return val;
        }

        // Buscar en todos los dispositivos no-teclado/ratón registrados en InputSystem (Joysticks, DInput, etc.)
        var allDevices = InputSystem.devices;
        for (int i = 0; i < allDevices.Count; i++)
        {
            var d = allDevices[i];
            if (d is Keyboard || d is Mouse || d is Touchscreen)
                continue;

            Vector2 val = ReadRightStickFromDevice(d);
            if (val.sqrMagnitude > 0.001f)
                return val;
        }

        return Vector2.zero;
    }

    /// <summary>
    /// Evalúa de forma resiliente la rotación/mirada de cámara (Look),
    /// respetando rigurosamente los dispositivos asignados a este jugador en pantalla dividida
    /// y garantizando que el joystick derecho del gamepad mueva la cámara de manera fiable.
    /// </summary>
    private Vector2 EvaluatePhysicalLook()
    {
        IsLookFromStick = false;

        if (lookAction == null || !lookAction.enabled)
        {
            if (playerInput != null && playerInput.actions != null)
                lookAction = playerInput.actions.FindAction("Look", false);
        }

        var binder = GetComponent<Gameplay.Match.PlayerInputBinder>();
        bool isExplicitKeyboardMouse = binder != null && binder.Owner == Gameplay.Match.PlayerInputBinder.InputOwner.KeyboardMouse;
        bool isExplicitGamepad1 = binder != null && binder.Owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad1;
        bool isExplicitGamepad2 = binder != null && binder.Owner == Gameplay.Match.PlayerInputBinder.InputOwner.Gamepad2;

        // --- CASO 1: JUGADOR ASIGNADO EXCLUSIVAMENTE A TECLADO Y RATÓN (AISLADO EN PANTALLA DIVIDIDA) ---
        if (isExplicitKeyboardMouse)
        {
            // Solo lee ratón, nunca gamepad
            if (playerInput != null && playerInput.user.valid && playerInput.user.pairedDevices.Count > 0)
            {
                var devices = playerInput.user.pairedDevices;
                for (int i = 0; i < devices.Count; i++)
                {
                    if (devices[i] is Mouse mouse)
                    {
                        Vector2 delta = mouse.delta.ReadValue();
                        if (delta.sqrMagnitude > 0.001f)
                        {
                            IsLookFromStick = false;
                            return delta;
                        }
                    }
                }
            }

            var curMouse = Mouse.current;
            if (curMouse != null)
            {
                Vector2 delta = curMouse.delta.ReadValue();
                if (delta.sqrMagnitude > 0.001f)
                {
                    IsLookFromStick = false;
                    return delta;
                }
            }

            return Vector2.zero;
        }

        // --- CASO 2: JUGADOR ASIGNADO EXCLUSIVAMENTE A GAMEPAD (GAMEPAD 1 O GAMEPAD 2) ---
        if (isExplicitGamepad1 || isExplicitGamepad2)
        {
            // 1. Si la acción Look reporta valor desde el mando asignado a este jugador
            if (lookAction != null && lookAction.enabled && IsActionTriggeredByAllowedDevice(lookAction))
            {
                Vector2 actionVal = lookAction.ReadValue<Vector2>();
                if (actionVal.sqrMagnitude > 0.001f)
                {
                    IsLookFromStick = true;
                    return ApplyStickDeadzone(actionVal, 0.05f);
                }
            }

            // 2. Dispositivos emparejados a este jugador
            if (playerInput != null && playerInput.user.valid && playerInput.user.pairedDevices.Count > 0)
            {
                var devices = playerInput.user.pairedDevices;
                for (int i = 0; i < devices.Count; i++)
                {
                    if (!IsDeviceAllowedForCurrentOwner(devices[i]))
                        continue;

                    Vector2 stick = ReadRightStickFromDevice(devices[i]);
                    if (stick.sqrMagnitude > 0.001f)
                    {
                        IsLookFromStick = true;
                        return ApplyStickDeadzone(stick, 0.05f);
                    }
                }
            }

            // 3. Fallback directo según índice exclusivo de Gamepad (0 para Gamepad1, 1 para Gamepad2)
            var assignedDev = ResolveAssignedGamepadDevice(isExplicitGamepad1 ? 0 : 1);
            if (assignedDev != null)
            {
                Vector2 stick = ReadRightStickFromDevice(assignedDev);
                if (stick.sqrMagnitude > 0.001f)
                {
                    IsLookFromStick = true;
                    return ApplyStickDeadzone(stick, 0.05f);
                }
            }

            return Vector2.zero;
        }

        // --- CASO 3: MODO GLOBAL / SIN BINDER (ENTRENAMIENTO, SINGLEPLAYER O MODO ONLINE) ---
        // 1. Probar acción Look del Input System
        if (lookAction != null && lookAction.enabled)
        {
            bool ignoreAction = false;
            if (lookAction.activeControl != null && lookAction.activeControl.device is UnityEngine.InputSystem.Touchscreen)
                ignoreAction = true;
                
            if (!ignoreAction)
            {
                Vector2 actionVal = lookAction.ReadValue<Vector2>();
                if (actionVal.sqrMagnitude > 0.001f)
                {
                    // Si la magnitud es unitaria (<= 1.05), es un stick analógico de gamepad
                    if (actionVal.magnitude <= 1.05f)
                    {
                        IsLookFromStick = true;
                        return ApplyStickDeadzone(actionVal, 0.05f);
                    }
                    // Si es mayor a 1.05, es delta de píxeles de ratón
                    IsLookFromStick = false;
                    return actionVal;
                }
            }
        }

        // 2. Dispositivos emparejados al InputUser
        if (playerInput != null && playerInput.user.valid && playerInput.user.pairedDevices.Count > 0)
        {
            var devices = playerInput.user.pairedDevices;
            for (int i = 0; i < devices.Count; i++)
            {
                var dev = devices[i];
                if (dev is Mouse mouse)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    if (delta.sqrMagnitude > 0.001f)
                    {
                        IsLookFromStick = false;
                        return delta;
                    }
                }
                else
                {
                    Vector2 stick = ReadRightStickFromDevice(dev);
                    if (stick.sqrMagnitude > 0.001f)
                    {
                        IsLookFromStick = true;
                        return ApplyStickDeadzone(stick, 0.05f);
                    }
                }
            }
        }

        // 3. Fallback global: probar mandos físicos
        Vector2 globalStick = ReadRightStickFromAnyGamepad();
        if (globalStick.sqrMagnitude > 0.001f)
        {
            IsLookFromStick = true;
            return ApplyStickDeadzone(globalStick, 0.05f);
        }

        // 4. Fallback global: ratón del sistema (Omitir si estamos en móvil para evitar que el drag táctil emule ratón)
        bool isTouch = CapsuleArena.Core.Platform.MobilePlay.IsTouchPlay || UnityEngine.Application.isMobilePlatform;
        if (!isTouch)
        {
            var mouseCurrent = Mouse.current;
            if (mouseCurrent != null)
            {
                Vector2 delta = mouseCurrent.delta.ReadValue();
                if (delta.sqrMagnitude > 0.001f)
                {
                    IsLookFromStick = false;
                    return delta;
                }
            }
        }

        return Vector2.zero;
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

        if (IsDrivenByMobile)
        {
            // Aislamiento total en mÃ³vil: ignorar acciones globales y del ratÃ³n.
            // SÃ³lo leemos los vectores inyectados.
            Look = _hasTouchLook ? _touchLookValue : Vector2.zero;
            IsLookFromStick = true; // Forzar isStick para CinemachineInputBridge y CameraController
            Move = _hasTouchMove ? _touchMove : Vector2.zero;
        }
        else
        {
            // Flujo normal fÃ­sico (Teclado/RatÃ³n, Gamepads)
            if (_hasTouchLook)
            {
                Look = _touchLookValue;
                IsLookFromStick = true;
            }
            else
            {
                Look = EvaluatePhysicalLook();
            }

            if (_hasTouchMove)
            {
                Move = _touchMove;
            }
            else if (moveAction != null && moveAction.enabled)
            {
                if (GetInputOwner() == Gameplay.Match.PlayerInputBinder.InputOwner.Global ||
                    (moveAction.activeControl != null && IsDeviceAllowedForCurrentOwner(moveAction.activeControl.device)))
                {
                    Move = moveAction.ReadValue<Vector2>();
                }
                else
                {
                    Move = Vector2.zero;
                }
            }
        }

        HitLightHeld = _touchHitLightHeld || (!IsDrivenByMobile && EvaluatePhysicalHitHeld(hitLightAction, isStrong: false));
        HitStrongHeld = _touchHitStrongHeld || (!IsDrivenByMobile && EvaluatePhysicalHitHeld(hitStrongAction, isStrong: true));

        SprintHeld = _touchSprintHeld || (!IsDrivenByMobile && EvaluatePhysicalSprint());
        JumpHeld = _touchJumpHeld || (!IsDrivenByMobile && EvaluatePhysicalJumpHeld());

        bool physJump = !IsDrivenByMobile && EvaluatePhysicalJumpPressed();
        if (_touchJumpPressed || physJump)
        {
            JumpPressed = true;
            _touchJumpPressed = false; // Consumido
        }

        if (_touchHitLightPressed || (!IsDrivenByMobile && hitLightAction != null && hitLightAction.WasPressedThisFrame() && IsActionTriggeredByAllowedDevice(hitLightAction)))
        {
            HitLightPressed = true;
            _touchHitLightPressed = false; // Consumido
        }

        if (_touchHitStrongPressed || (!IsDrivenByMobile && hitStrongAction != null && hitStrongAction.WasPressedThisFrame() && IsActionTriggeredByAllowedDevice(hitStrongAction)))
        {
            HitStrongPressed = true;
            _touchHitStrongPressed = false; // Consumido
        }
    }

    private void OnSprintPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        _actionSprintHeld = ctx.ReadValueAsButton();
        SprintHeld = _touchSprintHeld || _actionSprintHeld || EvaluatePhysicalSprint();
    }

    private void OnSprintCanceled(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        _actionSprintHeld = false;
        SprintHeld = _touchSprintHeld || EvaluatePhysicalSprint();
    }

    private void OnJumpPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        if (ctx.ReadValueAsButton())
            JumpPressed = true;
    }

    private void OnHitLightPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        if (ctx.ReadValueAsButton())
            HitLightPressed = true;
    }

    private void OnHitStrongPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        if (ctx.ReadValueAsButton())
            HitStrongPressed = true;
    }

    private void OnCamFirstPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        if (ctx.ReadValueAsButton())
            CamFirstPressed = true;
    }

    private void OnCamShoulderPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        if (ctx.ReadValueAsButton())
            CamShoulderPressed = true;
    }

    private void OnCamThirdPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        if (ctx.ReadValueAsButton())
            CamThirdPressed = true;
    }

    private void OnCamCyclePerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.control != null && !IsDeviceAllowedForCurrentOwner(ctx.control.device))
            return;
        if (ctx.ReadValueAsButton())
            CamCyclePressed = true;
    }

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