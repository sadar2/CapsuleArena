using Gameplay.Match;
using Gameplay.Match.Hazards;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputHandler))]
public sealed class PlayerJump : MonoBehaviour
{
    [Header("Jump")]
    [SerializeField] private int maxJumps = 2;
    [SerializeField] private float jumpVelocity = 7.0f;               // salto determinista (set Y)
    [SerializeField] private bool zeroYBeforeJump = true;             // evita “stack” de velocidad vertical

    [Header("Coyote & Buffer")]
    [SerializeField] private float coyoteTime = 0.10f;
    [SerializeField] private float jumpBufferTime = 0.12f;

    [Header("Ground Check (SphereCast, no triggers)")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private Transform groundCheckOrigin;             // ideal: punto cerca de la base
    [SerializeField] private float groundRadius = 0.28f;
    [SerializeField] private float groundDistance = 0.35f;
    [SerializeField] private float castUpOffset = 0.05f;

    [Header("Stable Grounded (anti flicker)")]
    [SerializeField] private float groundedStableHold = 0.05f;        // “histéresis”: mantiene grounded unos ms

    [Header("Debug")]
    [SerializeField] private bool debugLogs = false;

    private Rigidbody rb;
    private PlayerInputHandler input;

    // --- State ---
    private int jumpsRemaining;

    private bool isGroundedRaw;
    private bool wasGroundedRaw;

    private float lastGroundedTime;
    private float groundedStableUntil;

    private float lastJumpPressedTime;
    private bool jumpQueued;

    // Exposed for other systems
    public bool IsGroundedRaw => isGroundedRaw;
    public bool IsGroundedStable => Time.time <= groundedStableUntil;
    public int JumpsRemaining => jumpsRemaining;

    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
        input = GetComponent<PlayerInputHandler>();
        groundCheckOrigin = transform;
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        input = GetComponent<PlayerInputHandler>();
        if (groundCheckOrigin == null) groundCheckOrigin = transform;

        jumpsRemaining = maxJumps;
        lastGroundedTime = -999f;
        groundedStableUntil = -999f;
        lastJumpPressedTime = -999f;
        jumpQueued = false;
    }

    private void Update()
    {
        if (input != null && input.JumpPressed && !GameStateManager.IsFrozenNow)
        {
            var rocks = GetComponent<ArenaHazardPlayerDriver>();
            if (rocks == null || !rocks.BlocksControl)
            {
                lastJumpPressedTime = Time.time;
                jumpQueued = true;
                if (debugLogs)
                    Debug.Log($"[Jump] Input queued @ {lastJumpPressedTime:F3}");
            }
        }

        UpdateGroundState();
    }

    private void FixedUpdate()
    {
        // Opcional pero recomendado: repetir ground check aquí para máxima determinación física
        UpdateGroundState();

        // Expira buffer
        if (jumpQueued && (Time.time - lastJumpPressedTime) > jumpBufferTime)
        {
            jumpQueued = false;
            if (debugLogs) Debug.Log("[Jump] Buffer expired");
        }

        // Ejecuta salto SOLO aquí (física)
        if (jumpQueued && CanConsumeJump() && !GameStateManager.IsFrozenNow)
        {
            var rocks = GetComponent<ArenaHazardPlayerDriver>();
            if (rocks != null)
            {
                if (rocks.BlocksControl)
                {
                    jumpQueued = false;
                    return;
                }

                // Despegue desde el suelo durante terremoto: 34% de tropezar y cancelar el salto
                if (IsGroundedStable || isGroundedRaw)
                {
                    if (rocks.TryTripOnJumpTakeoff())
                    {
                        jumpQueued = false;
                        lastJumpPressedTime = -999f;
                        return;
                    }
                }
            }
            DoJump();
        }
    }

    private void UpdateGroundState()
    {
        wasGroundedRaw = isGroundedRaw;
        isGroundedRaw = GroundSphereCast();

        if (isGroundedRaw)
        {
            lastGroundedTime = Time.time;
            groundedStableUntil = Time.time + groundedStableHold;
        }

        // Flanco de aterrizaje: solo cuando pasas de air -> ground
        if (isGroundedRaw && !wasGroundedRaw)
        {
            jumpsRemaining = maxJumps;

            var rocks = GetComponent<ArenaHazardPlayerDriver>();
            if (rocks != null)
                rocks.TryTripOnLanding();

            if (debugLogs)
                Debug.Log($"[Jump] Landing -> reset jumps={jumpsRemaining} @ {Time.time:F3}");
        }
    }

    private bool CanConsumeJump()
    {
        if (!ArenaHazardGameplay.AllowJump())
            return false;

        // ¿Sigue dentro del buffer?
        if ((Time.time - lastJumpPressedTime) > jumpBufferTime)
            return false;

        if (jumpsRemaining <= 0)
            return false;

        // Para el primer salto desde tierra: requiere grounded o coyote.
        // Para saltos extra (doble salto): basta con haber consumido al menos 1 desde el último landing.
        bool withinCoyote = (Time.time - lastGroundedTime) <= coyoteTime;

        if (IsGroundedStable || withinCoyote)
            return true;

        // Air jumps permitidos solo si ya se usó el “primer salto” desde el último reset.
        // Ej: maxJumps=2 -> tras primer salto: jumpsRemaining=1 -> permite el segundo en aire.
        return jumpsRemaining < maxJumps;
    }

    private void DoJump()
    {
        // Consume buffer
        jumpQueued = false;
        lastJumpPressedTime = -999f;

        jumpsRemaining--;

        CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayJump();

        // Evita reusar coyote/ground instantáneamente tras saltar
        lastGroundedTime = -999f;
        groundedStableUntil = -999f;

        Vector3 v = rb.linearVelocity;
        if (zeroYBeforeJump) v.y = 0f;

        // Salto determinista: fija la Y a un valor constante (inundación / baja gravedad lo escalan)
        var hazardTuning = ArenaHazardDirector.Instance != null
            ? ArenaHazardDirector.Instance.Settings
            : null;
        v.y += jumpVelocity * ArenaHazardGameplay.JumpScale(hazardTuning);
        rb.linearVelocity = v;

        if (debugLogs)
            Debug.Log($"[Jump] JUMP! remaining={jumpsRemaining} velY={rb.linearVelocity.y:F3} @ {Time.time:F3}");
    }

    private bool GroundSphereCast()
    {
        Vector3 origin = (groundCheckOrigin != null ? groundCheckOrigin.position : transform.position);
        origin += Vector3.up * castUpOffset;

        // 1) OverlapSphere (contacto directo)
        bool overlap = Physics.CheckSphere(
            origin,
            groundRadius,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        if (overlap) return true;

        // 2) Raycast fallback (suelo fino / bordes)
        bool ray = Physics.Raycast(
            origin,
            Vector3.down,
            out _,
            groundDistance + groundRadius,
            groundMask,
            QueryTriggerInteraction.Ignore
        );

        return ray;
    }


#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (groundCheckOrigin == null) return;

        Gizmos.color = Color.yellow;

        Vector3 origin = groundCheckOrigin.position + Vector3.up * castUpOffset;
        Vector3 end = origin + Vector3.down * groundDistance;

        Gizmos.DrawWireSphere(origin, groundRadius);
        Gizmos.DrawLine(origin, end);
        Gizmos.DrawWireSphere(end, groundRadius);
    }
#endif
}
