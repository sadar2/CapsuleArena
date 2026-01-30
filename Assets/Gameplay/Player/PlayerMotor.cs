using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputHandler))]
public class PlayerMotor : MonoBehaviour
{
    [Header("Move")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float sprintMultiplier = 1.5f;
    [SerializeField] private float turnSpeed = 10f;

    [Header("Jump")]
    [SerializeField] private int maxJumps = 2;
    [SerializeField] private float jumpForce = 6f;

    [Header("Ground Check")]
    [SerializeField] private Transform footTransform; // asigna aquí el transform "Foot" (trigger bajo el jugador) opcional
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Camera")]
    [SerializeField] private Transform cameraTransform; // asigna la MainCamera o su pivot

    [Header("Physics")]
    [SerializeField] private float acceleration = 30f;   // cómo de rápido llega a la velocidad objetivo
    [SerializeField] private float maxSlopeAngle = 60f;
    
    [Header("Dash")]
    [SerializeField] private float dashSpeed = 12f;
    [SerializeField] private float dashDuration = 0.35f;   // 0.3–0.5 ajustable
    [SerializeField] private float dashCooldown = 0.6f;     // opcional
    [SerializeField] private bool dashOnlyOnGround = true;  // recomendado para competitivo
    [SerializeField] private bool dashGivesDodgeWindow = true;

    public bool IsDodging { get; private set; }

    private bool isDashing;
    private float dashTimer;
    private float dashCooldownTimer;
    private Vector3 dashDir;
    private int dashRequestedSide = 0; // -1 left, +1 right, 0 none


    //Movimientos básicos
    private Rigidbody rb;
    private PlayerInputHandler input;

    private int jumpsRemaining;
    private bool jumpRequested;
    private bool wasGrounded;
    [SerializeField] private bool footGrounded; // controlado por el trigger "Foot" si lo deseas

    private void Awake()
    {
        rb = GetComponentInParent<Rigidbody>();
        input = GetComponentInParent<PlayerInputHandler>();
        jumpsRemaining = maxJumps;
    }

    private void Update()
    {
        if (input == null) return;

        if (input.JumpPressed)
            jumpRequested = true;

        // OJO: grounded lo calculamos en FixedUpdate, así que aquí solo marcamos intención.
        // Lo vamos a resolver en FixedUpdate para no mezclar física con Update.
        if (input.DashLeftPressed)
            dashRequestedSide = -1;

        if (input.DashRightPressed)
            dashRequestedSide = +1;
    }

    private void FixedUpdate()
    {
        if (rb == null || input == null)
            return;

        bool grounded = IsGrounded();

        // Cooldown del dash
        if (dashCooldownTimer > 0f)
            dashCooldownTimer -= Time.fixedDeltaTime;

        // Si se ha pedido dash desde Update, lo intentamos ahora (en FixedUpdate)
        if (dashRequestedSide != 0)
        {
            RequestDash(dashRequestedSide, grounded);
            dashRequestedSide = 0;
        }

        // Si estamos dashing, forzamos la velocidad lateral y salimos (no aplicamos movimiento normal)
        if (isDashing)
        {
            dashTimer -= Time.fixedDeltaTime;

            Vector3 v = rb.linearVelocity;
            Vector3 dv = dashDir * dashSpeed;

            // Mantener Y (gravedad/salto), forzar XZ
            rb.linearVelocity = new Vector3(dv.x, v.y, dv.z);

            if (dashTimer <= 0f)
            {
                isDashing = false;
                IsDodging = false;
            }

            return;
        }
        if (grounded && !wasGrounded)
        {
            // aterrizaje: resetear saltos
            jumpsRemaining = maxJumps;
        }
        wasGrounded = grounded;

        // Movimiento relativo a cámara
        Vector2 m = input.Move;
        Vector3 camForward = Vector3.forward;
        Vector3 camRight = Vector3.right;

        if (cameraTransform != null)
        {
            camForward = cameraTransform.forward;
            camForward.y = 0f;
            camForward.Normalize();

            camRight = cameraTransform.right;
            camRight.y = 0f;
            camRight.Normalize();
        }

        Vector3 moveDir = (camForward * m.y + camRight * m.x);
        if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

        float speed = GetCurrentMoveSpeed();
        Vector3 targetVel = moveDir.normalized * speed;

        // Velocidad actual en XZ (no tocar Y para respetar gravedad/salto)
        Vector3 vel = rb.linearVelocity; // coherente con el código existente
        Vector3 velXZ = new Vector3(vel.x, 0f, vel.z);

        // Acelera hacia la velocidad objetivo
        Vector3 velChange = (targetVel - velXZ);
        Vector3 accelStep = Vector3.ClampMagnitude(velChange, acceleration * Time.fixedDeltaTime);
        rb.AddForce(accelStep, ForceMode.VelocityChange);

        // Rotación: el jugador mira siempre hacia la forward proyectada de la cámara cuando hay entrada.
        // Esto permite strafear (moverse lateralmente) sin girar el cuerpo.
        if (moveDir.sqrMagnitude > 0.0001f)
        {
            Vector3 desiredLook;
            if (cameraTransform != null)
            {
                desiredLook = cameraTransform.forward;
                desiredLook.y = 0f;
                if (desiredLook.sqrMagnitude < 0.001f) desiredLook = transform.forward;
            }
            else
            {
                // Si no hay cámara, mirar la dirección de movimiento
                desiredLook = moveDir;
                desiredLook.y = 0f;
                if (desiredLook.sqrMagnitude < 0.001f) desiredLook = transform.forward;
            }

            Quaternion targetRot = Quaternion.LookRotation(desiredLook.normalized, Vector3.up);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRot, turnSpeed * Time.fixedDeltaTime));
        }

        // Saltos
        if (jumpRequested)
        {
            TryJump(grounded);
            jumpRequested = false;
        }
    }

    private void TryJump(bool grounded)
    {
        if (grounded)
        {
            DoJump();
            jumpsRemaining = maxJumps - 1;
        }
        else if (jumpsRemaining > 0)
        {
            DoJump();
            jumpsRemaining--;
        }
    }

    private void DoJump()
    {
        // Asegura consistencia: cancelar componente vertical antes de aplicar impulso
        Vector3 v = rb.linearVelocity;
        v.y = 0f;
        rb.linearVelocity = v;
        rb.AddForce(Vector3.up * jumpForce, ForceMode.VelocityChange);
    }

    // Comprueba suelo usando el trigger 'Foot' si lo alimentas vía SetGrounded, sino usa CheckSphere
    private bool IsGrounded()
    {
        if (footGrounded)
            return true;

        Vector3 origin = (footTransform != null) ? footTransform.position : transform.position + Vector3.down * 0.5f;
        return Physics.CheckSphere(origin, groundCheckRadius, groundMask, QueryTriggerInteraction.Ignore);
    }

    // Permite que un trigger 'Foot' llame a este método en OnTriggerEnter/Exit para informar estado de suelo
    public void SetGrounded(bool grounded)
    {
        footGrounded = grounded;
    }

    private float GetCurrentMoveSpeed()
    {
        return moveSpeed * (input != null && input.SprintHeld ? sprintMultiplier : 1f);
    }

    private void OnDrawGizmosSelected()
    {
        if (footTransform != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(footTransform.position, groundCheckRadius);
        }
    }

    private void RequestDash(int side, bool grounded)
    {
        if (isDashing) return;
        if (dashCooldownTimer > 0f) return;
        if (dashOnlyOnGround && !grounded) return;

        // Dirección lateral respecto a cámara (si no hay cámara, world right)
        Vector3 right = Vector3.right;
        if (cameraTransform != null)
        {
            right = cameraTransform.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
        }

        dashDir = right * side; // -1 = izquierda, +1 = derecha
        dashTimer = dashDuration;
        isDashing = true;
        IsDodging = dashGivesDodgeWindow;

        dashCooldownTimer = dashCooldown;
    }
}