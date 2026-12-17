using System;
using CapsuleArena.Core.Audio;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// PROPÓSITO: Sistema de audio y clasificación de voces/quejidos de impacto para los jugadores.
/// Emite gruñidos de dolor cuando la cápsula recibe un impacto contundente de la pelota,
/// determinando automáticamente el perfil vocal (masculino o femenino) según la identidad del personaje,
/// el equipo o el color cromático del material (Azul/Verde = Femenino, Rojo/Amarillo = Masculino).
/// 
/// DÓNDE SE COLOCA (UNITY):
/// - Clase estática utilitaria global (no se añade a ningún GameObject).
/// - Es invocada directamente por BallController.cs durante la resolución física de colisiones con jugadores.
/// 
/// DEPENDENCIAS:
/// - CapsuleArena.Core.Audio.SfxService: Emite el clip de audio mediante PlayHitVoice().
/// - NetworkMatchBootstrapOnline: En partidas online, el servidor replica la emisión de audio a todos los clientes.
/// - NetworkPlayerIdentity: Inspecciona el ModelId del jugador para inferir el género del avatar.
/// </summary>
public static class PlayerHitVoice
{
    private const float CooldownSeconds = 0.45f;
    private static readonly System.Collections.Generic.Dictionary<int, float> NextAllowed =
        new System.Collections.Generic.Dictionary<int, float>(8);

    /// <summary>
    /// Intenta reproducir el sonido de impacto vocal de un jugador si se superan los umbrales de velocidad y enfriamiento.
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// 1. Comprueba velocidad mínima de impacto (2.5 unidades/s) y GameStateManager.IsFrozenNow.
    /// 2. Aplica un cooldown individual de 0.45s por instancia de PlayerMotor para evitar saturación de audio.
    /// 3. Infiere el perfil vocal llamando a IsWoman(motor.transform).
    /// 4. Si la sesión es online y se ejecuta en el servidor:
    ///    Llama a NetworkMatchBootstrapOnline.Instance.NotifyPlayerHitVoice(woman) para replicar el sonido a todos los clientes.
    /// 5. Si la sesión es local:
    ///    Llama a SfxService.EnsureInstance().PlayHitVoice(woman).
    /// </summary>
    /// <param name="motor">Motor del jugador que recibió el balonazo.</param>
    /// <param name="impactSpeed">Velocidad lineal con la que impactó el balón.</param>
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

    /// <summary>
    /// Determina si el avatar corresponde a un modelo femenino basándose en jerarquía de nombres,
    /// identidad de red o análisis cromático HSV de los materiales del render.
    /// </summary>
    /// <param name="player">Transform raíz o hijo del jugador.</param>
    /// <returns>True si se clasifica como voz femenina; false para masculina.</returns>
    public static bool IsWoman(Transform player)
    {
        if (player == null)
            return false;

        // 1. Consulta NetworkPlayerIdentity
        var identity = player.GetComponentInParent<NetworkPlayerIdentity>()
                       ?? player.GetComponentInChildren<NetworkPlayerIdentity>(true);
        if (identity != null && TryGenderFromText(identity.ModelId, out bool fromModel))
            return fromModel;

        // 2. Consulta jerarquía de nombres de GameObjects padres
        Transform t = player;
        while (t != null)
        {
            if (TryGenderFromText(t.name, out bool fromName))
                return fromName;
            t = t.parent;
        }

        // 3. Fallback heurístico mediante análisis cromático del cuerpo
        return IsWomanByBodyColor(player);
    }

    /// <summary>
    /// Evalúa cadenas de texto en busca de patrones léxicos asociados a equipos y colores.
    /// Azul / Verde -> Femenino; Rojo / Amarillo -> Masculino.
    /// </summary>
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

    /// <summary>
    /// Analiza el material del renderer "PlayerBody" en el espacio de color HSV.
    /// Matices fríos (Cyan, Azul, Verde) se clasifican como voz femenina; matices cálidos como masculina.
    /// </summary>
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