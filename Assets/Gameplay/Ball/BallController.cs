using UnityEngine;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match;
using Gameplay.Match.Hazards;

/// <summary>
/// PROPÓSITO:
/// Núcleo físico y de simulación dinámica del balón de juego en CapsuleArena.
/// Gobierna el movimiento por Rigidbody, la recepción y validación de impactos autoritativos (Host-Authoritative),
/// el cálculo dinámico del multiplicador de peloteo continuo (Rally Multiplier), la amortiguación por rozamiento
/// en suelo (<see cref="_groundDecay"/>), la mecánica de retención/agarre físico (<see cref="PlayerBallCarry"/>),
/// la integración con peligros ambientales (<see cref="ArenaHazardBallDriver"/>), el límite de velocidad máxima
/// adaptativo (<see cref="ClampVelocity"/>) y la rotación angular física natural sincronizada (<see cref="SyncSpinToSpeed"/>).
///
/// DÓNDE SE COLOCA (UNITY):
/// Adjunto al GameObject raíz del prefab del balón (<c>Ball.prefab</c> o <c>BallOnline.prefab</c>).
/// Debe contar con un <see cref="Rigidbody"/> y un <see cref="SphereCollider"/> esférico.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="Rigidbody"/>: Componente requerido por atributo que ejecuta las fuerzas y velocidades.
/// - <see cref="ArenaHazardBallDriver"/>: Añadido automáticamente en runtime si no está presente para gobernar
///   efectos ambientales sobre el balón (balón de fuego, hierro, etc.).
/// - <see cref="Unity.Netcode.NetworkManager"/>: Evalúa el rol de red. En clientes remotos, desactiva la simulación
///   local (<c>isKinematic = true</c>) para sincronizar fluidamente por interpolación desde el Host autoritativo.
/// - <see cref="NetworkMatchBootstrapOnline"/>: Canal de mensajería RPC para enviar peticiones de golpe desde clientes.
/// - <see cref="ArenaHazardDirector"/>: Proporciona la configuración global de spin y límites de velocidad de hierro.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class BallController : MonoBehaviour
{
    [Header("Refs")]
    [Tooltip("Referencia al Rigidbody que simula las físicas del balón.")]
    [SerializeField] private Rigidbody rb;

    [Header("Physics Tuning")]
    [Tooltip("Velocidad máxima horizontal y vertical combinada permitida para el balón.")]
    [SerializeField] private float maxSpeed = 40f;

    [Tooltip("Si es verdadero, limita únicamente la velocidad sobre el plano XZ preservando la velocidad vertical Y.")]
    [SerializeField] private bool clampOnlyXZ = true;

    [Header("Stop / Rest Detection (optional for despawn later)")]
    [Tooltip("Umbral de velocidad lineal por debajo del cual se considera que el balón está detenido.")]
    [SerializeField] private float stopSpeedThreshold = 0.15f;

    [Tooltip("Tiempo continuo en segundos por debajo del umbral de detención para considerar el balón en reposo.")]
    [SerializeField] private float stopTimeToConsiderResting = 1.0f;

    [Header("Power Progression (DJ06)")]
    [Tooltip("Velocidad inicial del primer golpe fuerte en una jugada (m/s).")]
    [SerializeField] private float strongBaseSpeed = 18f;

    [Tooltip("Incremento de velocidad por cada devolución fuerte válida de otro jugador (m/s).")]
    [SerializeField] private float strongSpeedStep = 6f;

    [Tooltip("Velocidad máxima permitida para el golpe fuerte en pelota normal (m/s).")]
    [SerializeField] private float strongMaxSpeed = 30f;

    [Tooltip("Umbral de velocidad total en contacto con el suelo por debajo del cual se reinicia el nivel de potencia (m/s).")]
    [SerializeField] private float powerResetSpeedThreshold = 2.5f;

    [Header("Parabolic Strong Shot (DJ02)")]
    [Tooltip("Ángulo base en grados aplicado al golpe fuerte terrestre con cámara horizontal.")]
    [SerializeField] private float strongBaseElevationDeg = 25f;

    [Tooltip("Ángulo vertical mínimo garantizado en grados para el golpe fuerte terrestre cuando el margen de altura lo permite.")]
    [SerializeField] private float strongMinElevationDeg = 15f;

    [Tooltip("Ángulo vertical máximo permitido en grados para el golpe fuerte terrestre controlado por cámara.")]
    [SerializeField] private float strongMaxElevationDeg = 40f;

    [Tooltip("Altura máxima segura objetivo en metros para el cálculo balístico del golpe fuerte terrestre.")]
    [SerializeField] private float strongSafeMaxApexHeight = 9f;

    [Header("Vertical Reception (DJ05)")]
    [Tooltip("Altura absoluta objetivo en metros para la recepción vertical mediante golpe débil.")]
    [SerializeField] private float receptionTargetHeight = 9f;

    [Tooltip("Velocidad mínima entrante de la pelota en m/s para activar la recepción vertical.")]
    [SerializeField] private float receptionMinIncomingSpeed = 3f;

    private const float ReceptionMaxApexMargin = 0.1f;

    [Header("Aerial Strong Shot (DJ03)")]
    [Tooltip("Velocidad mínima aplicada al remate aéreo fuerte en pelota normal (m/s).")]
    [SerializeField] private float aerialStrongMinSpeed = 24f;

    [Tooltip("Margen adicional al radio del balón para evitar impactos con postes y larguero en remates aéreos.")]
    [SerializeField] private float aerialStrongGoalClearance = 0.14f;

    [Header("Runtime (read-only)")]
    [Tooltip("Magnitud del daño o fuerza del último impacto recibido.")]
    [SerializeField] private float currentDamage;

    [Tooltip("Tiempo acumulado en reposo por debajo del umbral.")]
    [SerializeField] private float timeBelowStopThreshold;

    private bool _simulatePhysics = true;
    private int _lastHitterId = int.MinValue;
    private int _receptionReceiverId = int.MinValue;
    private int _strongPowerLevel;
    private float _activeShotMinCap;
    private bool _groundDecay;
    private float _lastGroundContactTime = -999f;
    private PlayerBallCarry _carrier;
    private bool _carried;
    private Vector3 _preCollisionVelocity;
    private Collider _selfCollider;

    [Header("Player Impact Knockback")]
    [Tooltip("Velocidad de referencia por defecto tras QuickHit (12 m/s).")]
    [SerializeField] private float baseQuickHitSpeed = 12f;
    [Tooltip("Distancia base de empuje en metros tras QuickHit (0.2 m).")]
    [SerializeField] private float baseKnockbackMeters = 0.2f;

    /// <summary>Magnitud de daño/impacto actual registrada en el balón.</summary>
    public float CurrentDamage => currentDamage;

    /// <summary>Indica si el balón se encuentra actualmente retenido por las manos de un jugador.</summary>
    public bool IsCarried => _carried;

    /// <summary>Portador actual del balón si está siendo retenido; null en caso contrario.</summary>
    public PlayerBallCarry Carrier => _carried ? _carrier : null;

    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
    }

    /// <summary>
    /// Configura restricciones angulares, asegura los drivers de peligros de arena y ajusta
    /// la autoridad física según el estado de la sesión de red en el momento del spawn.
    /// </summary>
    private void Awake()
    {
        if (!rb) rb = GetComponent<Rigidbody>();
        _selfCollider = GetComponent<Collider>();
        UnlockBallRotation();
        if (GetComponent<ArenaHazardBallDriver>() == null)
            gameObject.AddComponent<ArenaHazardBallDriver>();

        // Si ya estamos en sesión online como cliente no-servidor,
        // suspender físicas locales para prevenir discrepancias visuales en los primeros frames.
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsListening && !nm.IsServer)
            SetNetworkSimulationAuthority(false);
    }

    private void OnDisable()
    {
        if (_selfCollider == null)
            _selfCollider = GetComponent<Collider>();
        PlayerHitboxAvanzado.ClearTemporaryHitIgnoresForBall(_selfCollider);
    }

    /// <summary>
    /// Configura la autoridad de simulación del Rigidbody para adaptarse a la topología Host-Cliente.
    /// </summary>
    /// <param name="isAuthority">Verdadero si esta instancia es el Host/Servidor o juego local offline.</param>
    public void SetNetworkSimulationAuthority(bool isAuthority)
    {
        _simulatePhysics = isAuthority;
        if (rb == null)
            return;

        if (!isAuthority)
        {
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
        else
        {
            UnlockBallRotation();
        }
    }

    /// <summary>
    /// Bucle de simulación física fija autoritativa.
    /// Controla la velocidad máxima, atenuación de peloteo en suelo, rotación angular y reposo.
    /// </summary>
    private void FixedUpdate()
    {
        if (!_simulatePhysics || rb == null) return;
        if (_carried) return;

        ClampVelocity();
        ApplyGroundFriction(Time.fixedDeltaTime);
        SyncSpinToSpeed();
        UpdateRestState(Time.fixedDeltaTime);
        _preCollisionVelocity = rb.linearVelocity;
    }

    /// <summary>
    /// Aplica un impacto genérico sobre el balón (por ejemplo desde triggers, bots o atajos).
    /// </summary>
    /// <param name="direction">Dirección del vector de impulso.</param>
    /// <param name="speed">Velocidad lineal a aplicar.</param>
    /// <param name="damage">Magnitud de daño/fuerza registrada.</param>
    public void ApplyHit(Vector3 direction, float speed, float damage)
    {
        var nm = NetworkManager.Singleton;
        bool online = nm != null && nm.IsListening;

        if (online)
        {
            if (NetworkMatchBootstrapOnline.Instance != null)
            {
                NetworkMatchBootstrapOnline.Instance.RequestBallHit(direction, speed, damage);
                return;
            }

            if (!nm.IsServer) return;
        }

        ApplyHitLocal(direction, speed, damage, HitType.Light, null, false);
    }

    /// <summary>
    /// Aplica un impacto producido intencionalmente por un jugador (golpe ligero, fuerte o agarre).
    /// Enruta la orden al Host autoritativo si la partida es online o la ejecuta directamente si es local.
    /// </summary>
    /// <param name="direction">Dirección orientada del disparo.</param>
    /// <param name="speed">Velocidad base impartida por el golpe.</param>
    /// <param name="damage">Magnitud de daño base del ataque.</param>
    /// <param name="hitType">Tipo de golpe (Ligero o Fuerte).</param>
    /// <param name="hitter">Referencia al PlayerMotor del jugador atacante.</param>
    /// <param name="grab">Si es verdadero, solicita capturar el balón (Hold-to-Catch) en lugar de dispararlo.</param>
    public void ApplyPlayerHit(
        Vector3 direction,
        float speed,
        float damage,
        HitType hitType,
        PlayerMotor hitter,
        bool grab,
        bool preserveTrajectory = false)
    {
        var nm = NetworkManager.Singleton;
        bool online = nm != null && nm.IsListening;

        if (online)
        {
            if (NetworkMatchBootstrapOnline.Instance != null)
            {
                NetworkMatchBootstrapOnline.Instance.RequestBallHit(
                    direction, speed, damage, (byte)hitType, grab, preserveTrajectory);
                return;
            }

            if (!nm.IsServer) return;
        }

        ApplyHitLocal(direction, speed, damage, hitType, hitter, grab, preserveTrajectory);
    }

    /// <summary>
    /// Sobrecarga para impacto local con parámetros por defecto.
    /// </summary>
    public void ApplyHitLocal(Vector3 direction, float speed, float damage)
    {
        ApplyHitLocal(direction, speed, damage, HitType.Light, null, false);
    }

    /// <summary>
    /// Ejecución física local autoritativa de un impacto sobre el balón.
    /// 
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// 1. Si el balón ya está siendo transportado por el mismo jugador, descarta el impacto para evitar auto-colisión.
    /// 2. Consulta <see cref="ArenaHazardBallDriver.AllowHit"/> para comprobar si las reglas de la arena permiten golpear.
    /// 3. Notifica a <see cref="ArenaHazardBallDriver.OnKicked"/> para modular la velocidad según peligros activos.
    /// 4. Aplica el multiplicador de peloteo continuo mediante <see cref="NextRallyMultiplier"/>.
    /// 5. Si se solicitó agarre (<paramref name="grab"/>), invoca <see cref="PlayerBallCarry.BeginCarry"/> en el jugador.
    /// 6. Si no es agarre, impulsa el balón mediante <see cref="Launch"/>.
    /// </summary>
    public void ApplyHitLocal(
        Vector3 direction,
        float speed,
        float damage,
        HitType hitType,
        PlayerMotor hitter,
        bool grab,
        bool preserveTrajectory = false)
    {
        if (rb == null) return;
        if (_carried && _carrier != null && hitter != null && _carrier.GetComponent<PlayerMotor>() == hitter)
            return;

        PlayerBallCarry grabCarry = null;
        if (grab)
        {
            if (_carried || hitter == null)
                return;

            grabCarry = hitter.GetComponent<PlayerBallCarry>();
            if (grabCarry == null || !grabCarry.CanGrab)
                return;
        }

        var ballHazard = GetComponent<ArenaHazardBallDriver>();
        if (ballHazard != null && !ballHazard.AllowHit(hitter, hitType))
            return;

        if (!float.IsFinite(direction.x)
            || !float.IsFinite(direction.y)
            || !float.IsFinite(direction.z)
            || direction.sqrMagnitude < 0.0001f)
            direction = transform.forward;
        direction.Normalize();
        currentDamage = damage;

        bool isIron = ArenaHazardRuntime.Ball == BallHazard.Iron && !ArenaHazardRuntime.BallWarning;
        bool isExplosive = ArenaHazardRuntime.Ball == BallHazard.Explosive && !ArenaHazardRuntime.BallWarning;
        if (ballHazard != null)
            speed = ballHazard.OnKicked(speed, hitter, hitType);

        if (grab)
        {
            if (!isIron && hitType == HitType.Strong)
                speed = strongBaseSpeed;

            if (grabCarry.BeginCarry(this, hitType, direction, speed))
            {
                BeginCarry(grabCarry);
                timeBelowStopThreshold = 0f;
            }
            return;
        }

        bool aerialAllowed = CanPreserveAerialTrajectory(preserveTrajectory, hitType, hitter);
        if (preserveTrajectory && !aerialAllowed && hitType == HitType.Light)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f)
            {
                direction = transform.forward;
                direction.y = 0f;
                if (direction.sqrMagnitude < 0.0001f)
                    direction = Vector3.forward;
            }
            direction.Normalize();
        }

        if (ShouldTriggerVerticalReception(hitType, hitter, isIron, isExplosive, aerialAllowed))
        {
            ExecuteVerticalReception(hitter);
            return;
        }

        if (!isIron)
            speed = ResolvePowerProgressionSpeed(hitType, hitter, speed);
        _groundDecay = false;
        _activeShotMinCap = 0f;

        float shotScale = ArenaHazardGameplay.ShotSpeedScale(HazardSettings.ResolveTuning());
        bool isAerialStrongShot = false;
        if (hitType == HitType.Strong && aerialAllowed)
        {
            float effectiveSpeed = (!isIron ? Mathf.Max(speed, aerialStrongMinSpeed) : speed) * shotScale;
            if (GoalShotAim.TryComputeAerialStrongDirection(
                    hitter,
                    rb.position,
                    direction,
                    effectiveSpeed,
                    GetBallRadius(),
                    aerialStrongGoalClearance,
                    strongSafeMaxApexHeight,
                    out Vector3 goalDir))
            {
                speed = effectiveSpeed;
                direction = goalDir;
                isAerialStrongShot = true;
                _activeShotMinCap = speed + 4f;
            }
        }

        if (!isAerialStrongShot)
            speed *= shotScale;

        bool isStrongGroundLaunch = hitType == HitType.Strong && !isAerialStrongShot;
        if (isStrongGroundLaunch)
            direction = ResolveStrongParabolicDirection(direction, speed);

        ApplyTemporaryHitIgnore(hitter);

        Launch(direction, speed, overwriteVerticalVelocity: isStrongGroundLaunch || isAerialStrongShot);
        timeBelowStopThreshold = 0f;
    }

    /// <summary>
    /// Actualiza la posición del balón durante el transporte manual (Hold-to-Catch).
    /// </summary>
    /// <param name="worldPos">Posición espacial de sujeción dictada por el portador.</param>
    public void FollowCarry(Vector3 worldPos)
    {
        if (rb == null)
            return;
        rb.MovePosition(worldPos);
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
    }

    /// <summary>
    /// Concluye la fase de transporte del balón, restaurando sus propiedades dinámicas y opcionalmente lanzándolo.
    /// </summary>
    /// <param name="throwBall">Si es verdadero, dispara el balón en la dirección dada.</param>
    /// <param name="direction">Dirección orientada del lanzamiento.</param>
    /// <param name="speed">Velocidad del lanzamiento.</param>
    /// <param name="hitType">Tipo de golpe con el que se libera.</param>
    /// <param name="hitter">Jugador que realiza el lanzamiento.</param>
    public void EndCarry(bool throwBall, Vector3 direction, float speed, HitType hitType, PlayerMotor hitter)
    {
        _carried = false;
        _carrier = null;
        _strongPowerLevel = 0;
        _lastHitterId = (throwBall && hitter != null) ? hitter.GetInstanceID() : int.MinValue;
        _receptionReceiverId = int.MinValue;
        _activeShotMinCap = 0f;
        _groundDecay = false;
        if (rb == null)
            return;

        rb.isKinematic = false;
        UnlockBallRotation();
        transform.SetParent(null, true);

        if (throwBall)
        {
            speed *= ArenaHazardGameplay.ShotSpeedScale(HazardSettings.ResolveTuning());
            var hazard = GetComponent<ArenaHazardBallDriver>();
            hazard?.SnapshotArmContacts();
            bool isStrongThrow = hitType == HitType.Strong;
            if (isStrongThrow)
                direction = ResolveStrongParabolicDirection(direction, speed);
            Launch(direction, speed, overwriteVerticalVelocity: true);
        }
    }

    /// <summary>
    /// Coloca el balón en estado de transporte bloqueando velocidades cinemáticas.
    /// </summary>
    /// <param name="carry">Componente PlayerBallCarry del jugador que asume la posesión.</param>
    public void BeginCarry(PlayerBallCarry carry)
    {
        _carrier = carry;
        _carried = true;
        ResetPowerProgression();
        _groundDecay = false;
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
        }
    }

    /// <summary>
    /// Notifica que el balón ha hecho contacto con el suelo de la arena para amortiguación de rodadura y reinicio en baja velocidad.
    /// </summary>
    public void NotifyGroundHit()
    {
        if (_carried)
            return;
        _groundDecay = true;
        _lastGroundContactTime = Time.time;
    }

    /// <summary>
    /// Restablece el estado del balón tras la anotación de un gol o reinicio de saque neutral.
    /// </summary>
    public void ResetMatchState()
    {
        if (_carrier != null)
            _carrier.ReleaseWithoutThrow();
        _carried = false;
        _carrier = null;
        ResetPowerProgression();
        _groundDecay = false;
        _lastGroundContactTime = -999f;
        if (rb != null)
            rb.isKinematic = false;

        var hazard = GetComponent<ArenaHazardBallDriver>();
        hazard?.ResetAfterKickoff();
    }

    /// <summary>
    /// Imparte velocidad lineal y rotación angular de impacto sobre el Rigidbody.
    /// </summary>
    /// <param name="direction">Vector de dirección normalizado.</param>
    /// <param name="speed">Magnitud de la velocidad calculada.</param>
    private void Launch(Vector3 direction, float speed, bool overwriteVerticalVelocity = false)
    {
        if (rb == null)
            return;
        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector3.forward;
        direction.Normalize();

        Vector3 v = rb.linearVelocity;
        if (!overwriteVerticalVelocity && Mathf.Abs(direction.y) < 0.02f)
        {
            Vector3 xz = new Vector3(direction.x, 0f, direction.z);
            if (xz.sqrMagnitude < 0.0001f)
                xz = Vector3.forward;
            xz.Normalize();
            rb.linearVelocity = new Vector3(xz.x * speed, v.y, xz.z * speed);
            ApplyHitSpin(xz, speed);
        }
        else
        {
            rb.linearVelocity = direction * speed;
            Vector3 spinDir = new Vector3(direction.x, 0f, direction.z);
            if (spinDir.sqrMagnitude < 0.0001f)
                spinDir = Vector3.forward;
            ApplyHitSpin(spinDir.normalized, speed);
        }
    }

    private bool CanPreserveAerialTrajectory(bool preserveTrajectory, HitType hitType, PlayerMotor hitter)
    {
        if (!preserveTrajectory || (hitType != HitType.Strong && hitType != HitType.Light) || hitter == null)
            return false;

        var team = hitter.GetComponent<PlayerTeam>() ?? hitter.GetComponentInParent<PlayerTeam>();
        if (team == null)
            return false;

        var jump = hitter.GetComponent<PlayerJump>();
        if (jump != null && jump.enabled)
            return !jump.IsGroundedStable;

        if (jump != null)
            return !jump.IsGroundedForServerCheck() || (rb != null && rb.position.y > 1.15f);

        return false;
    }

    private void ApplyTemporaryHitIgnore(PlayerMotor hitter)
    {
        if (hitter == null)
            return;

        if (_selfCollider == null)
            _selfCollider = GetComponent<Collider>();
        Collider hitterCol = PlayerHitboxAvanzado.FindSolidPlayerCollider(hitter);
        PlayerHitboxAvanzado.BeginTemporaryHitIgnore(this, hitterCol, _selfCollider, 0.25f);
    }

    private bool ShouldTriggerVerticalReception(
        HitType hitType,
        PlayerMotor hitter,
        bool isIron,
        bool isExplosive,
        bool aerialAllowed)
    {
        if (hitType != HitType.Light || isIron || isExplosive || aerialAllowed || hitter == null || rb == null)
            return false;

        int hitterId = hitter.GetInstanceID();
        if (_lastHitterId == int.MinValue || hitterId == _lastHitterId)
            return false;

        Vector3 incomingVel = rb.linearVelocity;
        float minSpeed = Mathf.Max(0f, receptionMinIncomingSpeed);
        if (incomingVel.sqrMagnitude < minSpeed * minSpeed)
            return false;

        Vector3 toPlayerXZ = hitter.transform.position - rb.position;
        toPlayerXZ.y = 0f;
        Vector3 vXZ = new Vector3(incomingVel.x, 0f, incomingVel.z);

        return incomingVel.y <= -1.5f
            || vXZ.sqrMagnitude < 6.25f
            || toPlayerXZ.sqrMagnitude <= 1.0f
            || Vector3.Dot(toPlayerXZ.normalized, vXZ.normalized) > -0.15f;
    }

    /// <summary>
    /// Ejecuta la recepción vertical defensiva (DJ05): neutraliza el desplazamiento horizontal,
    /// eleva el balón hasta la altura objetivo sin superar el techo seguro y concede crédito único de remate.
    /// </summary>
    private void ExecuteVerticalReception(PlayerMotor hitter)
    {
        int hitterId = hitter.GetInstanceID();
        _lastHitterId = hitterId;
        _receptionReceiverId = hitterId;
        _activeShotMinCap = 0f;
        _groundDecay = false;

        ApplyTemporaryHitIgnore(hitter);

        float deltaY = receptionTargetHeight - rb.position.y;
        float verticalSpeed = 0f;
        if (deltaY > ReceptionMaxApexMargin)
        {
            float gravity = Mathf.Abs(Physics.gravity.y);
            if (gravity > 0.0001f)
                verticalSpeed = Mathf.Sqrt(2f * gravity * deltaY);
        }

        UnlockBallRotation();
        rb.linearVelocity = Vector3.up * verticalSpeed;
        rb.angularVelocity = Vector3.zero;
        timeBelowStopThreshold = 0f;
    }

    /// <summary>
    /// Resuelve de forma autoritativa la inclinación parabólica del golpe fuerte terrestre (DJ02),
    /// combinando elevación base más elevación de cámara y limitando el ángulo según altura y velocidad efectivas.
    /// </summary>
    private Vector3 ResolveStrongParabolicDirection(Vector3 rawDirection, float speed)
    {
        Vector3 flat = new Vector3(rawDirection.x, 0f, rawDirection.z);
        float horizMag = flat.magnitude;
        float cameraElevationDeg = horizMag > 0.0001f
            ? Mathf.Atan2(rawDirection.y, horizMag) * Mathf.Rad2Deg
            : (rawDirection.y >= 0f ? 90f : -90f);

        if (horizMag <= 0.0001f)
        {
            flat = transform.forward;
            flat.y = 0f;
            if (flat.sqrMagnitude < 0.0001f)
                flat = Vector3.forward;
        }
        flat.Normalize();

        float minDeg = Mathf.Clamp(strongMinElevationDeg, 0f, 89f);
        float maxDeg = Mathf.Clamp(strongMaxElevationDeg, minDeg, 89f);
        float desiredDeg = Mathf.Clamp(strongBaseElevationDeg + cameraElevationDeg, minDeg, maxDeg);

        float launchY = rb != null ? rb.position.y : transform.position.y;
        float gravity = Mathf.Abs(Physics.gravity.y);
        float availableHeight = strongSafeMaxApexHeight - launchY;
        float ballisticMaxDeg;

        if (availableHeight <= 0f)
        {
            ballisticMaxDeg = 0f;
        }
        else if (gravity > 0.0001f && speed > 0.0001f)
        {
            float maxVy = Mathf.Sqrt(2f * gravity * availableHeight);
            float sinCap = Mathf.Clamp01(maxVy / speed);
            ballisticMaxDeg = Mathf.Asin(sinCap) * Mathf.Rad2Deg;
        }
        else
        {
            ballisticMaxDeg = maxDeg;
        }

        float finalDeg = Mathf.Min(desiredDeg, ballisticMaxDeg);
        float rad = finalDeg * Mathf.Deg2Rad;
        return (flat * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad)).normalized;
    }

    private void ResetPowerProgression()
    {
        _strongPowerLevel = 0;
        _lastHitterId = int.MinValue;
        _receptionReceiverId = int.MinValue;
        _activeShotMinCap = 0f;
    }

    private int MaxPowerSteps()
    {
        if (strongSpeedStep <= 0.0001f || strongMaxSpeed <= strongBaseSpeed)
            return 0;
        return Mathf.Max(0, Mathf.FloorToInt((strongMaxSpeed - strongBaseSpeed + 0.0001f) / strongSpeedStep));
    }

    private float GetCurrentStrongSpeed()
    {
        return Mathf.Min(strongMaxSpeed, strongBaseSpeed + strongSpeedStep * _strongPowerLevel);
    }

    /// <summary>
    /// Resuelve la velocidad de lanzamiento según los niveles de potencia del golpe fuerte (DJ06).
    /// Los golpes débiles conservan su velocidad base y habilitan devolución fuerte del rival sin escalar por sí mismos.
    /// </summary>
    private float ResolvePowerProgressionSpeed(HitType hitType, PlayerMotor hitter, float baseSpeed)
    {
        int id = hitter != null ? hitter.GetInstanceID() : int.MinValue;
        int receptionReceiverId = _receptionReceiverId;
        _receptionReceiverId = int.MinValue;

        if (hitType != HitType.Strong)
        {
            if (id != int.MinValue)
                _lastHitterId = id;
            return baseSpeed;
        }

        bool validReturn = _lastHitterId != int.MinValue
            && id != int.MinValue
            && (id != _lastHitterId || id == receptionReceiverId);

        if (validReturn)
            _strongPowerLevel = Mathf.Min(MaxPowerSteps(), _strongPowerLevel + 1);
        else if (_lastHitterId == int.MinValue)
            _strongPowerLevel = 0;

        _lastHitterId = id;
        return GetCurrentStrongSpeed();
    }

    /// <summary>
    /// Amortigua progresivamente la velocidad horizontal cuando el balón rueda sobre el suelo sin reducir el nivel de potencia.
    /// </summary>
    private void ApplyGroundFriction(float dt)
    {
        if (!_groundDecay || rb == null)
            return;

        Vector3 v = rb.linearVelocity;
        Vector3 xz = new Vector3(v.x, 0f, v.z);
        if (xz.sqrMagnitude < 0.0025f)
            return;

        xz *= Mathf.Max(0.2f, 1f - 0.18f * dt);
        rb.linearVelocity = new Vector3(xz.x, v.y, xz.z);
    }

    /// <summary>
    /// Libera las restricciones de rotación del Rigidbody para garantizar rodadura física tridimensional realista.
    /// </summary>
    private void UnlockBallRotation()
    {
        if (rb == null)
            return;

        rb.freezeRotation = false;
        rb.constraints &= ~RigidbodyConstraints.FreezeRotation;
        rb.maxAngularVelocity = 100f;
    }

    /// <summary>
    /// Obtiene el radio geométrico del collider esférico teniendo en cuenta la escala del transform.
    /// </summary>
    private float GetBallRadius()
    {
        var sphere = GetComponent<SphereCollider>();
        if (sphere != null)
            return Mathf.Max(0.05f, sphere.radius * Mathf.Max(0.01f, transform.lossyScale.x));
        return 0.5f;
    }

    /// <summary>
    /// Consulta al director de peligros de arena (<see cref="ArenaHazardDirector"/>) la escala de giro angular activa.
    /// </summary>
    private float GetSpinScale()
    {
        var t = HazardSettings.ResolveTuning();
        return t != null ? t.ballSpinScale : 1f;
    }

    /// <summary>
    /// Sincroniza la velocidad angular del balón con su velocidad de avance sobre el plano horizontal para
    /// que la textura ruede de manera realista sobre el pavimento.
    /// </summary>
    private void SyncSpinToSpeed()
    {
        Vector3 v = rb.linearVelocity;
        Vector3 xz = new Vector3(v.x, 0f, v.z);
        float speed = xz.magnitude;
        Vector3 current = rb.angularVelocity;

        if (speed < 0.12f)
        {
            rb.angularVelocity = Vector3.Lerp(current, new Vector3(0f, current.y, 0f), Time.fixedDeltaTime * 6f);
            return;
        }

        Vector3 axis = Vector3.Cross(Vector3.up, xz);
        if (axis.sqrMagnitude < 0.0001f)
            return;

        float targetOmega = (speed / GetBallRadius()) * GetSpinScale();
        Vector3 targetRoll = axis.normalized * targetOmega;
        Vector3 blended = Vector3.Lerp(current, targetRoll, 0.28f);
        blended.y = current.y;
        rb.angularVelocity = blended;
    }

    /// <summary>
    /// Imprime un torque angular inicial instantáneo al ser golpeado en una dirección determinada.
    /// </summary>
    private void ApplyHitSpin(Vector3 direction, float speed)
    {
        if (rb == null)
            return;

        UnlockBallRotation();

        Vector3 axis = Vector3.Cross(Vector3.up, direction);
        if (axis.sqrMagnitude < 0.0001f)
            axis = Vector3.right;
        axis.Normalize();

        rb.angularVelocity = axis * (speed / GetBallRadius()) * GetSpinScale();
    }

    /// <summary>
    /// Limita la velocidad lineal máxima del balón según el tope configurado o las modificaciones
    /// ambientales impuestas por la arena activa (e.g. Balón de Hierro en <see cref="ArenaHazardRuntime"/>).
    /// </summary>
    private void ClampVelocity()
    {
        if (rb == null) return;

        Vector3 v = rb.linearVelocity;

        float cap = Mathf.Max(Mathf.Max(maxSpeed, GetCurrentStrongSpeed() + 4f), _activeShotMinCap);
        if (ArenaHazardRuntime.Ball == BallHazard.Iron && !ArenaHazardRuntime.BallWarning)
        {
            var t = HazardSettings.ResolveTuning();
            if (t != null)
                cap = t.ironMaxSpeed;
        }

        if (clampOnlyXZ)
        {
            Vector3 xz = new Vector3(v.x, 0f, v.z);
            float xzMag = xz.magnitude;

            if (xzMag > cap)
            {
                Vector3 xzClamped = xz / xzMag * cap;
                rb.linearVelocity = new Vector3(xzClamped.x, v.y, xzClamped.z);
            }
        }
        else
        {
            float mag = v.magnitude;
            if (mag > cap)
                rb.linearVelocity = v / mag * cap;
        }
    }

    /// <summary>
    /// Actualiza el temporizador de detención continua si la velocidad desciende del umbral mínimo.
    /// </summary>
    private void UpdateRestState(float dt)
    {
        float speed = rb.linearVelocity.magnitude;

        if (speed < stopSpeedThreshold)
            timeBelowStopThreshold += dt;
        else
            timeBelowStopThreshold = 0f;

        if ((_strongPowerLevel > 0 || _lastHitterId != int.MinValue)
            && (Time.time - _lastGroundContactTime) <= 0.15f
            && speed < powerResetSpeedThreshold)
        {
            ResetPowerProgression();
        }
    }

    /// <summary>
    /// Comprueba si el balón ha permanecido detenido el tiempo suficiente para considerarlo en reposo absoluto.
    /// </summary>
    /// <returns>Verdadero si el tiempo detenido iguala o supera <see cref="stopTimeToConsiderResting"/>.</returns>
    public bool IsResting()
    {
        return timeBelowStopThreshold >= stopTimeToConsiderResting;
    }

    /// <summary>
    /// Gestiona la colisión física contra jugadores cuando estos no devuelven la pelota antes del impacto.
    /// Según la velocidad del balón (QuickHit base vs Strong / rally acumulado), empuja al jugador en la dirección
    /// que llevaba la pelota:
    /// - Con velocidad base QuickHit (~12 m/s): impulso de 0.2m.
    /// - Con velocidad extra: 0.2m * (porcentaje extra de velocidad / 2).
    ///   Ej: +20% extra -> 0.2 * (20 / 2) = 2.0m.
    ///   Ej: +40% extra -> 0.2 * (40 / 2) = 4.0m.
    /// </summary>
    private void OnCollisionEnter(Collision collision)
    {
        if (!_simulatePhysics || _carried)
            return;

        var motor = collision.collider.GetComponentInParent<PlayerMotor>();
        if (motor == null)
            return;

        // Si el jugador está transportando la pelota, ignorar impacto
        if (_carrier != null && _carrier.GetComponent<PlayerMotor>() == motor)
            return;

        // Si el jugador está esquivando activamente con Dash, no sufre el empuje
        if (motor.IsDodging)
            return;

        // Si el jugador está en postura de agarre (Hold para Catch), capturar el balón en lugar de colisionar físicamente
        var carry = motor.GetComponent<PlayerBallCarry>();
        if (carry != null && carry.CanGrab && !carry.IsHolding)
        {
            var input = motor.GetComponent<PlayerInputHandler>();
            if (input != null && (input.HitLightHeld || input.HitStrongHeld))
            {
                HitType ht = input.HitStrongHeld ? HitType.Strong : HitType.Light;
                if (carry.WantsGrab(ht))
                {
                    carry.NotifyGrabIntent(ht);
                    float spd = (ht == HitType.Strong) ? 18f : 12f;
                    Vector3 throwDir = motor.transform.forward;
                    var combat = motor.GetComponent<PlayerCombatAvanzado>();
                    if (combat != null)
                    {
                        Vector3 aim = combat.GetAimDirection();
                        if (aim.sqrMagnitude > 0.0001f) throwDir = aim;
                    }
                    ApplyPlayerHit(throwDir, spd, 10f, ht, motor, true);
                    return;
                }
            }
        }

        var playerRb = motor.GetComponent<Rigidbody>();
        if (playerRb == null || playerRb.isKinematic)
            return;

        // Determinar vector de dirección y velocidad efectiva antes de la resolución del choque
        Vector3 incomingVel = _preCollisionVelocity;
        if (incomingVel.sqrMagnitude < 0.25f && rb != null)
            incomingVel = rb.linearVelocity;

        Vector3 pushDir = incomingVel;
        pushDir.y = 0f;
        if (pushDir.sqrMagnitude < 0.001f)
        {
            pushDir = motor.transform.position - transform.position;
            pushDir.y = 0f;
        }

        if (pushDir.sqrMagnitude < 0.0001f)
            pushDir = transform.forward;

        pushDir.Normalize();

        float effectiveSpeed = incomingVel.magnitude;
        float refSpeed = baseQuickHitSpeed > 0.1f ? baseQuickHitSpeed : 12f;

        // Si la pelota lleva velocidad despreciable (ej. en reposo o rodando muy lento), no desplazar
        if (effectiveSpeed < 1.0f)
            return;

        float knockbackDist;
        if (effectiveSpeed <= refSpeed + 0.1f)
        {
            // Velocidad base QuickHit o inferior
            knockbackDist = baseKnockbackMeters; // 0.2m
        }
        else
        {
            // Velocidad extra acumulada (StrongHit o Rally)
            float extraPercent = ((effectiveSpeed - refSpeed) / refSpeed) * 100f;
            knockbackDist = baseKnockbackMeters * (extraPercent / 2f);
            if (knockbackDist < baseKnockbackMeters)
                knockbackDist = baseKnockbackMeters;
        }

        // Convertir la distancia de desplazamiento objetivo a impulso de velocidad instantáneo
        // En Unity con ForceMode.VelocityChange: dv = distancia / dt_efectivo (o impulso equivalente)
        float impulse = knockbackDist / Time.fixedDeltaTime;
        // Limitamos impulso por seguridad para no desbordar física si rally es extremo
        impulse = Mathf.Min(impulse, 80f);

        playerRb.AddForce(pushDir * impulse, ForceMode.VelocityChange);
    }
}