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

        private void Start()
        {
            SpawnPlayers1v1();
        }

        private void SpawnPlayers1v1()
        {
            // Player A
            var playerA = Instantiate(
                playerPrefabA,
                teamASpawn.position,
                teamASpawn.rotation
            );

            ConfigurePlayer(playerA, Team.TeamA, 0);

            // Player B
            var playerB = Instantiate(
                playerPrefabB,
                teamBSpawn.position,
                teamBSpawn.rotation
            );

            ConfigurePlayer(playerB, Team.TeamB, 0);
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
}
