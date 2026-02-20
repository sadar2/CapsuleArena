using CapsuleArena.Core.Networking.Models;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime
{
    public sealed class NetworkMatchBootstrapOnline : NetworkBehaviour
    {
        [Header("Player Prefab (optional override)")]
        [Tooltip("Si lo dejas vacío, se usa NetworkManager.NetworkConfig.PlayerPrefab.")]
        [SerializeField] private GameObject playerPrefabOverride;

        [Header("Spawns (1v1)")]
        [SerializeField] private Transform teamA_1v1;
        [SerializeField] private Transform teamB_1v1;

        [Header("Spawns (2v2) - Team A")]
        [SerializeField] private Transform teamA_2v2_0;
        [SerializeField] private Transform teamA_2v2_1;

        [Header("Spawns (2v2) - Team B")]
        [SerializeField] private Transform teamB_2v2_0;
        [SerializeField] private Transform teamB_2v2_1;

        [Header("Arena Config (optional)")]
        [SerializeField] private Gameplay.Match.ArenaConfigurator arenaConfigurator;

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;

            Debug.Log("[NetworkMatchBootstrapOnline] OnNetworkSpawn (SERVER). Spawning players...");
            StartCoroutine(SpawnAfterOneFrame());
        }

        private IEnumerator SpawnAfterOneFrame()
        {
            // Espera 1 frame para asegurar que la escena está lista
            yield return null;

            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                Debug.LogError("[NetworkMatchBootstrapOnline] NetworkManager.Singleton is null.");
                yield break;
            }

            // --- 1) Determinar modo ---
            // Preferimos leerlo del lobby (si está vivo como DontDestroy)
            var mode = OnlineQueueMode.OneVsOne;
            var lobby = OnlineLobbyService2.Instance;
            if (lobby != null && lobby.CurrentRoom != null)
                mode = lobby.CurrentRoom.mode;

            Debug.Log($"[NetworkMatchBootstrapOnline] Mode={mode}");

            // Configurar arena (paredes/goals) si existe
            if (arenaConfigurator != null)
            {
                // Ojo: tu ArenaConfigurator usa MatchMode, aquí usamos OnlineQueueMode.
                // Ajusta según tu enum real; ejemplo típico:
                var matchMode = (mode == OnlineQueueMode.TwoVsTwo)
                    ? Gameplay.Match.MatchMode.TwoVsTwo
                    : Gameplay.Match.MatchMode.OneVsOne;

                arenaConfigurator.Apply(matchMode);
            }

            // --- 2) Resolver prefab ---
            GameObject prefabGO = playerPrefabOverride != null
                ? playerPrefabOverride
                : nm.NetworkConfig.PlayerPrefab;

            if (prefabGO == null)
            {
                Debug.LogError("[NetworkMatchBootstrapOnline] Player prefab is NULL. Assign playerPrefabOverride OR set NetworkManager Default Player Prefab.");
                yield break;
            }

            var prefabNO = prefabGO.GetComponent<NetworkObject>();
            if (prefabNO == null)
            {
                Debug.LogError("[NetworkMatchBootstrapOnline] Player prefab does NOT have NetworkObject component.");
                yield break;
            }

            // --- 3) Spawnear players para cada cliente conectado ---
            // Importante: en Host hay 2 clientIds conectados: 0 (host) y el client remoto (ej 1).
            List<ulong> ids = new List<ulong>(nm.ConnectedClientsIds);
            ids.Sort();

            Debug.Log($"[NetworkMatchBootstrapOnline] ConnectedClientsIds=[{string.Join(",", ids)}]");

            int maxPlayers = (mode == OnlineQueueMode.TwoVsTwo) ? 4 : 2;
            if (ids.Count > maxPlayers)
                Debug.LogWarning($"[NetworkMatchBootstrapOnline] More clients than maxPlayers: {ids.Count}>{maxPlayers}");

            for (int i = 0; i < ids.Count && i < maxPlayers; i++)
            {
                ulong clientId = ids[i];

                // Decide team/slot según orden (simple para empezar)
                // 1v1: i=0 TeamA slot0 ; i=1 TeamB slot0
                // 2v2: i=0 TeamA slot0 ; i=1 TeamA slot1 ; i=2 TeamB slot0 ; i=3 TeamB slot1
                var (spawn, team, slot) = ResolveSpawn(mode, i);

                if (spawn == null)
                {
                    Debug.LogError($"[NetworkMatchBootstrapOnline] Spawn is NULL for index={i}. Revisa referencias en inspector.");
                    continue;
                }

                // Instanciar
                GameObject go = Instantiate(prefabGO, spawn.position, spawn.rotation);
                var no = go.GetComponent<NetworkObject>();

                if (no == null)
                {
                    Debug.LogError("[NetworkMatchBootstrapOnline] Instantiated player has no NetworkObject (should be impossible).");
                    Destroy(go);
                    continue;
                }

                // IMPORTANTE: como tienes CreatePlayerObject=false en approval,
                // debes usar SpawnAsPlayerObject para asignar ownership.
                no.SpawnAsPlayerObject(clientId, true);

                // Si tu prefab trae PlayerTeam, inicialízalo (server-side)
                var playerTeam = go.GetComponentInChildren<Gameplay.Match.PlayerTeam>(true);
                if (playerTeam != null)
                    playerTeam.Initialize(team, slot);

                Debug.Log($"[NetworkMatchBootstrapOnline] Spawned clientId={clientId} -> team={team} slot={slot} spawn={spawn.name}");
            }

            Debug.Log("[NetworkMatchBootstrapOnline] Server ready.");
        }

        private (Transform spawn, Gameplay.Match.Team team, int slot) ResolveSpawn(OnlineQueueMode mode, int i)
        {
            if (mode == OnlineQueueMode.TwoVsTwo)
            {
                // i:0 A0, i:1 A1, i:2 B0, i:3 B1
                switch (i)
                {
                    case 0: return (teamA_2v2_0, Gameplay.Match.Team.TeamA, 0);
                    case 1: return (teamA_2v2_1, Gameplay.Match.Team.TeamA, 1);
                    case 2: return (teamB_2v2_0, Gameplay.Match.Team.TeamB, 0);
                    case 3: return (teamB_2v2_1, Gameplay.Match.Team.TeamB, 1);
                    default: return (teamA_2v2_0, Gameplay.Match.Team.TeamA, 0);
                }
            }

            // OneVsOne
            if (i == 0) return (teamA_1v1, Gameplay.Match.Team.TeamA, 0);
            return (teamB_1v1, Gameplay.Match.Team.TeamB, 0);
        }
    }
}