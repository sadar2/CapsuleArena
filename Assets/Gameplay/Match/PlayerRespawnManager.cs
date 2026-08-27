using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using CapsuleArena.Core.Networking.Runtime;

namespace Gameplay.Match
{
    public class PlayerRespawnManager : MonoBehaviour
    {
        [Header("Spawn Roots")]
        [SerializeField] private Transform playerSpawns1v1Root;
        [SerializeField] private Transform playerSpawns2v2Root;

        [Header("Auto-discovery")]
        [SerializeField] private bool autoFindPlayers = true;

        [Header("Debug")]
        [SerializeField] private bool debugLogs = false;

        [Header("Debug (Inspector)")]
        [SerializeField] private List<PlayerTeam> teamAPlayers = new();
        [SerializeField] private List<PlayerTeam> teamBPlayers = new();

        [Header("Physics Reset")]
        [SerializeField] private bool resetRigidbodyVelocities = true;

        private Transform _localSpawnTeamA;
        private Transform _localSpawnTeamB;

        /// <summary>
        /// Spawns exactos del arranque 1v1 (local u online). El kickoff tras gol reutiliza estos.
        /// </summary>
        public void RegisterLocal1v1Spawns(Transform teamA, Transform teamB)
        {
            _localSpawnTeamA = teamA;
            _localSpawnTeamB = teamB;
        }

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
            bool online = IsOnlineSession();
            foreach (var pt in found)
            {
                if (pt == null || !pt.gameObject.activeInHierarchy) continue;

                // Online: ignorar clones del LocalMatchBootstrap (sin NetworkObject).
                if (online)
                {
                    var no = pt.GetComponentInParent<NetworkObject>();
                    if (no == null || !no.IsSpawned)
                        continue;
                }

                if (ResolveTeam(pt) == Team.TeamA) teamAPlayers.Add(pt);
                else teamBPlayers.Add(pt);
            }

            if (debugLogs || teamAPlayers.Count + teamBPlayers.Count == 0)
                Debug.Log(
                    $"[PlayerRespawnManager] Detectados -> TeamA: {teamAPlayers.Count} | TeamB: {teamBPlayers.Count}",
                    this);
        }

        /// <summary>
        /// Punto de spawn 1v1 bajo TeamX_Spawn.
        /// Prefiere el hijo TeamX_Spawn_0 si es un marcador 1v1 (offset sobre todo en Z,
        /// p.ej. (0,0,±5)). Si el hijo parece layout 2v2 (offset lateral en X), usa el padre.
        /// </summary>
        public static Transform Resolve1v1SpawnPoint(Transform teamSpawnRoot)
        {
            if (teamSpawnRoot == null)
                return null;

            var child = teamSpawnRoot.Find(teamSpawnRoot.name + "_0");
            if (child == null)
                return teamSpawnRoot;

            Vector3 lp = child.localPosition;
            if (lp.sqrMagnitude <= 0.0001f)
                return child;

            // Marcador 1v1 típico: centrado en X, separado en Z hacia la portería.
            if (Mathf.Abs(lp.x) < 0.1f && Mathf.Abs(lp.z) > 0.1f)
                return child;

            // Offset lateral (p.ej. ±7.5): layout 2v2 colgado bajo el root 1v1 → padre.
            return teamSpawnRoot;
        }

        /// <summary>
        /// Team B en 1v1 debe mirar hacia el rival. Algunos prefabs ya rotan TeamB_Spawn_0 (Y=180);
        /// en otros el marcador va a Y=0 y hay que girar aquí. Evitar doble giro de 180°.
        /// </summary>
        public static Quaternion ResolveSpawnFacing(Transform spawn, Team team, MatchMode mode)
        {
            if (spawn == null)
                return Quaternion.identity;

            if (mode == MatchMode.OneVsOne && team == Team.TeamB)
            {
                float yaw = spawn.rotation.eulerAngles.y;
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, 180f)) > 45f)
                    return spawn.rotation * Quaternion.Euler(0f, 180f, 0f);
            }

            return spawn.rotation;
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

            if (debugLogs || teamAPlayers.Count + teamBPlayers.Count == 0)
                Debug.Log(
                    $"[PlayerRespawnManager] RespawnAllPlayers mode={mode} root={root.name} A={teamAPlayers.Count} B={teamBPlayers.Count}",
                    this);

            int moved = 0;
            moved += RespawnTeam(teamAPlayers, root, mode);
            moved += RespawnTeam(teamBPlayers, root, mode);

            if (moved > 0)
                Debug.Log($"[PlayerRespawnManager] Kickoff respawn: {moved} jugador(es) teletransportados.", this);
            else
                Debug.LogWarning(
                    $"[PlayerRespawnManager] Kickoff respawn: 0 jugadores (A={teamAPlayers.Count} B={teamBPlayers.Count}).",
                    this);
        }

        /// <summary>
        /// Teleporta a un jugador a su spawn de kickoff (fuera de campo).
        /// </summary>
        public void RespawnPlayer(PlayerTeam pt)
        {
            if (pt == null)
                return;
            if (autoFindPlayers)
                RefreshPlayers();

            MatchMode mode = MatchRuntime.Mode;
            Transform root = (mode == MatchMode.TwoVsTwo) ? playerSpawns2v2Root : playerSpawns1v1Root;
            if (root == null)
                return;

            Team team = ResolveTeam(pt);
            int slot = ResolveSlot(pt);
            Transform spawn = FindSpawn(root, team, slot, mode);
            if (spawn == null)
                return;

            TeleportPlayer(pt, spawn);
        }

        private int RespawnTeam(List<PlayerTeam> teamList, Transform root, MatchMode mode)
        {
            int moved = 0;
            foreach (var pt in teamList)
            {
                if (pt == null) continue;

                if (IsOnlineSession())
                {
                    var no = pt.GetComponentInParent<NetworkObject>();
                    if (no != null && !no.IsOwner)
                        continue;
                }

                Team team = ResolveTeam(pt);
                int slot = ResolveSlot(pt);
                Transform spawn = FindSpawn(root, team, slot, mode);
                if (spawn == null)
                {
                    Debug.LogWarning(
                        $"[PlayerRespawnManager] Sin spawn para '{pt.name}' team={team} slot={slot}.",
                        this);
                    continue;
                }

                TeleportPlayer(pt, spawn);
                moved++;
            }

            return moved;
        }

        private static Team ResolveTeam(PlayerTeam pt)
        {
            if (IsOnlineSession())
            {
                var identity = pt.GetComponentInParent<NetworkPlayerIdentity>();
                if (identity != null && identity.IsSpawned)
                    return (Team)identity.TeamValue.Value;
            }

            return pt.Team;
        }

        private static int ResolveSlot(PlayerTeam pt)
        {
            if (IsOnlineSession())
            {
                var identity = pt.GetComponentInParent<NetworkPlayerIdentity>();
                if (identity != null && identity.IsSpawned)
                    return identity.SlotValue.Value;
            }

            return pt.SlotIndex;
        }

        private static bool IsOnlineSession()
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening;
        }

        private Transform FindSpawn(Transform root, Team team, int slotIndex, MatchMode mode)
        {
            // Mismos transforms que el spawn inicial (local u online).
            if (mode == MatchMode.OneVsOne)
            {
                if (team == Team.TeamA && _localSpawnTeamA != null)
                    return _localSpawnTeamA;
                if (team == Team.TeamB && _localSpawnTeamB != null)
                    return _localSpawnTeamB;
            }

            if (mode == MatchMode.OneVsOne)
            {
                Transform teamRoot = root.Find($"{team}_Spawn");
                if (teamRoot == null)
                {
                    Debug.LogWarning(
                        $"[PlayerRespawnManager] No existe '{team}_Spawn' bajo '{root.name}'.",
                        this);
                    return null;
                }

                Transform spawn = Resolve1v1SpawnPoint(teamRoot);
                if (spawn == null)
                    spawn = teamRoot;

                if (debugLogs)
                    Debug.Log($"[PlayerRespawnManager] Spawn 1v1 -> {root.name}/{spawn.name}", spawn);

                return spawn;
            }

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

        private void TeleportPlayer(PlayerTeam playerTeam, Transform spawn)
        {
            Team team = ResolveTeam(playerTeam);
            Quaternion rot = ResolveSpawnFacing(spawn, team, MatchRuntime.Mode);
            Vector3 pos = spawn.position;

            Transform root = playerTeam.transform;
            Transform body = root.Find("PlayerBody");
            Rigidbody rootRb = root.GetComponent<Rigidbody>();
            Rigidbody bodyRb = body != null ? body.GetComponent<Rigidbody>() : null;

            if (rootRb != null && bodyRb != null && rootRb != bodyRb)
            {
                rootRb.isKinematic = true;
                rootRb.detectCollisions = false;
                rootRb.useGravity = false;
            }

            Rigidbody physicsRb = bodyRb ?? rootRb;

            if (physicsRb != null && resetRigidbodyVelocities && !physicsRb.isKinematic)
            {
                physicsRb.linearVelocity = Vector3.zero;
                physicsRb.angularVelocity = Vector3.zero;
            }

            if (physicsRb != null)
            {
                physicsRb.position = pos;
                physicsRb.rotation = rot;
            }

            if (body != null)
                body.SetPositionAndRotation(pos, rot);

            root.SetPositionAndRotation(pos, rot);

            Physics.SyncTransforms();

            NotifyLocalCameraReset(playerTeam, rot);

            if (physicsRb != null && !physicsRb.isKinematic)
                physicsRb.WakeUp();

            var gate = playerTeam.GetComponentInParent<NetworkPlayerInputGate>();
            if (gate != null)
                gate.ForcePublishPose();

            Debug.Log(
                $"[PlayerRespawnManager] Teleport -> {playerTeam.name} team={team} spawn={spawn.name} worldPos={pos} physicsRoot={(body != null ? body.name : root.name)}",
                playerTeam);
        }

        private static void NotifyLocalCameraReset(PlayerTeam playerTeam, Quaternion facing)
        {
            var cams = playerTeam.GetComponentsInChildren<CameraController>(true);
            foreach (var cam in cams)
            {
                if (cam != null && cam.isActiveAndEnabled)
                    cam.ResetLookToSpawn(facing);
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
