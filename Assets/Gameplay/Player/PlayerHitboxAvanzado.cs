using UnityEngine;
using Gameplay.Match;

[RequireComponent(typeof(CapsuleCollider))]
public sealed class PlayerHitboxAvanzado : MonoBehaviour
{
    [Header("Config")]
    [SerializeField] private LayerMask ballMask;

    [Header("Hit Tuning")]
    [SerializeField] private float lightSpeed = 12f;
    [SerializeField] private float strongSpeed = 18f;
    [SerializeField] private float lightDamage = 10f;
    [SerializeField] private float strongDamage = 25f;
    [SerializeField] private float strongDispersionDeg = 8f;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = false;

    private CapsuleCollider col;

    private bool active;
    private float endTime;

    private Vector3 aimDir;
    private HitType hitType;

    private void Awake()
    {
        col = GetComponent<CapsuleCollider>();
        col.isTrigger = true;
        col.enabled = false; // 🔑 solo existe durante ventana
    }

    public void OpenWindow(Vector3 aimDirection, HitType type, float duration)
    {
        aimDir = aimDirection;
        hitType = type;

        active = true;
        endTime = Time.time + duration;

        col.enabled = true;

        // 🔑 asegura que el collider recién activado sea visible para queries
        Physics.SyncTransforms();

        if (debugLogs) Debug.Log($"[HitboxAdv] OpenWindow {name} type={type} dur={duration}");

        // Chequeo inmediato por si la bola ya estaba dentro
        TryHitOverlappingBalls();
    }

    private void FixedUpdate()
    {
        if (!active) return;

        // Repetimos overlap en ticks de física mientras esté activa la ventana
        TryHitOverlappingBalls();

        if (Time.time >= endTime)
        {
            active = false;
            col.enabled = false;
        }
    }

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

        var motor = GetComponentInParent<PlayerMotor>();
        var jump = motor != null ? motor.GetComponent<PlayerJump>() : null;
        bool airborne = jump != null && !jump.IsGroundedStable;

        if (airborne && GoalShotAim.TryAimAtOpponentGoal(motor, motor.transform.position, out Vector3 airDir))
        {
            dir = airDir;
        }
        else
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = Vector3.forward;
            dir.Normalize();

            if (hitType == HitType.Strong)
            {
                if (strongDispersionDeg > 0f)
                    dir = ApplyYawDispersion(dir, strongDispersionDeg);
                dir = Quaternion.AngleAxis(-22f, Vector3.Cross(Vector3.up, dir)) * dir;
            }
        }

        var carry = motor != null ? motor.GetComponent<PlayerBallCarry>() : null;
        bool grab = carry != null && carry.WantsGrab(hitType) && carry.CanGrab;
        if (grab)
            carry.NotifyGrabIntent(hitType);

        ball.ApplyPlayerHit(dir, speed, dmg, hitType, motor, grab);

        // 1 hit por ventana
        active = false;
        col.enabled = false;

        if (debugLogs) Debug.Log($"[HitboxAdv] HIT {hitType} -> {ball.name}");
    }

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

    private static Vector3 ApplyYawDispersion(Vector3 dir, float degrees)
    {
        float yaw = Random.Range(-degrees, degrees);
        return Quaternion.AngleAxis(yaw, Vector3.up) * dir;
    }
}
