using Gameplay.Match;
using Gameplay.Match.Arenas;
using UnityEngine;

public sealed class PlayerPlayAreaBounds : MonoBehaviour
{
    [SerializeField] private float fallY = -4f;
    [SerializeField] private float spawnGrace = 1.4f;
    [SerializeField] private float reenterCooldown = 1.2f;

    private PlayerTeam _team;
    private PlayerRespawnManager _respawn;
    private ArenaConfigurator _arena;
    private GameStateManager _gsm;
    private float _nextCheck;

    private void Awake()
    {
        _team = GetComponent<PlayerTeam>() ?? GetComponentInParent<PlayerTeam>();
        _nextCheck = Time.time + spawnGrace;
    }

    private void Update()
    {
        if (Time.time < _nextCheck)
            return;
        if (_team == null)
        {
            _team = GetComponent<PlayerTeam>() ?? GetComponentInParent<PlayerTeam>();
            if (_team == null)
                return;
        }

        var nm = Unity.Netcode.NetworkManager.Singleton;
        if (nm != null && nm.IsListening)
        {
            var no = GetComponentInParent<Unity.Netcode.NetworkObject>();
            if (no != null && !no.IsOwner)
                return;
        }

        if (_gsm == null)
            _gsm = FindFirstObjectByType<GameStateManager>();
        if (_gsm != null && _gsm.IsPaused)
            return;

        if (_arena == null)
        {
            if (ArenaThemeRuntime.ActiveThemeRoot != null)
                _arena = ArenaThemeRuntime.ActiveThemeRoot.GetComponent<ArenaConfigurator>();
            if (_arena == null)
                _arena = FindFirstObjectByType<ArenaConfigurator>();
        }

        if (_arena == null || !_arena.TryGetPlayRect(out float minX, out float maxX, out float minZ, out float maxZ))
            return;

        Vector3 p = transform.position;
        bool outXz = p.x < minX || p.x > maxX || p.z < minZ || p.z > maxZ;
        bool fell = p.y < fallY;
        if (!outXz && !fell)
            return;

        if (_respawn == null)
            _respawn = FindFirstObjectByType<PlayerRespawnManager>();
        if (_respawn == null)
            return;

        _respawn.RespawnPlayer(_team);
        _nextCheck = Time.time + reenterCooldown;
    }
}
