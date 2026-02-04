using UnityEngine;

[RequireComponent(typeof(PlayerInputHandler))]
public sealed class PlayerCombat : MonoBehaviour
{
    public enum RequestedHit { None, Light, Strong }

    [Header("Refs")]
    [SerializeField] private PlayerInputHandler input;
    [SerializeField] private Transform cameraTransform;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = false;

    private RequestedHit pendingHit = RequestedHit.None;

    private void Awake()
    {
        if (!input) input = GetComponent<PlayerInputHandler>();
    }

    private void Update()
    {
        if (input == null) return;

        // Prioridad: si ambos se pulsan (raro), Strong gana
        if (input.HitLightPressed) pendingHit = RequestedHit.Light;
        if (input.HitStrongPressed) pendingHit = RequestedHit.Strong;

        if (debugLogs && pendingHit != RequestedHit.None)
            Debug.Log($"[Combat] PendingHit={pendingHit}");
    }

    // Consumido por el hitbox cuando la pelota está dentro
    public bool ConsumeHitRequest(RequestedHit type)
    {
        if (pendingHit != type) return false;
        pendingHit = RequestedHit.None;
        return true;
    }

    // Dirección de aim “tipo pantalla” (por ahora plano XZ)
    public Vector3 GetAimDirectionFlat()
    {
        Vector3 dir = (cameraTransform != null) ? cameraTransform.forward : transform.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        return dir.normalized;
    }
}
