using UnityEngine;
using CapsuleArena.Core.Audio;

/// <summary>
/// PROPÃ“SITO: Controlador de combate cuerpo a cuerpo bÃ¡sico / legacy del jugador.
/// Registra las solicitudes pendientes de golpe (Light o Strong) en un modelo por sondeo (polling),
/// que son consumidas bajo demanda por PlayerHitboxLegacy cuando el balÃ³n penetra en el Ã¡rea de influencia del trigger.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// - En el GameObject raÃ­z del Prefab del Jugador en configuraciones legacy o escenas de pruebas unitarias.
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - [RequireComponent] PlayerInputHandler: Fuente de eventos de pulsaciÃ³n HitLightPressed y HitStrongPressed.
/// - cameraTransform: Transform de la cÃ¡mara para orientar la direcciÃ³n de expulsiÃ³n en el plano horizontal (XZ).
/// </summary>
[RequireComponent(typeof(PlayerInputHandler))]
public sealed class PlayerCombat : MonoBehaviour
{
    /// <summary>
    /// Estado de la solicitud de golpe pendiente de ser consumida por el hitbox.
    /// </summary>
    public enum RequestedHit { None, Light, Strong }

    [Header("Refs")]
    [Tooltip("Referencia al manejador de entradas desacoplado del jugador.")]
    [SerializeField] private PlayerInputHandler input;

    [Tooltip("Transform de la cÃ¡mara para proyectar el vector frontal en el plano horizontal.")]
    [SerializeField] private Transform cameraTransform;

    [Header("Debug")]
    [Tooltip("Habilita registros de diagnÃ³stico de solicitudes de combate en consola.")]
    [SerializeField] private bool debugLogs = false;

    private RequestedHit pendingHit = RequestedHit.None;

    /// <summary>
    /// Resuelve la referencia al componente PlayerInputHandler si no se asignÃ³ en el Inspector.
    /// </summary>
    private void Awake()
    {
        if (!input) input = GetComponent<PlayerInputHandler>();
    }

    /// <summary>
    /// Captura pulsaciones de ataque por frame en Update().
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// - EvalÃºa HitLightPressed y HitStrongPressed (Strong tiene prioridad si ocurren simultÃ¡neamente).
    /// - Invoca SfxService.EnsureInstance().PlayQuickHit() o PlayStrongHit() para feedback sonoro si no fue un clic de UI.
    /// - Almacena la intenciÃ³n en pendingHit a la espera de que el hitbox detecte contacto con el balÃ³n.
    /// </summary>
    private void Update()
    {
        if (input == null) return;

        // Prioridad: si ambos se pulsan en el mismo frame, Strong prevalece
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

    /// <summary>
    /// Consume la solicitud de golpe pendiente si coincide con el tipo evaluado por el sensor.
    /// FLUJO: Invocado por PlayerHitboxLegacy.OnTriggerStay/Enter cuando el balÃ³n entra en el Ã¡rea.
    /// </summary>
    /// <param name="type">Tipo de golpe esperado a consumir.</param>
    /// <returns>True si la solicitud coincidÃ­a y fue consumida satisfactoriamente; false en caso contrario.</returns>
    public bool ConsumeHitRequest(RequestedHit type)
    {
        if (pendingHit != type) return false;
        pendingHit = RequestedHit.None;
        return true;
    }

    /// <summary>
    /// Obtiene el vector frontal de apuntado proyectado sobre el plano horizontal (XZ).
    /// </summary>
    /// <returns>Vector unitario normalizado en el plano XZ.</returns>
    public Vector3 GetAimDirectionFlat()
    {
        Vector3 dir = (cameraTransform != null) ? cameraTransform.forward : transform.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
        return dir.normalized;
    }
}