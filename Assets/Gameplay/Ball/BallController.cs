using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match.Hazards;

[RequireComponent(typeof(Rigidbody))]
public sealed class BallController : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Rigidbody rb;

    [Header("Physics Tuning")]
    [Tooltip("Hard cap for horizontal+vertical speed magnitude.")]
    [SerializeField] private float maxSpeed = 40f;

    [Tooltip("If true, clamps only XZ speed and preserves Y.")]
    [SerializeField] private bool clampOnlyXZ = true;

    [Header("Stop / Rest Detection (optional for despawn later)")]
    [SerializeField] private float stopSpeedThreshold = 0.15f;
    [SerializeField] private float stopTimeToConsiderResting = 1.0f;

    [Header("Runtime (read-only)")]
    [SerializeField] private float currentDamage;
    [SerializeField] private float timeBelowStopThreshold;

    private bool _simulatePhysics = true;
    private int _lastHitterId = int.MinValue;
    private float _rallyMultiplier = 1f;
    private bool _groundDecay;
    private PlayerBallCarry _carrier;
    private bool _carried;

    public float CurrentDamage => currentDamage;
    public bool IsCarried => _carried;

    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Awake()
    {
        if (!rb) rb = GetComponent<Rigidbody>();
        UnlockBallRotation();
        if (GetComponent<ArenaHazardBallDriver>() == null)
            gameObject.AddComponent<ArenaHazardBallDriver>();

        // Antes de que spawne el NetworkObject: si ya estamos online como cliente,
        // no simular fisica local (evita desync los primeros frames).
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsListening && !nm.IsServer)
            SetNetworkSimulationAuthority(false);
    }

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

    private void Update()
    {
        if (!_simulatePhysics) return;
        if (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            ApplyHit(Vector3.forward, 12f, 10f);
    }

    private void FixedUpdate()
    {
        if (!_simulatePhysics || rb == null) return;
        if (_carried) return;

        ClampVelocity();
        ApplyGroundRallyDecay(Time.fixedDeltaTime);
        SyncSpinToSpeed();
        UpdateRestState(Time.fixedDeltaTime);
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

        ApplyHitLocal(direction, speed, damage, HitType.Light, null, false);
    }

    public void ApplyPlayerHit(
        Vector3 direction,
        float speed,
        float damage,
        HitType hitType,
        PlayerMotor hitter,
        bool grab)
    {
        var nm = NetworkManager.Singleton;
        bool online = nm != null && nm.IsListening;

        if (online)
        {
            if (NetworkMatchBootstrapOnline.Instance != null)
            {
                NetworkMatchBootstrapOnline.Instance.RequestBallHit(
                    direction, speed, damage, (byte)hitType, grab);
                return;
            }

            if (!nm.IsServer) return;
        }

        ApplyHitLocal(direction, speed, damage, hitType, hitter, grab);
    }

    public void ApplyHitLocal(Vector3 direction, float speed, float damage)
    {
        ApplyHitLocal(direction, speed, damage, HitType.Light, null, false);
    }

    public void ApplyHitLocal(
        Vector3 direction,
        float speed,
        float damage,
        HitType hitType,
        PlayerMotor hitter,
        bool grab)
    {
        if (rb == null) return;
        if (_carried && _carrier != null && hitter != null && _carrier.GetComponent<PlayerMotor>() == hitter)
            return;

        var ballHazard = GetComponent<ArenaHazardBallDriver>();
        if (ballHazard != null && !ballHazard.AllowHit(hitter, hitType))
            return;

        if (direction.sqrMagnitude < 0.0001f)
            direction = transform.forward;
        direction.Normalize();
        currentDamage = damage;

        if (ballHazard != null)
            speed = ballHazard.OnKicked(speed, hitter, hitType);

        speed *= NextRallyMultiplier(hitter);
        _groundDecay = false;

        if (grab && hitter != null)
        {
            var carry = hitter.GetComponent<PlayerBallCarry>();
            if (carry != null && carry.BeginCarry(this, hitType, direction, speed))
            {
                BeginCarry(carry);
                timeBelowStopThreshold = 0f;
                return;
            }
        }

        Launch(direction, speed);
        timeBelowStopThreshold = 0f;
    }

    public void FollowCarry(Vector3 worldPos)
    {
        if (rb == null)
            return;
        rb.MovePosition(worldPos);
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    public void EndCarry(bool throwBall, Vector3 direction, float speed, HitType hitType, PlayerMotor hitter)
    {
        _carried = false;
        _carrier = null;
        if (rb == null)
            return;

        rb.isKinematic = false;
        UnlockBallRotation();
        transform.SetParent(null, true);

        if (throwBall)
        {
            var hazard = GetComponent<ArenaHazardBallDriver>();
            hazard?.SnapshotArmContacts();
            Launch(direction, speed);
        }
    }

    public void BeginCarry(PlayerBallCarry carry)
    {
        _carrier = carry;
        _carried = true;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
    }

    public void NotifyGroundHit()
    {
        if (_carried)
            return;
        _groundDecay = true;
    }

    public void ResetMatchState()
    {
        if (_carrier != null)
            _carrier.ReleaseWithoutThrow();
        _carried = false;
        _carrier = null;
        _lastHitterId = int.MinValue;
        _rallyMultiplier = 1f;
        _groundDecay = false;
        if (rb != null)
            rb.isKinematic = false;

        var hazard = GetComponent<ArenaHazardBallDriver>();
        hazard?.ResetAfterKickoff();
    }

    private void Launch(Vector3 direction, float speed)
    {
        if (rb == null)
            return;
        if (direction.sqrMagnitude < 0.0001f)
            direction = Vector3.forward;
        direction.Normalize();

        Vector3 v = rb.linearVelocity;
        if (Mathf.Abs(direction.y) < 0.02f)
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
            ApplyHitSpin(new Vector3(direction.x, 0f, direction.z).normalized, speed);
        }
    }

    private float NextRallyMultiplier(PlayerMotor hitter)
    {
        int id = hitter != null ? hitter.GetInstanceID() : int.MinValue;
        if (_lastHitterId != int.MinValue && id != int.MinValue && id != _lastHitterId)
            _rallyMultiplier = Mathf.Min(1.8f, _rallyMultiplier + 0.2f);
        else if (_lastHitterId == int.MinValue)
            _rallyMultiplier = 1f;

        _lastHitterId = id;
        return _rallyMultiplier;
    }

    private void ApplyGroundRallyDecay(float dt)
    {
        if (!_groundDecay || rb == null)
            return;

        float before = _rallyMultiplier;
        _rallyMultiplier = Mathf.MoveTowards(_rallyMultiplier, 1f, 0.45f * dt);

        Vector3 v = rb.linearVelocity;
        Vector3 xz = new Vector3(v.x, 0f, v.z);
        float mag = xz.magnitude;
        if (mag < 0.05f)
            return;

        float scale = before > 0.01f ? _rallyMultiplier / before : 1f;
        scale *= Mathf.Max(0.2f, 1f - 0.18f * dt);
        xz *= scale;
        rb.linearVelocity = new Vector3(xz.x, v.y, xz.z);
    }

    private void UnlockBallRotation()
    {
        if (rb == null)
            return;

        rb.freezeRotation = false;
        rb.constraints &= ~RigidbodyConstraints.FreezeRotation;
        rb.maxAngularVelocity = 100f;
    }

    private float GetBallRadius()
    {
        var sphere = GetComponent<SphereCollider>();
        if (sphere != null)
            return Mathf.Max(0.05f, sphere.radius * Mathf.Max(0.01f, transform.lossyScale.x));
        return 0.5f;
    }

    private float GetSpinScale()
    {
        var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
        return t != null ? t.ballSpinScale : 1f;
    }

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

    private void ClampVelocity()
    {
        if (rb == null) return;

        Vector3 v = rb.linearVelocity;

        float cap = Mathf.Max(maxSpeed, 18f * _rallyMultiplier + 4f);
        if (ArenaHazardRuntime.Ball == BallHazard.Iron && !ArenaHazardRuntime.BallWarning)
        {
            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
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
