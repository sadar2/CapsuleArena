using Gameplay.Match;
using Gameplay.Match.Hazards;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputHandler))]
public class PlayerMotor : MonoBehaviour
{
    [Header("Move")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float sprintMultiplier = 1.5f;
    [SerializeField] private float turnSpeed = 10f;
    [SerializeField] private float acceleration = 30f;

    [Header("Camera")]
    [SerializeField] private Transform cameraTransform;

    [Header("Dash (double tap)")]
    [SerializeField] private float dashSpeed = 12f;
    [SerializeField] private float dashDuration = 0.35f;
    [SerializeField] private float dashCooldown = 0.6f;
    [SerializeField] private bool dashOnlyOnGround = true;
    [SerializeField] private bool dashGivesDodgeWindow = true;

    public bool IsDodging { get; private set; }
    public bool IsDashing => isDashing;

    private Rigidbody rb;
    private PlayerInputHandler input;

    private int dashRequestedSide = 0; // -1 left, +1 right
    private bool isDashing;
    private float dashTimer;
    private float dashCooldownTimer;
    private Vector3 dashDir;

    // Referencia opcional a PlayerJump para saber si estamos grounded (solo para dashOnlyOnGround)
    private PlayerJump playerJump;
    private ArenaHazardPlayerDriver hazardDriver;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        input = GetComponent<PlayerInputHandler>();
        playerJump = GetComponent<PlayerJump>();
        if (GetComponent<ArenaHazardPlayerDriver>() == null)
            gameObject.AddComponent<ArenaHazardPlayerDriver>();
        hazardDriver = GetComponent<ArenaHazardPlayerDriver>();
        if (GetComponent<PlayerBallCarry>() == null)
            gameObject.AddComponent<PlayerBallCarry>();
        if (GetComponent<PlayerPlayAreaBounds>() == null)
            gameObject.AddComponent<PlayerPlayAreaBounds>();
        if (GetComponent<PlayerMoveAudio>() == null)
            gameObject.AddComponent<PlayerMoveAudio>();
        if (GetComponent<PlayerCrosshair>() == null)
            gameObject.AddComponent<PlayerCrosshair>();
        if (cameraTransform == null)
        {
            var camCtrl = GetComponentInChildren<CameraController>(true);
            if (camCtrl != null)
                cameraTransform = camCtrl.transform;
            else if (Camera.main != null)
                cameraTransform = Camera.main.transform;
        }
    }

    private void Update()
    {
        if (input == null) return;

        if (input.DashLeftPressed) dashRequestedSide = -1;
        if (input.DashRightPressed) dashRequestedSide = +1;
    }

    private void FixedUpdate()
    {
        if (rb == null || input == null) return;
        if (GameStateManager.IsFrozenNow)
            return;
        if (hazardDriver != null && hazardDriver.BlocksControl)
            return;

        bool grounded = playerJump != null ? playerJump.IsGroundedStable : false;

        if (dashCooldownTimer > 0f)
            dashCooldownTimer -= Time.fixedDeltaTime;

        if (dashRequestedSide != 0)
        {
            if (ArenaHazardGameplay.AllowJump())
                RequestDash(dashRequestedSide, grounded);
            dashRequestedSide = 0;
        }

        if (isDashing)
        {
            dashTimer -= Time.fixedDeltaTime;

            Vector3 v = rb.linearVelocity;
            Vector3 dv = dashDir * dashSpeed;
            rb.linearVelocity = new Vector3(dv.x, v.y, dv.z);

            if (dashTimer <= 0f)
            {
                isDashing = false;
                IsDodging = false;
            }
        }

        // Movimiento relativo a camara (nauseas invierte ejes)
        Vector2 m = ArenaHazardGameplay.FilterMove(input.Move);
        var hazardTuning = ArenaHazardDirector.Instance != null
            ? ArenaHazardDirector.Instance.Settings
            : null;

        Vector3 camForward = Vector3.forward;
        Vector3 camRight = Vector3.right;

        if (cameraTransform != null)
        {
            camForward = cameraTransform.forward;
            camForward.y = 0f;
            if (camForward.sqrMagnitude > 0.0001f)
                camForward.Normalize();
            else
                camForward = transform.forward;

            camRight = cameraTransform.right;
            camRight.y = 0f;
            if (camRight.sqrMagnitude > 0.0001f)
                camRight.Normalize();
            else
                camRight = transform.right;
        }

        Vector3 moveDir = (camForward * m.y + camRight * m.x);
        if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

        float speed = moveSpeed * ArenaHazardGameplay.MoveScale(hazardTuning, input.SprintHeld, sprintMultiplier);
        Vector3 targetVel = moveDir * speed;
        targetVel += ArenaHazardGameplay.WindDriftVelocity(hazardTuning);

        Vector3 vel = rb.linearVelocity;
        Vector3 velXZ = new Vector3(vel.x, 0f, vel.z);

        float accelMul = moveDir.sqrMagnitude > 0.0001f
            ? ArenaHazardGameplay.AccelerationScale(hazardTuning)
            : ArenaHazardGameplay.BrakeScale(hazardTuning);
        float accel = acceleration * accelMul;
        Vector3 velChange = (targetVel - velXZ);
        Vector3 accelStep = Vector3.ClampMagnitude(velChange, accel * Time.fixedDeltaTime);
        rb.AddForce(accelStep, ForceMode.VelocityChange);

        if (moveDir.sqrMagnitude > 0.0001f)
        {
            Vector3 desiredLook = (cameraTransform != null) ? cameraTransform.forward : moveDir;
            desiredLook.y = 0f;
            if (desiredLook.sqrMagnitude < 0.001f) desiredLook = transform.forward;

            Quaternion targetRot = Quaternion.LookRotation(desiredLook.normalized, Vector3.up);
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, targetRot, turnSpeed * Time.fixedDeltaTime));
        }
        //Debug.Log($"raw={playerJump?.IsGroundedRaw} stable={playerJump?.IsGroundedStable} hold={Time.time}");  comprobador si esta detectando bien el suelo
    }

    private void RequestDash(int side, bool grounded)
    {
        if (isDashing) return;
        if (dashCooldownTimer > 0f) return;
        if (dashOnlyOnGround && !grounded) return;

        Vector3 right = Vector3.right;
        if (cameraTransform != null)
        {
            right = cameraTransform.right;
            right.y = 0f;
            if (right.sqrMagnitude < 0.001f) right = Vector3.right;
            right.Normalize();
        }

        dashDir = right * side;
        dashTimer = dashDuration;
        isDashing = true;
        IsDodging = dashGivesDodgeWindow;
        dashCooldownTimer = dashCooldown;
        CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayDash();
    }
}
