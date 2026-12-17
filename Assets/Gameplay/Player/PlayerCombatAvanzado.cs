using UnityEngine;
using CapsuleArena.Core.Audio;
using Gameplay.Match;
using Gameplay.Match.Hazards;

/// <summary>
/// PROPÓSITO: Coordinador central de las acciones de ataque (combate) del jugador.
/// Muestrea las intenciones de ataque (golpe ligero y fuerte) desde PlayerInputHandler,
/// gestiona el búfer de entrada para prevenir el spam anticipado o auto-golpes al entrar en colisión,
/// reproduce los efectos sonoros espaciales y activa temporalmente los hitboxes correspondientes
/// (PlayerHitboxAvanzado) alineados con la dirección de apuntado de la cámara.
/// 
/// DÓNDE SE COLOCA (UNITY):
/// - En el GameObject raíz del Prefab del Jugador (ej. "Player_Capsule" en local o "PlayerNetwork" en online).
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - [RequireComponent] PlayerInputHandler: Fuente desacoplada de pulsaciones HitLightPressed y HitStrongPressed.
/// - cameraTransform: Transform de la cámara para alinear el vector de disparo en el plano horizontal (XZ).
/// - hitboxLight / hitboxStrong: Referencias a los componentes PlayerHitboxAvanzado ubicados habitualmente
///   en la jerarquía hija "Hitboxes/Hitbox_Light" y "Hitboxes/Hitbox_Strong".
/// </summary>
[RequireComponent(typeof(PlayerInputHandler))]
public sealed class PlayerCombatAvanzado : MonoBehaviour
{
    [Header("Refs")]
    [Tooltip("Referencia al manejador de entradas del jugador.")]
    [SerializeField] private PlayerInputHandler input;

    [Tooltip("Transform de la cámara para proyectar la dirección frontal de apuntado.")]
    [SerializeField] private Transform cameraTransform;

    [Header("Hitboxes")]
    [Tooltip("Sensor de impacto volumétrico asignado al golpe débil.")]
    [SerializeField] private PlayerHitboxAvanzado hitboxLight;

    [Tooltip("Sensor de impacto volumétrico asignado al golpe fuerte.")]
    [SerializeField] private PlayerHitboxAvanzado hitboxStrong;

    [Header("Windows")]
    [Tooltip("Duración activa de la ventana de detección del golpe débil en segundos (ej. 0.14s).")]
    [SerializeField] private float lightWindow = 0.14f;

    [Tooltip("Duración activa de la ventana de detección del golpe fuerte en segundos (ej. 0.08s).")]
    [SerializeField] private float strongWindow = 0.08f;

    [Tooltip("Intervalo mínimo compartido en segundos entre ataques débiles y fuertes.")]
    [SerializeField] private float attackCooldown = 0.25f;

    [Header("Input buffer (anti \"auto-hit\")")]
    [Tooltip("Margen de tolerancia temporal durante el cual la pulsación se considera válida antes de consumirse.")]
    [SerializeField] private float inputBuffer = 0.10f;

    [Header("Debug")]
    [Tooltip("Muestra registros de solicitudes y aperturas de ventana de ataque en consola.")]
    [SerializeField] private bool debugLogs = false;

    private PlayerMotor motor;
    private float lightExpireTime = -999f;
    private float strongExpireTime = -999f;
    private float nextAttackTime = -999f;
    private bool lightSuppressSfx;
    private bool strongSuppressSfx;

    /// <summary>
    /// Inicializa referencias y autodescubre los hitboxes en la jerarquía hija si no fueron cableados en el Inspector.
    /// </summary>
    private void Awake()
    {
        if (!input) input = GetComponent<PlayerInputHandler>();
        motor = GetComponent<PlayerMotor>();

        // Auto-enlace de hitboxes buscando en el objeto contenedor "Hitboxes"
        if (!hitboxLight || !hitboxStrong)
        {
            var root = transform.Find("Hitboxes");
            if (root != null)
            {
                if (!hitboxLight) hitboxLight = root.Find("Hitbox_Light")?.GetComponent<PlayerHitboxAvanzado>();
                if (!hitboxStrong) hitboxStrong = root.Find("Hitbox_Strong")?.GetComponent<PlayerHitboxAvanzado>();
            }
        }
    }

    /// <summary>
    /// Bucle de supervisión de combate en Update().
    /// FLUJO Y POR QUÉ LLAMA A OTROS:
    /// 1. Comprueba GameStateManager.IsFrozenNow: inhibe ataques durante cinemáticas o pausas de gol.
    /// 2. Comprueba ArenaHazardPlayerDriver.BlocksControl: inhibe ataques si el personaje está aturdido o derribado.
    /// 3. Detecta HitLightPressed o HitStrongPressed:
    ///    - Calcula el tiempo de expiración (Time.time + inputBuffer).
    ///    - Invoca SfxService.EnsureInstance().PlayQuickHit() o PlayStrongHit() si no fue un clic en botón de UI.
    /// 4. Abre la ventana en el hitbox correspondiente invocando OpenWindow(GetAimDirection(), type, duration).
    /// </summary>
    private void Update()
    {
        if (input == null) return;
        if (GameStateManager.IsFrozenNow)
            return;
        var rocks = GetComponent<ArenaHazardPlayerDriver>();
        if (rocks != null && rocks.BlocksControl)
            return;

        // Registrar solicitudes con caducidad temporal (búfer), sin emitir sonido hasta ejecutar el ataque
        if (input.HitLightPressed)
        {
            lightExpireTime = Time.time + inputBuffer;
            strongExpireTime = -999f;
            lightSuppressSfx = SfxService.UiButtonPressedThisFrame;
            if (debugLogs) Debug.Log("[CombatAdv] Light requested");
        }

        if (input.HitStrongPressed)
        {
            strongExpireTime = Time.time + inputBuffer;
            lightExpireTime = -999f;
            strongSuppressSfx = SfxService.UiButtonPressedThisFrame;
            if (debugLogs) Debug.Log("[CombatAdv] Strong requested");
        }

        bool executedAttackThisFrame = false;

        // Consumir solicitud respetando cooldown compartido y exclusión mutua
        if (Time.time >= nextAttackTime)
        {
            if (Time.time <= strongExpireTime)
            {
                strongExpireTime = -999f;
                executedAttackThisFrame = TryExecuteAttack(
                    HitType.Strong, hitboxStrong, hitboxLight, strongWindow, strongSuppressSfx);
            }
            else if (Time.time <= lightExpireTime)
            {
                lightExpireTime = -999f;
                executedAttackThisFrame = TryExecuteAttack(
                    HitType.Light, hitboxLight, hitboxStrong, lightWindow, lightSuppressSfx);
            }
        }

        // Mantener postura receptiva de agarre (Hold para Catch) sin que el cooldown de ataques bloquee la captura
        var carry = GetComponent<PlayerBallCarry>();
        if (!executedAttackThisFrame && carry != null && carry.CanGrab && !carry.IsHolding)
        {
            bool anyWindowActive = (hitboxLight != null && hitboxLight.IsActive)
                || (hitboxStrong != null && hitboxStrong.IsActive);

            if (!anyWindowActive)
            {
                if (carry.WantsGrab(HitType.Light) && hitboxLight != null)
                {
                    lightExpireTime = -999f;
                    Vector3 aimDir = GetAimDirection();
                    motor?.AlignFacingToAim(aimDir);
                    hitboxLight.OpenWindow(aimDir, HitType.Light, lightWindow);
                }
                else if (carry.WantsGrab(HitType.Strong) && hitboxStrong != null)
                {
                    strongExpireTime = -999f;
                    Vector3 aimDir = GetAimDirection();
                    motor?.AlignFacingToAim(aimDir);
                    hitboxStrong.OpenWindow(GetAimDirection3D(), HitType.Strong, strongWindow);
                }
            }
        }
    }

    /// <summary>
    /// Ejecuta la apertura exclusiva de una ventana de ataque, actualiza el cooldown compartido
    /// y reproduce el efecto sonoro correspondiente solo cuando el ataque llega a ejecutarse.
    /// </summary>
    private bool TryExecuteAttack(
        HitType type,
        PlayerHitboxAvanzado targetHitbox,
        PlayerHitboxAvanzado otherHitbox,
        float duration,
        bool suppressSfx)
    {
        if (targetHitbox == null)
        {
            if (debugLogs)
                Debug.LogWarning(type == HitType.Strong ? "[CombatAdv] hitboxStrong NULL" : "[CombatAdv] hitboxLight NULL");
            return false;
        }

        if (otherHitbox != null && otherHitbox.IsActive)
            otherHitbox.CloseWindow();

        Vector3 aimDir = GetAimDirection();
        motor?.AlignFacingToAim(aimDir);
        Vector3 hitboxAimDir = (type == HitType.Strong) ? GetAimDirection3D() : aimDir;
        targetHitbox.OpenWindow(hitboxAimDir, type, duration);
        nextAttackTime = Time.time + Mathf.Max(0f, attackCooldown);

        if (!suppressSfx)
        {
            var sfx = SfxService.EnsureInstance();
            if (type == HitType.Strong) sfx.PlayStrongHit();
            else sfx.PlayQuickHit();
        }

        return true;
    }

    /// <summary>
    /// Calcula el vector unitario horizontal (plano XZ) de apuntado para los ataques.
    /// FLUJO: Proyecta cameraTransform.forward sobre el plano horizontal para alinear el golpe
    /// con la retícula visual del jugador. Si no hay cámara, recurre al forward del propio personaje.
    /// </summary>
    /// <returns>Vector unitario normalizado en el plano XZ.</returns>
    public Vector3 GetAimDirection()
    {
        Vector3 dir = (cameraTransform != null) ? cameraTransform.forward : transform.forward;
        dir.y = 0f;

        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        return dir.normalized;
    }

    /// <summary>
    /// Obtiene el vector unitario 3D de apuntado directamente desde el forward de CameraTargets
    /// preservando su elevación vertical sin depender de ángulos Euler.
    /// </summary>
    public Vector3 GetAimDirection3D()
    {
        Vector3 dir = (cameraTransform != null) ? cameraTransform.forward : transform.forward;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        return dir.normalized;
    }
}

/// <summary>
/// Clasificación canónica de los tipos de golpe cuerpo a cuerpo en CapsuleArena.
/// </summary>
public enum HitType
{
    /// <summary>Golpe rápido con menor tiempo de recuperación y trayectoria rasante.</summary>
    Light,
    /// <summary>Golpe potente con mayor empuje, dispersión angular y tiempo de recarga.</summary>
    Strong
}
