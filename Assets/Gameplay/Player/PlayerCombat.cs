using UnityEngine;
using CapsuleArena.Core.Audio;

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
        if (input.HitLightPressed)
        {
            pendingHit = RequestedHit.Light;
            if (!SfxService.UiButtonPressedThisFrame)
                SfxService.EnsureInstance().PlayQuickHit();
        }
        if (input.HitStrongPressed)
        {
            pendingHit = RequestedHit.Strong;
            if (!SfxService.UiButtonPressedThisFrame)
                SfxService.EnsureInstance().PlayStrongHit();
        }

        if (debugLogs && pendingHit != RequestedHit.None)
            Debug.Log($"[Combat] PendingHit={pendingHit}");
    }

    // Consumido por el hitbox cuando la pelota estù dentro
    public bool ConsumeHitRequest(RequestedHit type)
    {
        if (pendingHit != type) return false;
        pendingHit = RequestedHit.None;
        return true;
    }

    // Direcciùn de aim ùtipo pantallaù (por ahora plano XZ)
    public Vector3 GetAimDirectionFlat()
    {
        Vector3 dir = (cameraTransform != null) ? cameraTransform.forward : transform.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        return dir.normalized;
    }
}
