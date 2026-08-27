using UnityEngine;
using CapsuleArena.Core.Audio;
using Gameplay.Match;
using Gameplay.Match.Hazards;

[RequireComponent(typeof(PlayerInputHandler))]
public sealed class PlayerCombatAvanzado : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private PlayerInputHandler input;
    [SerializeField] private Transform cameraTransform;

    [Header("Hitboxes")]
    [SerializeField] private PlayerHitboxAvanzado hitboxLight;
    [SerializeField] private PlayerHitboxAvanzado hitboxStrong;

    [Header("Windows")]
    [SerializeField] private float lightWindow = 0.14f;
    [SerializeField] private float strongWindow = 0.08f;

    [Header("Input buffer (anti \"auto-hit\")")]
    [Tooltip("Si > 0, un input de golpe solo es v?lido durante este tiempo. Evita 'spamear' antes y que golpee solo al entrar.")]
    [SerializeField] private float inputBuffer = 0.10f;

    [Header("Debug")]
    [SerializeField] private bool debugLogs = false;

    private float lightExpireTime = -999f;
    private float strongExpireTime = -999f;

    private void Awake()
    {
        if (!input) input = GetComponent<PlayerInputHandler>();

        // Auto-wire si no se asign? en Inspector
        if (!hitboxLight || !hitboxStrong)
        {
            var root = transform.Find("Hitboxes");
            if (root != null)
            {
                if (!hitboxLight) hitboxLight = root.Find("Hitbox_Light")?.GetComponent<PlayerHitboxAvanzado>();
                if (!hitboxStrong) hitboxStrong = root.Find("Hitbox_Strong")?.GetComponent<PlayerHitboxAvanzado>();
            }
        }
    }

    private void Update()
    {
        if (input == null) return;
        if (GameStateManager.IsFrozenNow)
            return;
        var rocks = GetComponent<ArenaHazardPlayerDriver>();
        if (rocks != null && rocks.BlocksControl)
            return;

        // Registrar requests con caducidad (buffer)
        if (input.HitLightPressed)
        {
            lightExpireTime = Time.time + inputBuffer;
            if (!SfxService.UiButtonPressedThisFrame)
                SfxService.EnsureInstance().PlayQuickHit();
            if (debugLogs) Debug.Log("[CombatAdv] Light requested");
        }

        if (input.HitStrongPressed)
        {
            strongExpireTime = Time.time + inputBuffer;
            if (!SfxService.UiButtonPressedThisFrame)
                SfxService.EnsureInstance().PlayStrongHit();
            if (debugLogs) Debug.Log("[CombatAdv] Strong requested");
        }

        // Consumir request y abrir ventana (1 input -> 1 ventana)
        if (Time.time <= lightExpireTime)
        {
            if (hitboxLight != null)
            {
                hitboxLight.OpenWindow(GetAimDirection(), HitType.Light, lightWindow);
                lightExpireTime = -999f;
            }
            else if (debugLogs) Debug.LogWarning("[CombatAdv] hitboxLight NULL");
        }

        if (Time.time <= strongExpireTime)
        {
            if (hitboxStrong != null)
            {
                hitboxStrong.OpenWindow(GetAimDirection(), HitType.Strong, strongWindow);
                strongExpireTime = -999f;
            }
            else if (debugLogs) Debug.LogWarning("[CombatAdv] hitboxStrong NULL");
        }
    }

    public Vector3 GetAimDirection()
    {
        Vector3 dir = (cameraTransform != null) ? cameraTransform.forward : transform.forward;

        // Por ahora plano XZ (determinista). Si luego quieres lobs, quitamos este clamp.
        dir.y = 0f;

        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        return dir.normalized;
    }
}

public enum HitType { Light, Strong }

