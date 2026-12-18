using Gameplay.Match;
using Gameplay.Match.Hazards;
using UnityEngine;

/// <summary>
/// PROPÓSITO: Controlador físico principal de locomoción de la cápsula del jugador.
/// Gestiona el movimiento sobre el plano horizontal (XZ) relativo a la orientación de la cámara,
/// la aceleración y frenado físico mediante fuerzas de Rigidbody, el sprint, la rotación del cuerpo
/// y la ejecución de maniobras evasivas laterales (Dash) con ventana de invulnerabilidad/esquiva.
/// 
/// DÓNDE SE COLOCA (UNITY):
/// - En el GameObject raíz del Prefab del Jugador (ej. "Player_Capsule" en modo local o "PlayerNetwork" en online).
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - [RequireComponent] Rigidbody: Físicas de Unity (masa, arrastre, linearVelocity).
/// - [RequireComponent] PlayerInputHandler: Fuente desacoplada de entradas de PC y móvil.
/// - cameraTransform: Transform de la cámara activa para orientar los ejes de avance y strafe (si no se asigna,
///   se autodescubre buscando CameraController o Camera.main).
/// - En Awake() garantiza la existencia de componentes clave: ArenaHazardPlayerDriver, PlayerBallCarry,
///   PlayerPlayAreaBounds, PlayerMoveAudio y PlayerCrosshair.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputHandler))]
public class PlayerMotor : MonoBehaviour
{
    [Header("Move")]
    [Tooltip("Velocidad de desplazamiento estándar caminando en unidades/segundo.")]
    [SerializeField] private float moveSpeed = 6f;

    [Tooltip("Multiplicador aplicado a la velocidad base cuando se mantiene el botón de sprint.")]
    [SerializeField] private float sprintMultiplier = 1.5f;

    [Tooltip("Velocidad de interpolación angular para orientar el personaje hacia la dirección de avance.")]
    [SerializeField] private float turnSpeed = 10f;

    [Tooltip("Aceleración física en unidades/s² aplicada mediante fuerzas de Rigidbody.")]
    [SerializeField] private float acceleration = 30f;

    [Header("Camera")]
    [Tooltip("Referencia a la cámara para alinear los vectores de movimiento y rotación.")]
    [SerializeField] private Transform cameraTransform;

    [Header("Dash (double tap)")]
    [Tooltip("Velocidad de desplazamiento forzado durante la maniobra de Dash.")]
    [SerializeField] private float dashSpeed = 12f;

    [Tooltip("Duración temporal del impulso de Dash en segundos.")]
    [SerializeField] private float dashDuration = 0.35f;

    [Tooltip("Tiempo de recarga (cooldown) mínimo entre maniobras de Dash consecutivas.")]
    [SerializeField] private float dashCooldown = 0.6f;

    [Tooltip("Si es verdadero, restringe el Dash exclusivamente a cuando el jugador toca suelo estable.")]
    [SerializeField] private bool dashOnlyOnGround = true;

    [Tooltip("Si es verdadero, activa el estado IsDodging durante el Dash para evitar colisiones dañinas.")]
    [SerializeField] private bool dashGivesDodgeWindow = true;

    [Header("Procedural Visual Animation")]
    [Tooltip("Transform del modelo visual de la cápsula. Si no se asigna, se autoconfigura automáticamente.")]
    [SerializeField] private Transform visualTransform;

    [Tooltip("Ángulo de inclinación al caminar en grados.")]
    [SerializeField] private float walkTiltAngle = 12f;

    [Tooltip("Ángulo de inclinación al correr (sprint) en grados.")]
    [SerializeField] private float sprintTiltAngle = 24f;

    [Tooltip("Velocidad de suavizado para entrar/salir de la inclinación y volver a vertical.")]
    [SerializeField] private float tiltSmoothSpeed = 14f;

    private float currentPitch = 0f;
    private float currentRoll = 0f;
    private int currentDashSide = 0;
    private float dashAnimTime = 999f;

    /// <summary>
    /// Indica si el jugador se encuentra actualmente en una ventana de esquiva activa (invulnerabilidad temporal).
    /// Consultado por PlayerHitboxAvanzado y sistemas de daño para verificar si el impacto debe ser mitigado.
    /// </summary>
    public bool IsDodging { get; private set; }

    /// <summary>
    /// Indica si la maniobra física de Dash se está ejecutando activamente en este frame.
    /// </summary>
    public bool IsDashing => isDashing;

    private Rigidbody rb;
    private PlayerInputHandler input;

    private int dashRequestedSide = 0; // -1: izquierda, +1: derecha, 0: inactivo
    private bool isDashing;
    private float dashTimer;
    private float dashCooldownTimer;
    private Vector3 dashDir;

    // Estado de deslizamiento sobre hielo (HAZ-03)
    private bool _hadIceMoveInput;
    private Vector3 _lastIceMoveDir;
    private bool _lastIceMoveWasSprinting;
    private bool _isIceSliding;
    private Vector3 _iceSlideDir;
    private float _iceSlideStartSpeed;
    private float _iceSlideDuration;
    private float _iceSlideElapsed;
    private bool _hasExpectedIceVel;
    private Vector3 _expectedIceVelXZ;
    private Vector2 _lastIceBodyPosXZ;

    private const float IceSteerAccelerationFactor = 0.45f;
    private const float IceExternalVelocityDeltaThresholdSq = 1.0f;
    private const float IceTeleportDeltaThresholdSq = 4.0f;

    // Referencias auxiliares cacheadas
    private PlayerJump playerJump;
    private ArenaHazardPlayerDriver hazardDriver;

    /// <summary>
    /// Inicializa las referencias locales al Rigidbody y al PlayerInputHandler.
    /// Auto-incorpora componentes de gameplay complementarios si no fueron preconfigurados en el Inspector.
    /// </summary>
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.freezeRotation = true;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
        }
        input = GetComponent<PlayerInputHandler>();
        playerJump = GetComponent<PlayerJump>();

        // Garantizar presencia de subsistemas acoplados al ciclo de vida del jugador
        if (GetComponent<ArenaHazardPlayerDriver>() == null)
            gameObject.AddComponent<ArenaHazardPlayerDriver>();
        hazardDriver = GetComponent<ArenaHazardPlayerDriver>();

        if (GetComponent<PlayerBallCarry>() == null)
            gameObject.AddComponent<PlayerBallCarry>();

        if (GetComponent<PlayerPlayAreaBounds>() == null)
            gameObject.AddComponent<PlayerPlayAreaBounds>();

        if (GetComponent<PlayerMoveAudio>() == null)
            gameObject.AddComponent<PlayerMoveAudio>();

        if (GetComponent<PlayerCrosshair>() == null)
            gameObject.AddComponent<PlayerCrosshair>();

        // Si el inspector tiene asignado el objeto viejo "Cameras" que ya no rota, lo descartamos
        if (cameraTransform != null && cameraTransform.name == "Cameras")
        {
            cameraTransform = null;
        }

        // Resolver la cámara si no fue asignada en el Inspector (o si la descartamos arriba)
        if (cameraTransform == null)
        {
            // Primero buscar el nuevo CameraTargets
            Transform targets = transform.Find("CameraTargets");
            if (targets != null)
            {
                cameraTransform = targets;
            }
            else
            {
                // Fallbacks antiguos
                var camCtrl = GetComponentInChildren<CameraController>(); // false para no coger el inactivo
                if (camCtrl != null && camCtrl.isActiveAndEnabled)
                    cameraTransform = camCtrl.transform;
                else if (Camera.main != null)
                    cameraTransform = Camera.main.transform;
            }
        }

        SetupVisualTransform();
    }

    /// <summary>
    /// Muestreo por frame de pulsaciones de corta duración (flancos) en Update().
    /// FLUJO: Lee DashLeftPressed y DashRightPressed desde PlayerInputHandler para encolar la solicitud
    /// antes del siguiente ciclo de física en FixedUpdate.
    /// </summary>
    private void Update()
    {
        if (input == null) return;

        if (input.DashLeftPressed) dashRequestedSide = -1;
        if (input.DashRightPressed) dashRequestedSide = +1;

        UpdateVisualAnimation();
    }

    /// <summary>
    /// Bucle de simulación física del motor.
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// 1. Consulta GameStateManager.IsFrozenNow: detiene la locomoción durante cinemáticas o pausas de gol.
    /// 2. Consulta hazardDriver.BlocksControl: ignora inputs si el jugador está aturdido o derribado por un terremoto.
    /// 3. Consulta playerJump.IsGroundedStable: comprueba suelo estable para autorizar el Dash.
    /// 4. Llama a ArenaHazardGameplay (FilterMove, MoveScale, WindDriftVelocity): aplica efectos de escenario
    ///    (viento, deslizamiento sobre hielo o inversión por náusea).
    /// 5. Aplica fuerza con rb.AddForce(accelStep, ForceMode.VelocityChange): garantiza una respuesta de aceleración
    ///    independiente de la masa del Rigidbody.
    /// 6. Interpola rb.rotation con Quaternion.Slerp hacia la orientación frontal de la cámara.
    /// </summary>
    private void FixedUpdate()
    {
        if (rb == null || input == null) return;

        // Anular cualquier rotación angular residual de PhysX (evita que el personaje gire sin fin como peonza)
        rb.angularVelocity = Vector3.zero;

        // Comprobación de congelación por estado de partida
        if (GameStateManager.IsFrozenNow)
        {
            ResetIceSlideState(clearLastInput: true);
            return;
        }

        // Comprobación de aturdimiento / bloqueo por peligros ambientales
        if (hazardDriver != null && hazardDriver.BlocksControl)
        {
            CancelDashForControlBlock();
            ResetIceSlideState(clearLastInput: true);
            return;
        }

        bool grounded = playerJump != null ? playerJump.IsGroundedStable : false;

        // Gestión del tiempo de recarga del Dash
        if (dashCooldownTimer > 0f)
            dashCooldownTimer -= Time.fixedDeltaTime;

        // Procesamiento de solicitudes de Dash encoladas desde Update()
        if (dashRequestedSide != 0)
        {
            if (ArenaHazardGameplay.AllowJump())
                RequestDash(dashRequestedSide, grounded);
            dashRequestedSide = 0;
        }

        // Ejecución activa del Dash físico
        if (isDashing)
        {
            dashTimer -= Time.fixedDeltaTime;

            Vector3 v = rb.linearVelocity;
            Vector3 dv = dashDir * dashSpeed;
            rb.linearVelocity = new Vector3(dv.x, v.y, dv.z);

            if (dashTimer <= 0f)
            {
                isDashing = false;
                IsDodging = false;
            }
        }

        // Movimiento relativo a cámara con filtrado ambiental (inversión por náusea, etc.)
        Vector2 m = ArenaHazardGameplay.FilterMove(input.Move);
        var hazardTuning = HazardSettings.ResolveTuning();

        Vector3 camForward = Vector3.forward;
        Vector3 camRight = Vector3.right;

        // Proyección horizontal de la orientación de cámara para evitar inclinaciones verticales
        if (cameraTransform != null)
        {
            camForward = cameraTransform.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude > 0.0001f)
                camForward.Normalize();
            else
                camForward = transform.forward;

            camRight = cameraTransform.right;
            camRight.y = 0f;
            if (camRight.sqrMagnitude > 0.0001f)
                camRight.Normalize();
            else
                camRight = transform.right;
        }

        // Vector final de dirección combinando avance y strafe
        Vector3 moveDir = (camForward * m.y + camRight * m.x);
        if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

        // Cálculo de velocidad objetivo incorporando modificadores ambientales y sprint
        float speed = moveSpeed * ArenaHazardGameplay.MoveScale(hazardTuning, input.SprintHeld, sprintMultiplier);
        Vector3 targetVel = moveDir * speed;
        targetVel += ArenaHazardGameplay.WindDriftVelocity(hazardTuning);

        Vector3 vel = rb.linearVelocity;
        Vector3 velXZ = new Vector3(vel.x, 0f, vel.z);

        bool iceActive = ArenaHazardGameplay.IceActive;
        if (!iceActive || isDashing)
        {
            ResetIceSlideState(clearLastInput: true);
        }
        else if (TryUpdateIceMovement(moveDir, hazardTuning, vel, velXZ))
        {
            return;
        }

        // Aceleración y frenado físico estándar (o control progresivo con inercia reducida en hielo)
        float accel = iceActive ? acceleration * IceSteerAccelerationFactor : acceleration;
        Vector3 velChange = (targetVel - velXZ);
        Vector3 accelStep = Vector3.ClampMagnitude(velChange, accel * Time.fixedDeltaTime);
        rb.AddForce(accelStep, ForceMode.VelocityChange);

        // Rotación del cuerpo orientada hacia el punto de mira de la cámara
        if (moveDir.sqrMagnitude > 0.0001f)
        {
            Vector3 desiredLook = (cameraTransform != null) ? cameraTransform.forward : moveDir;
            desiredLook.y = 0f;
            if (desiredLook.sqrMagnitude < 0.001f) desiredLook = transform.forward;

            Quaternion targetRot = Quaternion.LookRotation(desiredLook.normalized, Vector3.up);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRot, turnSpeed * Time.fixedDeltaTime));
        }
    }

    private void OnDisable()
    {
        ResetIceSlideState(clearLastInput: true);
    }

    private void ResetIceSlideState(bool clearLastInput)
    {
        _isIceSliding = false;
        _hasExpectedIceVel = false;
        _iceSlideElapsed = 0f;
        if (clearLastInput)
            _hadIceMoveInput = false;
    }

    /// <summary>
    /// Gestiona el registro de dirección y la transición única a deslizamiento progresivo sobre hielo.
    /// Devuelve true si en este paso físico aplica deslizamiento y debe omitirse el frenado normal.
    /// </summary>
    private bool TryUpdateIceMovement(
        Vector3 moveDir,
        ArenaHazardDirector.Tuning hazardTuning,
        Vector3 currentVelocity,
        Vector3 velXZ)
    {
        bool hasMoveInput = moveDir.sqrMagnitude > 0.0001f;
        if (hasMoveInput)
        {
            _lastIceMoveDir = moveDir.normalized;
            _lastIceMoveWasSprinting = input != null && input.SprintHeld;
            _hadIceMoveInput = true;
            ResetIceSlideState(clearLastInput: false);
            return false;
        }

        if (!_isIceSliding && _hadIceMoveInput)
        {
            _hadIceMoveInput = false;
            if (Vector3.Dot(velXZ, _lastIceMoveDir) > 0.75f && hazardTuning != null)
            {
                float slideDur = _lastIceMoveWasSprinting
                    ? hazardTuning.iceSprintSlideDuration
                    : hazardTuning.iceWalkSlideDuration;
                float slideSpeed = _lastIceMoveWasSprinting
                    ? hazardTuning.iceSprintSlideInitialSpeed
                    : hazardTuning.iceWalkSlideInitialSpeed;

                if (slideDur > 0.0001f && slideSpeed > 0.0001f)
                {
                    _isIceSliding = true;
                    _iceSlideDir = _lastIceMoveDir;
                    _iceSlideStartSpeed = slideSpeed;
                    _iceSlideDuration = slideDur;
                    _iceSlideElapsed = 0f;
                    _hasExpectedIceVel = false;
                }
            }
        }

        if (!_isIceSliding)
            return false;

        if (_hasExpectedIceVel)
        {
            Vector2 posXZ = new Vector2(rb.position.x, rb.position.z);
            bool teleported = (posXZ - _lastIceBodyPosXZ).sqrMagnitude > IceTeleportDeltaThresholdSq;
            bool externalVelocityChanged = (velXZ - _expectedIceVelXZ).sqrMagnitude > IceExternalVelocityDeltaThresholdSq;
            if (teleported || externalVelocityChanged)
            {
                // Colisión fuerte, knockback externo o respawn: ceder el control al motor físico sin sobrescribir la fuerza.
                ResetIceSlideState(clearLastInput: true);
                return false;
            }
        }

        _iceSlideElapsed += Time.fixedDeltaTime;
        if (_iceSlideElapsed >= _iceSlideDuration)
        {
            ResetIceSlideState(clearLastInput: true);
            return false;
        }

        float progress = Mathf.Clamp01(_iceSlideElapsed / _iceSlideDuration);
        float currentSlideSpeed = Mathf.Lerp(_iceSlideStartSpeed, 0f, progress);
        Vector3 slideVelXZ = _iceSlideDir * currentSlideSpeed + ArenaHazardGameplay.WindDriftVelocity(hazardTuning);

        rb.linearVelocity = new Vector3(slideVelXZ.x, currentVelocity.y, slideVelXZ.z);
        _expectedIceVelXZ = slideVelXZ;
        _lastIceBodyPosXZ = new Vector2(rb.position.x, rb.position.z);
        _hasExpectedIceVel = true;
        return true;
    }

    /// <summary>
    /// Alinea instantáneamente la orientación horizontal (eje Y) del cuerpo físico con la dirección de apuntado
    /// sin arrastrar la rotación mundial de cameraTransform ni modificar estados bloqueados o derribos.
    /// </summary>
    public void AlignFacingToAim(Vector3 aimDirection)
    {
        if (GameStateManager.IsFrozenNow)
            return;
        if (hazardDriver != null && hazardDriver.BlocksControl)
            return;

        aimDirection.y = 0f;
        if (aimDirection.sqrMagnitude < 0.0001f)
            return;

        Quaternion targetRot = Quaternion.LookRotation(aimDirection.normalized, Vector3.up);
        if (Quaternion.Angle(transform.rotation, targetRot) < 0.1f
            && (rb == null || Quaternion.Angle(rb.rotation, targetRot) < 0.1f))
            return;

        bool preserveCamera = cameraTransform != null;
        Quaternion savedCamRot = preserveCamera ? cameraTransform.rotation : Quaternion.identity;

        transform.rotation = targetRot;
        if (rb != null)
            rb.rotation = targetRot;

        if (preserveCamera)
            cameraTransform.rotation = savedCamRot;
    }

    /// <summary>
    /// Cancela un dash activo y su ventana de esquiva cuando un peligro ambiental bloquea el control.
    /// </summary>
    public void CancelDashForControlBlock()
    {
        isDashing = false;
        IsDodging = false;
        dashTimer = 0f;
        dashRequestedSide = 0;
    }

    /// <summary>
    /// Inicia una maniobra de Dash hacia la izquierda o derecha relativa a la vista de la cámara.
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// - Verifica cooldown y contacto con suelo si dashOnlyOnGround está habilitado.
    /// - Activa IsDodging para señalizar invulnerabilidad temporal a PlayerHitboxAvanzado.
    /// - Invoca CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayDash() para emitir feedback sonoro espacial.
    /// </summary>
    /// <param name="side">-1 para evasión izquierda, +1 para evasión derecha.</param>
    /// <param name="grounded">Estado de contacto estable con el suelo reportado por PlayerJump.</param>
    private void RequestDash(int side, bool grounded)
    {
        if (isDashing) return;
        if (dashCooldownTimer > 0f) return;
        if (dashOnlyOnGround && !grounded) return;

        Vector3 right = Vector3.right;
        if (cameraTransform != null)
        {
            right = cameraTransform.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
        }

        dashDir = right * side;
        dashTimer = dashDuration;
        dashAnimTime = 0f;
        currentDashSide = side;
        isDashing = true;
        IsDodging = dashGivesDodgeWindow;
        dashCooldownTimer = dashCooldown;
        CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayDash();
    }

    /// <summary>
    /// Configura el transform visual desacoplándolo de las físicas si es necesario.
    /// </summary>
    private void SetupVisualTransform()
    {
        if (visualTransform != null) return;

        Transform found = transform.Find("CapsuleVisual");
        if (found == null) found = transform.Find("Visual");
        if (found != null)
        {
            visualTransform = found;
            return;
        }

        // Si este GameObject tiene su propio MeshFilter y MeshRenderer,
        // desacoplamos el renderizado a un objeto hijo para que las inclinaciones y giros
        // no alteren la cámara ni las físicas del Rigidbody/Collider:
        var mf = GetComponent<MeshFilter>();
        var mr = GetComponent<MeshRenderer>();
        if (mf != null && mr != null)
        {
            GameObject visualGo = new GameObject("CapsuleVisual");
            visualGo.transform.SetParent(transform, false);
            visualGo.transform.localPosition = Vector3.zero;
            visualGo.transform.localRotation = Quaternion.identity;
            visualGo.transform.localScale = Vector3.one;

            var newMf = visualGo.AddComponent<MeshFilter>();
            newMf.sharedMesh = mf.sharedMesh;

            var newMr = visualGo.AddComponent<MeshRenderer>();
            newMr.sharedMaterials = mr.sharedMaterials;

            mr.enabled = false;
            visualTransform = visualGo.transform;

            Transform indicator = transform.Find("TeamIdentificator");
            if (indicator != null)
            {
                indicator.SetParent(visualTransform, true);
            }
        }
    }

    /// <summary>
    /// Gestiona la animación procedural de inclinación (adelante/atrás/strafe) y giro lateral de 360 en Dash.
    /// </summary>
    private void UpdateVisualAnimation()
    {
        if (visualTransform == null) return;

        // Si está ejecutando el Dash, animamos el giro de 360 lateral
        if (dashAnimTime < dashDuration && dashDuration > 0f)
        {
            dashAnimTime += Time.deltaTime;
            float progress = Mathf.Clamp01(dashAnimTime / dashDuration);
            float spinProgress = Mathf.SmoothStep(0f, 1f, progress);
            float rollAngle = -currentDashSide * 360f * spinProgress;

            visualTransform.localRotation = Quaternion.Euler(currentPitch, 0f, rollAngle);
            return;
        }

        // Movimiento regular e inclinación según input
        Vector2 m = input != null ? input.Move : Vector2.zero;
        bool isSprinting = input != null && input.SprintHeld;
        float maxAngle = isSprinting ? sprintTiltAngle : walkTiltAngle;

        // Adelante/Atrás (rotación en X): adelante = inclinar hacia +Z (rotación positiva en X en Unity)
        float targetPitch = m.y * maxAngle;

        // Lateral/Strafe (rotación en Z): derecha = inclinar hacia +X (rotación negativa en Z)
        float targetRoll = -m.x * maxAngle;

        // Standby (sin input): targetPitch y targetRoll son 0f, volviendo suavemente a la vertical
        currentPitch = Mathf.Lerp(currentPitch, targetPitch, tiltSmoothSpeed * Time.deltaTime);
        currentRoll = Mathf.Lerp(currentRoll, targetRoll, tiltSmoothSpeed * Time.deltaTime);

        visualTransform.localRotation = Quaternion.Euler(currentPitch, 0f, currentRoll);
    }
}

