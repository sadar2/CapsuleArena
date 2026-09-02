using System;
using CapsuleArena.Core.Audio;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Gruñido al recibir un golpe de pelota. Azul/verde = mujer, rojo/amarillo = hombre.
/// </summary>
public static class PlayerHitVoice
{
    private const float CooldownSeconds = 0.45f;
    private static readonly System.Collections.Generic.Dictionary<int, float> NextAllowed =
        new System.Collections.Generic.Dictionary<int, float>(8);

    public static void TryPlay(PlayerMotor motor, float impactSpeed)
    {
        if (motor == null || impactSpeed < 2.5f)
            return;
        if (GameStateManager.IsFrozenNow)
            return;

        int id = motor.GetInstanceID();
        float now = Time.unscaledTime;
        if (NextAllowed.TryGetValue(id, out float next) && now < next)
            return;
        NextAllowed[id] = now + CooldownSeconds;

        bool woman = IsWoman(motor.transform);
        var nm = NetworkManager.Singleton;
        bool online = nm != null && nm.IsListening;
        if (online)
        {
            var boot = NetworkMatchBootstrapOnline.Instance;
            if (boot != null && boot.IsServer)
                boot.NotifyPlayerHitVoice(woman);
            return;
        }

        SfxService.EnsureInstance().PlayHitVoice(woman);
    }

    public static bool IsWoman(Transform player)
    {
        if (player == null)
            return false;

        var identity = player.GetComponentInParent<NetworkPlayerIdentity>()
                       ?? player.GetComponentInChildren<NetworkPlayerIdentity>(true);
        if (identity != null && TryGenderFromText(identity.ModelId, out bool fromModel))
            return fromModel;

        Transform t = player;
        while (t != null)
        {
            if (TryGenderFromText(t.name, out bool fromName))
                return fromName;
            t = t.parent;
        }

        return IsWomanByBodyColor(player);
    }

    private static bool TryGenderFromText(string text, out bool woman)
    {
        woman = false;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string n = text.ToLowerInvariant();
        if (n.Contains("blue") || n.Contains("green") || n.Contains("azul") || n.Contains("verde"))
        {
            woman = true;
            return true;
        }

        if (n.Contains("red") || n.Contains("yellow") || n.Contains("rojo") || n.Contains("amarillo"))
        {
            woman = false;
            return true;
        }

        return false;
    }

        private static bool IsWomanByBodyColor(Transform player)
        {
            var renderers = player.GetComponentsInChildren<Renderer>(true);
            Renderer body = null;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null &&
                    string.Equals(renderers[i].gameObject.name, "PlayerBody", StringComparison.Ordinal))
                {
                    body = renderers[i];
                    break;
                }
            }

            Color best = default;
            float bestSat = -1f;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled)
                    continue;
                if (body != null && r != body)
                    continue;
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer)
                    continue;

                var mat = r.sharedMaterial;
                if (mat == null)
                    continue;

                Color c = Color.white;
                if (mat.HasProperty("_BaseColor"))
                    c = mat.GetColor("_BaseColor");
                else if (mat.HasProperty("_Color"))
                    c = mat.color;
                else
                    continue;

                Color.RGBToHSV(c, out _, out float s, out float v);
                if (s < 0.18f || v < 0.12f)
                    continue;
                if (s > bestSat)
                {
                    bestSat = s;
                    best = c;
                }
            }

            if (bestSat < 0f)
                return false;

            Color.RGBToHSV(best, out float h, out _, out _);
            return h > 0.22f && h < 0.78f;
        }
}
