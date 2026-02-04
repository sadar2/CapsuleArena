using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class PlayerHitboxLegacy : MonoBehaviour
{
    public enum HitType { Light, Strong }

    [Header("Type")]
    [SerializeField] private HitType type = HitType.Light;

    [Header("Config")]
    [SerializeField] private LayerMask ballMask = ~0; // por defecto Everything (luego lo pones a Ball)
    [SerializeField] private bool requireBallRigidbody = true;

    [Header("Hit Tuning")]
    [SerializeField] private float lightSpeed = 12f;
    [SerializeField] private float strongSpeed = 18f;
    [SerializeField] private float lightDamage = 10f;
    [SerializeField] private float strongDamage = 25f;
    [SerializeField] private float strongDispersionDeg = 8f;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = false;

    private Collider col;
    private PlayerCombat combat;

    // Bloqueo tipo tu script antiguo: 1 golpe por “estancia”
    private bool hitLocked;

    private void Awake()
    {
        col = GetComponent<Collider>();
        col.isTrigger = true;

        combat = GetComponentInParent<PlayerCombat>();
        if (combat == null)
            Debug.LogError($"[HitboxLegacy] No PlayerCombat found in parents for {name}");

        if (debugLogs) Debug.Log($"[HitboxLegacy] Awake -> {name} type={type}");
    }

    private void OnTriggerStay(Collider other)
    {
        // Filtrado por layer
        if (((1 << other.gameObject.layer) & ballMask.value) == 0)
            return;

        // Encontrar BallController (en tu setup está en la Sphere)
        BallController ball = other.GetComponent<BallController>();
        if (ball == null)
            ball = other.GetComponentInParent<BallController>();

        if (ball == null) return;

        if (requireBallRigidbody && other.attachedRigidbody == null)
            return;

        if (combat == null) return;

        // Si ya golpeamos mientras estaba dentro, no repetir
        if (hitLocked) return;

        // ¿Hay request de golpe de este tipo?
        if (!combat.ConsumeHitRequest(type == HitType.Light ? PlayerCombat.RequestedHit.Light : PlayerCombat.RequestedHit.Strong))
            return;

        // Aplicar golpe
        Vector3 dir = combat.GetAimDirectionFlat(); // dirección cámara proyectada en XZ (determinista)
        float speed = (type == HitType.Light) ? lightSpeed : strongSpeed;
        float dmg = (type == HitType.Light) ? lightDamage : strongDamage;

        if (type == HitType.Strong && strongDispersionDeg > 0f)
            dir = ApplyYawDispersion(dir, strongDispersionDeg);

        ball.ApplyHit(dir, speed, dmg);

        hitLocked = true;

        if (debugLogs) Debug.Log($"[HitboxLegacy] HIT {type} on {ball.name} speed={speed} dmg={dmg}");
    }

    private void OnTriggerExit(Collider other)
    {
        // Reset bloqueo cuando la bola sale del área (como tu script antiguo)
        if (((1 << other.gameObject.layer) & ballMask.value) == 0)
            return;

        if (other.GetComponent<BallController>() != null || other.GetComponentInParent<BallController>() != null)
        {
            hitLocked = false;
            if (debugLogs) Debug.Log($"[HitboxLegacy] Exit -> unlock on {name}");
        }
    }

    private static Vector3 ApplyYawDispersion(Vector3 dir, float degrees)
    {
        float yaw = Random.Range(-degrees, degrees);
        return Quaternion.AngleAxis(yaw, Vector3.up) * dir;
    }
}
