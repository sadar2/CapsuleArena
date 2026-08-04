using System.Collections.Generic;
using Unity.Netcode;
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
        [SerializeField] private bool refreshPlayersOnRespawn = true;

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

            var found = Object.FindObjectsByType<PlayerTeam>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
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
            // Siempre re-descubrir: en online los players spawnean tarde y el team
            // puede llegar por NetworkVariable un frame despues.
            if (autoFindPlayers)
                RefreshPlayers();

            Transform root = (mode == MatchMode.TwoVsTwo) ? playerSpawns2v2Root : playerSpawns1v1Root;
            if (root == null)
            {
                Debug.LogError($"[PlayerRespawnManager] Root spawns NULL para modo {mode}.", this);
                return;
            }

            if (debugLogs)
                Debug.Log($"[PlayerRespawnManager] RespawnAllPlayers mode={mode} root={root.name} A={teamAPlayers.Count} B={teamBPlayers.Count}", this);

            RespawnTeam(teamAPlayers, root, mode);
            RespawnTeam(teamBPlayers, root, mode);
        }

        private void RespawnTeam(List<PlayerTeam> teamList, Transform root, MatchMode mode)
        {
            foreach (var pt in teamList)
            {
                if (pt == null) continue;

                // Online: cada peer solo teletransporta SU jugador (owner).
                // Los remotos llegan por sync de pose; teletransportarlos localmente
                // pelea con el NetworkPlayerInputGate y rompe la camara.
                if (IsOnlineSession())
                {
                    var no = pt.GetComponentInParent<NetworkObject>();
                    if (no != null && !no.IsOwner)
                        continue;
                }

                Transform spawn = FindSpawn(root, pt.Team, pt.SlotIndex, mode);
                if (spawn == null) continue;

                TeleportPlayer(pt, spawn);
            }
        }

        private static bool IsOnlineSession()
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening;
        }

        private Transform FindSpawn(Transform root, Team team, int slotIndex, MatchMode mode)
        {
            if (mode == MatchMode.OneVsOne)
            {
                // Mismo punto que el bootstrap (TeamX_Spawn/TeamX_Spawn_0), no el padre.
                string path = $"{team}_Spawn/{team}_Spawn_0";
                Transform t = root.Find(path);

                if (t == null)
                {
                    // Fallback por si alguna escena solo tiene el padre
                    t = root.Find($"{team}_Spawn");
                }

                if (t == null)
                {
                    if (debugLogs)
                        Debug.LogError($"[PlayerRespawnManager] NO spawn 1v1 '{root.name}/{path}'", root);
                }
                else if (debugLogs)
                {
                    Debug.Log($"[PlayerRespawnManager] Spawn 1v1 -> {root.name}/{t.name}", t);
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
                    Debug.LogError("[PlayerRespawnManager] No se encontro Rigidbody para teletransportar.", playerTeam);

                playerTeam.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
                NotifyLocalCameraReset(playerTeam, spawn);
                return;
            }

            if (resetRigidbodyVelocities && !rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            if (rb.isKinematic)
            {
                rb.MovePosition(spawn.position);
                rb.MoveRotation(spawn.rotation);
            }
            else
            {
                rb.position = spawn.position;
                rb.rotation = spawn.rotation;
            }

            // Tambien alinear el root NetworkObject (camara cuelga de PlayerBody)
            playerTeam.transform.SetPositionAndRotation(spawn.position, spawn.rotation);

            NotifyLocalCameraReset(playerTeam, spawn);

            // Forzar publish inmediato del pose de red
            var gate = playerTeam.GetComponentInParent<NetworkPlayerInputGate>();
            if (gate != null)
                gate.ForcePublishPose();

            if (debugLogs)
                Debug.Log($"[PlayerRespawnManager] Teleport OK -> {playerTeam.name} team={playerTeam.Team} a {spawn.name}", playerTeam);
        }

        private static void NotifyLocalCameraReset(PlayerTeam playerTeam, Transform spawn)
        {
            var cams = playerTeam.GetComponentsInChildren<CameraController>(true);
            foreach (var cam in cams)
            {
                if (cam != null && cam.isActiveAndEnabled)
                    cam.ResetLookToSpawn(spawn.rotation);
            }

            var modes = playerTeam.GetComponentsInChildren<CameraModeController>(true);
            foreach (var mode in modes)
            {
                if (mode != null && mode.isActiveAndEnabled)
                    mode.SnapToCurrentTarget();
            }
        }
    }
}
