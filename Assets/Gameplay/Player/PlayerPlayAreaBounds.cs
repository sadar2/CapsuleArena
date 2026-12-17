using Gameplay.Match;
using UnityEngine;

/// <summary>
/// PROPÓSITO:
/// Vigilancia perimétrica y detección de caídas al vacío para la cápsula del jugador.
/// Evalúa periódicamente si el personaje se encuentra fuera del rectángulo jugable delimitado
/// por la arena actual (<see cref="ArenaConfigurator.TryGetPlayRect"/>) o si su coordenada Y
/// ha descendido por debajo del umbral de muerte/caída (<see cref="fallY"/>). En caso de infracción,
/// delega la recolocación segura en <see cref="PlayerRespawnManager"/>.
///
/// DÓNDE SE COLOCA (UNITY):
/// Componente obligatorio en los prefabs de jugador jugables (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>)
/// o en el objeto raíz de la cápsula instanciada en partidos locales y online.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="PlayerTeam"/>: Componente en el mismo GameObject o en el padre que identifica al equipo.
/// - <see cref="ArenaConfigurator"/>: Localizado dinámicamente vía <see cref="ArenaThemeRuntime.ActiveThemeRoot"/>
///   o búsqueda en escena para consultar los límites XZ de la arena activa.
/// - <see cref="GameStateManager"/>: Inhabilita comprobaciones si el partido está en pausa.
/// - <see cref="PlayerRespawnManager"/>: Gestor de reposicionamiento en puntos de spawn autoritativos.
/// - <see cref="Unity.Netcode.NetworkObject"/>: En partidas multijugador, la comprobación se filtra para
///   ejecutarse exclusivamente en el cliente propietario (<c>IsOwner</c>).
/// </summary>
public sealed class PlayerPlayAreaBounds : MonoBehaviour
{
    [Tooltip("Cota Y mínima absoluta; si la posición del jugador desciende de este valor, se considera caído.")]
    [SerializeField] private float fallY = -4f;

    [Tooltip("Tiempo de gracia inicial en segundos tras el spawn antes de comenzar a evaluar los límites.")]
    [SerializeField] private float spawnGrace = 1.4f;

    [Tooltip("Tiempo de espera mínimo entre comprobaciones consecutivas tras disparar un respawn.")]
    [SerializeField] private float reenterCooldown = 1.2f;

    private PlayerTeam _team;
    private PlayerRespawnManager _respawn;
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
    /// Comprobación periódica de límites perimétricos y de altura.
    /// 
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// 1. Comprueba temporizador de enfriamiento (<see cref="_nextCheck"/>).
    /// 2. Filtra propiedad en red: en entorno multijugador (<see cref="Unity.Netcode.NetworkManager.IsListening"/>),
    ///    únicamente el cliente dueño (<see cref="Unity.Netcode.NetworkObject.IsOwner"/>) procesa y solicita su respawn.
    /// 3. Consulta <see cref="GameStateManager.IsPaused"/> para suspender detección durante pausas de UI/partido.
    /// 4. Resuelve la arena activa mediante <see cref="ArenaThemeRuntime.ActiveThemeRoot"/> y obtiene los límites
    ///    XZ mediante <see cref="ArenaConfigurator.TryGetPlayRect"/>.
    /// 5. Si la posición X/Z rebasa los límites o Y es inferior a <see cref="fallY"/>, invoca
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

        if (_respawn == null || !_respawn.isActiveAndEnabled)
            _respawn = PlayerRespawnManager.ResolveActive();
        if (_respawn == null)
            return;

        Vector3 p = transform.position;
        if (PlayerRespawnManager.IsFinitePosition(p))
        {
            if (!_respawn.TryGetPlayBounds(out float minX, out float maxX, out float minZ, out float maxZ))
                return;

            const float boundaryMargin = 1.0f;
            if (!_respawn.IsOutOfBounds(p, minX, maxX, minZ, maxZ, boundaryMargin, fallY))
                return;
        }

        _respawn.RespawnPlayer(_team);
        _nextCheck = Time.time + reenterCooldown;
    }
}