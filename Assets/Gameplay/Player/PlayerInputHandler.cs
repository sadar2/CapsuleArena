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

        // ? Desuscripci�n correcta de c�mara
        if (camFirstAction != null) camFirstAction.performed -= OnCamFirstPerformed;
        if (camShoulderAction != null) camShoulderAction.performed -= OnCamShoulderPerformed;
        if (camThirdAction != null) camThirdAction.performed -= OnCamThirdPerformed;
        if (camCycleAction != null) camCycleAction.performed -= OnCamCyclePerformed;
    }

    private void DetectDashDoubleTap(float x)
    {
        // Consideramos "neutral" cuando el eje est� casi a 0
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

        // Aqu�: ven�amos de neutral y ahora estamos fuera -> es un tap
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

    // ? Callbacks de c�mara (para evitar lambdas)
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
        // Reset botones que se usan como "pulsaci�n" (no mantienen)
        HitLightPressed = false;
        HitStrongPressed = false;
        JumpPressed = false;
        DashLeftPressed = false;
        DashRightPressed = false;

        // ? Reset de c�mara (pulsaci�n)
        CamFirstPressed = false;
        CamShoulderPressed = false;
        CamThirdPressed = false;
        CamCyclePressed = false;

        // Move/Look se mantienen para que otros sistemas los lean cada frame
    }
}*/
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class PlayerInputHandler : MonoBehaviour
{
    // --- Dash (double tap) ---
    [SerializeField] private float doubleTapWindow = 0.28f;
    [SerializeField] private float tapThreshold = 0.75f;
    [SerializeField] private float neutralThreshold = 0.2f;

    public bool DashLeftPressed { get; private set; }
    public bool DashRightPressed { get; private set; }

    private float lastLeftTapTime = -999f;
    private float lastRightTapTime = -999f;
    private bool wasNeutral = true;

    // --- BASIC MOVES ---
    public Vector2 Move { get; private set; }
    public Vector2 Look { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool HitLightPressed { get; private set; }
    public bool HitStrongPressed { get; private set; }
    public bool HitLightHeld { get; private set; }
    public bool HitStrongHeld { get; private set; }
    public bool JumpPressed { get; private set; }

    // --- CAMERA MODES ---
    public bool CamFirstPressed { get; private set; }
    public bool CamShoulderPressed { get; private set; }
    public bool CamThirdPressed { get; private set; }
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

    private void Awake()
    {
        playerInput = GetComponent<PlayerInput>();
    }

    private void OnEnable()
    {
        BindActionsAndSubscribe();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void BindActionsAndSubscribe()
    {
        if (playerInput == null || playerInput.actions == null) return;

        // Evita doble suscripci�n si Unity re-enables sin pasar por OnDisable en alg�n edge-case
        if (subscribed) return;

        // Busca acciones por nombre; ajusta si tu asset usa otros nombres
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

    // ---------------- Dash detection ----------------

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

    // ---------------- InputAction callbacks ----------------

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

    /// <summary>Limpia Look pegado (p.ej. tras respawn / reset de c�mara).</summary>
    public void ClearLook()
    {
        Look = Vector2.zero;
        _hasTouchLook = false;
    }

    public void SetTouchMove(Vector2 move)
    {
        _touchMove = Vector2.ClampMagnitude(move, 1f);
        _hasTouchMove = true;
        Move = _touchMove;
        DetectDashDoubleTap(Move.x);
    }

    public void ClearTouchMove()
    {
        if (!_hasTouchMove)
            return;
        _hasTouchMove = false;
        _touchMove = Vector2.zero;
        Move = Vector2.zero;
        DetectDashDoubleTap(0f);
    }

    public void AddTouchLook(Vector2 pixelDelta)
    {
        Look = pixelDelta;
        _hasTouchLook = true;
    }

    public void NotifyTouchJump() => JumpPressed = true;
    public void NotifyTouchHitLight() => HitLightPressed = true;
    public void NotifyTouchHitStrong() => HitStrongPressed = true;
    public void NotifyTouchDashLeft() => DashLeftPressed = true;
    public void NotifyTouchDashRight() => DashRightPressed = true;
    public void SetTouchSprint(bool sprint) => SprintHeld = sprint;

    public void SetTouchHitLightHeld(bool held)
    {
        _touchHitLightHeld = held;
        HitLightHeld = _touchHitLightHeld || (hitLightAction != null && hitLightAction.IsPressed());
    }

    public void SetTouchHitStrongHeld(bool held)
    {
        _touchHitStrongHeld = held;
        HitStrongHeld = _touchHitStrongHeld || (hitStrongAction != null && hitStrongAction.IsPressed());
    }

    private void Update()
    {
        // Critico: <Mouse>/delta NO siempre dispara canceled al parar.
        // Si nos quedamos con el último delta, CameraController orbita sin fin.
        // ReadValue cada frame devuelve 0 cuando el ratón no se mueve; el stick sigue vivo.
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
    }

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

    private void OnCamFirstPerformed(InputAction.CallbackContext ctx) { if (ctx.ReadValueAsButton()) CamFirstPressed = true; }
    private void OnCamShoulderPerformed(InputAction.CallbackContext ctx) { if (ctx.ReadValueAsButton()) CamShoulderPressed = true; }
    private void OnCamThirdPerformed(InputAction.CallbackContext ctx) { if (ctx.ReadValueAsButton()) CamThirdPressed = true; }
    private void OnCamCyclePerformed(InputAction.CallbackContext ctx) { if (ctx.ReadValueAsButton()) CamCyclePressed = true; }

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

