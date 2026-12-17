using CapsuleArena.Core.Audio;
using CapsuleArena.Core.Auth;
using CapsuleArena.Core.Match.Timing;
using CapsuleArena.Core.Networking.Models;
using CapsuleArena.Core.Networking.Runtime.MatchReports;
using CapsuleArena.Core.Networking.Runtime.PreMatch;
using CapsuleArena.Core.Profile;
using CapsuleArena.Core.Profile.Models;
using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.UI.Networking;
using Gameplay.Match;
using Gameplay.Match.Arenas;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Orquestador maestro autoritativo (Host-Authoritative) para partidos competitivos online en <c>SceneOnlineMatch</c>.
    /// Responsabilidades arquitectÃ³nicas fundamentales:
    /// 1. Spawn autoritativo de cÃ¡psulas de jugadores (<see cref="SpawnAfterOneFrame"/>): asigna a cada cliente su equipo
    ///    (<see cref="Team.TeamA"/> Rojo vs <see cref="Team.TeamB"/> Azul), slot y modelo cosmÃ©tico resuelto desde <see cref="CapsuleModelCatalog"/>.
    /// 2. ReplicaciÃ³n fÃ­sica del balÃ³n: difunde periÃ³dicamente a 20 Hz posiciÃ³n, rotaciÃ³n y velocidades (<see cref="_ballPos"/>,
    ///    <see cref="_ballVel"/>, etc.) e interpola suavemente en clientes no autoritativos (<see cref="ApplyBallState"/>).
    /// 3. Procesamiento de impactos y retenciÃ³n fÃ­sica del balÃ³n: canaliza solicitudes de golpe (<see cref="RequestBallHit"/>)
    ///    y liberaciÃ³n de acarreo (<see cref="RequestBallCarryRelease"/>) mediante ServerRpcs autoritativos.
    /// 4. GestiÃ³n del cronÃ³metro del partido: ejecuta <see cref="MatchTimerService"/> en el Host, pausÃ¡ndolo durante estados
    ///    de pausa o goles, y sincroniza los segundos restantes hacia el HUD de todos los clientes.
    /// 5. DetecciÃ³n de fin de partido por tiempo reglamentario (<see cref="HandleHostTimeExpired"/>): difunde el resultado
    ///    a travÃ©s del mensaje con nombre <c>CA_MatchEnded</c>, coordina el reporte al backend con <see cref="OnlineMatchReportBridge"/>
    ///    y despliega el panel final <see cref="OnlineMatchReportEndPanelController"/>.
    /// 6. Re-enlace dinÃ¡mico de escenarios (<see cref="ApplyArenaThemeAndRebind"/>): adapta los puntos de spawn, detecta
    ///    el balÃ³n en escena y suprime componentes locales residuales (e.g. jugadores offline de prefabs importados).
    /// 7. Canal de chat post-partido y sincronizaciÃ³n de mÃºsica y efectos de voz en red.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Componente <see cref="NetworkBehaviour"/> adjunto al GameObject raÃ­z del bootstrap online en la escena <c>SceneOnlineMatch</c>.
    /// Requiere un componente <see cref="NetworkObject"/> para operar en sesiones Netcode.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - Puntos de spawn asignados para 1v1 y 2v2 (<see cref="teamA_1v1"/>, <see cref="teamB_1v1"/>, etc.).
    /// - <see cref="CapsuleModelCatalog"/>: CatÃ¡logo de variantes cosmÃ©ticas de cÃ¡psula.
    /// - <see cref="BallController"/>: Controlador fÃ­sico del balÃ³n.
    /// - <see cref="MatchTimerService"/> / <see cref="LocalMatchClock"/>: TemporizaciÃ³n del partido.
    /// - <see cref="OnlinePreMatchService"/>: Consulta de perfiles seleccionados en la sala previa.
    /// </summary>
    public sealed partial class NetworkMatchBootstrapOnline : NetworkBehaviour
    {
        public static NetworkMatchBootstrapOnline Instance { get; private set; }

        [Header("Player Prefab (optional override)")]
        [Tooltip("Prefab por defecto si no se especifica catÃ¡logo de cosmÃ©ticos o si falla la resoluciÃ³n de modelId.")]
        [SerializeField] private GameObject playerPrefabOverride;

        [Header("Model catalog (Fase D)")]
        [Tooltip("CatÃ¡logo de prefabs de cÃ¡psula segÃºn modelId (si estÃ¡ vacÃ­o, carga Resources/CapsuleModelCatalog).")]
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
        [Tooltip("Frecuencia de transmisiÃ³n periÃ³dica de la pose del balÃ³n desde el Host (~20 Hz).")]
        [SerializeField] private float ballSendInterval = 0.05f;

        [Tooltip("Velocidad de interpolaciÃ³n exponencial aplicada al balÃ³n en clientes remotos.")]
        [SerializeField] private float ballInterpolateSpeed = 20f;

        [Header("Match timer (host)")]
        [Tooltip("0 = usar duraciÃ³n configurada en MatchConfig (ej. 2 min). Un valor >0 fuerza segundos exactos para pruebas.")]
        [SerializeField] private float durationOverrideSeconds = 0f;

        // Variables de red para sincronizaciÃ³n de fÃ­sica del balÃ³n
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

        private const ulong NoCarrierClientId = ulong.MaxValue;

        private readonly NetworkVariable<ulong> _ballCarrierClientId = new(
            NoCarrierClientId,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private Rigidbody _ballRb;
        private Collider _ballCollider;
        private BallController _ballController;
        private float _ballSendTimer;
        private bool _ballHasPose;
        private ulong _appliedRemoteCarrierId = NoCarrierClientId;
        private PlayerBallCarry _appliedRemoteCarrierCarry;

        /// <summary>Collider principal del balón activo en la escena online.</summary>
        public Collider BallCollider => _ballCollider;

        private MatchTimerService _matchTimer;
        private LocalMatchClock _matchClock;
        private int _durationMinutes = 2;
        private bool _endBroadcast;
        private bool _endAppliedLocal;

        // SincronizaciÃ³n del tema de arena y tiempo restante para clientes
        private readonly NetworkVariable<FixedString64Bytes> _syncedArenaId = new(
            default,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<float> _syncedRemainingSeconds = new(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private const string MsgMatchEnded = "CA_MatchEnded";
        private const string MsgPostMatchChat = "CA_PostMatchChat";
        private const int MaxChatLen = 120;

        /// <summary>Evento emitido al recibir una lÃ­nea de chat en la pantalla de informe post-partido.</summary>
        public static event Action<string, string> OnPostMatchChat;

        /// <summary>
        /// Obtiene los segundos restantes de partido para alimentar el HUD.
        /// El Host lee directamente el servicio de reloj; los clientes leen la variable de red sincronizada.
        /// </summary>
        public float HudRemainingSeconds
        {
            get
            {
                if (IsServer && _matchTimer != null)
                    return _matchTimer.RemainingSeconds;
                return _syncedRemainingSeconds.Value;
            }
        }

        /// <summary>
        /// InicializaciÃ³n al spawnear en la red.
        /// 
        /// FLUJO Y POR QUÃ‰:
        /// 1. Establece la instancia singleton activa y enlaza los sistemas de peligros (<see cref="EnsureHazardSystems"/>).
        /// 2. Muestra el HUD de partido para la escena activa.
        /// 3. Si es Servidor/Host: calcula duraciÃ³n, sincroniza el tema de la arena a travÃ©s de NetworkVariable
        ///    y ClientRpc, inicia la corrutina de spawn diferido de jugadores (<see cref="SpawnAfterOneFrame"/>)
        ///    y arranca el temporizador oficial de partido (<see cref="StartHostMatchTimerWhenReady"/>).
        /// 4. Si es Cliente: aplica el tema visual de la arena recibido.
        /// 5. Configura la sincronizaciÃ³n de la pelota, el menÃº de pausa y los manejadores de fin de partida.
        /// </summary>
        public override void OnNetworkSpawn()
        {
            Instance = this;
            ArenaThemeRuntime.ClearCachedRoot();
            EnsureHazardSystems();

            _syncedArenaId.OnValueChanged += OnSyncedArenaIdChanged;
            _ballCarrierClientId.OnValueChanged += OnBallCarrierClientIdChanged;

            CapsuleArena.UI.HUD.MatchHudController.TryShowForCurrentScene();

            if (IsServer)
            {
                _syncedRemainingSeconds.Value = ResolveHudDurationSeconds();
                string arenaId = ArenaThemeRuntime.ResolveArenaId();
                _syncedArenaId.Value = new FixedString64Bytes(arenaId);
                ApplyArenaThemeAndRebind(arenaId);
                SyncArenaThemeClientRpc(new FixedString64Bytes(arenaId));

                Debug.Log("[NetworkMatchBootstrapOnline] OnNetworkSpawn (SERVER). Spawning players...");
                StartCoroutine(SpawnAfterOneFrame());
                StartCoroutine(StartHostMatchTimerWhenReady());
                BroadcastMatchMusic();
            }
            else
            {
                string localOrSynced = !_syncedArenaId.Value.IsEmpty
                    ? _syncedArenaId.Value.ToString()
                    : ArenaThemeRuntime.ResolveArenaId();
                ApplyArenaThemeAndRebind(localOrSynced);
            }

            SetupBallSync();
            EnsureOnlinePauseMenu();
            HookMatchEndedMessaging();
        }

        /// <summary>
        /// Limpieza rigurosa de suscripciones y detenciÃ³n de temporizadores al despawnearse el objeto.
        /// </summary>
        public override void OnNetworkDespawn()
        {
            _syncedArenaId.OnValueChanged -= OnSyncedArenaIdChanged;
            _ballCarrierClientId.OnValueChanged -= OnBallCarrierClientIdChanged;
            ClearRemoteBallCarrierImmediate();
            UnhookMatchEndedMessaging();
            StopHostMatchTimer();
            TeardownHazardSystems();
            if (Instance == this)
                Instance = null;
            base.OnNetworkDespawn();
        }

        private void OnSyncedArenaIdChanged(FixedString64Bytes previous, FixedString64Bytes current)
        {
            if (IsServer)
                return;
            if (current.IsEmpty)
                return;

            string arenaId = current.ToString();
            if (string.Equals(ArenaThemeRuntime.AppliedArenaId, arenaId, StringComparison.OrdinalIgnoreCase))
                return;

            Debug.Log($"[NetworkMatchBootstrapOnline] ArenaId NV changed -> {arenaId}");
            ApplyArenaThemeAndRebind(arenaId);
        }

        /// <summary>
        /// RPC enviado a clientes para forzar la sincronizaciÃ³n del tema visual de la arena activa.
        /// </summary>
        [ClientRpc]
        private void SyncArenaThemeClientRpc(FixedString64Bytes arenaIdFs)
        {
            if (IsServer)
                return;

            string arenaId = arenaIdFs.ToString();
            if (string.IsNullOrWhiteSpace(arenaId))
                arenaId = ArenaCatalog.DefaultArenaId;

            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
            {
                var cfg = MatchConfigStore.Current;
                if (!string.Equals(cfg.arenaId, arenaId, StringComparison.OrdinalIgnoreCase))
                {
                    cfg.arenaId = arenaId;
                    MatchConfigStore.Set(cfg);
                }
            }

            Debug.Log($"[NetworkMatchBootstrapOnline] SyncArenaThemeClientRpc arenaId={arenaId}");
            ApplyArenaThemeAndRebind(arenaId);
        }

        /// <summary>
        /// Difunde la pista musical del partido correspondiente a la arena hacia todos los clientes.
        /// </summary>
        private void BroadcastMatchMusic()
        {
            var music = MusicService.EnsureInstance();
            if (music.CurrentTheme != MusicTheme.Match)
                music.PlayMatch();
            int index = music.MatchClipIndex;
            if (index < 0)
                index = 0;
            SyncMatchMusicClientRpc((byte)index);
        }

        [ClientRpc]
        private void SyncMatchMusicClientRpc(byte clipIndex, ClientRpcParams rpcParams = default)
        {
            var music = MusicService.EnsureInstance();
            if (IsServer && music.MatchClipIndex == clipIndex && music.CurrentTheme == MusicTheme.Match)
                return;
            music.PlayMatchTrack(clipIndex);
        }

        /// <summary>
        /// Aplica la instanciaciÃ³n de la arena temÃ¡tica visual y reconecta referencias esenciales de juego.
        /// </summary>
        private void ApplyArenaThemeAndRebind(string arenaId)
        {
            var root = ArenaThemeRuntime.ApplyTheme(arenaId);
            if (root == null)
                return;

            Transform t = root.transform;
            teamA_1v1 = FindChild(t, "Spawns/PlayerSpawns_1v1/TeamA_Spawn")
                        ?? FindChild(t, "PlayerSpawns_1v1/TeamA_Spawn")
                        ?? teamA_1v1;
            teamB_1v1 = FindChild(t, "Spawns/PlayerSpawns_1v1/TeamB_Spawn")
                        ?? FindChild(t, "PlayerSpawns_1v1/TeamB_Spawn")
                        ?? teamB_1v1;
            teamA_2v2_0 = FindChild(t, "Spawns/PlayerSpawns_2v2/TeamA_Spawn/TeamA_Spawn_0")
                          ?? FindChild(t, "PlayerSpawns_2v2/TeamA_Spawn/TeamA_Spawn_0")
                          ?? teamA_2v2_0;
            teamA_2v2_1 = FindChild(t, "Spawns/PlayerSpawns_2v2/TeamA_Spawn/TeamA_Spawn_1")
                          ?? FindChild(t, "PlayerSpawns_2v2/TeamA_Spawn/TeamA_Spawn_1")
                          ?? teamA_2v2_1;
            teamB_2v2_0 = FindChild(t, "Spawns/PlayerSpawns_2v2/TeamB_Spawn/TeamB_Spawn_0")
                          ?? FindChild(t, "PlayerSpawns_2v2/TeamB_Spawn/TeamB_Spawn_0")
                          ?? teamB_2v2_0;
            teamB_2v2_1 = FindChild(t, "Spawns/PlayerSpawns_2v2/TeamB_Spawn/TeamB_Spawn_1")
                          ?? FindChild(t, "PlayerSpawns_2v2/TeamB_Spawn/TeamB_Spawn_1")
                          ?? teamB_2v2_1;

            var cfg = root.GetComponent<ArenaConfigurator>();
            if (cfg == null)
                cfg = root.GetComponentInChildren<ArenaConfigurator>(true);
            if (cfg != null)
                arenaConfigurator = cfg;

            Rigidbody ballRb = null;
            var ballGo = GameObject.Find("Ball");
            if (ballGo != null)
                ballRb = ballGo.GetComponentInChildren<Rigidbody>();
            if (ballRb == null)
            {
                var bc = FindFirstObjectByType<BallController>();
                if (bc != null)
                    ballRb = bc.GetComponent<Rigidbody>();
            }

            var ballRespawn = root.GetComponentInChildren<BallRespawnManager>(true);
            if (ballRespawn != null && ballRb != null)
                ballRespawn.BindBall(ballRb);

            SuppressThemeLocalSystems(root);
            DestroyOrphanOfflinePlayers();
            ForceMatchModeFromLobby();

            var spawnA = ResolveLeafSpawn(teamA_1v1);
            var spawnB = ResolveLeafSpawn(teamB_1v1);
            var respawnMgr = root.GetComponentInChildren<Gameplay.Match.PlayerRespawnManager>(true);
            if (respawnMgr != null && spawnA != null && spawnB != null)
                respawnMgr.RegisterLocal1v1Spawns(spawnA, spawnB);

            Debug.Log(
                $"[NetworkMatchBootstrapOnline] Arena rebind OK root={root.name} " +
                $"A1v1={teamA_1v1 != null} B1v1={teamB_1v1 != null} cfg={arenaConfigurator != null} ball={ballRb != null} " +
                $"mode={MatchRuntime.Mode}");
        }

        private static void SuppressThemeLocalSystems(GameObject root)
        {
            if (root == null)
                return;

            var selectors = root.GetComponentsInChildren<MatchModeSelector>(true);
            for (int i = 0; i < selectors.Length; i++)
            {
                if (selectors[i] != null)
                    selectors[i].enabled = false;
            }

            var bootstraps = root.GetComponentsInChildren<LocalMatchBootstrap>(true);
            for (int i = 0; i < bootstraps.Length; i++)
            {
                if (bootstraps[i] != null)
                    bootstraps[i].enabled = false;
            }

            var splits = root.GetComponentsInChildren<SplitScreenConfigurator>(true);
            for (int i = 0; i < splits.Length; i++)
            {
                if (splits[i] != null)
                    splits[i].enabled = false;
            }

            DisableAndDestroyComponents<LocalPauseController>(root);
            DisableAndDestroyComponents<CapsuleArena.Core.Input.Session.SessionPauseInputHandler>(root);
            DisableAndDestroyComponents<global::ExitToMenuHandler>(root);

            var runners = root.GetComponentsInChildren<LocalMatchTimerRunner>(true);
            for (int i = 0; i < runners.Length; i++)
            {
                var runner = runners[i];
                if (runner == null)
                    continue;
                runner.enabled = false;
                var go = runner.gameObject;
                if (go.GetComponentInChildren<GameStateManager>(true) == null &&
                    go.GetComponentInChildren<global::GoalDetector>(true) == null &&
                    go.GetComponentInChildren<ScoreManager>(true) == null)
                {
                    go.SetActive(false);
                }
                UnityEngine.Object.Destroy(runner);
            }

            DisableAndDestroyComponents<CapsuleArena.Core.GameLoop.Adapters.LocalMatchTimerGameStateAdapter>(root);
            DisableAndDestroyComponents<CapsuleArena.Core.Match.Results.Runtime.MatchEndCoordinator>(root);
            DisableAndDestroyComponents<CapsuleArena.Core.Match.Results.Runtime.LocalMatchReportBridge>(root);
            DisableAndDestroyComponents<CapsuleArena.Core.Match.Timing.Debugging.MatchTimerDebugView>(root);
            DisableAndDestroyComponents<LocalMatchClock>(root);
        }

        private static void DisableAndDestroyComponents<T>(GameObject root) where T : Behaviour
        {
            var components = root.GetComponentsInChildren<T>(true);
            for (int i = 0; i < components.Length; i++)
            {
                var comp = components[i];
                if (comp == null)
                    continue;
                comp.enabled = false;
                UnityEngine.Object.Destroy(comp);
            }
        }

        /// <summary>
        /// Elimina cápsulas de jugadores offline huérfanas creadas por prefabs de arena locales.
        /// </summary>
        private static void DestroyOrphanOfflinePlayers()
        {
            var teams = UnityEngine.Object.FindObjectsByType<PlayerTeam>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int destroyed = 0;
            for (int i = 0; i < teams.Length; i++)
            {
                var pt = teams[i];
                if (pt == null) continue;

                var no = pt.GetComponentInParent<NetworkObject>();
                if (no != null) continue;

                UnityEngine.Object.Destroy(pt.transform.root.gameObject);
                destroyed++;
            }

            if (destroyed > 0)
                Debug.Log($"[NetworkMatchBootstrapOnline] Destroyed {destroyed} offline orphan player(s).");
        }

        private void ForceMatchModeFromLobby()
        {
            var mode = OnlineQueueMode.OneVsOne;
            var lobby = OnlineLobbyService2.Instance;
            if (lobby != null && lobby.CurrentRoom != null)
                mode = lobby.CurrentRoom.mode;

            var matchMode = (mode == OnlineQueueMode.TwoVsTwo)
                ? MatchMode.TwoVsTwo
                : MatchMode.OneVsOne;

            ApplyMatchModeLocally(matchMode);
        }

        private static Transform FindChild(Transform root, string path)
        {
            if (root == null || string.IsNullOrEmpty(path))
                return null;
            return root.Find(path);
        }

        private static void EnsureOnlinePauseMenu()
        {
            if (UnityEngine.Object.FindFirstObjectByType<CapsuleArena.UI.Menus.Pause.PauseMenuPresenter>() != null)
                return;
            if (UnityEngine.Object.FindFirstObjectByType<OnlineMatchPauseBootstrap>() != null)
                return;

            var go = new GameObject("OnlineMatchPauseBootstrap");
            go.AddComponent<OnlineMatchPauseBootstrap>();
        }

        private void HookMatchEndedMessaging()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
                return;

            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgMatchEnded, HandleMatchEndedMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgPostMatchChat, HandlePostMatchChatMessage);
            Debug.Log("[NetworkMatchBootstrapOnline] Handlers CA_MatchEnded + CA_PostMatchChat registrados.");
        }

        private void UnhookMatchEndedMessaging()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
                return;

            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgMatchEnded);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgPostMatchChat);
        }

        /// <summary>
        /// EnvÃ­a un mensaje de chat post-partido para mostrarse en el panel final de reporte.
        /// </summary>
        public void SendPostMatchChat(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            message = message.Trim();
            if (message.Length > MaxChatLen)
                message = message.Substring(0, MaxChatLen);

            string displayName = ResolveLocalDisplayName();
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null)
                return;

            if (nm.IsServer)
            {
                BroadcastPostMatchChat(displayName, message);
                return;
            }

            using var writer = new FastBufferWriter(256, Allocator.Temp);
            WriteUtf8(writer, displayName);
            WriteUtf8(writer, message);
            nm.CustomMessagingManager.SendNamedMessage(MsgPostMatchChat, NetworkManager.ServerClientId, writer);
        }

        private void HandlePostMatchChatMessage(ulong senderClientId, FastBufferReader reader)
        {
            string displayName = ReadUtf8(reader);
            string message = ReadUtf8(reader);

            if (!IsServer)
            {
                OnPostMatchChat?.Invoke(displayName, message);
                return;
            }

            if (senderClientId != NetworkManager.ServerClientId)
                BroadcastPostMatchChat(displayName, message);
        }

        private void BroadcastPostMatchChat(string displayName, string message)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null)
                return;

            OnPostMatchChat?.Invoke(displayName, message);

            using var writer = new FastBufferWriter(256, Allocator.Temp);
            WriteUtf8(writer, displayName);
            WriteUtf8(writer, message);

            foreach (ulong clientId in nm.ConnectedClientsIds)
            {
                if (clientId == NetworkManager.ServerClientId)
                    continue;
                nm.CustomMessagingManager.SendNamedMessage(MsgPostMatchChat, clientId, writer);
            }
        }

        private static string ResolveLocalDisplayName()
        {
            var udm = UserDataManager.Instance;
            if (udm != null && !string.IsNullOrWhiteSpace(udm.DisplayName))
                return udm.DisplayName;

            if (AuthSession.Instance != null && !string.IsNullOrWhiteSpace(AuthSession.Instance.DisplayName))
                return AuthSession.Instance.DisplayName;

            return "Player";
        }

        private static void WriteUtf8(FastBufferWriter writer, string value)
        {
            value ??= "";
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            writer.WriteValueSafe(bytes.Length);
            if (bytes.Length > 0)
                writer.WriteBytesSafe(bytes);
        }

        private static string ReadUtf8(FastBufferReader reader)
        {
            reader.ReadValueSafe(out int len);
            if (len <= 0)
                return "";
            var bytes = new byte[len];
            reader.ReadBytesSafe(ref bytes, len);
            return Encoding.UTF8.GetString(bytes);
        }

        /// <summary>
        /// Corrutina del Host para iniciar el temporizador oficial de partido cuando el estado pasa a Playing.
        /// </summary>
        private IEnumerator StartHostMatchTimerWhenReady()
        {
            float timeout = 8f;
            GameStateManager gsm = null;
            while (timeout > 0f)
            {
                gsm = FindFirstObjectByType<GameStateManager>();
                if (gsm != null && gsm.CurrentState == MatchState.Playing)
                    break;
                timeout -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                yield return null;
            }

            _durationMinutes = ResolveDurationMinutes();
            float durationSeconds = durationOverrideSeconds > 0f
                ? durationOverrideSeconds
                : _durationMinutes * 60f;

            _matchClock = GetComponent<LocalMatchClock>();
            if (_matchClock == null)
                _matchClock = gameObject.AddComponent<LocalMatchClock>();
            _matchClock.UseUnscaledTime = true;

            _matchTimer = new MatchTimerService();
            _matchTimer.Initialize(_matchClock, durationSeconds);
            _matchTimer.OnMatchEnded += HandleHostTimeExpired;

            GameStateManager.OnGameplayPauseChanged += HandleGameplayPauseForTimer;

            _matchTimer.Start();
            if (gsm != null && gsm.IsGameplayFrozen)
                _matchTimer.Pause();
            _syncedRemainingSeconds.Value = _matchTimer.RemainingSeconds;
            Debug.Log(
                $"[NetworkMatchBootstrapOnline] Timer HOST arrancado. duration={durationSeconds:0}s " +
                $"(minutes={_durationMinutes}, override={durationOverrideSeconds:0})");

            if (_matchClock != null)
                _matchClock.OnTick += HandleMatchClockTickForMusic;
        }

        private void HandleMatchClockTickForMusic(float remainingSeconds)
        {
            if (IsServer)
                _syncedRemainingSeconds.Value = remainingSeconds;
            CapsuleArena.Core.Audio.MusicService.Instance?.NotifyMatchRemainingSeconds(remainingSeconds);
        }

        private float ResolveHudDurationSeconds()
        {
            if (durationOverrideSeconds > 0f)
                return durationOverrideSeconds;
            return ResolveDurationMinutes() * 60f;
        }

        private void StopHostMatchTimer()
        {
            GameStateManager.OnGameplayPauseChanged -= HandleGameplayPauseForTimer;
            if (_matchClock != null)
                _matchClock.OnTick -= HandleMatchClockTickForMusic;
            if (_matchTimer != null)
            {
                _matchTimer.OnMatchEnded -= HandleHostTimeExpired;
                _matchTimer.Dispose();
                _matchTimer = null;
            }
        }

        private void HandleGameplayPauseForTimer(bool paused)
        {
            if (!IsServer || _matchTimer == null || _endBroadcast)
                return;

            if (paused)
                _matchTimer.Pause();
            else
                _matchTimer.Resume();
        }

        /// <summary>
        /// Invocado en el Host cuando el tiempo reglamentario de partido se agota por completo.
        /// </summary>
        private void HandleHostTimeExpired()
        {
            if (!IsServer || _endBroadcast)
                return;

            _endBroadcast = true;

            int teamA = 0;
            int teamB = 0;
            var scores = FindFirstObjectByType<ScoreManager>();
            if (scores != null)
            {
                teamA = scores.ScoreTeamA;
                teamB = scores.ScoreTeamB;
            }

            Debug.Log(
                $"[NetworkMatchBootstrapOnline] Tiempo agotado en HOST. Marcador A={teamA} B={teamB}. " +
                "Aplico local + NamedMessage a guests.");

            BroadcastMatchEndedToGuests(teamA, teamB, _durationMinutes);
            ApplyMatchEndedLocal(teamA, teamB, _durationMinutes);
        }

        private void BroadcastMatchEndedToGuests(int teamAScore, int teamBScore, int durationMinutes)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null)
                return;

            using var writer = new FastBufferWriter(64, Allocator.Temp);
            writer.WriteValueSafe(teamAScore);
            writer.WriteValueSafe(teamBScore);
            writer.WriteValueSafe(durationMinutes);

            int sent = 0;
            foreach (ulong clientId in nm.ConnectedClientsIds)
            {
                if (clientId == NetworkManager.ServerClientId)
                    continue;

                nm.CustomMessagingManager.SendNamedMessage(MsgMatchEnded, clientId, writer);
                sent++;
            }

            Debug.Log($"[NetworkMatchBootstrapOnline] CA_MatchEnded enviado a {sent} guest(s).");
        }

        private void HandleMatchEndedMessage(ulong senderClientId, FastBufferReader reader)
        {
            reader.ReadValueSafe(out int teamAScore);
            reader.ReadValueSafe(out int teamBScore);
            reader.ReadValueSafe(out int durationMinutes);

            Debug.Log(
                $"[NetworkMatchBootstrapOnline] CA_MatchEnded recibido de {senderClientId}. " +
                $"score={teamAScore}-{teamBScore}");

            ApplyMatchEndedLocal(teamAScore, teamBScore, durationMinutes);
        }

        private void ApplyMatchEndedLocal(int teamAScore, int teamBScore, int durationMinutes)
        {
            if (_endAppliedLocal)
                return;
            _endAppliedLocal = true;

            Debug.Log(
                $"[NetworkMatchBootstrapOnline] FIN PARTIDA (cliente local). " +
                $"score={teamAScore}-{teamBScore} duration={durationMinutes}min winner={(teamAScore > teamBScore ? "TeamA" : teamBScore > teamAScore ? "TeamB" : "Draw")}");

            var gsm = FindFirstObjectByType<GameStateManager>();
            if (gsm != null)
                gsm.EndMatch();

            try
            {
                OnlineMatchReportBridge.EnsureInstance()
                    .ApplyNetworkTimeExpired(teamAScore, teamBScore, durationMinutes);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NetworkMatchBootstrapOnline] Error reportando fin de partida online: {ex}");
            }

            OnlineMatchReportEndPanelController.EnsureInstance()
                .Show(teamAScore, teamBScore, durationMinutes);
        }

        private static int ResolveDurationMinutes()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return Mathf.Clamp(MatchConfigStore.Current.matchDurationMinutes, 2, 15);

            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                return Mathf.Clamp(MatchConfigReceiver.Instance.Config.matchDurationMinutes, 2, 15);

            return 2;
        }

        /// <summary>
        /// Inicializa la sincronizaciÃ³n de la pelota segÃºn el rol de red.
        /// </summary>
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

            _ballCollider = _ballRb.GetComponent<Collider>();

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

        /// <summary>
        /// ActualizaciÃ³n periÃ³dica en fÃ­sica fija de la sincronizaciÃ³n del balÃ³n.
        /// </summary>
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
            ulong carrierId = ResolveCurrentBallCarrierClientId();

            if (!force
                && carrierId == _ballCarrierClientId.Value
                && (p - _ballPos.Value).sqrMagnitude < 0.0001f
                && (v - _ballVel.Value).sqrMagnitude < 0.0001f
                && Quaternion.Angle(r, _ballRot.Value) < 0.5f)
                return;

            _ballPos.Value = p;
            _ballRot.Value = r;
            _ballVel.Value = v;
            _ballAngVel.Value = w;
            if (_ballCarrierClientId.Value != carrierId)
                _ballCarrierClientId.Value = carrierId;
            _ballHasPose = true;
        }

        private ulong ResolveCurrentBallCarrierClientId()
        {
            if (_ballController == null || !_ballController.IsCarried)
                return NoCarrierClientId;

            var carrier = _ballController.Carrier;
            if (carrier == null)
                return NoCarrierClientId;

            var netObj = carrier.GetComponentInParent<NetworkObject>();
            return (netObj != null && netObj.IsSpawned) ? netObj.OwnerClientId : NoCarrierClientId;
        }

        private void OnBallCarrierClientIdChanged(ulong previous, ulong current)
        {
            if (IsServer)
                return;
            SyncRemoteBallCarrierState(current);
        }

        private void SyncRemoteBallCarrierState(ulong targetCarrierId)
        {
            if (IsServer)
                return;

            if (_ballCollider == null && _ballRb != null)
                _ballCollider = _ballRb.GetComponent<Collider>();

            if (_appliedRemoteCarrierId == targetCarrierId &&
                (targetCarrierId == NoCarrierClientId || _appliedRemoteCarrierCarry != null))
            {
                return;
            }

            if (_appliedRemoteCarrierCarry != null)
            {
                bool applyCooldown = !GameStateManager.IsFrozenNow;
                var gsm = FindFirstObjectByType<GameStateManager>();
                if (gsm != null && gsm.IsPaused)
                    applyCooldown = false;

                _appliedRemoteCarrierCarry.SetRemoteCarryState(false, _ballCollider, applyCooldown);
                _appliedRemoteCarrierCarry = null;
            }

            _appliedRemoteCarrierId = targetCarrierId;

            if (targetCarrierId == NoCarrierClientId)
                return;

            PlayerMotor carrierMotor = FindPlayerMotor(targetCarrierId);
            var carry = carrierMotor != null ? carrierMotor.GetComponent<PlayerBallCarry>() : null;
            if (carry != null)
            {
                _appliedRemoteCarrierCarry = carry;
                carry.SetRemoteCarryState(true, _ballCollider, applyCooldown: false);
            }
        }

        private void ClearRemoteBallCarrierImmediate()
        {
            if (_appliedRemoteCarrierCarry != null)
            {
                _appliedRemoteCarrierCarry.ClearRemoteCarryStateImmediate();
                _appliedRemoteCarrierCarry = null;
            }
            _appliedRemoteCarrierId = NoCarrierClientId;
        }

        private void ApplyBallState(bool instant)
        {
            // Sincronizar IgnoreCollision con el portador confirmado ANTES de desplazar el balón
            SyncRemoteBallCarrierState(_ballCarrierClientId.Value);

            Vector3 targetPos = _ballPos.Value;
            Quaternion targetRot = _ballRot.Value;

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

        /// <summary>
        /// Fuerza la transmisiÃ³n inmediata del estado actual del balÃ³n hacia la red.
        /// </summary>
        public void ForcePublishBallState()
        {
            if (!IsServer || _ballRb == null) return;
            PublishBallState(force: true);
        }

        /// <summary>
        /// Solicita la aplicaciÃ³n de un golpe sobre el balÃ³n (redirecciona a Host vÃ­a RPC o ejecuta localmente).
        /// </summary>
        public void RequestBallHit(Vector3 direction, float speed, float damage)
        {
            RequestBallHit(direction, speed, damage, (byte)HitType.Light, false);
        }

        /// <summary>
        /// Solicita un golpe o agarre fÃ­sico (Hold-to-Catch) sobre el balÃ³n con tipo de impacto especificado.
        /// </summary>
        public void RequestBallHit(Vector3 direction, float speed, float damage, byte hitType, bool grab, bool preserveTrajectory = false)
        {
            if (!IsSpawned) return;

            if (IsServer)
                ApplyBallHitServer(direction, speed, damage, hitType, grab, preserveTrajectory, NetworkManager.LocalClientId);
            else
                SubmitBallHitServerRpc(direction, speed, damage, hitType, grab, preserveTrajectory);
        }

        /// <summary>
        /// Solicita la liberaciÃ³n o lanzamiento del balÃ³n retenido en la dirección de apuntado del propietario.
        /// </summary>
        public void RequestBallCarryRelease(Vector3 aimDirection)
        {
            if (!IsSpawned) return;

            if (IsServer)
                ApplyBallCarryRelease(NetworkManager.LocalClientId, aimDirection);
            else
                SubmitBallCarryReleaseServerRpc(aimDirection);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitBallHitServerRpc(Vector3 direction, float speed, float damage, byte hitType, bool grab, bool preserveTrajectory = false, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            ApplyBallHitServer(direction, speed, damage, hitType, grab, preserveTrajectory, sender);
        }

        private void ApplyBallHitServer(Vector3 direction, float speed, float damage, byte hitType, bool grab, bool preserveTrajectory, ulong senderClientId)
        {
            PlayerMotor hitter = FindPlayerMotor(senderClientId);
            if (_ballController != null)
                _ballController.ApplyHitLocal(direction, speed, damage, (HitType)hitType, hitter, grab, preserveTrajectory);
            else if (_ballRb != null)
            {
                if (direction.sqrMagnitude < 0.0001f) direction = Vector3.forward;
                direction.Normalize();
                _ballRb.linearVelocity = direction * speed;
            }

            PublishBallState(force: true);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitBallCarryReleaseServerRpc(Vector3 aimDirection, RpcParams rpcParams = default)
        {
            ApplyBallCarryRelease(rpcParams.Receive.SenderClientId, aimDirection);
        }

        private void ApplyBallCarryRelease(ulong senderClientId, Vector3 aimDirection)
        {
            PlayerMotor hitter = FindPlayerMotor(senderClientId);
            var carry = hitter != null ? hitter.GetComponent<PlayerBallCarry>() : null;
            if (carry == null || !carry.IsHolding)
                return;

            carry.NetworkReleaseThrow(aimDirection);
            PublishBallState(force: true);
        }

        private static PlayerMotor FindPlayerMotor(ulong clientId)
        {
            var identities = UnityEngine.Object.FindObjectsByType<NetworkPlayerIdentity>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < identities.Length; i++)
            {
                var id = identities[i];
                if (id == null || !id.IsSpawned)
                    continue;
                if (id.OwnerClientId != clientId)
                    continue;
                return id.GetComponentInChildren<PlayerMotor>();
            }

            return null;
        }

        /// <summary>
        /// Difunde a todos los participantes el efecto audiovisual de aparición/respawn de la pelota.
        /// </summary>
        public void NotifyBallRespawnFx(Vector3 pos)
        {
            if (!IsServer)
                return;
            PlayBallRespawnFxClientRpc(pos);
        }

        [ClientRpc]
        private void PlayBallRespawnFxClientRpc(Vector3 pos)
        {
            var ballRespawn = BallRespawnManager.Instance != null
                ? BallRespawnManager.Instance
                : FindFirstObjectByType<BallRespawnManager>();
            if (ballRespawn != null)
                ballRespawn.PlayRespawnFx(pos);
        }

        /// <summary>
        /// Difunde el sonido de voz de quejido o daÃ±o del jugador a todos los clientes.
        /// </summary>
        public void NotifyPlayerHitVoice(bool woman)
        {
            if (!IsServer)
                return;
            PlayPlayerHitVoiceClientRpc(woman);
        }

        [ClientRpc]
        private void PlayPlayerHitVoiceClientRpc(bool woman)
        {
            SfxService.EnsureInstance().PlayHitVoice(woman);
        }

        /// <summary>
        /// Difunde el evento de gol anotado por un equipo hacia todos los clientes para activar el kickoff.
        /// </summary>
        public void BroadcastGoal(Gameplay.Match.Team team)
        {
            if (!IsServer) return;
            NotifyGoalKickoffClientRpc((byte)team);
        }

        [ClientRpc]
        private void NotifyGoalKickoffClientRpc(byte teamByte)
        {
            if (IsServer) return;

            var gsm = FindFirstObjectByType<GameStateManager>();
            if (gsm == null)
            {
                Debug.LogError("[NetworkMatchBootstrapOnline] GameStateManager no encontrado en cliente para kickoff de gol.");
                return;
            }

            gsm.TriggerGoalKickoffFromNetwork((Gameplay.Match.Team)teamByte);
        }

        private void ApplyMatchModeLocally(Gameplay.Match.MatchMode mode)
        {
            Gameplay.Match.MatchRuntime.Mode = mode;

            if (arenaConfigurator != null)
                arenaConfigurator.Apply(mode);

            var ballRespawn = FindFirstObjectByType<BallRespawnManager>();
            if (ballRespawn != null)
                ballRespawn.CacheSpawnsForMode(mode);
        }

        [ClientRpc]
        private void SyncMatchModeClientRpc(byte modeByte)
        {
            if (IsServer) return;
            ApplyMatchModeLocally((Gameplay.Match.MatchMode)modeByte);
            Debug.Log($"[NetworkMatchBootstrapOnline] Match mode synced on client -> {(Gameplay.Match.MatchMode)modeByte}");
        }

        private static Transform ResolveLeafSpawn(Transform teamRoot)
        {
            return Gameplay.Match.PlayerRespawnManager.Resolve1v1SpawnPoint(teamRoot);
        }

        /// <summary>
        /// Corrutina del Host para instanciar a los jugadores tras un frame de espera para permitir la configuraciÃ³n de la arena.
        /// </summary>
        private IEnumerator SpawnAfterOneFrame()
        {
            yield return null;
            yield return null;

            DestroyOrphanOfflinePlayers();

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

            var matchMode = (mode == OnlineQueueMode.TwoVsTwo)
                ? Gameplay.Match.MatchMode.TwoVsTwo
                : Gameplay.Match.MatchMode.OneVsOne;

            ApplyMatchModeLocally(matchMode);
            SyncMatchModeClientRpc((byte)matchMode);

            var catalog = modelCatalog != null ? modelCatalog : CapsuleModelCatalog.LoadDefault();
            GameObject fallbackPrefab = playerPrefabOverride != null
                ? playerPrefabOverride
                : nm.NetworkConfig.PlayerPrefab;

            if (fallbackPrefab == null && (catalog == null || !catalog.TryResolve(UserProfile.DefaultModelId, out fallbackPrefab)))
            {
                Debug.LogError("[NetworkMatchBootstrapOnline] No hay prefab de jugador (override / NetworkConfig / catÃ¡logo).");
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

                Quaternion facing = Gameplay.Match.PlayerRespawnManager.ResolveSpawnFacing(spawn);
                GameObject go = Instantiate(prefabGO, spawn.position, facing);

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

                var identity = go.GetComponent<NetworkPlayerIdentity>();
                if (identity != null)
                {
                    identity.TeamValue.Value = (int)team;
                    identity.SlotValue.Value = slot;
                    identity.ModelIdValue.Value = new FixedString64Bytes(modelId);
                }

                Debug.Log($"[NetworkMatchBootstrapOnline] Spawned clientId={clientId} modelId={modelId} prefab={prefabGO.name} -> team={team} slot={slot} spawn={spawn.name}");
            }

            if (mode == OnlineQueueMode.OneVsOne)
            {
                var (spawnA, _, _) = ResolveSpawn(mode, 0);
                var (spawnB, _, _) = ResolveSpawn(mode, 1);
                var respawnMgr = FindFirstObjectByType<Gameplay.Match.PlayerRespawnManager>();
                if (respawnMgr != null && spawnA != null && spawnB != null)
                {
                    respawnMgr.RegisterLocal1v1Spawns(spawnA, spawnB);
                    respawnMgr.RefreshPlayers();
                    Debug.Log(
                        $"[NetworkMatchBootstrapOnline] Respawn 1v1 registrado A={spawnA.name}@{spawnA.position} B={spawnB.name}@{spawnB.position}");
                }
            }

            if (_ballRb != null)
                NotifyBallRespawnFx(_ballRb.position);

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

            if (i == 0) return (ResolveLeafSpawn(teamA_1v1), Gameplay.Match.Team.TeamA, 0);
            return (ResolveLeafSpawn(teamB_1v1), Gameplay.Match.Team.TeamB, 0);
        }
    }
}