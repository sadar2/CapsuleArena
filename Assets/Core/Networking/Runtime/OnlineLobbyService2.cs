using CapsuleArena.Core.Networking.Models;
using CapsuleArena.Core.Networking.Runtime.Utils;
using CapsuleArena.Core.Networking.Runtime.PreMatch;
using CapsuleArena.Core.Networking.Services;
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

        [Header("Dependencies")]
        [SerializeField] private bool useMockDirectory = false;

        private IRoomDirectory _directory;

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

            _directory = useMockDirectory ? new MockRoomDirectory() : new SharedFileRoomDirectory();
            SetState(OnlineLobbyState2.Idle);

            // Limpia salas fantasma al arrancar
            _directory.GetOpenRooms();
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
            var rooms = _directory.GetOpenRooms();
            Debug.Log($"[OnlineLobbyService2] RefreshRooms modeFilter={modeFilter} roomsTotal={rooms.Count}");

            var filtered = new List<RoomDescriptor>();
            foreach (var r in rooms)
                if (r.mode == modeFilter)
                    filtered.Add(r);

            OnRoomListChanged?.Invoke(filtered);
        }

        // ---- Host Flow ----
        public bool CreateAndHost(string matchName, OnlineQueueMode mode, string password)
        {
            if (NetworkSessionManager.Instance == null)
            {
                Fail("NetworkSessionManager not available.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(matchName))
            {
                Fail("Match name required.");
                return false;
            }

            SetState(OnlineLobbyState2.Hosting);
            _preMatchStarted = false;
            _tearingDown = false;

            if (!PortUtility.TryFindFreeUdpPort(7777, 50, out var freePort))
            {
                Fail("No free UDP ports found in range 7777-7826.");
                return false;
            }

            const string hostAddress = "127.0.0.1";
            string trimmedName = matchName.Trim();
            string hostPassword = password ?? "";

            if (_directory is SharedFileRoomDirectory shared)
            {
                currentRoom = shared.CreateRoom(trimmedName, mode, hostPassword, hostAddress, freePort);
            }
            else
            {
                currentRoom = _directory.CreateRoom(trimmedName, mode, hostPassword);
                currentRoom.address = hostAddress;
                currentRoom.port = freePort;
            }

            string roomId = currentRoom.roomId;

            bool ok = NetworkSessionManager.Instance.StartHostWithPassword(hostPassword, freePort);
            if (!ok)
            {
                _directory.DeleteRoom(roomId);
                currentRoom = null;

                Fail(
                    $"Failed to start host on {hostAddress}:{freePort}. " +
                    "The port may already be in use or Netcode failed to initialize the transport. " +
                    "The room entry was rolled back.");
                return false;
            }

            HookNetcode();
            OnlinePreMatchService.EnsureInstance().PrepareForNetworkSession();
            HookLeaveMessaging();
            StartHeartbeat();

            Debug.Log($"[OnlineLobbyService2] Host room published. needed={currentRoom.maxPlayers} port={currentRoom.port}");
            SetState(OnlineLobbyState2.InLobby);
            return true;
        }

        // ---- Join Flow ----
        public bool JoinSelectedRoom(RoomDescriptor room, string password)
        {
            if (NetworkSessionManager.Instance == null)
            {
                Fail("NetworkSessionManager not available.");
                return false;
            }

            if (room == null)
            {
                Fail("No room selected.");
                return false;
            }

            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsClient && (nm.IsConnectedClient || nm.IsListening))
            {
                Debug.Log("[OnlineLobbyService2] Join ignored: already connected as client.");
                if (State == OnlineLobbyState2.Joining || State == OnlineLobbyState2.Error || State == OnlineLobbyState2.Idle)
                    SetState(OnlineLobbyState2.InLobby);

                OnlinePreMatchService.EnsureInstance().NotifyLocalClientConnected();
                return true;
            }

            if (room.requiresPassword && string.IsNullOrWhiteSpace(password))
            {
                Fail("Password required for this room.");
                return false;
            }

            SetState(OnlineLobbyState2.Joining);
            _preMatchStarted = false;
            _tearingDown = false;

            bool dirOk = _directory.JoinRoom(room.roomId, password ?? "");
            if (!dirOk)
            {
                Fail("Failed to join room (full / closed). If you see ghost rooms, Refresh again or recreate the host room.");
                return false;
            }

            currentRoom = room;

            bool netOk = NetworkSessionManager.Instance.StartClientWithPassword(password ?? "", room.address, room.port);
            if (!netOk)
            {
                _directory.LeaveRoom(room.roomId);
                currentRoom = null;
                Fail("Failed to start client.");
                return false;
            }

            HookNetcode();
            OnlinePreMatchService.EnsureInstance().PrepareForNetworkSession();
            OnlinePreMatchService.EnsureInstance().NotifyLocalClientConnected();
            HookLeaveMessaging();

            SetState(OnlineLobbyState2.InLobby);
            return true;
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
                    _directory.TouchRoom(currentRoom.roomId);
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
                SetState(OnlineLobbyState2.InMatch);

            if (scene.name == mainMenuSceneName)
            {
                RestoreMenuCursor();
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
                _directory.DeleteRoom(currentRoom.roomId);
                Debug.Log($"[OnlineLobbyService2] Host DeleteRoom {currentRoom.roomId}");
            }

            currentRoom = null;
            _preMatchStarted = false;
            OnlinePreMatchService.Instance?.EndPreMatchLocal();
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
                try { _directory.LeaveRoom(currentRoom.roomId); }
                catch { /* ignore */ }
            }

            currentRoom = null;
            _preMatchStarted = false;
            OnlinePreMatchService.Instance?.EndPreMatchLocal();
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
