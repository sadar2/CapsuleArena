using UnityEngine;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match;

/// <summary>
/// PROPÓSITO: Implementación canónica de la mecánica "Hold para Catch" (Fase 11) en el jugador.
/// Permite atrapar, transportar y lanzar el balón manteniendo presionado el botón de golpe (débil o fuerte).
/// Controla la ventana de retención segura (2.0s), la sobrecarga explosiva si se retiene más de 2.5s,
/// la supresión temporal de colisiones físicas entre jugador y balón, y la sincronización cliente-servidor en partidas online.
/// 
/// DÓNDE SE COLOCA (UNITY):
/// - En el GameObject raíz del Prefab del Jugador (ej. "Player_Capsule" o "PlayerNetwork").
/// - Es añadido automáticamente por PlayerMotor.Awake() si no se encuentra en el Inspector.
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - [RequireComponent] PlayerInputHandler: Consulta HitLightHeld y HitStrongHeld para evaluar la intención de agarre.
/// - [RequireComponent] PlayerMotor: Referencia al motor para asociar al portador del balón.
/// - holdPoint: Punto de anclaje frontal donde se posiciona el balón mientras es transportado (si es null,
///   se crea un hijo "BallHoldPoint" a 1.15m al frente y 0.7m de altura).
/// </summary>
[RequireComponent(typeof(PlayerInputHandler))]
[RequireComponent(typeof(PlayerMotor))]
public sealed class PlayerBallCarry : MonoBehaviour
{
    /// <summary>Tiempo máximo recomendado de posesión segura antes de que el balón comience a sobrecalentarse (2.0 segundos).</summary>
    public const float SafeHoldSeconds = 2f;

    /// <summary>Tiempo límite absoluto tras el cual el balón detona por retención excesiva (2.5 segundos).</summary>
    public const float ExplodeHoldSeconds = 2.5f;

    /// <summary>Tiempo de recarga (5.0 segundos) antes de poder volver a atrapar el balón tras haberlo lanzado.</summary>
    public const float CooldownSeconds = 5f;

    /// <summary>Duración máxima de protección de colisión en el cliente Guest mientras espera confirmación del Host.</summary>
    private const float PendingGrabProtectionSeconds = 0.35f;

    [Header("Hold Transform")]
    [Tooltip("Punto de anclaje al que se adhiere el balón durante la posesión.")]
    [SerializeField] private Transform holdPoint;

    [Tooltip("Distancia frontal de separación del punto de anclaje respecto al centro del jugador.")]
    [SerializeField] private float holdForward = 1.15f;

    [Tooltip("Elevación vertical del punto de anclaje respecto a los pies del jugador.")]
    [SerializeField] private float holdHeight = 0.7f;

    [Header("Overhold Penalty")]
    [Tooltip("Magnitud del impulso físico aplicado al jugador hacia arriba cuando el balón explota por sobrecarga.")]
    [SerializeField] private float overholdLaunch = 4f;

    [Header("Hold Tuning")]
    [Tooltip("Tiempo mínimo en segundos sosteniendo el botón para considerar intención de agarre (Hold para Catch).")]
    [SerializeField] private float minHoldSecondsToCatch = 0.08f;

    private float _lightPressStartTime = -1f;
    private float _strongPressStartTime = -1f;

    private PlayerInputHandler _input;
    private PlayerMotor _motor;
    private Rigidbody _rb;
    private BallController _held;
    private HitType _heldWith;
    private Vector3 _throwDir = Vector3.forward;
    private float _throwSpeed = 12f;
    private float _holdStart = -999f;
    private float _readyAt;
    private Collider _playerCol;
    private Collider _ballCol;
    private Collider _deferredRestoreBallCol;
    private GameStateManager _gsm;
    private bool _watchRemoteRelease;

    // Estado de posesión remota en cliente Guest (autoridad del Host vía NetworkMatchBootstrapOnline)
    private bool _remoteHolding;
    private bool _pendingGrabProtection;
    private float _pendingGrabUntil;
    private bool _pendingGrabBlockedUntilRelease;
    private bool _pendingRemoteRestore;
    private float _remoteRestoreEarliestTime;
    private Collider _remoteIgnoredBallCol;

    /// <summary>
    /// Indica si el jugador puede atrapar el balón en este instante (sin balón en mano y cooldown superado).
    /// Consultado por PlayerHitboxAvanzado al detectar una colisión con el balón.
    /// </summary>
    public bool CanGrab => _held == null && !_remoteHolding && Time.time >= _readyAt;

    /// <summary>
    /// Indica si la pareja jugador-balón tiene activa una protección de colisión por captura o liberación diferida.
    /// </summary>
    public bool IsBallCollisionProtected(Collider ballCol)
    {
        if (ballCol == null)
            return false;

        if (_held != null && _ballCol == ballCol)
            return true;

        if (_deferredRestoreBallCol == ballCol)
            return true;

        return _remoteIgnoredBallCol == ballCol
            && (_remoteHolding || _pendingGrabProtection || _pendingRemoteRestore);
    }

    /// <summary>
    /// Indica si el jugador tiene actualmente el balón en posesión activa (local/Host o confirmada en Guest).
    /// </summary>
    public bool IsHolding => _held != null || _remoteHolding;

    /// <summary>
    /// Transform de anclaje donde el balón debe seguir al portador en cada ciclo de FixedUpdate.
    /// </summary>
    public Transform HoldAnchor => holdPoint != null ? holdPoint : transform;

    /// <summary>
    /// Inicializa referencias internas y genera el Transform de anclaje frontal si no fue asignado.
    /// </summary>
    private void Awake()
    {
        _input = GetComponent<PlayerInputHandler>();
        _motor = GetComponent<PlayerMotor>();
        _rb = GetComponent<Rigidbody>();
        _playerCol = FindSolidCollider();
        if (holdPoint == null)
        {
            var go = new GameObject("BallHoldPoint");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, holdHeight, holdForward);
            holdPoint = go.transform;
        }
    }

    /// <summary>
    /// Evalúa si el usuario mantiene pulsado el botón correspondiente al tipo de golpe ejecutado.
    /// FLUJO:
    /// - Consultado por PlayerHitboxAvanzado al colisionar: si devuelve true y CanGrab es true,
    ///   el golpe se convierte en captura en lugar de rechace cinético.
    /// </summary>
    /// <param name="type">Tipo de golpe (Light o Strong).</param>
    /// <returns>True si el botón asociado se encuentra presionado en este frame.</returns>
    public bool WantsGrab(HitType type)
    {
        if (_input == null)
            return false;
        if (type == HitType.Strong)
        {
            if (!_input.HitStrongHeld) return false;
            if (_strongPressStartTime < 0f) _strongPressStartTime = Time.time;
            return (Time.time - _strongPressStartTime) >= minHoldSecondsToCatch;
        }

        if (!_input.HitLightHeld) return false;
        if (_lightPressStartTime < 0f) _lightPressStartTime = Time.time;
        return (Time.time - _lightPressStartTime) >= minHoldSecondsToCatch;
    }

    /// <summary>
    /// Notifica la intención de agarre en clientes remotos (no host/servidor) para coordinar
    /// la liberación de red y activar protección temporal no renovable de colisión durante el RTT.
    /// </summary>
    /// <param name="type">Tipo de golpe con el que se pretende atrapar.</param>
    public void NotifyGrabIntent(HitType type)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening || nm.IsServer)
            return;

        _watchRemoteRelease = true;
        _heldWith = type;
        _holdStart = Time.time;

        // Protección temporal acotada (0.35s) no renovable mientras se confirma la captura en el Host
        if (!_remoteHolding && !_pendingGrabProtection && !_pendingGrabBlockedUntilRelease)
        {
            Collider ballCol = NetworkMatchBootstrapOnline.Instance != null
                ? NetworkMatchBootstrapOnline.Instance.BallCollider
                : null;
            if (ballCol == null)
            {
                var ball = FindFirstObjectByType<BallController>();
                ballCol = ball != null ? ball.GetComponent<Collider>() : null;
            }

            if (ballCol != null)
            {
                _pendingGrabProtection = true;
                _pendingGrabUntil = Time.time + PendingGrabProtectionSeconds;
                _pendingGrabBlockedUntilRelease = true;
                _pendingRemoteRestore = false;
                SetRemoteBallCollisionIgnored(ballCol, true);
            }
        }
    }

    /// <summary>
    /// Aplica en clientes Guest el estado autoritativo de posesión confirmado por el Host.
    /// Gestiona la transición sin fisuras entre protección temporal, posesión confirmada y restauración segura.
    /// </summary>
    public void SetRemoteCarryState(bool holding, Collider ballCol, bool applyCooldown)
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening || nm.IsServer)
            return;

        if (holding)
        {
            _remoteHolding = true;
            _pendingGrabProtection = false;
            _pendingRemoteRestore = false;
            SetRemoteBallCollisionIgnored(ballCol, true);

            // Si el Guest soltó el botón antes de recibir confirmación, solicitar liberación inmediata al Host
            if (HasLocalHoldInput())
            {
                bool lightHeld = _input != null && _input.HitLightHeld;
                bool strongHeld = _input != null && _input.HitStrongHeld;
                bool stillHolding = (_heldWith == HitType.Strong) ? strongHeld : lightHeld;
                if (!stillHolding)
                {
                    _watchRemoteRelease = false;
                    NetworkMatchBootstrapOnline.Instance?.RequestBallCarryRelease(GetCurrentThrowDirection());
                }
                else
                {
                    _watchRemoteRelease = true;
                }
            }
            return;
        }

        bool wasHolding = _remoteHolding;
        _remoteHolding = false;
        _pendingGrabProtection = false;
        _watchRemoteRelease = false;

        if (wasHolding && applyCooldown)
            _readyAt = Time.time + CooldownSeconds;

        if (_remoteIgnoredBallCol != null)
        {
            _pendingRemoteRestore = true;
            _remoteRestoreEarliestTime = applyCooldown ? (Time.time + 0.35f) : Time.time;
        }
    }

    /// <summary>
    /// Restaura de inmediato cualquier estado remoto pendiente (desconexión, fin de partida o despawn).
    /// </summary>
    public void ClearRemoteCarryStateImmediate()
    {
        _remoteHolding = false;
        _pendingGrabProtection = false;
        _pendingGrabBlockedUntilRelease = false;
        _pendingRemoteRestore = false;
        _watchRemoteRelease = false;
        SetRemoteBallCollisionIgnored(null, false);
    }

    private void SetRemoteBallCollisionIgnored(Collider ballCol, bool ignore)
    {
        if (_playerCol == null)
            _playerCol = FindSolidCollider();

        if (ignore)
        {
            if (ballCol == null || _playerCol == null)
                return;

            if (_remoteIgnoredBallCol != null && _remoteIgnoredBallCol != ballCol
                && !PlayerHitboxAvanzado.HasActiveHitIgnore(_playerCol, _remoteIgnoredBallCol))
                Physics.IgnoreCollision(_playerCol, _remoteIgnoredBallCol, false);

            _remoteIgnoredBallCol = ballCol;
            Physics.IgnoreCollision(_playerCol, _remoteIgnoredBallCol, true);
        }
        else if (_remoteIgnoredBallCol != null)
        {
            if (_playerCol != null && !PlayerHitboxAvanzado.HasActiveHitIgnore(_playerCol, _remoteIgnoredBallCol))
                Physics.IgnoreCollision(_playerCol, _remoteIgnoredBallCol, false);
            _remoteIgnoredBallCol = null;
        }
    }

    private bool IsBallOverlappingPlayer(Collider ballCol)
    {
        if (_playerCol == null || ballCol == null || !_playerCol.enabled || !ballCol.enabled)
            return false;

        Bounds playerBounds = _playerCol.bounds;
        playerBounds.Expand(0.05f);
        return playerBounds.Intersects(ballCol.bounds);
    }

    /// <summary>
    /// Comienza activamente la posesión física del balón por parte de este jugador.
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// - Es invocado por BallController.ApplyPlayerHit() en el Host cuando la condición de captura se cumple.
    /// - Desactiva colisiones mutuas entre jugador y balón con Physics.IgnoreCollision para evitar empujes anómalos.
    /// </summary>
    /// <param name="ball">Instancia del balón a sujetar.</param>
    /// <param name="type">Tipo de golpe usado para la captura.</param>
    /// <param name="throwDir">Dirección vectorial calculada para el lanzamiento posterior.</param>
    /// <param name="throwSpeed">Velocidad que se imprimirá al balón al soltar el botón.</param>
    /// <returns>True si la posesión inició exitosamente.</returns>
    public bool BeginCarry(BallController ball, HitType type, Vector3 throwDir, float throwSpeed)
    {
        if (ball == null || !CanGrab)
            return false;

        _held = ball;
        _heldWith = type;
        _throwDir = throwDir.sqrMagnitude > 0.0001f ? throwDir.normalized : transform.forward;
        _throwSpeed = throwSpeed;
        _holdStart = Time.time;
        _watchRemoteRelease = false;
        _ballCol = ball.GetComponent<Collider>();
        if (_playerCol != null && _ballCol != null)
            Physics.IgnoreCollision(_playerCol, _ballCol, true);
        return true;
    }

    /// <summary>
    /// Suelta el balón de inmediato sin aplicar velocidad de lanzamiento ni tiempo de recarga
    /// (usado en pausas, goles o reinicios de escenario).
    /// </summary>
    public void ReleaseWithoutThrow()
    {
        EndCarry(false, Vector3.zero, 0f, applyCooldown: false);
    }

    /// <summary>
    /// Calcula la dirección vectorial actual hacia la que apunta el jugador al lanzar el balón.
    /// Conserva la inclinación 3D de la cámara en liberaciones fuertes y se mantiene plana (XZ) en débiles.
    /// </summary>
    private Vector3 GetCurrentThrowDirection()
    {
        var combat = GetComponent<PlayerCombatAvanzado>();
        if (combat != null)
        {
            Vector3 aim = (_heldWith == HitType.Strong) ? combat.GetAimDirection3D() : combat.GetAimDirection();
            if (aim.sqrMagnitude > 0.0001f)
                return aim.normalized;
        }

        Vector3 fwd = transform.forward;
        if (_heldWith != HitType.Strong)
            fwd.y = 0f;
        if (fwd.sqrMagnitude > 0.0001f)
            return fwd.normalized;

        return _throwDir.sqrMagnitude > 0.0001f ? _throwDir : Vector3.forward;
    }

    /// <summary>
    /// Ejecuta el lanzamiento de la pelota ordenado a través de RPC de red en clientes sincronizados,
    /// validando la dirección de apuntado recibida del propietario y manteniendo la autoridad del Host.
    /// </summary>
    public void NetworkReleaseThrow(Vector3 aimDirection)
    {
        if (_held == null)
            return;

        Vector3 throwDir = ResolveValidatedThrowDirection(aimDirection);
        EndCarry(true, throwDir, _throwSpeed);
    }

    private Vector3 ResolveValidatedThrowDirection(Vector3 aimDirection)
    {
        if (float.IsFinite(aimDirection.x)
            && float.IsFinite(aimDirection.y)
            && float.IsFinite(aimDirection.z))
        {
            Vector3 flat = new Vector3(aimDirection.x, 0f, aimDirection.z);
            if (flat.sqrMagnitude >= 0.0001f)
                return (_heldWith == HitType.Strong) ? aimDirection.normalized : flat.normalized;
        }

        return GetCurrentThrowDirection();
    }

    /// <summary>
    /// Bucle de control y temporización de la posesión en Update().
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// 1. Comprueba GameStateManager.IsPaused: libera el balón pacíficamente si la partida se pausa.
    /// 2. En clientes online sin balón local (_watchRemoteRelease): supervisa si el botón se soltó
    ///    para enviar un RPC al servidor mediante NetworkMatchBootstrapOnline.Instance.RequestBallCarryRelease().
    /// 3. Comprueba sobrecarga (Time.time - _holdStart >= ExplodeHoldSeconds): si se retuvo más de 2.5s,
    ///    invoca OverholdExplode().
    /// 4. Si el jugador local soltó el botón (!WantsGrab), llama a EndCarry() para disparar el lanzamiento.
    /// </summary>
    private void Update()
    {
        if (_gsm == null)
            _gsm = FindFirstObjectByType<GameStateManager>();
        if (_gsm != null && _gsm.IsPaused)
        {
            if (_held != null)
                EndCarry(false, Vector3.zero, 0f, applyCooldown: false);
            _watchRemoteRelease = false;
            return;
        }

        bool lightHeld = _input != null && _input.HitLightHeld;
        if (lightHeld)
        {
            if (_lightPressStartTime < 0f) _lightPressStartTime = Time.time;
        }
        else
        {
            _lightPressStartTime = -1f;
        }

        bool strongHeld = _input != null && _input.HitStrongHeld;
        if (strongHeld)
        {
            if (_strongPressStartTime < 0f) _strongPressStartTime = Time.time;
        }
        else
        {
            _strongPressStartTime = -1f;
        }

        if (!lightHeld && !strongHeld)
            _pendingGrabBlockedUntilRelease = false;

        // Expiración de protección temporal si el Host no confirmó la captura en 0.35s
        if (_pendingGrabProtection && !_remoteHolding && Time.time >= _pendingGrabUntil)
        {
            _pendingGrabProtection = false;
            _watchRemoteRelease = false;
            if (_remoteIgnoredBallCol != null)
            {
                _pendingRemoteRestore = true;
                _remoteRestoreEarliestTime = Time.time;
            }
        }

        // Restauración segura de colisión en Guest: solo cuando no exista solapamiento físico ni protección de golpe vigente
        if (_pendingRemoteRestore && !_remoteHolding && !_pendingGrabProtection && Time.time >= _remoteRestoreEarliestTime)
        {
            if (_remoteIgnoredBallCol == null
                || (!IsBallOverlappingPlayer(_remoteIgnoredBallCol)
                    && !PlayerHitboxAvanzado.HasActiveHitIgnore(_playerCol, _remoteIgnoredBallCol)))
            {
                SetRemoteBallCollisionIgnored(null, false);
                _pendingRemoteRestore = false;
            }
        }

        bool stillHolding = (_heldWith == HitType.Strong) ? strongHeld : lightHeld;

        // Supervisión en clientes remotos
        if (_watchRemoteRelease && _held == null)
        {
            if (!stillHolding)
            {
                _watchRemoteRelease = false;
                if (NetworkMatchBootstrapOnline.Instance != null)
                    NetworkMatchBootstrapOnline.Instance.RequestBallCarryRelease(GetCurrentThrowDirection());
            }
            return;
        }

        if (_held == null)
            return;

        // Comprobación de tiempo límite de posesión (castigo por retención excesiva)
        float heldFor = Time.time - _holdStart;
        if (heldFor >= ExplodeHoldSeconds)
        {
            OverholdExplode();
            return;
        }

        // Lanzamiento al soltar el botón retenido en la dirección actual de apuntado
        if (HasLocalHoldInput() && !stillHolding)
        {
            Vector3 throwDir = GetCurrentThrowDirection();
            EndCarry(true, throwDir, _throwSpeed);
        }
    }

    /// <summary>
    /// Bucle físico para mantener el balón alineado al ancla frontal.
    /// FLUJO: Invoca BallController.FollowCarry(holdPoint.position) para que el balón se desplace suavemente
    /// sin jitter físico junto con la cápsula.
    /// </summary>
    private void FixedUpdate()
    {
        if (_held == null || holdPoint == null)
            return;
        _held.FollowCarry(holdPoint.position);
    }

    /// <summary>
    /// Determina si este jugador posee control local de entrada (en modo local o como dueño de NetworkObject).
    /// </summary>
    private bool HasLocalHoldInput()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening)
            return true;
        var no = GetComponentInParent<NetworkObject>();
        if (no == null)
            return true;
        return no.IsOwner;
    }

    /// <summary>
    /// Localiza el collider sólido principal del jugador descartando triggers auxiliares.
    /// </summary>
    private Collider FindSolidCollider()
    {
        return PlayerHitboxAvanzado.FindSolidPlayerCollider(this);
    }

    /// <summary>
    /// Castigo por sobrecalentamiento de posesión: detona el balón, emite VFX de explosión
    /// y propulsa al jugador verticalmente mediante fuerzas físicas.
    /// FLUJO: Llama a ArenaHazardBallDriver.ExplodeAt() o PlayExplosionOnly() y aplica AddForce al Rigidbody.
    /// </summary>
    private void OverholdExplode()
    {
        var ball = _held;
        Vector3 pos = ball != null ? ball.transform.position : transform.position;
        EndCarry(false, Vector3.zero, 0f);

        var hazard = ball != null ? ball.GetComponent<Gameplay.Match.Hazards.ArenaHazardBallDriver>() : null;
        if (hazard != null)
            hazard.ExplodeAt(pos);
        else if (ball != null)
            Gameplay.Match.Hazards.ArenaHazardBallDriver.PlayExplosionOnly(pos);

        if (_rb != null && !_rb.isKinematic)
        {
            Vector3 dir = Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.4f + 0.2f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector3.up;
            dir.Normalize();
            _rb.AddForce(dir * overholdLaunch, ForceMode.VelocityChange);
        }
    }

    /// <summary>
    /// Finaliza el estado de posesión del balón.
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// 1. Asigna el tiempo de recarga _readyAt = Time.time + CooldownSeconds para impedir posesiones infinitas.
    /// 2. Restablece colisiones físicas normales con Physics.IgnoreCollision de forma diferida tras lanzamiento.
    /// 3. Invoca ball.EndCarry(throwBall, dir, speed, _heldWith, _motor) para que el balón retome su simulación
    ///    física con la inercia calculada.
    /// </summary>
    /// <param name="throwBall">True si se realiza un lanzamiento con impulso; false si se suelta inerte.</param>
    /// <param name="dir">Dirección vectorial del lanzamiento.</param>
    /// <param name="speed">Velocidad escalar imprimida al balón.</param>
    /// <param name="applyCooldown">Si es true, activa los 5 segundos de espera antes del próximo agarre.</param>
    private void EndCarry(bool throwBall, Vector3 dir, float speed, bool applyCooldown = true)
    {
        var ball = _held;
        _held = null;
        _watchRemoteRelease = false;
        if (applyCooldown)
            _readyAt = Time.time + CooldownSeconds;

        if (_playerCol != null && _ballCol != null)
        {
            if (throwBall)
                StartCoroutine(RestoreCollisionDeferred(_playerCol, _ballCol, 0.35f));
            else if (!PlayerHitboxAvanzado.HasActiveHitIgnore(_playerCol, _ballCol))
                Physics.IgnoreCollision(_playerCol, _ballCol, false);
        }
        _ballCol = null;

        if (ball != null)
        {
            if (throwBall)
                CapsuleArena.Core.Audio.SfxService.EnsureInstance()?.PlayQuickHit();
            ball.EndCarry(throwBall, dir, speed, _heldWith, _motor);
        }
    }

    private System.Collections.IEnumerator RestoreCollisionDeferred(Collider c1, Collider c2, float delay)
    {
        _deferredRestoreBallCol = c2;
        if (c1 == null || c2 == null)
        {
            _deferredRestoreBallCol = null;
            yield break;
        }

        yield return new WaitForSeconds(delay);
        while (c1 != null && c2 != null && PlayerHitboxAvanzado.HasActiveHitIgnore(c1, c2))
            yield return null;

        if (_deferredRestoreBallCol == c2)
            _deferredRestoreBallCol = null;

        if (c1 != null && c2 != null && !IsBallCollisionProtected(c2))
            Physics.IgnoreCollision(c1, c2, false);
    }

    /// <summary>
    /// Asegura la liberación limpia del balón si el componente se desactiva (p. ej. respawn o destrucción).
    /// </summary>
    private void OnDisable()
    {
        if (_held != null)
            EndCarry(false, Vector3.zero, 0f, applyCooldown: false);
        if (_deferredRestoreBallCol != null)
        {
            if (_playerCol != null && !PlayerHitboxAvanzado.HasActiveHitIgnore(_playerCol, _deferredRestoreBallCol))
                Physics.IgnoreCollision(_playerCol, _deferredRestoreBallCol, false);
            _deferredRestoreBallCol = null;
        }
        ClearRemoteCarryStateImmediate();
    }
}
