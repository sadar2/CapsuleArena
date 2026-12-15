using System.Collections;
using UnityEngine;
using Gameplay.Match.Arenas;
using Gameplay.Match.Hazards;
using CapsuleArena.Core.GameLoop.Adapters;
using CapsuleArena.Core.Match.Results.Runtime;
using CapsuleArena.Core.Match.Timing;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Bootstrap orquestador de inicio para partidas locales (modo entrenamiento y 1vs1 local con pantalla dividida).
    /// Ejecutado con prioridad alta (<see cref="DefaultExecutionOrder"/> de -100):
    /// 1. Cancela su ejecuciÃ³n si detecta una sesiÃ³n multijugador online activa (<see cref="Unity.Netcode.NetworkManager.IsListening"/>).
    /// 2. Fuerza el modo de partido a 1vs1 (<see cref="MatchRuntime.Mode"/>).
    /// 3. Aplica el tema visual de la arena mediante <see cref="ArenaThemeRuntime.ApplySelectedTheme"/>.
    /// 4. Suprime scripts ajenos de assets de terceros (como puertas interactivas) y selectores residuales.
    /// 5. Ajusta la geometrÃ­a fÃ­sica con <see cref="ArenaConfigurator"/>.
    /// 6. Enlaza el balÃ³n al <see cref="BallRespawnManager"/> y ejecuta su reposicionamiento inicial.
    /// 7. Conecta eventos entre el <see cref="GoalDetector"/> y el <see cref="GameStateManager"/>.
    /// 8. Asegura la generaciÃ³n de jugadores y configuraciÃ³n de pantalla dividida (<see cref="SplitScreenConfigurator"/>).
    /// 9. Genera de forma limpia el GameObject "MatchSystems" con reloj, timer, coordinador de fin de partida y peligros ambientales.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "LocalArenaBootstrap" dentro de la escena local de entrenamiento/partida ("Training2players").
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LocalArenaBootstrap : MonoBehaviour
    {
        [Header("Fallback player prefabs (si el tema no trae LocalMatchBootstrap)")]
        [Tooltip("Prefab del Jugador A (Equipo A) utilizado como respaldo si el tema carece de bootstrap propio.")]
        [SerializeField] private GameObject playerPrefabA;
        [Tooltip("Prefab del Jugador B (Equipo B) utilizado como respaldo si el tema carece de bootstrap propio.")]
        [SerializeField] private GameObject playerPrefabB;

        /// <summary>
        /// Inicializa secuencialmente la configuraciÃ³n del estadio, tema, geometrÃ­a y jugadores locales.
        /// </summary>
        private void Awake()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                Debug.Log("[LocalArenaBootstrap] Skip: sesiÃ³n Netcode activa.");
                enabled = false;
                return;
            }

            MatchRuntime.Mode = MatchMode.OneVsOne;
            ArenaThemeRuntime.ClearCachedRoot();

            GameObject root = ArenaThemeRuntime.ApplySelectedTheme();
            if (root == null)
            {
                Debug.LogError("[LocalArenaBootstrap] No hay tema de arena en la escena.");
                return;
            }

            SuppressMatchModeSelector(root);
            SuppressForeignArenaScripts(root);
            SuppressPrefabMatchSystems(root);
            EnsureLocalPauseSystems();
            ApplyArenaGeometry(root);
            BindBall(root);
            WireMatchGameplay(root);
            EnsureLocalSpawn(root);
        }

        /// <summary>
        /// Muestra el HUD de partido local y arranca la corrutina que instancia los sistemas de tiempo tras el cambio de tema.
        /// </summary>
        private void Start()
        {
            CapsuleArena.UI.HUD.MatchHudController.TryShowForCurrentScene();
            StartCoroutine(EnsureLocalMatchSystemsAfterThemeSwap());
        }

        /// <summary>
        /// Espera a que finalice el frame actual para garantizar que los GameObjects destruidos del tema previo
        /// hayan sido eliminados completamente de la memoria antes de crear la instancia Ãºnica de "MatchSystems".
        /// </summary>
        private static IEnumerator EnsureLocalMatchSystemsAfterThemeSwap()
        {
            // Destroy() del tema anterior ocurre al final del frame; Start() aÃºn lo veÃ­a vivo.
            yield return null;

            var runners = Object.FindObjectsByType<LocalMatchTimerRunner>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] != null)
                    Object.Destroy(runners[i].gameObject);
            }

            yield return null;

            CreateMatchSystems();
        }

        /// <summary>
        /// Instancia el GameObject contenedor "MatchSystems" con todos los componentes requeridos para la partida local:
        /// reloj (<see cref="LocalMatchClock"/>), ejecutor del temporizador (<see cref="LocalMatchTimerRunner"/>),
        /// puente con el estado de juego (<see cref="LocalMatchTimerGameStateAdapter"/>),
        /// coordinador de fin de encuentro (<see cref="MatchEndCoordinator"/>),
        /// gestores de peligros ambientales (<see cref="ArenaHazardDirector"/>, <see cref="ArenaHazardPresentation"/>)
        /// y ciclo de atmÃ³sfera diurna/vespertina (<see cref="MatchAtmosphere"/>).
        /// </summary>
        private static void CreateMatchSystems()
        {
            if (Object.FindFirstObjectByType<LocalMatchTimerRunner>() != null)
            {
                Debug.LogWarning("[LocalArenaBootstrap] MatchSystems duplicado evitado.");
                return;
            }

            var go = new GameObject("MatchSystems");
            var newClock = go.AddComponent<LocalMatchClock>();
            newClock.UseUnscaledTime = true;
            go.AddComponent<LocalMatchTimerRunner>();
            go.AddComponent<LocalMatchTimerGameStateAdapter>();
            go.AddComponent<MatchEndCoordinator>();
            go.AddComponent<LocalMatchReportBridge>();
            go.AddComponent<ArenaHazardDirector>();
            go.AddComponent<ArenaHazardPresentation>();
            go.AddComponent<MatchAtmosphere>();
            EnsureLocalPauseSystems();
            Debug.Log("[LocalArenaBootstrap] MatchSystems creado (timer + fin de partida local + hazards).");
        }

        /// <summary>
        /// Garantiza que existan instancias activas de <see cref="CapsuleArena.Core.GameLoop.Pause.LocalPauseController"/>,
        /// <see cref="CapsuleArena.Core.Input.Session.SessionPauseInputHandler"/> y <see cref="ExitToMenuHandler"/>
        /// independientes del prefab del tema de arena (cuyo MatchSystems embebido se desactiva y destruye),
        /// y revincula el <see cref="CapsuleArena.UI.Menus.Pause.PauseMenuPresenter"/> de la escena para que la tecla Escape
        /// y el botón Start del mando desplieguen el menú de pausa correctamente.
        /// </summary>
        private static void EnsureLocalPauseSystems()
        {
            var pause = Object.FindFirstObjectByType<CapsuleArena.Core.GameLoop.Pause.LocalPauseController>();
            var pauseInput = Object.FindFirstObjectByType<CapsuleArena.Core.Input.Session.SessionPauseInputHandler>();
            var exit = Object.FindFirstObjectByType<ExitToMenuHandler>();

            GameObject pauseRoot = null;
            if (pause != null)
                pauseRoot = pause.gameObject;
            else if (pauseInput != null)
                pauseRoot = pauseInput.gameObject;
            else if (exit != null)
                pauseRoot = exit.gameObject;

            if (pauseRoot == null)
                pauseRoot = new GameObject("LocalPauseSystems");

            if (pause == null)
                pause = pauseRoot.AddComponent<CapsuleArena.Core.GameLoop.Pause.LocalPauseController>();

            if (pauseInput == null)
                pauseInput = pauseRoot.AddComponent<CapsuleArena.Core.Input.Session.SessionPauseInputHandler>();

            if (exit == null)
                exit = pauseRoot.AddComponent<ExitToMenuHandler>();

            var presenter = Object.FindFirstObjectByType<CapsuleArena.UI.Menus.Pause.PauseMenuPresenter>(FindObjectsInactive.Include);
            if (presenter != null)
            {
                presenter.BindControllers(pause, exit);
            }
        }

        /// <summary>
        /// Conecta las referencias entre el <see cref="GameStateManager"/>, el <see cref="GoalDetector"/>
        /// y el <see cref="PlayerRespawnManager"/> dentro de la jerarquÃ­a de la arena.
        /// </summary>
        private static void WireMatchGameplay(GameObject root)
        {
            var gsm = root.GetComponent<GameStateManager>()
                ?? root.GetComponentInChildren<GameStateManager>(true);
            var detector = root.GetComponent<GoalDetector>()
                ?? root.GetComponentInChildren<GoalDetector>(true);
            var respawn = root.GetComponentInChildren<PlayerRespawnManager>(true);

            if (gsm != null)
            {
                gsm.ResolveReferences();
                gsm.ForceSubscribeGoals(detector);
            }

            if (detector != null)
                detector.ResetLock();

            if (respawn != null)
                respawn.RefreshPlayers();
        }

        /// <summary>
        /// Desactiva scripts ajenos procedentes de paquetes de assets 3D (por ejemplo interactores de puertas)
        /// que interfieren con la fÃ­sica de la pelota o los jugadores.
        /// </summary>
        private static void SuppressForeignArenaScripts(GameObject root)
        {
            var doors = root.GetComponentsInChildren<Door>(true);
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] != null)
                    doors[i].enabled = false;
            }
        }

        /// <summary>
        /// Desactiva sistemas de match embebidos en los prefabs originales de los temas para evitar timers duplicados.
        /// </summary>
        private static void SuppressPrefabMatchSystems(GameObject root)
        {
            // Los temas Ruis/Japanese traen MatchSystems embebido. Destroy() es deferred
            // y su Start() corrÃ­a antes de que la coroutine lo eliminara â†’ timer duplicado.
            var runners = root.GetComponentsInChildren<LocalMatchTimerRunner>(true);
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] != null)
                    runners[i].gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Desactiva selectores de modo manuales incrustados en los temas para no sobreescribir la configuraciÃ³n local.
        /// </summary>
        private static void SuppressMatchModeSelector(GameObject root)
        {
            var selectors = root.GetComponentsInChildren<MatchModeSelector>(true);
            for (int i = 0; i < selectors.Length; i++)
            {
                if (selectors[i] != null)
                    selectors[i].enabled = false;
            }
        }

        /// <summary>
        /// Ordena al componente <see cref="ArenaConfigurator"/> que aplique la escala y muros de 1vs1.
        /// </summary>
        private static void ApplyArenaGeometry(GameObject root)
        {
            var cfg = root.GetComponent<ArenaConfigurator>();
            if (cfg == null)
                cfg = root.GetComponentInChildren<ArenaConfigurator>(true);
            if (cfg != null)
                cfg.Apply(MatchMode.OneVsOne);
        }

        /// <summary>
        /// Localiza el Rigidbody del balÃ³n en escena y lo vincula al <see cref="BallRespawnManager"/>
        /// del tema activo, forzando el saque inicial.
        /// </summary>
        private static void BindBall(GameObject root)
        {
            Rigidbody ballRb = null;
            var ballGo = GameObject.Find("Ball");
            if (ballGo != null)
                ballRb = ballGo.GetComponentInChildren<Rigidbody>();

            var ballRespawn = root.GetComponentInChildren<BallRespawnManager>(true);
            if (ballRespawn != null && ballRb != null)
            {
                ballRespawn.BindBall(ballRb);
                ballRespawn.CacheSpawnsForMode(MatchMode.OneVsOne);
                ballRespawn.TryInitialSpawnLocal();
            }
        }

        /// <summary>
        /// Asegura la instanciaciÃ³n de los dos jugadores locales mediante <see cref="LocalMatchBootstrap"/>
        /// o el mecanismo de fallback si el prefab del tema no lo incluye.
        /// </summary>
        private void EnsureLocalSpawn(GameObject root)
        {
            var split = root.GetComponentInChildren<SplitScreenConfigurator>(true);
            var boot = root.GetComponentInChildren<LocalMatchBootstrap>(true);

            if (boot == null)
                boot = TryCreateRuntimeBootstrap(root, split);

            if (boot != null)
            {
                if (split != null)
                    split.enabled = true;

                boot.enabled = true;
                boot.SpawnForLocalMatch();
                WireMatchGameplay(root);
                return;
            }

            Debug.LogWarning(
                "[LocalArenaBootstrap] El tema no trae LocalMatchBootstrap. Usando spawn fallback.");
            SpawnFallback(root, split);
        }

        /// <summary>
        /// Crea e inyecta dinÃ¡micamente el componente <see cref="LocalMatchBootstrap"/> en tiempo de ejecuciÃ³n
        /// si el prefab instanciado no lo incorporaba de serie.
        /// </summary>
        private LocalMatchBootstrap TryCreateRuntimeBootstrap(GameObject root, SplitScreenConfigurator split)
        {
            if (playerPrefabA == null || playerPrefabB == null)
                return null;

            Transform spawnA = Find1v1TeamSpawn(root.transform, "TeamA_Spawn");
            Transform spawnB = Find1v1TeamSpawn(root.transform, "TeamB_Spawn");
            if (spawnA == null || spawnB == null)
            {
                Debug.LogError("[LocalArenaBootstrap] Spawns 1v1 no encontrados para bootstrap runtime.");
                return null;
            }

            if (split == null)
                split = root.gameObject.AddComponent<SplitScreenConfigurator>();

            var boot = root.gameObject.AddComponent<LocalMatchBootstrap>();
            boot.ConfigureForLocalSpawn(playerPrefabA, playerPrefabB, spawnA, spawnB, split);
            Debug.Log("[LocalArenaBootstrap] LocalMatchBootstrap creado en runtime para este tema.");
            return boot;
        }

        /// <summary>
        /// Busca los transforms correspondientes a los puntos de spawn 1v1 del equipo indicado.
        /// </summary>
        private static Transform Find1v1TeamSpawn(Transform root, string teamSpawnName)
        {
            return ArenaThemeRuntime.FindSpawn(root, $"Spawns/PlayerSpawns_1v1/{teamSpawnName}")
                ?? ArenaThemeRuntime.FindSpawn(root, $"PlayerSpawns_1v1/{teamSpawnName}");
        }

        /// <summary>
        /// MÃ©todo de rescate para generar manualmente a los dos jugadores y asignar la pantalla dividida
        /// cuando no se puede crear un componente <see cref="LocalMatchBootstrap"/>.
        /// </summary>
        private void SpawnFallback(GameObject root, SplitScreenConfigurator split)
        {
            if (playerPrefabA == null || playerPrefabB == null)
            {
                Debug.LogError("[LocalArenaBootstrap] Faltan playerPrefabA/B para fallback.");
                return;
            }

            Transform spawnA =
                ArenaThemeRuntime.FindSpawn(root.transform, "Spawns/PlayerSpawns_1v1/TeamA_Spawn")
                ?? ArenaThemeRuntime.FindSpawn(root.transform, "PlayerSpawns_1v1/TeamA_Spawn");
            Transform spawnB =
                ArenaThemeRuntime.FindSpawn(root.transform, "Spawns/PlayerSpawns_1v1/TeamB_Spawn")
                ?? ArenaThemeRuntime.FindSpawn(root.transform, "PlayerSpawns_1v1/TeamB_Spawn");

            spawnA = PlayerRespawnManager.Resolve1v1SpawnPoint(spawnA);
            spawnB = PlayerRespawnManager.Resolve1v1SpawnPoint(spawnB);

            if (spawnA == null || spawnB == null)
            {
                Debug.LogError("[LocalArenaBootstrap] No se encontraron spawns 1v1 en el tema.");
                return;
            }

            if (split == null)
                split = root.AddComponent<SplitScreenConfigurator>();
            split.enabled = true;

            LocalMatchBootstrap.SpawnPair(
                playerPrefabA,
                playerPrefabB,
                spawnA,
                spawnB,
                split);

            var respawn = root.GetComponentInChildren<PlayerRespawnManager>(true);
            if (respawn != null)
            {
                respawn.RegisterLocal1v1Spawns(spawnA, spawnB);
                respawn.RefreshPlayers();
            }

            WireMatchGameplay(root);
        }
    }
}