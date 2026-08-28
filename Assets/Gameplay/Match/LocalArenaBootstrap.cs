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
    /// Boot local de Training2players: aplica tema del catálogo, fuerza 1v1
    /// y activa spawn/split-screen (los prefabs de tema los traen desactivados para online).
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class LocalArenaBootstrap : MonoBehaviour
    {
        [Header("Fallback player prefabs (si el tema no trae LocalMatchBootstrap)")]
        [SerializeField] private GameObject playerPrefabA;
        [SerializeField] private GameObject playerPrefabB;

        private void Awake()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                Debug.Log("[LocalArenaBootstrap] Skip: sesión Netcode activa.");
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
            ApplyArenaGeometry(root);
            BindBall(root);
            WireMatchGameplay(root);
            EnsureLocalSpawn(root);
        }

        private void Start()
        {
            CapsuleArena.UI.HUD.MatchHudController.TryShowForCurrentScene();
            StartCoroutine(EnsureLocalMatchSystemsAfterThemeSwap());
        }

        private static IEnumerator EnsureLocalMatchSystemsAfterThemeSwap()
        {
            // Destroy() del tema Ruis ocurre al final del frame; Start() aún lo veía vivo.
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
            Debug.Log("[LocalArenaBootstrap] MatchSystems creado (timer + fin de partida local + hazards).");
        }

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

        private static void SuppressForeignArenaScripts(GameObject root)
        {
            var doors = root.GetComponentsInChildren<Door>(true);
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i] != null)
                    doors[i].enabled = false;
            }
        }

        private static void SuppressPrefabMatchSystems(GameObject root)
        {
            // Los temas Ruis/Japanese traen MatchSystems embebido. Destroy() es deferred
            // y su Start() corría antes de que la coroutine lo eliminara → timer duplicado.
            var runners = root.GetComponentsInChildren<LocalMatchTimerRunner>(true);
            for (int i = 0; i < runners.Length; i++)
            {
                if (runners[i] != null)
                    runners[i].gameObject.SetActive(false);
            }
        }

        private static void SuppressMatchModeSelector(GameObject root)
        {
            var selectors = root.GetComponentsInChildren<MatchModeSelector>(true);
            for (int i = 0; i < selectors.Length; i++)
            {
                if (selectors[i] != null)
                    selectors[i].enabled = false;
            }
        }

        private static void ApplyArenaGeometry(GameObject root)
        {
            var cfg = root.GetComponent<ArenaConfigurator>();
            if (cfg == null)
                cfg = root.GetComponentInChildren<ArenaConfigurator>(true);
            if (cfg != null)
                cfg.Apply(MatchMode.OneVsOne);
        }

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

        private static Transform Find1v1TeamSpawn(Transform root, string teamSpawnName)
        {
            return ArenaThemeRuntime.FindSpawn(root, $"Spawns/PlayerSpawns_1v1/{teamSpawnName}")
                ?? ArenaThemeRuntime.FindSpawn(root, $"PlayerSpawns_1v1/{teamSpawnName}");
        }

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
