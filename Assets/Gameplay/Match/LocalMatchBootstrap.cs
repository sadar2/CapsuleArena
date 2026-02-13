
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

