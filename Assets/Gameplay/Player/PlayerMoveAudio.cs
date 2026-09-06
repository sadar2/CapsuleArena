using CapsuleArena.Core.Audio;
using Gameplay.Match;
using Gameplay.Match.Hazards;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// PROPÃ“SITO: Controlador de audio reactivo de locomociÃ³n para el jugador.
/// Gestiona la reproducciÃ³n en bucle de los efectos sonoros de pasos (caminar o correr),
/// modulando el volumen segÃºn los ajustes globales de SfxService y deteniendo el bucle instantÃ¡neamente
/// cuando el jugador salta, realiza un dash, se detiene, queda aturdido por una trampa o la partida se congela.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// - En el GameObject raÃ­z del Prefab del Jugador (ej. "Player_Capsule" o "PlayerNetwork").
/// - Es aÃ±adido automÃ¡ticamente por PlayerMotor.Awake() si no estÃ¡ presente en el Inspector.
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - [RequireComponent] PlayerMotor: Consulta el estado IsDashing para mutear pasos durante la esquiva.
/// - [RequireComponent] PlayerInputHandler: Lee Move y SprintHeld para alternar entre caminar y correr.
/// - PlayerJump: Verifica IsGroundedStable (no emitir pasos en el aire).
/// - ArenaHazardPlayerDriver: Silencia los pasos si el personaje estÃ¡ aturdido (BlocksControl).
/// - SfxCatalog: Carga los clips de audio walk y run desde Resources.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
[RequireComponent(typeof(PlayerInputHandler))]
public sealed class PlayerMoveAudio : MonoBehaviour
{
    private PlayerMotor _motor;
    private PlayerJump _jump;
    private PlayerInputHandler _input;
    private ArenaHazardPlayerDriver _hazard;
    private AudioSource _loop;
    private AudioClip _walk;
    private AudioClip _run;
    private AudioClip _playing;

    /// <summary>
    /// Inicializa referencias a componentes locales, carga los clips de audio desde SfxCatalog
    /// y configura el componente AudioSource dedicado en modo loop.
    /// </summary>
    private void Awake()
    {
        _motor = GetComponent<PlayerMotor>();
        _jump = GetComponent<PlayerJump>();
        _input = GetComponent<PlayerInputHandler>();
        _hazard = GetComponent<ArenaHazardPlayerDriver>();

        var catalog = SfxCatalog.Load();
        if (catalog != null)
        {
            _walk = catalog.walk;
            _run = catalog.run;
        }

        _loop = gameObject.AddComponent<AudioSource>();
        _loop.playOnAwake = false;
        _loop.loop = true;
        _loop.spatialBlend = 0f;
        _loop.ignoreListenerPause = true;
        _loop.dopplerLevel = 0f;
        _loop.volume = 0.5f;
    }

    /// <summary>
    /// Bucle de evaluaciÃ³n del estado de movimiento en Update().
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// 1. Comprueba IsLocalAudioOwner(): evita reproducir pasos de jugadores remotos en local.
    /// 2. Comprueba GameStateManager.IsFrozenNow y _hazard.BlocksControl: silencia si la partida estÃ¡ en pausa o aturdimiento.
    /// 3. Comprueba suelo (_jump.IsGroundedStable), movimiento (_input.Move) y esquiva (_motor.IsDashing).
    /// 4. Invoca PlayLoop() alternando entre _run o _walk segÃºn _input.SprintHeld.
    /// </summary>
    private void Update()
    {
        if (!IsLocalAudioOwner())
        {
            StopLoop();
            return;
        }

        if (GameStateManager.IsFrozenNow || (_hazard != null && _hazard.BlocksControl))
        {
            StopLoop();
            return;
        }

        bool grounded = _jump == null || _jump.IsGroundedStable;
        bool moving = _input != null && _input.Move.sqrMagnitude > 0.04f;
        bool dashing = _motor != null && _motor.IsDashing;
        bool sprint = _input != null && _input.SprintHeld;

        if (!grounded || !moving || dashing)
        {
            StopLoop();
            return;
        }

        PlayLoop(sprint ? _run : _walk, sprint ? 0.55f : 0.42f);
    }

    /// <summary>
    /// Detiene el audio si el objeto se desactiva.
    /// </summary>
    private void OnDisable()
    {
        StopLoop();
    }

    /// <summary>
    /// Inicia o mantiene la reproducciÃ³n en bucle de un clip especÃ­fico.
    /// FLUJO: Aplica el multiplicador global SfxService.VolumeScale para respetar el volumen de efectos configurado.
    /// </summary>
    /// <param name="clip">Clip de audio a reproducir (caminar o correr).</param>
    /// <param name="volume">Volumen base asignado a esa acciÃ³n.</param>
    private void PlayLoop(AudioClip clip, float volume)
    {
        if (clip == null || _loop == null)
        {
            StopLoop();
            return;
        }

        _loop.volume = volume * SfxService.VolumeScale;
        if (_playing == clip && _loop.isPlaying)
            return;

        _playing = clip;
        _loop.clip = clip;
        _loop.loop = true;
        _loop.Play();
    }

    /// <summary>
    /// Detiene la reproducciÃ³n en bucle y limpia el clip activo.
    /// </summary>
    private void StopLoop()
    {
        _playing = null;
        if (_loop != null && _loop.isPlaying)
            _loop.Stop();
    }

    /// <summary>
    /// Determina si este jugador posee propiedad local de audio en red para evitar eco de pasos remotos.
    /// </summary>
    private bool IsLocalAudioOwner()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening)
            return true;
        var no = GetComponentInParent<NetworkObject>();
        return no == null || no.IsOwner;
    }
}