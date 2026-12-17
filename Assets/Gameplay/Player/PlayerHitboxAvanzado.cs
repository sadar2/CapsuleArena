using System.Collections.Generic;
using UnityEngine;
using Gameplay.Match;

/// <summary>
/// PROPÓSITO: Sensor volumétrico y ejecutor de impacto físico entre los ataques del jugador y el balón.
/// Implementa detección mediante ventanas temporales activas (hitbox por frames de animación),
/// cálculo balístico de dirección (tiro asistido a portería si está en el aire vía GoalShotAim, o tiro raso/disperso en tierra),
/// y arbitraje de captura ("Hold para Catch") comunicándose con PlayerBallCarry.
/// 
/// DÓNDE SE COLOCA (UNITY):
/// - En un GameObject hijo dentro de la jerarquía del Prefab del Jugador (ej. "Player_Capsule/HitboxAvanzado").
/// - Posee un CapsuleCollider configurado como Trigger que permanece apagado excepto durante la ventana de ataque.
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - [RequireComponent] CapsuleCollider: Volumen geométrico que define el alcance frontal del golpe.
/// - ballMask: LayerMask correspondiente a la capa de colisión del balón (Ball).
/// - Referenciado e invocado por PlayerAttacks.cs para abrir la ventana de golpe.
/// </summary>
[RequireComponent(typeof(CapsuleCollider))]
public sealed class PlayerHitboxAvanzado : MonoBehaviour
{
    [Header("Config")]
    [Tooltip("Capa de colisión exclusiva asignada al balón.")]
    [SerializeField] private LayerMask ballMask;

    [Header("Hit Tuning")]
    [Tooltip("Velocidad inicial de expulsión del balón tras un golpe débil (Light).")]
    [SerializeField] private float lightSpeed = 12f;

    [Tooltip("Velocidad inicial de expulsión del balón tras un golpe fuerte (Strong).")]
    [SerializeField] private float strongSpeed = 18f;

    [Tooltip("Daño cinético o desgaste base de un golpe débil.")]
    [SerializeField] private float lightDamage = 10f;

    [Tooltip("Daño cinético o desgaste base de un golpe fuerte.")]
    [SerializeField] private float strongDamage = 25f;

    [Tooltip("Ángulo de dispersión aleatoria en el eje horizontal (Yaw) para golpes fuertes.")]
    [SerializeField] private float strongDispersionDeg = 8f;

    [Header("Debug")]
    [Tooltip("Muestra logs de detección de colisiones e impactos en consola.")]
    [SerializeField] private bool debugLogs = false;

    private CapsuleCollider col;

    private bool active;
    private float endTime;

    public bool IsActive => active;

    private Vector3 aimDir;
    private HitType hitType;

    private struct IgnoreEntry
    {
        public Collider playerCol;
        public Collider ballCol;
        public float deadline;
        public int generation;
    }

    private static readonly Dictionary<(int, int), IgnoreEntry> ActiveIgnores = new();
    private static readonly List<(int, int)> CleanupKeysBuffer = new();
    private static int _nextIgnoreGeneration;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetHitIgnoreState()
    {
        ActiveIgnores.Clear();
        CleanupKeysBuffer.Clear();
        _nextIgnoreGeneration = 0;
    }

    /// <summary>
    /// Configura el CapsuleCollider en modo Trigger y lo desactiva inicialmente.
    /// El collider solo se habilita durante la ventana de tiempo especificada por la animación de ataque.
    /// </summary>
    private void Awake()
    {
        col = GetComponent<CapsuleCollider>();
        col.isTrigger = true;
        col.enabled = false;
    }

    /// <summary>
    /// Abre la ventana activa de impacto del hitbox.
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// - Es invocado por PlayerAttacks.cs cuando el ataque alcanza su frame de golpe activo.
    /// - Habilita el collider y llama a Physics.SyncTransforms() para asegurar que el motor de física
    ///   actualice las posiciones en el árbol de colisiones de forma instantánea.
    /// - Realiza un chequeo inmediato (TryHitOverlappingBalls) por si el balón ya se encontraba dentro del radio.
    /// </summary>
    /// <param name="aimDirection">Dirección de apuntado del jugador.</param>
    /// <param name="type">Tipo de golpe (Light o Strong).</param>
    /// <param name="duration">Tiempo en segundos durante el cual el hitbox permanece activo.</param>
    public void OpenWindow(Vector3 aimDirection, HitType type, float duration)
    {
        aimDir = aimDirection;
        hitType = type;

        active = true;
        endTime = Time.time + duration;

        col.enabled = true;

        // Asegura que el collider recién activado sea visible para queries de física en este mismo ciclo
        Physics.SyncTransforms();

        if (debugLogs) Debug.Log($"[HitboxAdv] OpenWindow {name} type={type} dur={duration}");

        // Chequeo inmediato por si el balón ya estaba intersectando el volumen
        TryHitOverlappingBalls();
    }

    /// <summary>
    /// Cierra inmediatamente la ventana activa del hitbox para garantizar exclusión mutua entre ataques.
    /// </summary>
    public void CloseWindow()
    {
        active = false;
        if (col != null)
            col.enabled = false;
    }

    /// <summary>
    /// Bucle físico para evaluar solapamientos con el balón durante cada tick de FixedUpdate
    /// mientras la ventana permanezca activa. Se desactiva al expirar endTime o al cesar el hold.
    /// </summary>
    private void FixedUpdate()
    {
        if (!active) return;

        TryHitOverlappingBalls();

        // Si el jugador sigue sosteniendo el botón para atrapar (Hold para Catch) y puede capturar,
        // mantenemos la ventana receptiva mientras continúe sosteniendo el botón
        bool keepOpenForHold = false;
        var motor = GetComponentInParent<PlayerMotor>();
        if (motor != null)
        {
            var carry = motor.GetComponent<PlayerBallCarry>();
            var input = motor.GetComponent<PlayerInputHandler>();
            if (carry != null && input != null && carry.CanGrab && !carry.IsHolding)
            {
                bool isHeld = (hitType == HitType.Strong) ? input.HitStrongHeld : input.HitLightHeld;
                if (isHeld)
                    keepOpenForHold = true;
            }
        }

        if (!keepOpenForHold && Time.time >= endTime)
        {
            active = false;
            col.enabled = false;
        }
    }

    /// <summary>
    /// Muestreo geométrico mediante Physics.OverlapCapsule para detectar balones dentro del volumen.
    /// </summary>
    private void TryHitOverlappingBalls()
    {
        if (!active) return;

        GetCapsuleWorldPoints(out Vector3 p0, out Vector3 p1, out float radius);

        Collider[] hits = Physics.OverlapCapsule(
            p0, p1, radius,
            ballMask,
            QueryTriggerInteraction.Ignore
        );

        if (debugLogs) Debug.Log($"[HitboxAdv] Overlap hits={hits.Length}");

        for (int i = 0; i < hits.Length; i++)
        {
            if (!active) break;
            TryHitCollider(hits[i]);
        }
    }

    /// <summary>
    /// Procesa el impacto contra un collider específico detectado dentro de la cápsula de golpe.
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// 1. Obtiene el componente BallController del objeto impactado.
    /// 2. Si el jugador está en el aire (PlayerJump.IsGroundedStable == false):
    ///    Llama a GoalShotAim.TryAimAtOpponentGoal(...) para calcular una trayectoria de tiro bombeado
    ///    directo a la portería contraria (remate aéreo de volea).
    /// 3. Si está en tierra: calcula el vector frontal rasante (añadiendo elevación y dispersión si es Strong).
    /// 4. Consulta PlayerBallCarry:
    ///    - carry.WantsGrab(hitType) && carry.CanGrab: evalúa si el jugador desea y puede atrapar la pelota.
    ///    - Si es afirmativo, notifica carry.NotifyGrabIntent(hitType) y pasa grab = true.
    /// 5. Invoca ball.ApplyPlayerHit(dir, speed, dmg, hitType, motor, grab) para transferir la fuerza o captura al balón.
    /// 6. Cierra de inmediato la ventana (1 solo impacto por ataque) para evitar multi-hits en un solo golpe.
    /// </summary>
    /// <param name="other">Collider del objeto interceptado.</param>
    private void TryHitCollider(Collider other)
    {
        if (!active) return;

        if (((1 << other.gameObject.layer) & ballMask.value) == 0)
            return;

        BallController ball = other.GetComponent<BallController>();
        if (ball == null)
            ball = other.GetComponentInParent<BallController>();

        if (ball == null) return;

        float speed = (hitType == HitType.Light) ? lightSpeed : strongSpeed;
        float dmg = (hitType == HitType.Light) ? lightDamage : strongDamage;

        Vector3 dir = aimDir;
        if (dir.sqrMagnitude < 0.0001f)
            dir = transform.forward;

        bool isAerialGoalAim = false;
        var motor = GetComponentInParent<PlayerMotor>();
        var jump = motor != null ? motor.GetComponent<PlayerJump>() : null;
        bool airborne = jump != null && !jump.IsGroundedStable;

        // Volea aérea: asistencia balística hacia la portería rival si está saltando
        if (airborne && hitType == HitType.Strong && GoalShotAim.HasOpponentGoal(motor))
        {
            isAerialGoalAim = true;
            Vector3 ballCenter = ball.transform.position;
            float ballRadius = (other is SphereCollider sc)
                ? Mathf.Max(0.05f, sc.radius * Mathf.Max(0.01f, other.transform.lossyScale.x))
                : 0.5f;

            var cam = motor.GetComponentInChildren<Camera>(false);
            if (cam != null && cam.enabled)
            {
                Ray crosshairRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                if (GoalShotAim.TryResolveCrosshairGoalDirection(
                        motor,
                        ballCenter,
                        crosshairRay.origin,
                        crosshairRay.direction,
                        ballRadius,
                        GoalShotAim.DefaultGoalClearance,
                        out Vector3 crosshairDir))
                {
                    dir = crosshairDir;
                }
            }
        }
        else if (airborne && hitType == HitType.Light
            && GoalShotAim.TryAimAtOpponentGoal(motor, motor.transform.position, out Vector3 airDir))
        {
            dir = airDir;
            isAerialGoalAim = true;
        }
        else
        {
            Vector3 flatDir = dir;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.0001f)
                flatDir = Vector3.forward;
            flatDir.Normalize();

            if (hitType == HitType.Strong)
            {
                float horizMag = new Vector2(dir.x, dir.z).magnitude;
                float camElevationDeg = horizMag > 0.0001f
                    ? Mathf.Atan2(dir.y, horizMag) * Mathf.Rad2Deg
                    : (dir.y >= 0f ? 90f : -90f);

                if (strongDispersionDeg > 0f)
                    flatDir = ApplyYawDispersion(flatDir, strongDispersionDeg);

                float rad = camElevationDeg * Mathf.Deg2Rad;
                dir = (flatDir * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad)).normalized;
            }
            else
            {
                dir = flatDir;
            }
        }

        // Evaluación de mecánica "Hold para Catch"
        var carry = motor != null ? motor.GetComponent<PlayerBallCarry>() : null;
        bool grab = carry != null && carry.WantsGrab(hitType) && carry.CanGrab;
        if (grab)
        {
            carry.NotifyGrabIntent(hitType);
        }
        else
        {
            // En Guest se aplica protección inmediata durante el RTT; en Local y Host la aplica BallController.ApplyHitLocal antes de Launch
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening && !nm.IsServer)
            {
                var playerCol = FindSolidPlayerCollider(motor);
                BeginTemporaryHitIgnore(ball, playerCol, other, 0.25f);
            }
        }

        // Aplicación del impacto físico o captura en el balón
        ball.ApplyPlayerHit(dir, speed, dmg, hitType, motor, grab, isAerialGoalAim);

        // Regla: 1 hit por ventana activa
        active = false;
        col.enabled = false;

        if (debugLogs) Debug.Log($"[HitboxAdv] HIT {hitType} -> {ball.name}");
    }

    /// <summary>
    /// Localiza el collider sólido activo del jugador descartando triggers, deshabilitados e inactivos.
    /// </summary>
    public static Collider FindSolidPlayerCollider(Component playerRoot)
    {
        if (playerRoot == null)
            return null;

        var rootCol = playerRoot.GetComponent<Collider>();
        if (IsValidSolidCollider(rootCol))
            return rootCol;

        var cols = playerRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
        {
            if (IsValidSolidCollider(cols[i]))
                return cols[i];
        }

        return null;
    }

    private static bool IsValidSolidCollider(Collider c)
    {
        return c != null && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy;
    }

    /// <summary>
    /// Indica si existe una protección temporal de golpe vigente para la pareja jugador-balón.
    /// </summary>
    public static bool HasActiveHitIgnore(Collider c1, Collider c2)
    {
        if (c1 == null || c2 == null)
            return false;
        return ActiveIgnores.TryGetValue(MakeColliderPairKey(c1, c2), out var entry)
            && Time.time < entry.deadline;
    }

    /// <summary>
    /// Activa o extiende la supresión temporal de colisiones entre el collider sólido del jugador y el balón.
    /// </summary>
    public static void BeginTemporaryHitIgnore(MonoBehaviour coroutineHost, Collider playerCol, Collider ballCol, float duration)
    {
        if (playerCol == null || ballCol == null || playerCol.isTrigger || ballCol.isTrigger || duration <= 0f)
            return;

        Physics.IgnoreCollision(playerCol, ballCol, true);

        var key = MakeColliderPairKey(playerCol, ballCol);
        float newDeadline = Time.time + duration;

        if (ActiveIgnores.TryGetValue(key, out var existing))
        {
            if (newDeadline > existing.deadline)
            {
                existing.deadline = newDeadline;
                ActiveIgnores[key] = existing;
            }
            return;
        }

        if (coroutineHost == null || !coroutineHost.isActiveAndEnabled)
            return;

        int token = ++_nextIgnoreGeneration;
        ActiveIgnores[key] = new IgnoreEntry
        {
            playerCol = playerCol,
            ballCol = ballCol,
            deadline = newDeadline,
            generation = token
        };

        coroutineHost.StartCoroutine(TemporarilyIgnoreCollision(key, token));
    }

    /// <summary>
    /// Limpia las protecciones temporales asociadas al balón al desactivarse o destruirse,
    /// restaurando colisiones cuando no exista una protección activa de posesión (ERR-18.2).
    /// </summary>
    public static void ClearTemporaryHitIgnoresForBall(Collider ballCol)
    {
        if (ballCol == null || ActiveIgnores.Count == 0)
            return;

        CleanupKeysBuffer.Clear();
        foreach (var kv in ActiveIgnores)
        {
            if (kv.Value.ballCol == ballCol || kv.Value.ballCol == null || kv.Value.playerCol == null)
                CleanupKeysBuffer.Add(kv.Key);
        }

        for (int i = 0; i < CleanupKeysBuffer.Count; i++)
        {
            var key = CleanupKeysBuffer[i];
            if (!ActiveIgnores.TryGetValue(key, out var entry))
                continue;

            ActiveIgnores.Remove(key);
            if (entry.playerCol != null && entry.ballCol != null
                && !IsCarryCollisionProtected(entry.playerCol, entry.ballCol))
            {
                Physics.IgnoreCollision(entry.playerCol, entry.ballCol, false);
            }
        }
        CleanupKeysBuffer.Clear();
    }

    private static (int, int) MakeColliderPairKey(Collider c1, Collider c2)
    {
        int id1 = c1.GetInstanceID();
        int id2 = c2.GetInstanceID();
        return id1 <= id2 ? (id1, id2) : (id2, id1);
    }

    private static bool IsCarryCollisionProtected(Collider playerCol, Collider ballCol)
    {
        var carry = playerCol != null ? playerCol.GetComponentInParent<PlayerBallCarry>() : null;
        if (carry != null && carry.IsBallCollisionProtected(ballCol))
            return true;

        var ball = ballCol != null ? ballCol.GetComponentInParent<BallController>() : null;
        return ball != null && ball.IsCarried && carry != null && ball.Carrier == carry;
    }

    private static System.Collections.IEnumerator TemporarilyIgnoreCollision((int, int) key, int token)
    {
        while (ActiveIgnores.TryGetValue(key, out var entry) && entry.generation == token)
        {
            if (entry.playerCol == null || entry.ballCol == null)
                break;

            float remaining = entry.deadline - Time.time;
            if (remaining <= 0f)
                break;

            yield return new WaitForSeconds(remaining);
        }

        if (!ActiveIgnores.TryGetValue(key, out var finalEntry) || finalEntry.generation != token)
            yield break;

        ActiveIgnores.Remove(key);

        if (finalEntry.playerCol != null && finalEntry.ballCol != null
            && !IsCarryCollisionProtected(finalEntry.playerCol, finalEntry.ballCol))
        {
            Physics.IgnoreCollision(finalEntry.playerCol, finalEntry.ballCol, false);
        }
    }

    /// <summary>
    /// Calcula las posiciones globales de los extremos esféricos y el radio del CapsuleCollider
    /// para ejecutar la consulta espacial OverlapCapsule de forma matemáticamente exacta.
    /// </summary>
    private void GetCapsuleWorldPoints(out Vector3 p0, out Vector3 p1, out float radius)
    {
        radius = col.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);

        Vector3 center = transform.TransformPoint(col.center);
        float height = Mathf.Max(col.height * transform.lossyScale.y, radius * 2f);

        Vector3 axis = col.direction switch
        {
            0 => transform.right,
            1 => transform.up,
            _ => transform.forward
        };

        float half = (height * 0.5f) - radius;
        p0 = center + axis * half;
        p1 = center - axis * half;
    }

    /// <summary>
    /// Aplica una desviación angular aleatoria sobre el eje horizontal (Yaw) para enriquecer
    /// la variabilidad en los disparos fuertes.
    /// </summary>
    private static Vector3 ApplyYawDispersion(Vector3 dir, float degrees)
    {
        float yaw = Random.Range(-degrees, degrees);
        return Quaternion.AngleAxis(yaw, Vector3.up) * dir;
    }
}
