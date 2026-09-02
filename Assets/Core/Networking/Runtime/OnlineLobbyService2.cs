using CapsuleArena.Core.Auth;
using CapsuleArena.Core.Networking.Models;
using CapsuleArena.Core.Networking.Runtime.Relay;
using CapsuleArena.Core.Networking.Runtime.Utils;
using CapsuleArena.Core.Networking.Runtime.PreMatch;
using CapsuleArena.Core.Networking.Session;
using CapsuleArena.Core.Profile;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections;
using System.Collections.Generic;

namespace CapsuleArena.Core.Networking.Runtime
{
    public enum OnlineLobbyState2
    {
        Idle,
        Hosting,
        Joining,
        InLobby,
        PreMatch,
        InMatch,
        Error
    }

    /// <summary>
    /// Lobby online + teardown Fase 7.5 (leave, host perdido, heartbeat).
    /// </summary>
    public sealed class OnlineLobbyService2 : MonoBehaviour
    {
        public static OnlineLobbyService2 Instance { get; private set; }

        private const string MsgGuestAbandon = "CA_SESS_GUEST_ABANDON";
        private const string MsgHostClosing = "CA_SESS_HOST_CLOSING";
        private const float HeartbeatIntervalSeconds = 10f;

        [Header("Runtime")]
        [SerializeField] private OnlineLobbyState2 state = OnlineLobbyState2.Idle;
        [SerializeField] private RoomDescriptor currentRoom;
        [SerializeField] private string lastError;

        public OnlineLobbyState2 State => state;
        public RoomDescriptor CurrentRoom => currentRoom;
        public string LastError => lastError;

        public event Action<OnlineLobbyState2> OnStateChanged;
        public event Action<IReadOnlyList<RoomDescriptor>> OnRoomListChanged;
        public event Action<string> OnError;

        [Header("Scenes")]
        [SerializeField] private string onlineMatchSceneName = "SceneOnlineMatch";
        [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";

        [Header("Pre-Match (Fase C)")]
        [SerializeField] private bool usePreMatchRoom = true;

        private bool _hooked;
        private bool _leaveMessagingHooked;
        private bool _preMatchStarted;
        private bool _tearingDown;
        private Coroutine _heartbeatRoutine;

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            AccountApiClient.EnsureInstance();
            SetState(OnlineLobbyState2.Idle);
        }

        private void OnEnable()
        {
            HookNetcode();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            UnhookNetcode();
            UnhookLeaveMessaging();
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            StopHeartbeat();
            if (Instance == this)
                Instance = null;
        }

        private void HookNetcode()
        {
            if (_hooked) return;

            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.OnClientConnectedCallback += HandleClientConnected;
            nm.OnClientDisconnectCallback += HandleClientDisconnected;
            _hooked = true;
        }

        private void UnhookNetcode()
        {
            if (!_hooked) return;

            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                _hooked = false;
                return;
            }

            nm.OnClientConnectedCallback -= HandleClientConnected;
            nm.OnClientDisconnectCallback -= HandleClientDisconnected;
            _hooked = false;
        }

        private void HookLeaveMessaging()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null || _leaveMessagingHooked)
                return;

            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgGuestAbandon, HandleGuestAbandonMessage);
            nm.CustomMessagingManager.RegisterNamedMessageHandler(MsgHostClosing, HandleHostClosingMessage);
            _leaveMessagingHooked = true;
        }

        private void UnhookLeaveMessaging()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null || !_leaveMessagingHooked)
            {
                _leaveMessagingHooked = false;
                return;
            }

            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgGuestAbandon);
            nm.CustomMessagingManager.UnregisterNamedMessageHandler(MsgHostClosing);
            _leaveMessagingHooked = false;
        }

        // ---- Directory API (for UI) ----
        public void RefreshRooms(OnlineQueueMode modeFilter)
        {
            StartCoroutine(RefreshRoomsRoutine(modeFilter));
        }

        private IEnumerator RefreshRoomsRoutine(OnlineQueueMode modeFilter)
        {
            if (!TryGetToken(out string token, out string authError))
            {
                Fail(authError);
                yield break;
            }

            bool done = false;
            AccountApiResult<RoomListResponseDto> result = null;
            AccountApiClient.EnsureInstance().ListRooms(token, r =>
            {
                result = r;
                done = true;
            });

            while (!done)
                yield return null;

            if (result == null || !result.ok)
            {
                lastError = result != null ? result.userMessage : "No se pudieron listar las salas.";
                OnError?.Invoke(lastError);
                OnRoomListChanged?.Invoke(new List<RoomDescriptor>());
                yield break;
            }

            var filtered = new List<RoomDescriptor>();
            var rooms = result.data != null ? result.data.rooms : null;
            if (rooms != null)
            {
                for (int i = 0; i < rooms.Length; i++)
                {
                    var descriptor = ToDescriptor(rooms[i]);
                    if (descriptor != null && descriptor.mode == modeFilter)
                        filtered.Add(descriptor);
                }
            }

            Debug.Log($"[OnlineLobbyService2] RefreshRooms modeFilter={modeFilter} rooms={filtered.Count}");
            OnRoomListChanged?.Invoke(filtered);
        }

        // ---- Host Flow ----
        public void CreateAndHost(string matchName, OnlineQueueMode mode, string password)
        {
            StartCoroutine(CreateAndHostRoutine(matchName, mode, password));
        }

        private IEnumerator CreateAndHostRoutine(string matchName, OnlineQueueMode mode, string password)
        {
            if (NetworkSessionManager.Instance == null)
            {
                Fail("NetworkSessionManager not available.");
                yield break;
            }

            if (string.IsNullOrWhiteSpace(matchName))
            {
                Fail("Match name required.");
                yield break;
            }

            if (!TryGetToken(out string token, out string authError))
            {
                Fail(authError);
                yield break;
            }

            if (NetworkSessionManager.Instance != null &&
                NetworkManager.Singleton != null &&
                NetworkManager.Singleton.IsListening)
            {
                NetworkSessionManager.Instance.Shutdown();
            }

            SetState(OnlineLobbyState2.Hosting);
            _preMatchStarted = false;
            _tearingDown = false;

            string trimmedName = matchName.Trim();
            string hostPassword = password ?? "";
            int maxPlayers = (int)mode;

            string hostAddress;
            ushort hostPort;
            bool bindLan;
            bool relayDone = false;
            bool relayOk = false;
            string relayJoin = null;
            string relayError = null;

            yield return UnityRelaySession.CreateHostAllocation(maxPlayers, (ok, joinCode, error) =>
            {
                relayDone = true;
                relayOk = ok;
                relayJoin = joinCode;
                relayError = error;
            });

            while (!relayDone)
                yield return null;

            if (relayOk && !string.IsNullOrWhiteSpace(relayJoin))
            {
                hostAddress = UnityRelaySession.FormatAddress(relayJoin);
                // El backend exige port >= 1; Relay no usa UDP local. 7777 es placeholder.
                hostPort = 7777;
                bindLan = false;
                Debug.Log($"[OnlineLobbyService2] Relay host listo. {hostAddress}");
            }
            else
            {
                Debug.LogWarning(
                    $"[OnlineLobbyService2] Relay no disponible ({relayError}). Fallback LAN.");

                if (!PortUtility.TryFindFreeUdpPort(7777, 50, out var freePort))
                {
                    Fail("No free UDP ports found in range 7777-7826.");
                    yield break;
                }

                hostAddress = PortUtility.GetAdvertisedLanAddress();
                hostPort = freePort;
                bindLan = true;
            }

            if (!TryGetToken(out token, out authError))
            {
                Fail(authError);
                yield break;
            }

            var body = new CreateRoomRequestDto
            {
                name = trimmedName,
                maxPlayers = maxPlayers,
                password = hostPassword,
                address = hostAddress,
                port = hostPort
            };

            bool done = false;
            AccountApiResult<RoomResponseDto> result = null;
            AccountApiClient.EnsureInstance().CreateRoom(token, body, r =>
            {
                result = r;
                done = true;
            });

            while (!done)
                yield return null;

            if (result == null || !result.ok || result.data == null || result.data.room == null)
            {
                Fail(result != null ? result.userMessage : "No se pudo crear la sala en el servidor.");
                yield break;
            }

            currentRoom = ToDescriptor(result.data.room);
            string roomId = currentRoom.roomId;

            bool okHost = NetworkSessionManager.Instance.StartHostWithPassword(hostPassword, hostPort, bindLan);
            if (!okHost)
            {
                AccountApiClient.EnsureInstance().DeleteRoom(token, roomId, _ => { });
                currentRoom = null;
                Fail(
                    bindLan
                        ? $"Failed to start host on {hostAddress}:{hostPort}. " +
                          "The port may already be in use or Netcode failed to initialize the transport. " +
                          "The room entry was rolled back."
                        : "Failed to start host on Unity Relay. The room entry was rolled back.");
                yield break;
            }

            HookNetcode();
            OnlinePreMatchService.EnsureInstance().PrepareForNetworkSession();
            HookLeaveMessaging();
            StartHeartbeat();

            Debug.Log($"[OnlineLobbyService2] Host room published. needed={currentRoom.maxPlayers} {hostAddress}:{currentRoom.port}");
            SetState(OnlineLobbyState2.InLobby);
        }

        // ---- Join Flow ----
        public void JoinSelectedRoom(RoomDescriptor room, string password)
        {
            StartCoroutine(JoinSelectedRoomRoutine(room, password));
        }

        private IEnumerator JoinSelectedRoomRoutine(RoomDescriptor room, string password)
        {
            if (NetworkSessionManager.Instance == null)
            {
                Fail("NetworkSessionManager not available.");
                yield break;
            }

            if (room == null)
            {
                Fail("No room selected.");
                yield break;
            }

            if (!TryGetToken(out string token, out string authError))
            {
                Fail(authError);
                yield break;
            }

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsClient && (nm.IsConnectedClient || nm.IsListening))
            {
                Debug.Log("[OnlineLobbyService2] Join ignored: already connected as client.");
                if (State == OnlineLobbyState2.Joining || State == OnlineLobbyState2.Error || State == OnlineLobbyState2.Idle)
                    SetState(OnlineLobbyState2.InLobby);

                OnlinePreMatchService.EnsureInstance().NotifyLocalClientConnected();
                yield break;
            }

            if (room.requiresPassword && string.IsNullOrWhiteSpace(password))
            {
                Fail("Password required for this room.");
                yield break;
            }

            SetState(OnlineLobbyState2.Joining);
            _preMatchStarted = false;
            _tearingDown = false;

            if (NetworkSessionManager.Instance != null &&
                NetworkManager.Singleton != null &&
                NetworkManager.Singleton.IsListening)
            {
                NetworkSessionManager.Instance.Shutdown();
            }

            bool done = false;
            AccountApiResult<RoomResponseDto> result = null;
            AccountApiClient.EnsureInstance().JoinRoom(token, room.roomId, password ?? "", r =>
            {
                result = r;
                done = true;
            });

            while (!done)
                yield return null;

            if (result == null || !result.ok || result.data == null || result.data.room == null)
            {
                Fail(result != null ? result.userMessage : "Failed to join room (full / closed). If you see ghost rooms, Refresh again or recreate the host room.");
                yield break;
            }

            currentRoom = ToDescriptor(result.data.room);

            HookNetcode();
            OnlinePreMatchService.EnsureInstance().PrepareForNetworkSession();

            bool useRelay = UnityRelaySession.TryGetJoinCode(currentRoom.address, out string joinCode);
            bool netOk;
            if (useRelay)
            {
                bool joinDone = false;
                bool joinOk = false;
                string joinErr = null;
                yield return UnityRelaySession.JoinAllocation(joinCode, (ok, _, error) =>
                {
                    joinDone = true;
                    joinOk = ok;
                    joinErr = error;
                });
                while (!joinDone)
                    yield return null;

                if (!joinOk)
                {
                    AccountApiClient.EnsureInstance().LeaveRoom(token, currentRoom.roomId, _ => { });
                    currentRoom = null;
                    Fail("No se pudo unir al Relay: " + (joinErr ?? "error desconocido") +
                         ". Activa Relay y Anonymous Auth en el dashboard de Unity.");
                    yield break;
                }

                netOk = NetworkSessionManager.Instance.StartClientWithPassword(password ?? "", currentRoom.address, currentRoom.port, configureEndpoint: false);
            }
            else
            {
                netOk = NetworkSessionManager.Instance.StartClientWithPassword(password ?? "", currentRoom.address, currentRoom.port);
            }

            if (!netOk)
            {
                AccountApiClient.EnsureInstance().LeaveRoom(token, currentRoom.roomId, _ => { });
                currentRoom = null;
                Fail("Failed to start client.");
                yield break;
            }

            // StartClient solo arranca el intento; hay que esperar la conexión real.
            float connectTimeoutSeconds = useRelay ? 25f : 12f;
            float elapsed = 0f;
            while (elapsed < connectTimeoutSeconds)
            {
                var nmWait = NetworkManager.Singleton;
                if (nmWait != null && nmWait.IsConnectedClient)
                    break;

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            var nmAfter = NetworkManager.Singleton;
            if (nmAfter == null || !nmAfter.IsConnectedClient)
            {
                string endpoint = useRelay
                    ? currentRoom.address
                    : $"{currentRoom.address}:{currentRoom.port}";
                string roomId = currentRoom.roomId;
                NetworkSessionManager.Instance.Shutdown();
                AccountApiClient.EnsureInstance().LeaveRoom(token, roomId, _ => { });
                currentRoom = null;
                Fail(
                    $"No se pudo conectar al host en {endpoint}. " +
                    (useRelay
                        ? "Comprueba Unity Relay (dashboard), el join code y que el host sigue en lobby."
                        : "Comprueba que el host sigue en lobby, misma LAN, contraseña Netcode y firewall UDP."));
                yield break;
            }

            OnlinePreMatchService.EnsureInstance().NotifyLocalClientConnected();
            HookLeaveMessaging();

            SetState(OnlineLobbyState2.InLobby);
        }

        /// <summary>Salida genérica legacy (decrementa jugadores). Preferir RequestLeave.</summary>
        public void LeaveLobby()
        {
            RequestLeave();
        }

        /// <summary>
        /// Fase 7.5: salir de Lobby / PreMatch / Match (host o guest).
        /// </summary>
        public void RequestLeave()
        {
            if (_tearingDown)
                return;

            if (State == OnlineLobbyState2.InMatch)
            {
                CapsuleArena.Core.Networking.Runtime.MatchReports.OnlineMatchReportBridge.EnsureInstance()
                    .ReportAbandonFromLeave();
            }

            var nm = NetworkManager.Singleton;
            bool isServer = nm != null && nm.IsServer;

            if (isServer)
            {
                TeardownAsHost(notifyClients: true, feedbackMessage: null);
            }
            else
            {
                StartCoroutine(ClientLeaveRoutine());
            }
        }

        private IEnumerator ClientLeaveRoutine()
        {
            if (_tearingDown) yield break;
            _tearingDown = true;

            NotifyHostGuestAbandon();
            yield return new WaitForSecondsRealtime(0.2f);
            FinishClientTeardown("Has abandonado la partida.");
        }

        // ---- Heartbeat ----
        private void StartHeartbeat()
        {
            StopHeartbeat();
            _heartbeatRoutine = StartCoroutine(HeartbeatLoop());
        }

        private void StopHeartbeat()
        {
            if (_heartbeatRoutine != null)
            {
                StopCoroutine(_heartbeatRoutine);
                _heartbeatRoutine = null;
            }
        }

        private IEnumerator HeartbeatLoop()
        {
            var wait = new WaitForSecondsRealtime(HeartbeatIntervalSeconds);
            while (currentRoom != null && !_tearingDown)
            {
                var nm = NetworkManager.Singleton;
                    if (nm != null && nm.IsServer && !string.IsNullOrEmpty(currentRoom.roomId))
                    {
                        if (TryGetToken(out string token, out _))
                            AccountApiClient.EnsureInstance().HeartbeatRoom(token, currentRoom.roomId, _ => { });
                    }

                yield return wait;
            }
        }

        // ---- Disconnect ----
        private void HandleClientConnected(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            Debug.Log($"[OnlineLobbyService2] ClientConnected id={clientId} IsServer={nm.IsServer} Connected={nm.ConnectedClients.Count} scene={SceneManager.GetActiveScene().name}");

            if (!nm.IsServer)
            {
                OnlinePreMatchService.EnsureInstance().NotifyLocalClientConnected();
                return;
            }

            if (State != OnlineLobbyState2.InLobby && State != OnlineLobbyState2.PreMatch) return;
            if (CurrentRoom == null) return;

            int needed = CurrentRoom.maxPlayers;
            int connected = nm.ConnectedClients.Count;

            Debug.Log($"[OnlineLobbyService2] Connected={connected}/{needed} (room={CurrentRoom.roomId})");

            if (connected < needed)
                return;

            if (usePreMatchRoom)
            {
                var pre = OnlinePreMatchService.EnsureInstance();

                if (_preMatchStarted)
                {
                    pre.InviteClientToPreMatch(clientId);
                    return;
                }

                _preMatchStarted = true;

                Debug.Log($"[OnlineLobbyService2] Lobby full -> entering PreMatch (scene later={onlineMatchSceneName})");
                SetState(OnlineLobbyState2.PreMatch);
                pre.BeginPreMatchAsHost(onlineMatchSceneName);
            }
            else
            {
                Debug.Log($"[OnlineLobbyService2] Starting match -> Netcode LoadScene({onlineMatchSceneName})");
                SetState(OnlineLobbyState2.InMatch);
                nm.SceneManager.LoadScene(onlineMatchSceneName, LoadSceneMode.Single);
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (_tearingDown)
                return;

            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            Debug.Log($"[OnlineLobbyService2] ClientDisconnected id={clientId} IsServer={nm.IsServer} scene={SceneManager.GetActiveScene().name}");

            // Cliente perdió al host / servidor
            if (!nm.IsServer)
            {
                TeardownAsClient("Host perdido");
                return;
            }

            // Host: se fue un guest (1v1 => cancelar)
            if (currentRoom != null && currentRoom.maxPlayers <= 2)
            {
                string name = ResolveDisplayName(clientId);
                string msg = string.IsNullOrWhiteSpace(name) || name.StartsWith("Player ", StringComparison.Ordinal)
                    ? "Rival desconectado"
                    : $"{name} abandonó la partida";

                TeardownAsHost(notifyClients: false, feedbackMessage: msg);
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == onlineMatchSceneName && currentRoom != null && !_tearingDown)
            {
                SetState(OnlineLobbyState2.InMatch);
                CapsuleArena.Core.Networking.Runtime.MatchReports.OnlineMatchReportBridge.EnsureInstance()
                    .BeginOnlineMatch(currentRoom.roomId);
            }

            if (scene.name == mainMenuSceneName)
            {
                RestoreMenuCursor();
                CapsuleArena.UI.Networking.OnlineMatchReportEndPanelController.ReleasePreservedPanel();
                if (OnlineLeaveFeedback.HasPending)
                    EnsureLeaveBanner();
            }
        }

        private static void EnsureLeaveBanner()
        {
            if (UnityEngine.Object.FindFirstObjectByType<CapsuleArena.UI.Networking.OnlineLeaveBannerPresenter>() != null)
                return;

            var go = new GameObject("OnlineLeaveBanner");
            go.AddComponent<CapsuleArena.UI.Networking.OnlineLeaveBannerPresenter>();
        }

        // ---- Leave messaging ----
        private void NotifyHostGuestAbandon()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null || !nm.IsClient)
                return;

            string name = GetLocalDisplayName();
            var writer = new FastBufferWriter(128, Allocator.Temp);
            try
            {
                WriteString(writer, name);
                nm.CustomMessagingManager.SendNamedMessage(MsgGuestAbandon, NetworkManager.ServerClientId, writer);
            }
            finally
            {
                writer.Dispose();
            }
        }

        private void NotifyClientsHostClosing()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null)
                return;

            var writer = new FastBufferWriter(8, Allocator.Temp);
            try
            {
                foreach (var id in nm.ConnectedClientsIds)
                {
                    if (id == nm.LocalClientId) continue;
                    nm.CustomMessagingManager.SendNamedMessage(MsgHostClosing, id, writer);
                }
            }
            finally
            {
                writer.Dispose();
            }
        }

        private void HandleGuestAbandonMessage(ulong senderId, FastBufferReader reader)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer || _tearingDown)
                return;

            string name = ReadString(reader);
            string msg = string.IsNullOrWhiteSpace(name)
                ? "Un jugador abandonó la partida"
                : $"{name} abandonó la partida";

            Debug.Log($"[OnlineLobbyService2] Guest abandon from {senderId}: {msg}");
            TeardownAsHost(notifyClients: false, feedbackMessage: msg);
        }

        private void HandleHostClosingMessage(ulong senderId, FastBufferReader reader)
        {
            if (_tearingDown) return;
            Debug.Log("[OnlineLobbyService2] Host closing message received");
            TeardownAsClient("Host perdido");
        }

        // ---- Teardown ----
        private void TeardownAsHost(bool notifyClients, string feedbackMessage)
        {
            if (_tearingDown) return;
            _tearingDown = true;

            if (notifyClients)
            {
                StartCoroutine(HostLeaveRoutine(feedbackMessage));
                return;
            }

            FinishHostTeardown(feedbackMessage);
        }

        private IEnumerator HostLeaveRoutine(string feedbackMessage)
        {
            NotifyClientsHostClosing();
            yield return new WaitForSecondsRealtime(0.15f);
            FinishHostTeardown(feedbackMessage);
        }

        private void FinishHostTeardown(string feedbackMessage)
        {
            StopHeartbeat();

            if (!string.IsNullOrWhiteSpace(feedbackMessage))
                OnlineLeaveFeedback.Set(feedbackMessage);

            if (currentRoom != null && !string.IsNullOrEmpty(currentRoom.roomId))
            {
                if (TryGetToken(out string token, out _))
                    AccountApiClient.EnsureInstance().DeleteRoom(token, currentRoom.roomId, _ => { });
                Debug.Log($"[OnlineLobbyService2] Host DeleteRoom {currentRoom.roomId}");
            }

            currentRoom = null;
            _preMatchStarted = false;
            OnlinePreMatchService.Instance?.NotifyNetworkSessionEnded();
            UnhookLeaveMessaging();

            Time.timeScale = 1f;
            RestoreMenuCursor();
            NetworkSessionManager.Instance?.Shutdown();
            SetState(OnlineLobbyState2.Idle);

            LoadMainMenu();
        }

        private void TeardownAsClient(string feedbackMessage)
        {
            if (_tearingDown) return;
            _tearingDown = true;
            FinishClientTeardown(feedbackMessage);
        }

        private void FinishClientTeardown(string feedbackMessage)
        {
            StopHeartbeat();

            if (!string.IsNullOrWhiteSpace(feedbackMessage))
                OnlineLeaveFeedback.Set(feedbackMessage);

            // Guest no borra la sala: el host DeleteRoom o stale 60s.
            if (currentRoom != null && !string.IsNullOrEmpty(currentRoom.roomId))
            {
                if (TryGetToken(out string token, out _))
                    AccountApiClient.EnsureInstance().LeaveRoom(token, currentRoom.roomId, _ => { });
            }

            currentRoom = null;
            _preMatchStarted = false;
            OnlinePreMatchService.Instance?.NotifyNetworkSessionEnded();
            UnhookLeaveMessaging();

            Time.timeScale = 1f;
            RestoreMenuCursor();
            NetworkSessionManager.Instance?.Shutdown();
            SetState(OnlineLobbyState2.Idle);

            LoadMainMenu();
        }

        private void LoadMainMenu()
        {
            RestoreMenuCursor();

            string scene = string.IsNullOrWhiteSpace(mainMenuSceneName) ? "Scene_MainMenu" : mainMenuSceneName;
            if (SceneManager.GetActiveScene().name == scene)
            {
                if (!CapsuleArena.UI.Networking.OnlineMatchReportEndPanelController.IsPanelAvailableInScene())
                    SceneManager.LoadScene(scene);
                else
                    EnsureLeaveBanner();
                return;
            }

            SceneManager.LoadScene(scene);
        }

        /// <summary>
        /// Tras partida online el cursor suele quedar Locked/invisible (CameraController / pause).
        /// El menú necesita ratón visible.
        /// </summary>
        public static void RestoreMenuCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private static bool TryGetToken(out string token, out string error)
        {
            token = null;
            error = null;
            if (AuthSession.Instance == null || !AuthSession.Instance.IsAuthenticated)
            {
                error = "Inicia sesión para jugar online.";
                return false;
            }

            token = AuthSession.Instance.Token;
            return true;
        }

        private static RoomDescriptor ToDescriptor(RoomDto dto)
        {
            if (dto == null)
                return null;

            int max = dto.maxPlayers == 4 ? 4 : 2;
            string address = string.IsNullOrWhiteSpace(dto.address) ? "127.0.0.1" : dto.address;
            ushort port;
            if (UnityRelaySession.IsRelayAddress(address))
                port = 0;
            else if (dto.port <= 0 || dto.port > 65535)
                port = 7777;
            else
                port = (ushort)dto.port;

            return new RoomDescriptor
            {
                roomId = dto.id,
                matchName = dto.name,
                mode = max == 4 ? OnlineQueueMode.TwoVsTwo : OnlineQueueMode.OneVsOne,
                requiresPassword = dto.requiresPassword,
                maxPlayers = max,
                currentPlayers = dto.currentPlayers,
                inProgress = dto.inProgress,
                address = string.IsNullOrWhiteSpace(dto.address) ? "127.0.0.1" : dto.address,
                port = port
            };
        }

        private void Fail(string msg)
        {
            lastError = msg;
            SetState(OnlineLobbyState2.Error);
            OnError?.Invoke(msg);
            Debug.LogWarning($"[OnlineLobbyService2] {msg}");
        }

        private void SetState(OnlineLobbyState2 newState)
        {
            if (state == newState) return;
            state = newState;
            OnStateChanged?.Invoke(state);
        }

        private static string GetLocalDisplayName()
        {
            var data = UserDataManager.EnsureInstance();
            if (!data.IsLoaded)
                data.LoadOrCreateForCurrentUser();
            if (!string.IsNullOrWhiteSpace(data.DisplayName))
                return data.DisplayName;
            return "Player";
        }

        private static string ResolveDisplayName(ulong clientId)
        {
            var pre = OnlinePreMatchService.Instance;
            if (pre?.Roster != null)
            {
                for (int i = 0; i < pre.Roster.Count; i++)
                {
                    var s = pre.Roster[i];
                    if (s != null && s.occupied && s.clientId == clientId && !string.IsNullOrWhiteSpace(s.displayName))
                        return s.displayName;
                }
            }

            return $"Player {clientId}";
        }

        private static void WriteString(FastBufferWriter writer, string value)
        {
            string v = value ?? "";
            writer.WriteValueSafe((ushort)v.Length);
            for (int i = 0; i < v.Length; i++)
                writer.WriteValueSafe(v[i]);
        }

        private static string ReadString(FastBufferReader reader)
        {
            reader.ReadValueSafe(out ushort len);
            if (len == 0) return "";
            var chars = new char[len];
            for (int i = 0; i < len; i++)
            {
                reader.ReadValueSafe(out char c);
                chars[i] = c;
            }
            return new string(chars);
        }
    }
}
