using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    public Vector2 Move { get; private set; }
    public Vector2 Look { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool HitLightPressed { get; private set; }
    public bool HitStrongPressed { get; private set; }
    public bool JumpPressed { get; private set; }

    private PlayerInput playerInput;

    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction sprintAction;
    private InputAction jumpAction;
    private InputAction hitLightAction;
    private InputAction hitStrongAction;

    private void OnEnable()
    {
        playerInput = GetComponent<PlayerInput>();
        if (playerInput?.actions != null)
        {
            // Busca acciones por nombre; ajusta los nombres si tu asset usa otros
            moveAction = playerInput.actions.FindAction("Move", false);
            lookAction = playerInput.actions.FindAction("Look", false);
            sprintAction = playerInput.actions.FindAction("Sprint", false);
            jumpAction = playerInput.actions.FindAction("Jump", false);
            hitLightAction = playerInput.actions.FindAction("HitLight", false);
            hitStrongAction = playerInput.actions.FindAction("HitStrong", false);

            if (moveAction != null)
            {
                moveAction.performed += OnMovePerformed;
                moveAction.canceled += OnMoveCanceled;
            }

            if (lookAction != null)
            {
                lookAction.performed += OnLookPerformed;
                lookAction.canceled += OnLookCanceled;
            }

            if (sprintAction != null)
            {
                sprintAction.performed += OnSprintPerformed;
                sprintAction.canceled += OnSprintCanceled;
            }

            if (jumpAction != null)
            {
                jumpAction.performed += OnJumpPerformed;
            }

            if (hitLightAction != null)
            {
                hitLightAction.performed += OnHitLightPerformed;
            }

            if (hitStrongAction != null)
            {
                hitStrongAction.performed += OnHitStrongPerformed;
            }
        }
    }

    private void OnDisable()
    {
        if (moveAction != null)
        {
            moveAction.performed -= OnMovePerformed;
            moveAction.canceled -= OnMoveCanceled;
        }

        if (lookAction != null)
        {
            lookAction.performed -= OnLookPerformed;
            lookAction.canceled -= OnLookCanceled;
        }

        if (sprintAction != null)
        {
            sprintAction.performed -= OnSprintPerformed;
            sprintAction.canceled -= OnSprintCanceled;
        }

        if (jumpAction != null)
            jumpAction.performed -= OnJumpPerformed;

        if (hitLightAction != null)
            hitLightAction.performed -= OnHitLightPerformed;

        if (hitStrongAction != null)
            hitStrongAction.performed -= OnHitStrongPerformed;
    }

    // ----- Callbacks para InputAction (nuevo Input System) -----
    private void OnMovePerformed(InputAction.CallbackContext ctx) => Move = ctx.ReadValue<Vector2>();
    private void OnMoveCanceled(InputAction.CallbackContext ctx) => Move = Vector2.zero;

    private void OnLookPerformed(InputAction.CallbackContext ctx) => Look = ctx.ReadValue<Vector2>();
    private void OnLookCanceled(InputAction.CallbackContext ctx) => Look = Vector2.zero;

    private void OnSprintPerformed(InputAction.CallbackContext ctx) => SprintHeld = ctx.ReadValueAsButton();
    private void OnSprintCanceled(InputAction.CallbackContext ctx) => SprintHeld = false;

    private void OnJumpPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            JumpPressed = true;
    }

    private void OnHitLightPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            HitLightPressed = true;
    }

    private void OnHitStrongPerformed(InputAction.CallbackContext ctx)
    {
        if (ctx.ReadValueAsButton())
            HitStrongPressed = true;
    }

    // ----- Handlers para SendMessage (Invoke/Send Messages) -----
    public void OnMove(InputValue value) => Move = value.Get<Vector2>();
    public void OnLook(InputValue value) => Look = value.Get<Vector2>();
    public void OnSprint(InputValue value) => SprintHeld = value.isPressed;
    public void OnJump(InputValue value) { if (value.isPressed) JumpPressed = true; }
    public void OnHitLight(InputValue value) { if (value.isPressed) HitLightPressed = true; }
    public void OnHitStrong(InputValue value) { if (value.isPressed) HitStrongPressed = true; }

    private void LateUpdate()
    {
        // Reset botones que se usan como "pulsación" (no mantienen)
        HitLightPressed = false;
        HitStrongPressed = false;
        JumpPressed = false;
        // Move/Look se mantienen para que otros sistemas los lean cada frame
    }
}