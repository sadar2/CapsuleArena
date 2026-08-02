using CapsuleArena.Core.Networking.Models;
using CapsuleArena.Core.Networking.Runtime.Utils; // PortUtility
using CapsuleArena.Core.Networking.Services;
using CapsuleArena.Core.Networking.Session;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections.Generic;

namespace CapsuleArena.Core.Networking.Runtime
{
    public enum OnlineLobbyState2
    {
        Idle,
        Hosting,
        Joining,
        InLobby,
        Error
    }

    public sealed class OnlineLobbyService2 : MonoBehaviour
    {
        public static OnlineLobbyService2 Instance { get; private set; }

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

        [Header("Match Scene")]
        [SerializeField] private string onlineMatchSceneName = "SceneOnlineMatch";

        private bool _hooked;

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
        }

        private void OnEnable()
        {
            HookNetcode();
        }

        private void OnDisable()
        {
            UnhookNetcode();
        }

        private void HookNetcode()
        {
            if (_hooked) return;

            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.OnClientConnectedCallback += HandleClientConnected;
            _hooked = true;
        }

        private void UnhookNetcode()
        {
            if (!_hooked) return;

            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            nm.OnClientConnectedCallback -= HandleClientConnected;
            _hooked = false;
        }

        // ---- Directory API (for UI) ----
        public void RefreshRooms(OnlineQueueMode modeFilter)
        {
            var rooms = _directory.GetOpenRooms();
            Debug.Log($"[OnlineLobbyService2] RefreshRooms modeFilter={modeFilter} roomsTotal={rooms.Count}");

            foreach (var r in rooms)
                Debug.Log($"[OnlineLobbyService2] Room: id={r.roomId} mode={r.mode} players={r.currentPlayers}/{r.maxPlayers} {r.address}:{r.port}");

            var filtered = new List<RoomDescriptor>();
            foreach (var r in rooms)
                if (r.mode == modeFilter)
                    filtered.Add(r);

            Debug.Log($"[OnlineLobbyService2] Filtered count={filtered.Count}");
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

            if (room.requiresPassword && string.IsNullOrWhiteSpace(password))
            {
                Fail("Password required for this room.");
                return false;
            }

            SetState(OnlineLobbyState2.Joining);

            bool dirOk = _directory.JoinRoom(room.roomId, password ?? "");
            if (!dirOk)
            {
                Fail("Failed to join room (full / closed).");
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

            SetState(OnlineLobbyState2.InLobby);
            return true;
        }

        public void LeaveLobby()
        {
            if (currentRoom != null)
            {
                _directory.LeaveRoom(currentRoom.roomId);
                currentRoom = null;
            }

            NetworkSessionManager.Instance?.Shutdown();
            SetState(OnlineLobbyState2.Idle);
        }

        private void HandleClientConnected(ulong clientId)
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return;

            Debug.Log($"[OnlineLobbyService2] ClientConnected id={clientId} IsServer={nm.IsServer} Connected={nm.ConnectedClients.Count} scene={SceneManager.GetActiveScene().name}");

            if (!nm.IsServer) return;                  // solo host decide
            if (State != OnlineLobbyState2.InLobby) return;
            if (CurrentRoom == null) return;

            int needed = CurrentRoom.maxPlayers;       // 2 o 4
            int connected = nm.ConnectedClients.Count;

            Debug.Log($"[OnlineLobbyService2] Connected={connected}/{needed} (room={CurrentRoom.roomId})");

            if (connected >= needed)
            {
                Debug.Log($"[OnlineLobbyService2] Starting match -> Netcode LoadScene({onlineMatchSceneName})");
                nm.SceneManager.LoadScene(onlineMatchSceneName, LoadSceneMode.Single);
            }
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
    }
}