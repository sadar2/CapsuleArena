/*using UnityEngine;

namespace Gameplay.Match
{
    public class LocalMatchBootstrap : MonoBehaviour
    {
        [Header("Player Prefabs")]
        [SerializeField] private GameObject playerPrefabA;
        [SerializeField] private GameObject playerPrefabB;

        [Header("Player Spawns 1v1")]
        [SerializeField] private Transform teamASpawn;
        [SerializeField] private Transform teamBSpawn;

        [Header("Split Screen")]
        [SerializeField] private SplitScreenConfigurator splitScreen;

        private void Start()
        {
            SpawnPlayers1v1();
        }

        private void SpawnPlayers1v1()
        {
            var cfg = (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                ? MatchConfigStore.Current
                : new MatchConfig
                {
                    sessionType = SessionType.Local,
                    localMode = LocalMode.OneVsOne,
                    matchDurationMinutes = 2,
                    player1Input = PlayerInputType.KeyboardMouse,
                    player2Input = PlayerInputType.Gamepad
                };

            ResolveOwners(cfg, out var ownerA, out var ownerB);

            // Player A (instanciar inactivo)
            var playerA = Instantiate(playerPrefabA, teamASpawn.position, teamASpawn.rotation);
            playerA.SetActive(false);
            ConfigurePlayer(playerA, Team.TeamA, 0);
            ApplyInputOwner(playerA, ownerA);
            playerA.SetActive(true);

            // Player B (instanciar inactivo)
            var playerB = Instantiate(playerPrefabB, teamBSpawn.position, teamBSpawn.rotation);
            playerB.SetActive(false);
            ConfigurePlayer(playerB, Team.TeamB, 1);
            ApplyInputOwner(playerB, ownerB);
            playerB.SetActive(true);

            var camA = playerA.GetComponentInChildren<Camera>(true);
            var camB = playerB.GetComponentInChildren<Camera>(true);

            splitScreen.SetCameras(camA, camB);
            splitScreen.Apply();

            Debug.Log($"[LocalMatchBootstrap] A={ownerA} B={ownerB} | Duration={cfg.matchDurationMinutes} min");
        }

        private void ResolveOwners(MatchConfig cfg,
            out PlayerInputBinder.InputOwner ownerA,
            out PlayerInputBinder.InputOwner ownerB)
        {
            ownerA = cfg.player1Input switch
            {
                PlayerInputType.KeyboardMouse => PlayerInputBinder.InputOwner.KeyboardMouse,
                PlayerInputType.Gamepad => PlayerInputBinder.InputOwner.Gamepad1,
                _ => PlayerInputBinder.InputOwner.KeyboardMouse
            };

            // Si P1 usa Gamepad y P2 usa Gamepad -> P2 debe ser Gamepad2
            ownerB = cfg.player2Input switch
            {
                PlayerInputType.KeyboardMouse => PlayerInputBinder.InputOwner.KeyboardMouse,
                PlayerInputType.Gamepad => (cfg.player1Input == PlayerInputType.Gamepad)
                    ? PlayerInputBinder.InputOwner.Gamepad2
                    : PlayerInputBinder.InputOwner.Gamepad1,
                _ => PlayerInputBinder.InputOwner.Gamepad1
            };
        }

        private void ApplyInputOwner(GameObject player, PlayerInputBinder.InputOwner owner)
        {
            var binder = player.GetComponent<PlayerInputBinder>();
            if (binder == null)
            {
                Debug.LogError("[LocalMatchBootstrap] PlayerInputBinder no encontrado en el prefab (debe estar donde está PlayerInput).", player);
                return;
            }

            binder.SetOwner(owner, rebindNow: true);
        }

        private void ConfigurePlayer(GameObject player, Team team, int slot)
        {
            var playerTeam = player.GetComponent<PlayerTeam>();
            if (playerTeam != null)
                playerTeam.Initialize(team, slot);
            else
                Debug.LogError("[LocalMatchBootstrap] PlayerTeam no encontrado", player);
        }
    }
}*/
using UnityEngine;

namespace Gameplay.Match
{
    public class LocalMatchBootstrap : MonoBehaviour
    {
        [Header("Player Prefabs")]
        [SerializeField] private GameObject playerPrefabA;
        [SerializeField] private GameObject playerPrefabB;

        [Header("Player Spawns 1v1")]
        [SerializeField] private Transform teamASpawn;
        [SerializeField] private Transform teamBSpawn;

        [Header("Split Screen")]
        [SerializeField] private SplitScreenConfigurator splitScreen;

        private void Start()
        {
            SpawnPlayers1v1();
        }

        private void SpawnPlayers1v1()
        {
            // Player A
            var playerA = Instantiate(playerPrefabA, teamASpawn.position, teamASpawn.rotation);
            ConfigurePlayer(playerA, Team.TeamA, 0);

            // Player B
            var playerB = Instantiate(playerPrefabB, teamBSpawn.position, teamBSpawn.rotation);
            ConfigurePlayer(playerB, Team.TeamB, 1);

            // Input binding (busca en hijos: PlayerBody)
            var binderA = playerA.GetComponentInChildren<PlayerInputBinder>(true);
            var binderB = playerB.GetComponentInChildren<PlayerInputBinder>(true);

            if (binderA == null) Debug.LogError("[LocalMatchBootstrap] PlayerInputBinder no encontrado en Player A (debe estar donde está PlayerInput).", playerA);
            if (binderB == null) Debug.LogError("[LocalMatchBootstrap] PlayerInputBinder no encontrado en Player B (debe estar donde está PlayerInput).", playerB);

            // Si ya tienes MatchConfigStore, aquí luego meteremos la asignación por config.
            // De momento deja el default del prefab o asigna fijo:
            // binderA?.SetOwner(PlayerInputBinder.InputOwner.KeyboardMouse, true);
            // binderB?.SetOwner(PlayerInputBinder.InputOwner.Gamepad1, true);

            var camA = playerA.GetComponentInChildren<Camera>(true);
            var camB = playerB.GetComponentInChildren<Camera>(true);

            splitScreen.SetCameras(camA, camB);
            splitScreen.Apply();
        }

        private void ConfigurePlayer(GameObject player, Team team, int slot)
        {
            var playerTeam = player.GetComponentInChildren<PlayerTeam>(true);
            if (playerTeam != null)
                playerTeam.Initialize(team, slot);
            else
                Debug.LogError("[LocalMatchBootstrap] PlayerTeam no encontrado", player);
        }
    }
}

