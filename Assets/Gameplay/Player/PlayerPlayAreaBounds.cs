using Gameplay.Match;
using Gameplay.Match.Arenas;
using UnityEngine;

/// <summary>
/// PROPÃ“SITO:
/// Vigilancia perimÃ©trica y detecciÃ³n de caÃ­das al vacÃ­o para la cÃ¡psula del jugador.
/// EvalÃºa periÃ³dicamente si el personaje se encuentra fuera del rectÃ¡ngulo jugable delimitado
/// por la arena actual (<see cref="ArenaConfigurator.TryGetPlayRect"/>) o si su coordenada Y
/// ha descendido por debajo del umbral de muerte/caÃ­da (<see cref="fallY"/>). En caso de infracciÃ³n,
/// delega la recolocaciÃ³n segura en <see cref="PlayerRespawnManager"/>.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Componente obligatorio en los prefabs de jugador jugables (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>)
/// o en el objeto raÃ­z de la cÃ¡psula instanciada en partidos locales y online.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="PlayerTeam"/>: Componente en el mismo GameObject o en el padre que identifica al equipo.
/// - <see cref="ArenaConfigurator"/>: Localizado dinÃ¡micamente vÃ­a <see cref="ArenaThemeRuntime.ActiveThemeRoot"/>
///   o bÃºsqueda en escena para consultar los lÃ­mites XZ de la arena activa.
/// - <see cref="GameStateManager"/>: Inhabilita comprobaciones si el partido estÃ¡ en pausa.
/// - <see cref="PlayerRespawnManager"/>: Gestor de reposicionamiento en puntos de spawn autoritativos.
/// - <see cref="Unity.Netcode.NetworkObject"/>: En partidas multijugador, la comprobaciÃ³n se filtra para
///   ejecutarse exclusivamente en el cliente propietario (<c>IsOwner</c>).
/// </summary>
public sealed class PlayerPlayAreaBounds : MonoBehaviour
{
    [Tooltip("Cota Y mÃ­nima absoluta; si la posiciÃ³n del jugador desciende de este valor, se considera caÃ­do.")]
    [SerializeField] private float fallY = -4f;

    [Tooltip("Tiempo de gracia inicial en segundos tras el spawn antes de comenzar a evaluar los lÃ­mites.")]
    [SerializeField] private float spawnGrace = 1.4f;

    [Tooltip("Tiempo de espera mÃ­nimo entre comprobaciones consecutivas tras disparar un respawn.")]
    [SerializeField] private float reenterCooldown = 1.2f;

    private PlayerTeam _team;
    private PlayerRespawnManager _respawn;
    private ArenaConfigurator _arena;
    private GameStateManager _gsm;
    private float _nextCheck;

    /// <summary>
    /// Inicializa la referencia al equipo del jugador e instaura la ventana de gracia temporal inicial.
    /// </summary>
    private void Awake()
    {
        _team = GetComponent<PlayerTeam>() ?? GetComponentInParent<PlayerTeam>();
        _nextCheck = Time.time + spawnGrace;
    }

    /// <summary>
    /// ComprobaciÃ³n periÃ³dica de lÃ­mites perimÃ©tricos y de altura.
    /// 
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// 1. Comprueba temporizador de enfriamiento (<see cref="_nextCheck"/>).
    /// 2. Filtra propiedad en red: en entorno multijugador (<see cref="Unity.Netcode.NetworkManager.IsListening"/>),
    ///    Ãºnicamente el cliente dueÃ±o (<see cref="Unity.Netcode.NetworkObject.IsOwner"/>) procesa y solicita su respawn.
    /// 3. Consulta <see cref="GameStateManager.IsPaused"/> para suspender detecciÃ³n durante pausas de UI/partido.
    /// 4. Resuelve la arena activa mediante <see cref="ArenaThemeRuntime.ActiveThemeRoot"/> y obtiene los lÃ­mites
    ///    XZ mediante <see cref="ArenaConfigurator.TryGetPlayRect"/>.
    /// 5. Si la posiciÃ³n X/Z rebasa los lÃ­mites o Y es inferior a <see cref="fallY"/>, invoca
    ///    <see cref="PlayerRespawnManager.RespawnPlayer"/> para reubicar al jugador en su spawn asignado.
    /// </summary>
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
        const float boundaryMargin = 3.5f;
        bool outXz = p.x < (minX - boundaryMargin) || p.x > (maxX + boundaryMargin) || p.z < (minZ - boundaryMargin) || p.z > (maxZ + boundaryMargin);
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