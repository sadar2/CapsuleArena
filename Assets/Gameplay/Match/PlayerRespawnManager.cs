using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Gestor centralizado de teletransporte y reposicionamiento de jugadores para saques iniciales,
    /// saques neutrales tras gol y caÃ­das al vacÃ­o.
    /// Resuelve de forma autoritativa:
    /// 1. Puntos de spawn segÃºn equipo (<see cref="Team.TeamA"/> vs <see cref="Team.TeamB"/>) y slot competitivo.
    /// 2. OrientaciÃ³n angular hacia el centro de la arena (<see cref="ResolveSpawnFacing"/>).
    /// 3. Reseteo de velocidades fÃ­sicas cinemÃ¡ticas en los Rigidbodies de los jugadores.
    /// 4. SincronizaciÃ³n y reseteo de orientaciÃ³n de las cÃ¡maras locales (<see cref="NotifyLocalCameraReset"/>).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Adjunto al GameObject de control de arena o gestor de partido en la escena activa.
    /// </summary>
    public class PlayerRespawnManager : MonoBehaviour
    {
        [Header("Settings")]
        [Tooltip("Si es verdadero, anula velocidades residuales en el Rigidbody al teletransportar.")]
        [SerializeField] private bool resetRigidbodyVelocities = true;
        [SerializeField] private bool debugLogs = false;

        private readonly List<PlayerTeam> teamAPlayers = new();
        private readonly List<PlayerTeam> teamBPlayers = new();

        private Transform _localSpawnTeamA;
        private Transform _localSpawnTeamB;

        private void Awake()
        {
            RefreshPlayers();
        }

        /// <summary>
        /// Registra puntos de spawn fijos para partidas 1v1 locales u online.
        /// </summary>
        public void RegisterLocal1v1Spawns(Transform spawnA, Transform spawnB)
        {
            _localSpawnTeamA = spawnA;
            _localSpawnTeamB = spawnB;
            if (debugLogs)
                Debug.Log($"[PlayerRespawnManager] RegisterLocal1v1Spawns A={spawnA?.name} B={spawnB?.name}");
        }

        /// <summary>
        /// Localiza el transform hoja efectivo del spawn para el formato 1v1.
        /// </summary>
        public static Transform Resolve1v1SpawnPoint(Transform teamRoot)
        {
            if (teamRoot == null) return null;
            Transform child = teamRoot.Find($"{teamRoot.name}_0");
            return child != null ? child : teamRoot;
        }

        /// <summary>
        /// Calcula la rotaciÃ³n adecuada para que el jugador mire hacia la porterÃ­a rival al reaparecer.
        /// </summary>
        public static Quaternion ResolveSpawnFacing(Transform spawn, Team team, MatchMode mode)
        {
            if (spawn == null)
                return Quaternion.identity;

            if (mode == MatchMode.OneVsOne)
            {
                Vector3 fwd = spawn.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 0.001f)
                    return Quaternion.LookRotation(fwd.normalized, Vector3.up);

                return team == Team.TeamA
                    ? Quaternion.Euler(0f, 90f, 0f)
                    : Quaternion.Euler(0f, -90f, 0f);
            }

            return spawn.rotation;
        }

        /// <summary>
        /// Re-escanea la escena buscando componentes <see cref="PlayerTeam"/> para actualizar las listas de equipos.
        /// </summary>
        public void RefreshPlayers()
        {
            teamAPlayers.Clear();
            teamBPlayers.Clear();

            var all = Object.FindObjectsByType<PlayerTeam>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var pt in all)
            {
                if (pt == null) continue;
                Team team = ResolveTeam(pt);
                if (team == Team.TeamA) teamAPlayers.Add(pt);
                else teamBPlayers.Add(pt);
            }
        }

        /// <summary>
        /// Reposiciona a todos los jugadores de ambos equipos en sus marcas de spawn.
        /// </summary>
        public void RespawnAllPlayers(MatchMode mode)
        {
            RefreshPlayers();

            var arena = FindFirstObjectByType<ArenaConfigurator>();
            if (arena == null)
            {
                Debug.LogError("[PlayerRespawnManager] No se encontrÃ³ ArenaConfigurator.", this);
                return;
            }

            string containerName = (mode == MatchMode.TwoVsTwo)
                ? "PlayerSpawns_2v2"
                : "PlayerSpawns_1v1";

            Transform spawnsRoot = arena.transform.Find(containerName);
            if (spawnsRoot == null)
                spawnsRoot = arena.transform.Find($"Spawns/{containerName}");

            if (spawnsRoot == null)
            {
                Debug.LogError($"[PlayerRespawnManager] No se encontrÃ³ '{containerName}' en '{arena.name}'.", this);
                return;
            }

            RespawnTeam(teamAPlayers, spawnsRoot, mode);
            RespawnTeam(teamBPlayers, spawnsRoot, mode);
        }

        /// <summary>
        /// Reposiciona a un jugador individual (por ejemplo, tras caer al vacÃ­o).
        /// </summary>
        public void RespawnPlayer(PlayerTeam pt)
        {
            if (pt == null) return;

            MatchMode mode = MatchRuntime.Mode;
            var arena = FindFirstObjectByType<ArenaConfigurator>();
            if (arena == null) return;

            string containerName = (mode == MatchMode.TwoVsTwo) ? "PlayerSpawns_2v2" : "PlayerSpawns_1v1";
            Transform root = arena.transform.Find(containerName) ?? arena.transform.Find($"Spawns/{containerName}");
            if (root == null) return;

            Team team = ResolveTeam(pt);
            int slot = ResolveSlot(pt);
            Transform spawn = FindSpawn(root, team, slot, mode);
            if (spawn == null) return;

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
                if (spawn == null) continue;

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
                if (teamRoot == null) return null;

                Transform spawn = Resolve1v1SpawnPoint(teamRoot);
                if (spawn == null) spawn = teamRoot;

                return spawn;
            }

            string path = $"{team}_Spawn/{team}_Spawn_{slotIndex}";
            return root.Find(path);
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