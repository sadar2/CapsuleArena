using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerInputHandler))]
public class PlayerMotor : MonoBehaviour
{
    [Header("Move")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float sprintMultiplier = 1.5f;

    [Header("Physics")]
    [SerializeField] private float acceleration = 30f;   // cómo de rápido llega a la velocidad objetivo
    [SerializeField] private float maxSlopeAngle = 60f;

    private Rigidbody rb;
    private PlayerInputHandler input;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        input = GetComponent<PlayerInputHandler>();
    }

    private void FixedUpdate()
    {
        // Dirección en plano XZ (WASD / stick)
        Vector2 m = input.Move;
        Vector3 desiredDir = new Vector3(m.x, 0f, m.y);

        float speed = moveSpeed * (input.SprintHeld ? sprintMultiplier : 1f);

        // Velocidad objetivo en XZ
        Vector3 targetVel = desiredDir.normalized * speed;

        // Velocidad actual en XZ (no tocamos Y para que gravedad/ saltos funcionen después)
        Vector3 vel = rb.linearVelocity; // Unity 6 usa linearVelocity (si te da error, te digo el fallback)
        Vector3 velXZ = new Vector3(vel.x, 0f, vel.z);

        // Acelera hacia la velocidad objetivo
        Vector3 velChange = (targetVel - velXZ);
        Vector3 accelStep = Vector3.ClampMagnitude(velChange, acceleration * Time.fixedDeltaTime);

        rb.AddForce(accelStep, ForceMode.VelocityChange);
    }
}
