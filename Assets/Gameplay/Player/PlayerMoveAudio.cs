using CapsuleArena.Core.Audio;
using Gameplay.Match;
using Gameplay.Match.Hazards;
using Unity.Netcode;
using UnityEngine;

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

    private void OnDisable()
    {
        StopLoop();
    }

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

    private void StopLoop()
    {
        _playing = null;
        if (_loop != null && _loop.isPlaying)
            _loop.Stop();
    }

    private bool IsLocalAudioOwner()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening)
            return true;
        var no = GetComponentInParent<NetworkObject>();
        return no == null || no.IsOwner;
    }
}
