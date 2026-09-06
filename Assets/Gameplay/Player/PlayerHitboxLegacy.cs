using UnityEngine;

/// <summary>
/// PROPÃ“SITO: Sensor de colisiÃ³n pasivo / legacy para la detecciÃ³n de ataques sobre el balÃ³n.
/// Opera mediante callbacks fÃ­sicos OnTriggerStay: cuando el balÃ³n permanece dentro de su volumen de trigger,
/// consulta a PlayerCombat si existe una intenciÃ³n de golpe pendiente (polling). Si la hay, la consume,
/// orienta el lanzamiento mediante el vector horizontal de la cÃ¡mara y aplica la fuerza al balÃ³n (BallController.ApplyHit).
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// - En GameObjects hijos del Prefab del Jugador bajo el contenedor "Hitboxes" (ej. "Hitbox_Light" o "Hitbox_Strong").
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - [RequireComponent] Collider: Volumen geomÃ©trico en modo Trigger.
/// - PlayerCombat: Componente presente en el GameObject padre para consultar intenciones de ataque.
/// - ballMask: LayerMask asignada a la capa de colisiÃ³n del balÃ³n.
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class PlayerHitboxLegacy : MonoBehaviour
{
    /// <summary>
    /// Tipo de golpe que gestiona esta instancia particular del sensor.
    /// </summary>
    public enum HitType { Light, Strong }

    [Header("Type")]
    [Tooltip("ClasificaciÃ³n de ataque asignada a este collider hijo.")]
    [SerializeField] private HitType type = HitType.Light;

    [Header("Config")]
    [Tooltip("MÃ¡scara de capas para filtrar colisiones Ãºnicamente con el balÃ³n.")]
    [SerializeField] private LayerMask ballMask = ~0;

    [Tooltip("Si es verdadero, requiere que el objeto colisionado posea un Rigidbody activo.")]
    [SerializeField] private bool requireBallRigidbody = true;

    [Header("Hit Tuning")]
    [Tooltip("Velocidad de expulsiÃ³n aplicada si el golpe es dÃ©bil (Light).")]
    [SerializeField] private float lightSpeed = 12f;

    [Tooltip("Velocidad de expulsiÃ³n aplicada si el golpe es fuerte (Strong).")]
    [SerializeField] private float strongSpeed = 18f;

    [Tooltip("DaÃ±o o desgaste cinÃ©tico base para golpes dÃ©biles.")]
    [SerializeField] private float lightDamage = 10f;

    [Tooltip("DaÃ±o o desgaste cinÃ©tico base para golpes fuertes.")]
    [SerializeField] private float strongDamage = 25f;

    [Tooltip("DispersiÃ³n horizontal aleatoria (Yaw) para golpes fuertes.")]
    [SerializeField] private float strongDispersionDeg = 8f;

    [Header("Debug")]
    [Tooltip("Muestra trazas de activaciÃ³n y consumo de golpes en consola.")]
    [SerializeField] private bool debugLogs = false;

    private Collider col;
    private PlayerCombat combat;

    // Bloqueo para evitar impactos mÃºltiples durante una misma estancia dentro del trigger
    private bool hitLocked;

    /// <summary>
    /// Configura el Collider como Trigger y localiza el PlayerCombat en la jerarquÃ­a superior.
    /// </summary>
    private void Awake()
    {
        col = GetComponent<Collider>();
        col.isTrigger = true;

        combat = GetComponentInParent<PlayerCombat>();
        if (combat == null)
            Debug.LogError($"[HitboxLegacy] No PlayerCombat found in parents for {name}");

        if (debugLogs) Debug.Log($"[HitboxLegacy] Awake -> {name} type={type}");
    }

    /// <summary>
    /// Callback fÃ­sico mientras otro collider permanezca dentro del trigger.
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// 1. Filtra por capa (ballMask) y localiza BallController.
    /// 2. Comprueba hitLocked para asegurar 1 solo golpe por entrada.
    /// 3. Llama a combat.ConsumeHitRequest(...) para verificar si el jugador pulsÃ³ el botÃ³n de ataque.
    /// 4. Obtiene el vector de apuntado con combat.GetAimDirectionFlat().
    /// 5. Transfiere la fuerza al balÃ³n con ball.ApplyHit(dir, speed, dmg).
    /// </summary>
    /// <param name="other">Collider en contacto.</param>
    private void OnTriggerStay(Collider other)
    {
        if (((1 << other.gameObject.layer) & ballMask.value) == 0)
            return;

        BallController ball = other.GetComponent<BallController>();
        if (ball == null)
            ball = other.GetComponentInParent<BallController>();

        if (ball == null) return;

        if (requireBallRigidbody && other.attachedRigidbody == null)
            return;

        if (combat == null) return;

        // Evitar registrar impactos continuos mientras la pelota no abandone el Ã¡rea
        if (hitLocked) return;

        // Consultar si hay una orden de ataque pendiente en el combat controller
        if (!combat.ConsumeHitRequest(type == HitType.Light ? PlayerCombat.RequestedHit.Light : PlayerCombat.RequestedHit.Strong))
            return;

        // Aplicar el impacto al balÃ³n
        Vector3 dir = combat.GetAimDirectionFlat();
        float speed = (type == HitType.Light) ? lightSpeed : strongSpeed;
        float dmg = (type == HitType.Light) ? lightDamage : strongDamage;

        if (type == HitType.Strong && strongDispersionDeg > 0f)
            dir = ApplyYawDispersion(dir, strongDispersionDeg);

        ball.ApplyHit(dir, speed, dmg);

        hitLocked = true;

        if (debugLogs) Debug.Log($"[HitboxLegacy] HIT {type} on {ball.name} speed={speed} dmg={dmg}");
    }

    /// <summary>
    /// Restablece el bloqueo de golpe cuando el balÃ³n abandona el Ã¡rea del trigger.
    /// </summary>
    /// <param name="other">Collider saliente.</param>
    private void OnTriggerExit(Collider other)
    {
        if (((1 << other.gameObject.layer) & ballMask.value) == 0)
            return;

        if (other.GetComponent<BallController>() != null || other.GetComponentInParent<BallController>() != null)
        {
            hitLocked = false;
            if (debugLogs) Debug.Log($"[HitboxLegacy] Exit -> unlock on {name}");
        }
    }

    /// <summary>
    /// Aplica una desviaciÃ³n angular aleatoria sobre el eje vertical para dispersar tiros potentes.
    /// </summary>
    private static Vector3 ApplyYawDispersion(Vector3 dir, float degrees)
    {
        float yaw = Random.Range(-degrees, degrees);
        return Quaternion.AngleAxis(yaw, Vector3.up) * dir;
    }
}