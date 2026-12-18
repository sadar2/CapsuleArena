using Gameplay.Match;
using Gameplay.Match.Hazards;
using UnityEngine;

/// <summary>
/// PROPÓSITO: Controlador físico de salto, suspensión y detección de suelo de la cápsula del jugador.
/// Implementa mecánicas avanzadas de control responsivo (Coyote Time, Jump Buffering, anti-flicker de suelo),
/// soporte para doble salto en el aire y sincronización con las mecánicas de peligros ambientales (terremotos y trampas).
/// 
/// DÓNDE SE COLOCA (UNITY):
/// - En el GameObject raíz del Prefab del Jugador (ej. "Player_Capsule" en modo local o "PlayerNetwork" en online).
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - [RequireComponent] Rigidbody: Modificación directa de la velocidad vertical (linearVelocity.y).
/// - [RequireComponent] PlayerInputHandler: Lee JumpPressed para encolar saltos en el búfer de entrada.
/// - groundMask: LayerMask asignada a las capas de suelo del escenario (Geometry, Arena, Floor).
/// - groundCheckOrigin: Transform ubicado en la base inferior de la cápsula desde el que se proyecta el SphereCast.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputHandler))]
public sealed class PlayerJump : MonoBehaviour
{
    [Header("Jump")]
    [Tooltip("Número máximo de saltos permitidos antes de tocar tierra (1 = salto simple, 2 = doble salto).")]
    [SerializeField] private int maxJumps = 2;

    [Tooltip("Velocidad vertical fija (impulso determinista) aplicada al despegar.")]
    [SerializeField] private float jumpVelocity = 7.0f;

    [Tooltip("Si es verdadero, resetea la velocidad vertical previa antes de sumar el salto para evitar acumulación excesiva de inercia.")]
    [SerializeField] private bool zeroYBeforeJump = true;

    [Header("Coyote & Buffer")]
    [Tooltip("Ventana de gracia en segundos tras abandonar una plataforma durante la cual aún se autoriza el primer salto.")]
    [SerializeField] private float coyoteTime = 0.10f;

    [Tooltip("Ventana temporal en segundos durante la cual una pulsación anticipada de salto se conserva en memoria hasta tocar suelo.")]
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Ground Check (SphereCast, no triggers)")]
    [Tooltip("Capas de colisión que se consideran superficie transitable para pisar.")]
    [SerializeField] private LayerMask groundMask;

    [Tooltip("Punto de referencia espacial desde el que se lanza la comprobación de contacto hacia abajo.")]
    [SerializeField] private Transform groundCheckOrigin;

    [Tooltip("Radio de la esfera de detección de contacto.")]
    [SerializeField] private float groundRadius = 0.28f;

    [Tooltip("Distancia hacia abajo para el trazado de comprobación de suelo.")]
    [SerializeField] private float groundDistance = 0.35f;

    [Tooltip("Elevación del origen respecto al pivote para evitar falsos positivos dentro de la propia cápsula.")]
    [SerializeField] private float castUpOffset = 0.05f;

    [Header("Stable Grounded (anti flicker)")]
    [Tooltip("Histéresis temporal que mantiene el estado 'Grounded' unos milisegundos tras perder contacto para evitar parpadeos físicos.")]
    [SerializeField] private float groundedStableHold = 0.05f;

    [Header("Debug")]
    [Tooltip("Muestra registros detallados de eventos de salto y aterrizaje en la consola de Unity.")]
    [SerializeField] private bool debugLogs = false;

    private Rigidbody rb;
    private PlayerInputHandler input;
    private ArenaHazardPlayerDriver hazardDriver;

    // --- Variables de Estado Interno ---
    private int jumpsRemaining;
    private bool isGroundedRaw;
    private bool wasGroundedRaw;
    private float lastGroundedTime;
    private float groundedStableUntil;
    private float lastJumpPressedTime;
    private float lastDoJumpTime = -999f;
    private bool jumpQueued;

    /// <summary>
    /// Contacto físico bruto instantáneo reportado por la comprobación geométrica en este frame.
    /// </summary>
    public bool IsGroundedRaw => isGroundedRaw;

    /// <summary>
    /// Contacto estable con suelo con amortiguación anti-parpadeo (histéresis).
    /// Consultado por PlayerMotor para autorizar el Dash y por ArenaHazardPlayerDriver para caídas sísmicas.
    /// </summary>
    public bool IsGroundedStable => Time.time <= groundedStableUntil;

    /// <summary>
    /// Comprobación puntual de contacto esférico con el suelo para validación autoritativa en el Host
    /// cuando este componente está deshabilitado en proxies remotos.
    /// </summary>
    public bool IsGroundedForServerCheck()
    {
        if (enabled)
            return IsGroundedStable;

        Vector3 origin = (groundCheckOrigin != null ? groundCheckOrigin.position : transform.position);
        origin += Vector3.up * castUpOffset;
        return Physics.CheckSphere(origin, groundRadius, groundMask, QueryTriggerInteraction.Ignore);
    }

    /// <summary>
    /// Saltos disponibles en la maniobra actual antes de necesitar tocar tierra nuevamente.
    /// </summary>
    public int JumpsRemaining => jumpsRemaining;

    /// <summary>
    /// Inicializa valores por defecto al añadir o resetear el componente en el Inspector de Unity.
    /// </summary>
    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
        input = GetComponent<PlayerInputHandler>();
        groundCheckOrigin = transform;
    }

    /// <summary>
    /// Cachea componentes y resetea las variables de temporización y contadores de salto.
    /// </summary>
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        input = GetComponent<PlayerInputHandler>();
        hazardDriver = GetComponent<ArenaHazardPlayerDriver>();
        if (groundCheckOrigin == null) groundCheckOrigin = transform;

        jumpsRemaining = maxJumps;
        lastGroundedTime = -999f;
        groundedStableUntil = -999f;
        lastJumpPressedTime = -999f;
        jumpQueued = false;
    }

    private ArenaHazardPlayerDriver ResolveHazardDriver()
    {
        if (hazardDriver == null)
            hazardDriver = GetComponent<ArenaHazardPlayerDriver>();
        return hazardDriver;
    }

    /// <summary>
    /// Captura del evento de pulsación de salto en Update().
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// - Comprueba GameStateManager.IsFrozenNow: ignora entradas durante congelación de partida.
    /// - Consulta ArenaHazardPlayerDriver.BlocksControl: ignora la pulsación si el personaje está aturdido.
    /// - Registra lastJumpPressedTime y activa jumpQueued (Jump Buffering) para su ejecución en el bucle físico.
    /// </summary>
    private void Update()
    {
        if (input != null && !GameStateManager.IsFrozenNow)
        {
            var rocks = ResolveHazardDriver();
            bool canControl = (rocks == null || !rocks.BlocksControl);

            if (canControl)
            {
                if (input.JumpPressed)
                {
                    lastJumpPressedTime = Time.time;
                    jumpQueued = true;
                    if (debugLogs)
                        Debug.Log($"[Jump] Input queued @ {lastJumpPressedTime:F3}");
                }
            }
        }
    }

    /// <summary>
    /// Ejecución física del salto en FixedUpdate().
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// 1. Actualiza el estado de suelo (Ground Check).
    /// 2. Comprueba expiración del Jump Buffer (si pasaron más de jumpBufferTime segundos, descarta la pulsación).
    /// 3. Llama a CanConsumeJump() para verificar si existen saltos disponibles o Coyote Time activo.
    /// 4. Consulta ArenaHazardPlayerDriver.TryTripOnJumpTakeoff(): si el jugador está en el suelo durante un terremoto,
    ///    hay un 34% de probabilidad de tropezar y cancelar el salto antes de despegar.
    /// 5. Si la prueba pasa con éxito, invoca DoJump().
    /// </summary>
    private void FixedUpdate()
    {
        UpdateGroundState();

        // Expirar el búfer de entrada si ha transcurrido el tiempo límite
        if (jumpQueued && (Time.time - lastJumpPressedTime) > jumpBufferTime)
        {
            jumpQueued = false;
            if (debugLogs) Debug.Log("[Jump] Buffer expired");
        }

        // Ejecutar el salto exclusivamente dentro del ciclo de física
        if (jumpQueued && CanConsumeJump() && !GameStateManager.IsFrozenNow)
        {
            var rocks = ResolveHazardDriver();
            if (rocks != null)
            {
                if (rocks.BlocksControl)
                {
                    jumpQueued = false;
                    return;
                }

                // Despegue desde el suelo durante terremoto: evaluación de tropiezo sísmico
                if (IsGroundedStable || isGroundedRaw)
                {
                    if (rocks.TryTripOnJumpTakeoff())
                    {
                        jumpQueued = false;
                        lastJumpPressedTime = -999f;
                        return;
                    }
                }
            }
            DoJump();
        }
    }

    /// <summary>
    /// Actualiza la detección de contacto con la superficie mediante SphereCast y Raycast.
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// - Al detectar un flanco de aterrizaje (transición aire -> tierra):
    ///   1. Restablece jumpsRemaining = maxJumps.
    ///   2. Invoca ArenaHazardPlayerDriver.TryTripOnLanding() para evaluar si el impacto contra el suelo
    ///      provoca una caída durante un evento sísmico activo.
    /// </summary>
    private void UpdateGroundState()
    {
        wasGroundedRaw = isGroundedRaw;
        isGroundedRaw = GroundSphereCast();

        bool isTakingOff = (Time.time - lastDoJumpTime) <= 0.15f;

        if (isGroundedRaw && !isTakingOff)
        {
            lastGroundedTime = Time.time;
            groundedStableUntil = Time.time + groundedStableHold;

            if (rb == null || rb.linearVelocity.y <= 0.2f)
                jumpsRemaining = maxJumps;
        }

        // Detección de flanco de aterrizaje físico: solo cuenta como aterrizaje si NO estamos en pleno despegue
        // y la velocidad vertical es descendente o neutra
        if (isGroundedRaw && !wasGroundedRaw && !isTakingOff && (rb == null || rb.linearVelocity.y <= 0.2f))
        {
            var rocks = ResolveHazardDriver();
            if (rocks != null)
                rocks.TryTripOnLanding();

            if (debugLogs)
                Debug.Log($"[Jump] Landing -> reset jumps={jumpsRemaining} @ {Time.time:F3}");
        }
    }

    /// <summary>
    /// Determina si el jugador cumple las condiciones requeridas para ejecutar un salto.
    /// FLUJO:
    /// - Consulta ArenaHazardGameplay.AllowJump(): impide saltar si un modificador de arena lo prohíbe.
    /// - Evalúa la ventana de Coyote Time (si acaba de caer de una cornisa).
    /// - Autoriza saltos aéreos adicionales si aún restan cargas en jumpsRemaining.
    /// </summary>
    /// <returns>True si el salto puede ser consumido.</returns>
    private bool CanConsumeJump()
    {
        if (!ArenaHazardGameplay.AllowJump())
            return false;

        // Verificar si la pulsación en búfer sigue vigente
        if ((Time.time - lastJumpPressedTime) > jumpBufferTime)
            return false;

        if (jumpsRemaining <= 0)
            return false;

        // Primer salto: requiere suelo estable o periodo de Coyote Time
        bool withinCoyote = (Time.time - lastGroundedTime) <= coyoteTime;

        if (IsGroundedStable || withinCoyote)
            return true;

        // Salto aéreo (doble salto): permitido en el aire siempre que resten saltos disponibles
        return jumpsRemaining > 0;
    }

    /// <summary>
    /// Aplica el impulso vertical físico del salto.
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// - Consume el búfer de entrada y decrementa jumpsRemaining.
    /// - Invoca CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayJump() para reproducir el efecto sonoro.
    /// - Consulta ArenaHazardDirector.Instance.Settings para escalar la altura de salto en escenarios con baja gravedad.
    /// - Asigna el nuevo vector de velocidad vertical al Rigidbody.
    /// </summary>
    private void DoJump()
    {
        // Consumir el búfer
        jumpQueued = false;
        lastJumpPressedTime = -999f;
        lastDoJumpTime = Time.time;

        jumpsRemaining--;

        // Feedback sonoro
        CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayJump();

        // Invalidar de inmediato tiempos de suelo para evitar dobles saltos instantáneos
        lastGroundedTime = -999f;
        groundedStableUntil = -999f;

        Vector3 v = rb.linearVelocity;
        if (zeroYBeforeJump) v.y = 0f;

        // Escalado determinista del impulso vertical según modificadores ambientales
        var hazardTuning = HazardSettings.ResolveTuning();
        v.y += jumpVelocity * ArenaHazardGameplay.JumpScale(hazardTuning);
        rb.linearVelocity = v;

        if (debugLogs)
            Debug.Log($"[Jump] JUMP! remaining={jumpsRemaining} velY={rb.linearVelocity.y:F3} @ {Time.time:F3}");
    }

    /// <summary>
    /// Comprueba geométricamente si la cápsula colisiona con una superficie válida de suelo.
    /// Utiliza un método dual:
    /// 1. Physics.CheckSphere para detección volumétrica de contacto directo.
    /// 2. Physics.Raycast como respaldo para bordes finos, esquinas y desniveles.
    /// </summary>
    /// <returns>True si hay contacto físico con el suelo.</returns>
    private bool GroundSphereCast()
    {
        Vector3 origin = (groundCheckOrigin != null ? groundCheckOrigin.position : transform.position);
        origin += Vector3.up * castUpOffset;

        // 1) Contacto esférico directo
        bool overlap = Physics.CheckSphere(
            origin,
            groundRadius,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        if (overlap) return true;

        // 2) Raycast de respaldo para desniveles y bordes finos
        bool ray = Physics.Raycast(
            origin,
            Vector3.down,
            out _,
            groundDistance + groundRadius,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        return ray;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Dibuja gizmos de depuración en la vista de escena de Unity al seleccionar el jugador.
    /// </summary>
    private void OnDrawGizmosSelected()
    {
        if (groundCheckOrigin == null) return;

        Gizmos.color = Color.yellow;

        Vector3 origin = groundCheckOrigin.position + Vector3.up * castUpOffset;
        Vector3 end = origin + Vector3.down * groundDistance;

        Gizmos.DrawWireSphere(origin, groundRadius);
        Gizmos.DrawLine(origin, end);
        Gizmos.DrawWireSphere(end, groundRadius);
    }
#endif
}
