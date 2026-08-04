using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;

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
    [SerializeField] private float currentDamage;
    [SerializeField] private float timeBelowStopThreshold;

    private bool _simulatePhysics = true;

    public float CurrentDamage => currentDamage;

    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Awake()
    {
        if (!rb) rb = GetComponent<Rigidbody>();

        // Antes de que spawne el NetworkObject: si ya estamos online como cliente,
        // no simular fisica local (evita desync los primeros frames).
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsListening && !nm.IsServer)
            SetNetworkSimulationAuthority(false);
    }

    public void SetNetworkSimulationAuthority(bool isAuthority)
    {
        _simulatePhysics = isAuthority;
        if (!isAuthority && rb != null)
        {
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }

    private void Update()
    {
        if (!_simulatePhysics) return;
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            ApplyHit(Vector3.forward, 12f, 10f);
    }

    private void FixedUpdate()
    {
        if (!_simulatePhysics || rb == null) return;

        ClampVelocity();
        UpdateRestState(Time.fixedDeltaTime);

        if (Time.frameCount % 60 == 0)
            Debug.Log($"[Ball] speed={rb.linearVelocity.magnitude:F2}");
    }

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

        ApplyHitLocal(direction, speed, damage);
    }

    public void ApplyHitLocal(Vector3 direction, float speed, float damage)
    {
        if (rb == null) return;

        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
            direction = transform.forward;

        direction.Normalize();
        currentDamage = damage;

        Vector3 v = rb.linearVelocity;
        Vector3 newXZ = direction * speed;
        rb.linearVelocity = new Vector3(newXZ.x, v.y, newXZ.z);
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
                rb.linearVelocity = v / mag * maxSpeed;
        }
    }

    private void UpdateRestState(float dt)
    {
        float speed = rb.linearVelocity.magnitude;

        if (speed < stopSpeedThreshold)
            timeBelowStopThreshold += dt;
        else
            timeBelowStopThreshold = 0f;
    }

    public bool IsResting()
    {
        return timeBelowStopThreshold >= stopTimeToConsiderResting;
    }
}
