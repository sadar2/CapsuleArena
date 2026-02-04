using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public sealed class BallController : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Rigidbody rb;

    [Header("Physics Tuning")]
    [Tooltip("Hard cap for horizontal+vertical speed magnitude.")]
    [SerializeField] private float maxSpeed = 22f;

    [Tooltip("If true, clamps only XZ speed and preserves Y.")]
    [SerializeField] private bool clampOnlyXZ = true;

    [Header("Stop / Rest Detection (optional for despawn later)")]
    [SerializeField] private float stopSpeedThreshold = 0.15f;
    [SerializeField] private float stopTimeToConsiderResting = 1.0f;

    [Header("Runtime (read-only)")]
    [SerializeField] private float currentDamage; // placeholder para tu sistema de daño
    [SerializeField] private float timeBelowStopThreshold;

    public float CurrentDamage => currentDamage;

    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Awake()
    {
        if (!rb) rb = GetComponent<Rigidbody>();

        // Recomendaciones típicas (no fuerzo por código si prefieres setear en Inspector)
        // rb.interpolation = RigidbodyInterpolation.Interpolate;
        // rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    }
    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            ApplyHit(Vector3.forward, 12f, 10f);
    }

    private void FixedUpdate()
    {
        ClampVelocity();
        UpdateRestState(Time.fixedDeltaTime);
        if (Time.frameCount % 60 == 0)                                      //testeador para ver que la bola cambia de velocidad 
            Debug.Log($"[Ball] speed={rb.linearVelocity.magnitude:F2}");


    }

    /// <summary>
    /// Aplica un golpe a la pelota: define su velocidad en XZ hacia "direction" y actualiza daño.
    /// - direction: dirección deseada (normalizada o no; se normaliza)
    /// - speed: magnitud de la velocidad en XZ
    /// - damage: daño asociado a esta "pelota" tras el golpe (por ahora solo se guarda)
    /// </summary>
    public void ApplyHit(Vector3 direction, float speed, float damage)
    {
        if (rb == null) return;

        // Dirección de gameplay: por defecto en plano XZ (tipo tenis/fútbol)
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            direction = transform.forward;

        direction.Normalize();

        // Guarda “estado” de daño actual (luego lo usas en colisiones/vida)
        currentDamage = damage;

        // Set de velocidad determinista (competitivo): pisamos XZ
        Vector3 v = rb.linearVelocity;
        Vector3 newXZ = direction * speed;

        rb.linearVelocity = new Vector3(newXZ.x, v.y, newXZ.z);

        // Resetea estado de reposo (acabamos de golpearla)
        timeBelowStopThreshold = 0f;
    }

    private void ClampVelocity()
    {
        if (rb == null) return;

        Vector3 v = rb.linearVelocity;

        if (clampOnlyXZ)
        {
            Vector3 xz = new Vector3(v.x, 0f, v.z);
            float xzMag = xz.magnitude;

            if (xzMag > maxSpeed)
            {
                Vector3 xzClamped = xz / xzMag * maxSpeed;
                rb.linearVelocity = new Vector3(xzClamped.x, v.y, xzClamped.z);
            }
        }
        else
        {
            float mag = v.magnitude;
            if (mag > maxSpeed)
            {
                rb.linearVelocity = v / mag * maxSpeed;
            }
        }
    }

    private void UpdateRestState(float dt)
    {
        // Esto no hace nada todavía, pero te deja preparado para:
        // - despawn si se para
        // - reset/respawn
        // - triggers de “rally ended”
        float speed = rb.linearVelocity.magnitude;

        if (speed < stopSpeedThreshold)
            timeBelowStopThreshold += dt;
        else
            timeBelowStopThreshold = 0f;
    }

    /// <summary>
    /// True si la pelota se considera "parada" de forma estable (útil para despawn/respawn).
    /// </summary>
    public bool IsResting()
    {
        return timeBelowStopThreshold >= stopTimeToConsiderResting;
    }
}
