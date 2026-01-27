using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    public Vector2 Move { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool HitLightPressed { get; private set; }
    public bool HitStrongPressed { get; private set; }
    public bool JumpPressed { get; private set; }

    public void OnMove(InputValue value) => Move = value.Get<Vector2>();
    public void OnSprint(InputValue value) => SprintHeld = value.isPressed;

    public void OnHitLight(InputValue value) { if (value.isPressed) HitLightPressed = true; }
    public void OnHitStrong(InputValue value) { if (value.isPressed) HitStrongPressed = true; }
    public void OnJump(InputValue value) { if (value.isPressed) JumpPressed = true; }


    private void LateUpdate()
    {
        HitLightPressed = false;
        HitStrongPressed = false;
        JumpPressed = false;
    }
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    private void Update()
    {
        if (HitLightPressed) Debug.Log("HitLight");
        if (HitStrongPressed) Debug.Log("HitStrong");
        if (JumpPressed) Debug.Log("Jump");
    }
}
