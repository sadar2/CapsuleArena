using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Match
{
    public class PlayerRespawnManager : MonoBehaviour
    {
        [Header("Spawn Roots")]
        [SerializeField] private Transform playerSpawns1v1Root;
        [SerializeField] private Transform playerSpawns2v2Root;

        [Header("Auto-discovery")]
        [SerializeField] private bool autoFindPlayers = true;
        [SerializeField] private bool refreshPlayersOnRespawn = false;

        [Header("Debug")]
        [SerializeField] private bool debugLogs = false;

        [Header("Debug (Inspector)")]
        [SerializeField] private List<PlayerTeam> teamAPlayers = new();
        [SerializeField] private List<PlayerTeam> teamBPlayers = new();

        [Header("Physics Reset")]
        [SerializeField] private bool resetRigidbodyVelocities = true;

        private void Start()
        {
            if (autoFindPlayers)
                RefreshPlayers();
        }

        [ContextMenu("Refresh Players Now")]
        public void RefreshPlayers()
        {
            teamAPlayers.Clear();
            teamBPlayers.Clear();

            var found = FindObjectsOfType<PlayerTeam>(true);
            foreach (var pt in found)
            {
                if (pt == null || !pt.gameObject.activeInHierarchy) continue;

                if (pt.Team == Team.TeamA) teamAPlayers.Add(pt);
                else teamBPlayers.Add(pt);
            }

            if (debugLogs)
                Debug.Log($"[PlayerRespawnManager] Detectados -> TeamA: {teamAPlayers.Count} | TeamB: {teamBPlayers.Count}", this);
        }

        public void RespawnAllPlayers(MatchMode mode)
        {
            if (refreshPlayersOnRespawn && autoFindPlayers)
                RefreshPlayers();

            Transform root = (mode == MatchMode.TwoVsTwo) ? playerSpawns2v2Root : playerSpawns1v1Root;
            if (root == null)
            {
                Debug.LogError($"[PlayerRespawnManager] Root spawns NULL para modo {mode}.", this);
                return;
            }

            if (debugLogs)
                Debug.Log($"[PlayerRespawnManager] RespawnAllPlayers mode={mode} root={root.name}", this);

            RespawnTeam(teamAPlayers, root, mode);
            RespawnTeam(teamBPlayers, root, mode);
        }

        private void RespawnTeam(List<PlayerTeam> teamList, Transform root, MatchMode mode)
        {
            foreach (var pt in teamList)
            {
                if (pt == null) continue;

                Transform spawn = FindSpawn(root, pt.Team, pt.SlotIndex, mode);
                if (spawn == null) continue;

                TeleportPlayer(pt, spawn);
            }
        }

        private Transform FindSpawn(Transform root, Team team, int slotIndex, MatchMode mode)
        {
            if (mode == MatchMode.OneVsOne)
            {
                string name = $"{team}_Spawn";
                Transform t = root.Find(name);

                if (t == null)
                {
                    if (debugLogs)
                        Debug.LogError($"[PlayerRespawnManager] NO spawn 1v1 '{root.name}/{name}'", root);
                }
                else if (debugLogs)
                {
                    Debug.Log($"[PlayerRespawnManager] Spawn 1v1 -> {root.name}/{name}", t);
                }

                return t;
            }
            else
            {
                string path = $"{team}_Spawn/{team}_Spawn_{slotIndex}";
                Transform t = root.Find(path);

                if (t == null)
                {
                    if (debugLogs)
                        Debug.LogError($"[PlayerRespawnManager] NO spawn 2v2 '{root.name}/{path}'", root);
                }
                else if (debugLogs)
                {
                    Debug.Log($"[PlayerRespawnManager] Spawn 2v2 -> {root.name}/{path}", t);
                }

                return t;
            }
        }

        private void TeleportPlayer(PlayerTeam playerTeam, Transform spawn)
        {
            Rigidbody rb = null;

            var body = playerTeam.transform.Find("PlayerBody");
            if (body != null)
                rb = body.GetComponent<Rigidbody>();

            if (rb == null)
                rb = playerTeam.GetComponentInChildren<Rigidbody>();

            if (rb == null)
            {
                if (debugLogs)
                    Debug.LogError("[PlayerRespawnManager] No se encontró Rigidbody para teletransportar.", playerTeam);

                playerTeam.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                return;
            }

            if (resetRigidbodyVelocities)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.position = spawn.position;
            rb.rotation = spawn.rotation;

            if (debugLogs)
                Debug.Log($"[PlayerRespawnManager] Teleport OK -> {playerTeam.name} a {spawn.name}", playerTeam);
        }
    }
}
