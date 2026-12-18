using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using CapsuleArena.Core.Networking.Runtime;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÓSITO:
    /// Gestor centralizado de teletransporte y reposicionamiento de jugadores para saques iniciales,
    /// saques neutrales tras gol y caídas al vacío.
    /// Resuelve de forma autoritativa:
    /// 1. Puntos de spawn según equipo (<see cref="Team.TeamA"/> vs <see cref="Team.TeamB"/>) y slot competitivo.
    /// 2. Orientación angular hacia el centro de la arena (<see cref="ResolveSpawnFacing"/>).
    /// 3. Reseteo de velocidades físicas cinemáticas en los Rigidbodies de los jugadores.
    /// 4. Sincronización y reseteo de orientación de las cámaras locales (<see cref="NotifyLocalCameraReset"/>).
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Adjunto al GameObject de control de arena o gestor de partido en la escena activa.
    /// </summary>
    public class PlayerRespawnManager : MonoBehaviour
    {
        public static PlayerRespawnManager Instance { get; private set; }

        [Header("Settings")]
        [Tooltip("Si es verdadero, anula velocidades residuales en el Rigidbody al teletransportar.")]
        [SerializeField] private bool resetRigidbodyVelocities = true;
        [Tooltip("Intervalo de comprobación periódica de seguridad (watchdog) para verificar que ningún jugador esté fuera de límites.")]
        [SerializeField] private float boundsCheckInterval = 3.0f;
        [Tooltip("Cota Y máxima absoluta permitida para los jugadores; si se supera, se ejecuta recuperación individual.")]
        [SerializeField] private float maxHeightY = 20f;
        [SerializeField] private bool debugLogs = false;

        [Header("VFX")]
        [Tooltip("Prefab de Particle System nativo instanciado al aparecer o reaparecer un jugador (Stop Action = Destroy).")]
        [SerializeField] private GameObject respawnVfxPrefab;

        private readonly List<PlayerTeam> teamAPlayers = new();
        private readonly List<PlayerTeam> teamBPlayers = new();

        private Transform _localSpawnTeamA;
        private Transform _localSpawnTeamB;
        private float _nextPeriodicBoundsCheck;
        private ArenaConfigurator _cachedArena;
        private ArenaConfigurator _boundsArena;
        private MatchMode _boundsMode;
        private bool _hasCachedBounds;
        private float _cachedMinX, _cachedMaxX, _cachedMinZ, _cachedMaxZ;

        private void Awake()
        {
            Instance = this;
            _nextPeriodicBoundsCheck = Time.time + boundsCheckInterval;
            RefreshPlayers();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Resuelve el PlayerRespawnManager activo de la arena actual evitando referencias obsoletas.
        /// </summary>
        public static PlayerRespawnManager ResolveActive()
        {
            if (Instance != null && Instance.isActiveAndEnabled)
                return Instance;

            if (Arenas.ArenaThemeRuntime.ActiveThemeRoot != null)
            {
                var fromTheme = Arenas.ArenaThemeRuntime.ActiveThemeRoot.GetComponentInChildren<PlayerRespawnManager>(true);
                if (fromTheme != null)
                    return fromTheme;
            }

            return FindFirstObjectByType<PlayerRespawnManager>();
        }

        private void Update()
        {
            if (Time.time < _nextPeriodicBoundsCheck)
                return;

            _nextPeriodicBoundsCheck = Time.time + boundsCheckInterval;
            RunPeriodicBoundsCheck();
        }

        private ArenaConfigurator ResolveArena()
        {
            if (_cachedArena == null || !_cachedArena.gameObject.activeInHierarchy)
            {
                _cachedArena = Arenas.ArenaThemeRuntime.ActiveThemeRoot != null
                    ? Arenas.ArenaThemeRuntime.ActiveThemeRoot.GetComponent<ArenaConfigurator>()
                    : null;
                if (_cachedArena == null)
                    _cachedArena = FindFirstObjectByType<ArenaConfigurator>();
            }
            return _cachedArena;
        }

        /// <summary>
        /// Obtiene el rectángulo jugable XZ de la arena activa reutilizando ArenaConfigurator y caché invalidable.
        /// </summary>
        public bool TryGetPlayBounds(out float minX, out float maxX, out float minZ, out float maxZ)
        {
            var arena = ResolveArena();
            if (arena == null)
            {
                _hasCachedBounds = false;
                minX = maxX = minZ = maxZ = 0f;
                return false;
            }

            MatchMode mode = MatchRuntime.Mode;
            if (_hasCachedBounds && _boundsArena == arena && _boundsMode == mode)
            {
                minX = _cachedMinX;
                maxX = _cachedMaxX;
                minZ = _cachedMinZ;
                maxZ = _cachedMaxZ;
                return true;
            }

            if (arena.TryGetPlayRect(out minX, out maxX, out minZ, out maxZ))
            {
                _boundsArena = arena;
                _boundsMode = mode;
                _cachedMinX = minX;
                _cachedMaxX = maxX;
                _cachedMinZ = minZ;
                _cachedMaxZ = maxZ;
                _hasCachedBounds = true;
                return true;
            }

            _hasCachedBounds = false;
            return false;
        }

        /// <summary>
        /// Comprobación periódica de seguridad (watchdog) cada 3-5 segundos para 1vs1 y 2vs2.
        /// Verifica que los jugadores de cada equipo estén en el espacio de juego asignado y no fuera de la arena.
        /// Si alguno está fuera de límites o cayendo al vacío, ejecuta un respawn instantáneo.
        /// </summary>
        private void RunPeriodicBoundsCheck()
        {
            if (GameStateManager.Instance != null && GameStateManager.Instance.IsGameplayFrozen)
                return;

            if (IsOnlineSession())
            {
                var nm = NetworkManager.Singleton;
                if (nm != null && nm.IsListening && !nm.IsServer)
                    return; // En online, el Host ejecuta la verificación autoritativa
            }

            if (!TryGetPlayBounds(out float minX, out float maxX, out float minZ, out float maxZ))
                return;

            RefreshPlayers();

            CheckTeamBounds(teamAPlayers, minX, maxX, minZ, maxZ);
            CheckTeamBounds(teamBPlayers, minX, maxX, minZ, maxZ);
        }

        /// <summary>Comprueba si las tres componentes de una posición son finitas (sin NaN ni Infinity).</summary>
        public static bool IsFinitePosition(Vector3 p)
        {
            return float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);
        }

        /// <summary>
        /// Evalúa de forma uniforme si una posición es no finita o rebasa los límites horizontales o verticales.
        /// </summary>
        public bool IsOutOfBounds(Vector3 p, float minX, float maxX, float minZ, float maxZ, float margin, float minY)
        {
            if (!IsFinitePosition(p))
                return true;

            bool outXz = p.x < (minX - margin) || p.x > (maxX + margin) || p.z < (minZ - margin) || p.z > (maxZ + margin);
            bool outY = p.y < minY || p.y > maxHeightY;
            return outXz || outY;
        }

        private void CheckTeamBounds(List<PlayerTeam> teamList, float minX, float maxX, float minZ, float maxZ)
        {
            const float fallThresholdY = -4.0f;
            const float tolerance = 1.0f;
            for (int i = 0; i < teamList.Count; i++)
            {
                var pt = teamList[i];
                if (pt == null || !pt.gameObject.activeInHierarchy)
                    continue;

                var gate = pt.GetComponentInParent<NetworkPlayerInputGate>();
                if (gate != null && gate.HasRecentPhysicalTeleport(1.5f))
                    continue;

                Transform evalTransform = pt.GetComponentInChildren<PlayerMotor>(true)?.transform
                    ?? pt.transform.Find("PlayerBody")
                    ?? pt.transform;

                Vector3 p = gate != null
                    ? gate.GetServerEvaluationPosition(evalTransform)
                    : evalTransform.position;

                if (IsOutOfBounds(p, minX, maxX, minZ, maxZ, tolerance, fallThresholdY))
                {
                    Debug.LogWarning(
                        $"[PlayerRespawnManager] Watchdog detectó jugador fuera de límites -> {pt.name} pos={p} rect=({minX:F1}..{maxX:F1}, {minZ:F1}..{maxZ:F1}) y=({fallThresholdY:F1}..{maxHeightY:F1}) tol={tolerance}. Respawn instantáneo.");
                    RespawnPlayer(pt);
                }
            }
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
        /// Devuelve la rotación horizontal (yaw) del punto de aparición.
        /// </summary>
        public static Quaternion ResolveSpawnFacing(Transform spawn)
        {
            return spawn != null
                ? Quaternion.Euler(0f, spawn.eulerAngles.y, 0f)
                : Quaternion.identity;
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
                Debug.LogError("[PlayerRespawnManager] No se encontró ArenaConfigurator.", this);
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
                Debug.LogError($"[PlayerRespawnManager] No se encontró '{containerName}' en '{arena.name}'.", this);
                return;
            }

            RespawnTeam(teamAPlayers, spawnsRoot, mode);
            RespawnTeam(teamBPlayers, spawnsRoot, mode);
        }

        /// <summary>
        /// Reposiciona a un jugador individual (por ejemplo, tras caer al vacío).
        /// </summary>
        public void RespawnPlayer(PlayerTeam pt)
        {
            Transform spawn = FindSpawnForPlayer(pt);
            if (spawn == null) return;

            TeleportPlayer(pt, spawn, notifyOwnerRecoveryFx: true);
        }

        /// <summary>
        /// Obtiene la posición de respawn autoritativa esperada para el jugador indicado.
        /// </summary>
        public bool TryGetExpectedSpawnPosition(PlayerTeam pt, out Vector3 position)
        {
            Transform spawn = FindSpawnForPlayer(pt);
            if (spawn == null)
            {
                position = Vector3.zero;
                return false;
            }

            position = spawn.position;
            return true;
        }

        private Transform FindSpawnForPlayer(PlayerTeam pt)
        {
            if (pt == null) return null;

            MatchMode mode = MatchRuntime.Mode;
            var arena = ResolveArena();
            if (arena == null) return null;

            string containerName = (mode == MatchMode.TwoVsTwo) ? "PlayerSpawns_2v2" : "PlayerSpawns_1v1";
            Transform root = arena.transform.Find(containerName) ?? arena.transform.Find($"Spawns/{containerName}");
            if (root == null) return null;

            Team team = ResolveTeam(pt);
            int slot = ResolveSlot(pt);
            return FindSpawn(root, team, slot, mode);
        }

        private int RespawnTeam(List<PlayerTeam> teamList, Transform root, MatchMode mode)
        {
            int moved = 0;
            foreach (var pt in teamList)
            {
                if (pt == null) continue;

                if (IsOnlineSession())
                {
                    var nm = NetworkManager.Singleton;
                    bool isServer = nm != null && nm.IsServer;
                    var no = pt.GetComponentInParent<NetworkObject>();
                    if (!isServer && no != null && !no.IsOwner)
                        continue;
                }

                Team team = ResolveTeam(pt);
                int slot = ResolveSlot(pt);
                Transform spawn = FindSpawn(root, team, slot, mode);
                if (spawn == null) continue;

                TeleportPlayer(pt, spawn, notifyOwnerRecoveryFx: false);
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

        private void TeleportPlayer(PlayerTeam playerTeam, Transform spawn, bool notifyOwnerRecoveryFx)
        {
            Team team = ResolveTeam(playerTeam);
            Quaternion rot = ResolveSpawnFacing(spawn);
            Vector3 pos = spawn.position;

            var gate = playerTeam.GetComponentInParent<NetworkPlayerInputGate>();
            var no = playerTeam.GetComponentInParent<NetworkObject>();
            var nm = NetworkManager.Singleton;
            bool isServer = nm != null && nm.IsServer;

            if (isServer || !IsOnlineSession())
            {
                var carry = playerTeam.GetComponentInChildren<PlayerBallCarry>(true);
                if (carry != null && carry.IsHolding)
                {
                    carry.ReleaseWithoutThrow();
                    if (isServer && NetworkMatchBootstrapOnline.Instance != null)
                        NetworkMatchBootstrapOnline.Instance.ForcePublishBallState();
                }
            }

            if (isServer && gate != null && no != null)
            {
                gate.MarkServerTeleportEmitted();
                gate.TeleportOwnerClientRpc(pos, rot);
                gate.ExecuteLocalTeleport(pos, rot);
            }
            else if (gate != null)
            {
                if (IsOnlineSession() && no != null && no.IsOwner)
                {
                    var carry = playerTeam.GetComponentInChildren<PlayerBallCarry>(true);
                    if (carry != null && carry.IsHolding)
                    {
                        Transform evalTransform = playerTeam.GetComponentInChildren<PlayerMotor>(true)?.transform
                            ?? playerTeam.transform.Find("PlayerBody")
                            ?? playerTeam.transform;
                        Vector3 reportedPos = evalTransform.position;
                        if (IsFinitePosition(reportedPos))
                        {
                            gate.RequestAuthoritativeRecoveryServerRpc(reportedPos);
                            return;
                        }
                    }
                }

                gate.ExecuteLocalTeleport(pos, rot);
                if (notifyOwnerRecoveryFx && IsOnlineSession() && no != null && no.IsOwner)
                    gate.NotifyOwnerRespawnFxServerRpc(pos);
            }
            else
            {
                ExecuteLocalTeleportFallback(playerTeam, pos, rot);
            }

            if (no == null || no.IsOwner)
            {
                CapsuleArena.UI.Mobile.MobileTouchControls.ResetTouchTracking();
            }

            if (!IsOnlineSession())
                PlayRespawnFx(pos);

            Debug.Log(
                $"[PlayerRespawnManager] Teleport -> {playerTeam.name} team={team} spawn={spawn.name} clampedPos={pos}",
                playerTeam);
        }

        /// <summary>
        /// Instancia el efecto visual de respawn del jugador en la posición indicada y reproduce Morphing.
        /// </summary>
        public void PlayRespawnFx(Vector3 position)
        {
            if (respawnVfxPrefab != null)
                Instantiate(respawnVfxPrefab, position, Quaternion.identity);

            CapsuleArena.Core.Audio.SfxService.EnsureInstance()?.PlayMorphing();
        }

        private void ExecuteLocalTeleportFallback(PlayerTeam playerTeam, Vector3 pos, Quaternion rot)
        {
            var hazardDriver = playerTeam.GetComponentInChildren<Hazards.ArenaHazardPlayerDriver>(true);
            if (hazardDriver != null)
            {
                hazardDriver.ClearKnockdownImmediate();
                hazardDriver.NotifyRespawnGrace(1.4f);
            }
            Transform root = playerTeam.transform;
            Transform body = root.Find("PlayerBody");
            Rigidbody rootRb = root.GetComponent<Rigidbody>();
            Rigidbody bodyRb = body != null ? body.GetComponent<Rigidbody>() : null;
            
            var motor = playerTeam.GetComponentInChildren<PlayerMotor>(true);
            Rigidbody activeRb = motor != null ? motor.GetComponent<Rigidbody>() : (bodyRb ?? rootRb);

            if (rootRb != null && bodyRb != null && rootRb != bodyRb)
            {
                if (activeRb == bodyRb)
                {
                    rootRb.isKinematic = true;
                    rootRb.detectCollisions = false;
                    rootRb.useGravity = false;
                }
                else if (activeRb == rootRb)
                {
                    bodyRb.isKinematic = true;
                    bodyRb.detectCollisions = false;
                    bodyRb.useGravity = false;
                }
            }

            Rigidbody physicsRb = activeRb;

            if (physicsRb != null && resetRigidbodyVelocities && !physicsRb.isKinematic)
            {
                physicsRb.linearVelocity = Vector3.zero;
                physicsRb.angularVelocity = Vector3.zero;
            }

            root.SetPositionAndRotation(pos, rot);

            if (body != null)
            {
                body.localPosition = Vector3.zero;
                body.localRotation = Quaternion.identity;
            }

            if (physicsRb != null)
            {
                physicsRb.position = pos;
                physicsRb.rotation = rot;
            }

            Physics.SyncTransforms();

            NotifyLocalCameraReset(playerTeam, rot);

            if (physicsRb != null && !physicsRb.isKinematic)
                physicsRb.WakeUp();
        }

        private static void NotifyLocalCameraReset(PlayerTeam playerTeam, Quaternion facing)
        {
            var cams = playerTeam.GetComponentsInChildren<CameraController>(true);
            foreach (var cam in cams)
            {
                if (cam != null && cam.isActiveAndEnabled)
                    cam.ResetLookToSpawn(facing);
            }

            var cmBridges = playerTeam.GetComponentsInChildren<CinemachineInputBridge>(true);
            foreach (var bridge in cmBridges)
            {
                if (bridge != null && bridge.isActiveAndEnabled)
                    bridge.ResetLookToSpawn(facing);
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