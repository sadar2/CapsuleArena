using CapsuleArena.Core.Networking.Models;
using CapsuleArena.Core.Networking.Runtime.PreMatch;
using CapsuleArena.Core.Profile;
using CapsuleArena.Core.Profile.Models;
using CapsuleArena.Core.GameLoop.Pause;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime
{
    public sealed class NetworkMatchBootstrapOnline : NetworkBehaviour
    {
        public static NetworkMatchBootstrapOnline Instance { get; private set; }

        [Header("Player Prefab (optional override)")]
        [Tooltip("Si lo dejas vacio, se usa catálogo modelId o NetworkManager.PlayerPrefab.")]
        [SerializeField] private GameObject playerPrefabOverride;

        [Header("Model catalog (Fase D)")]
        [Tooltip("Si vacío, carga Resources/CapsuleModelCatalog.")]
        [SerializeField] private CapsuleModelCatalog modelCatalog;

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

        [Header("Ball sync")]
        [SerializeField] private float ballSendInterval = 0.05f;
        [SerializeField] private float ballInterpolateSpeed = 20f;

        private readonly NetworkVariable<Vector3> _ballPos = new(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<Quaternion> _ballRot = new(
            Quaternion.identity,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<Vector3> _ballVel = new(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<Vector3> _ballAngVel = new(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private Rigidbody _ballRb;
        private BallController _ballController;
        private float _ballSendTimer;
        private bool _ballHasPose;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            SetupBallSync();
            EnsureOnlinePauseMenu();

            if (!IsServer) return;

            Debug.Log("[NetworkMatchBootstrapOnline] OnNetworkSpawn (SERVER). Spawning players...");
            StartCoroutine(SpawnAfterOneFrame());
        }

        private static void EnsureOnlinePauseMenu()
        {
            if (Object.FindFirstObjectByType<LocalPauseController>() != null)
                return;
            if (Object.FindFirstObjectByType<OnlineMatchPauseBootstrap>() != null)
                return;

            var go = new GameObject("OnlineMatchPauseBootstrap");
            go.AddComponent<OnlineMatchPauseBootstrap>();
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
                Instance = null;
        }

        private void SetupBallSync()
        {
            _ballController = FindFirstObjectByType<BallController>();
            if (_ballController != null)
                _ballRb = _ballController.GetComponent<Rigidbody>();

            if (_ballRb == null)
            {
                var ballGo = GameObject.Find("Ball");
                if (ballGo != null)
                    _ballRb = ballGo.GetComponentInChildren<Rigidbody>();
            }

            if (_ballRb == null)
            {
                Debug.LogError("[NetworkMatchBootstrapOnline] Ball Rigidbody not found.");
                return;
            }

            if (IsServer)
            {
                if (_ballController != null)
                    _ballController.SetNetworkSimulationAuthority(true);
                _ballRb.isKinematic = false;
                PublishBallState(force: true);
                Debug.Log("[NetworkMatchBootstrapOnline] Ball server authority ON");
            }
            else
            {
                if (_ballController != null)
                    _ballController.SetNetworkSimulationAuthority(false);
                _ballRb.isKinematic = true;
                _ballRb.interpolation = RigidbodyInterpolation.Interpolate;
                _ballRb.detectCollisions = true;
                _ballHasPose = true;
                ApplyBallState(instant: true);
                Debug.Log("[NetworkMatchBootstrapOnline] Ball client proxy ON");
            }
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || _ballRb == null) return;

            if (IsServer)
            {
                _ballSendTimer += Time.fixedDeltaTime;
                if (_ballSendTimer >= ballSendInterval)
                {
                    _ballSendTimer = 0f;
                    PublishBallState(force: false);
                }
                return;
            }

            if (!_ballHasPose) return;
            ApplyBallState(instant: false);
        }

        private void PublishBallState(bool force)
        {
            Vector3 p = _ballRb.position;
            Quaternion r = _ballRb.rotation;
            Vector3 v = _ballRb.linearVelocity;
            Vector3 w = _ballRb.angularVelocity;

            if (!force
                && (p - _ballPos.Value).sqrMagnitude < 0.0001f
                && (v - _ballVel.Value).sqrMagnitude < 0.0001f)
                return;

            _ballPos.Value = p;
            _ballRot.Value = r;
            _ballVel.Value = v;
            _ballAngVel.Value = w;
            _ballHasPose = true;
        }

        private void ApplyBallState(bool instant)
        {
            Vector3 targetPos = _ballPos.Value;
            Quaternion targetRot = _ballRot.Value;

            // Evitar teleport a origen antes del primer snapshot del server.
            if (targetPos == Vector3.zero && _ballVel.Value == Vector3.zero)
                return;

            _ballHasPose = true;

            if (instant)
            {
                _ballRb.position = targetPos;
                _ballRb.rotation = targetRot;
                return;
            }

            float t = 1f - Mathf.Exp(-ballInterpolateSpeed * Time.fixedDeltaTime);
            _ballRb.MovePosition(Vector3.Lerp(_ballRb.position, targetPos, t));
            _ballRb.MoveRotation(Quaternion.Slerp(_ballRb.rotation, targetRot, t));
        }

        public void ForcePublishBallState()
        {
            if (!IsServer || _ballRb == null) return;
            PublishBallState(force: true);
        }

        public void RequestBallHit(Vector3 direction, float speed, float damage)
        {
            if (!IsSpawned) return;

            if (IsServer)
                ApplyBallHitServer(direction, speed, damage);
            else
                SubmitBallHitServerRpc(direction, speed, damage);
        }

        [ServerRpc(RequireOwnership = false)]
        private void SubmitBallHitServerRpc(Vector3 direction, float speed, float damage)
        {
            ApplyBallHitServer(direction, speed, damage);
        }

        private void ApplyBallHitServer(Vector3 direction, float speed, float damage)
        {
            if (_ballController != null)
                _ballController.ApplyHitLocal(direction, speed, damage);
            else if (_ballRb != null)
            {
                direction.y = 0f;
                if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
                direction.Normalize();
                Vector3 v = _ballRb.linearVelocity;
                _ballRb.linearVelocity = new Vector3(direction.x * speed, v.y, direction.z * speed);
            }

            PublishBallState(force: true);
        }

        public void BroadcastGoal(Gameplay.Match.Team team)
        {
            if (!IsServer) return;
            NotifyGoalClientRpc((byte)team);
        }

        [ClientRpc]
        private void NotifyGoalClientRpc(byte teamByte)
        {
            if (IsServer) return;
            if (GoalDetector.Instance == null) return;
            GoalDetector.Instance.TryRegisterGoal((Gameplay.Match.Team)teamByte, _ballRb);
        }

        private IEnumerator SpawnAfterOneFrame()
        {
            yield return null;

            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                Debug.LogError("[NetworkMatchBootstrapOnline] NetworkManager.Singleton is null.");
                yield break;
            }

            var mode = OnlineQueueMode.OneVsOne;
            var lobby = OnlineLobbyService2.Instance;
            if (lobby != null && lobby.CurrentRoom != null)
                mode = lobby.CurrentRoom.mode;

            Debug.Log($"[NetworkMatchBootstrapOnline] Mode={mode}");

            Gameplay.Match.MatchRuntime.Mode = (mode == OnlineQueueMode.TwoVsTwo)
                ? Gameplay.Match.MatchMode.TwoVsTwo
                : Gameplay.Match.MatchMode.OneVsOne;

            if (arenaConfigurator != null)
                arenaConfigurator.Apply(Gameplay.Match.MatchRuntime.Mode);

            var catalog = modelCatalog != null ? modelCatalog : CapsuleModelCatalog.LoadDefault();
            GameObject fallbackPrefab = playerPrefabOverride != null
                ? playerPrefabOverride
                : nm.NetworkConfig.PlayerPrefab;

            if (fallbackPrefab == null && (catalog == null || !catalog.TryResolve(UserProfile.DefaultModelId, out fallbackPrefab)))
            {
                Debug.LogError("[NetworkMatchBootstrapOnline] No hay prefab de jugador (override / NetworkConfig / catálogo).");
                yield break;
            }

            List<ulong> ids = new List<ulong>(nm.ConnectedClientsIds);
            ids.Sort();

            Debug.Log($"[NetworkMatchBootstrapOnline] ConnectedClientsIds=[{string.Join(",", ids)}]");

            int maxPlayers = (mode == OnlineQueueMode.TwoVsTwo) ? 4 : 2;
            if (ids.Count > maxPlayers)
                Debug.LogWarning($"[NetworkMatchBootstrapOnline] More clients than maxPlayers: {ids.Count}>{maxPlayers}");

            var preMatch = OnlinePreMatchService.Instance;

            for (int i = 0; i < ids.Count && i < maxPlayers; i++)
            {
                ulong clientId = ids[i];
                var (spawn, team, slot) = ResolveSpawn(mode, i);

                if (spawn == null)
                {
                    Debug.LogError($"[NetworkMatchBootstrapOnline] Spawn is NULL for index={i}.");
                    continue;
                }

                string modelId = UserProfile.DefaultModelId;
                if (preMatch != null)
                    preMatch.TryGetModelIdForMatch(clientId, out modelId);
                if (string.IsNullOrWhiteSpace(modelId))
                    modelId = UserProfile.DefaultModelId;

                GameObject prefabGO = fallbackPrefab;
                if (catalog != null && catalog.TryResolve(modelId, out var resolved) && resolved != null)
                    prefabGO = resolved;

                if (prefabGO.GetComponent<NetworkObject>() == null)
                {
                    Debug.LogError($"[NetworkMatchBootstrapOnline] Prefab for modelId='{modelId}' has no NetworkObject. Using fallback.");
                    prefabGO = fallbackPrefab;
                }

                GameObject go = Instantiate(prefabGO, spawn.position, spawn.rotation);

                foreach (var pi in go.GetComponentsInChildren<UnityEngine.InputSystem.PlayerInput>(true))
                {
                    if (pi == null) continue;
                    if (pi.inputIsActive) pi.DeactivateInput();
                    pi.enabled = false;
                }

                var no = go.GetComponent<NetworkObject>();
                if (no == null)
                {
                    Debug.LogError("[NetworkMatchBootstrapOnline] Instantiated player has no NetworkObject.");
                    Destroy(go);
                    continue;
                }

                no.SpawnAsPlayerObject(clientId, true);

                var playerTeam = go.GetComponentInChildren<Gameplay.Match.PlayerTeam>(true);
                if (playerTeam != null)
                    playerTeam.Initialize(team, slot);

                // Critico: sin esto el cliente ve ambos como TeamA y el respawn
                // los teletransporta al mismo spawn (camara "rara").
                var identity = go.GetComponent<NetworkPlayerIdentity>();
                if (identity != null)
                {
                    identity.TeamValue.Value = (int)team;
                    identity.SlotValue.Value = slot;
                    identity.ModelIdValue.Value = new FixedString64Bytes(modelId);
                }

                Debug.Log($"[NetworkMatchBootstrapOnline] Spawned clientId={clientId} modelId={modelId} prefab={prefabGO.name} -> team={team} slot={slot} spawn={spawn.name}");
            }

            Debug.Log("[NetworkMatchBootstrapOnline] Server ready.");
        }

        private (Transform spawn, Gameplay.Match.Team team, int slot) ResolveSpawn(OnlineQueueMode mode, int i)
        {
            if (mode == OnlineQueueMode.TwoVsTwo)
            {
                switch (i)
                {
                    case 0: return (teamA_2v2_0, Gameplay.Match.Team.TeamA, 0);
                    case 1: return (teamA_2v2_1, Gameplay.Match.Team.TeamA, 1);
                    case 2: return (teamB_2v2_0, Gameplay.Match.Team.TeamB, 0);
                    case 3: return (teamB_2v2_1, Gameplay.Match.Team.TeamB, 1);
                    default: return (teamA_2v2_0, Gameplay.Match.Team.TeamA, 0);
                }
            }

            if (i == 0) return (teamA_1v1, Gameplay.Match.Team.TeamA, 0);
            return (teamB_1v1, Gameplay.Match.Team.TeamB, 0);
        }
    }
}
