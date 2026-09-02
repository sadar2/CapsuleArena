using System;
using System.Text;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using Unity.Netcode.Transports.UTP;
using System.Collections.Generic;

namespace CapsuleArena.Core.Networking.Session
{
    public sealed class NetworkSessionManager : MonoBehaviour
    {
        public static NetworkSessionManager Instance { get; private set; }

        public enum SessionState { Offline, Hosting, Client }

        [SerializeField] private NetworkManager networkManager;

        [Header("Runtime")]
        [SerializeField] private SessionState state = SessionState.Offline;

        private string _hostPassword = "";

        public SessionState State => state;
        public event Action<SessionState> OnStateChanged;

        private UnityTransport Utp => networkManager != null
            ? networkManager.NetworkConfig.NetworkTransport as UnityTransport
            : null;

        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (networkManager == null)
                networkManager = NetworkManager.Singleton;

            if (networkManager == null)
            {
                Debug.LogError("[NetworkSessionManager] NetworkManager.Singleton is NULL in Awake.");
                return;
            }

            // Freeze baseline config ONCE (do not toggle per start)
            networkManager.NetworkConfig.ConnectionApproval = true;

            // Assign callback deterministically (no +=)
            networkManager.ConnectionApprovalCallback = ApprovalCheck;

            // ❌ Importante: NO fijar aquí 127.0.0.1:7777
            // El endpoint se configurará en StartHost/StartClient.
            var nm = networkManager;

            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;

            if (nm.SceneManager != null)
            {
                nm.SceneManager.OnSceneEvent += OnSceneEvent;
                nm.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            }
        }

        public bool StartHostWithPassword(string password, ushort port = 7777)
        {
            return StartHostWithPassword(password, port, bindLan: true);
        }

        /// <param name="bindLan">
        /// True: UDP en 0.0.0.0:port (LAN). False: el transport ya está
        /// configurado (Unity Relay) y no se pisa con SetConnectionData.
        /// </param>
        public bool StartHostWithPassword(string password, ushort port, bool bindLan)
        {
            if (networkManager == null)
            {
                Debug.LogError("[NetworkSessionManager] NetworkManager missing.");
                return false;
            }

            var utp = Utp;
            if (utp == null)
            {
                Debug.LogError("[NetworkSessionManager] UnityTransport missing or not UTP.");
                return false;
            }

            if (bindLan && networkManager.IsListening)
                networkManager.Shutdown();

            _hostPassword = password ?? "";

            // Important: host should not carry previous client payload
            networkManager.NetworkConfig.ConnectionData = Array.Empty<byte>();

            if (bindLan)
            {
                // Escuchar en todas las interfaces: el directorio publica la IP LAN
                // (p.ej. 192.168.x.x). Si bind es solo 127.0.0.1, Join desde otro
                // cliente (u otra máquina) nunca completa la conexión Netcode.
                utp.SetConnectionData("0.0.0.0", port);
            }

            bool ok = networkManager.StartHost();
            Debug.Log(
                bindLan
                    ? $"[NetworkSessionManager] StartHostWithPassword -> {ok} (pw='{_hostPassword}', listen=0.0.0.0:{port})"
                    : $"[NetworkSessionManager] StartHostWithPassword -> {ok} (pw='{_hostPassword}', transport=Relay)");

            if (ok) SetState(SessionState.Hosting);
            return ok;
        }

        // ✅ Nuevo: Client con address/port
        public bool StartClientWithPassword(string password, string address, ushort port)
        {
            return StartClientWithPassword(password, address, port, configureEndpoint: true);
        }

        /// <param name="configureEndpoint">
        /// True: SetConnectionData(address, port). False: Relay ya configurado.
        /// </param>
        public bool StartClientWithPassword(string password, string address, ushort port, bool configureEndpoint)
        {
            if (networkManager == null)
            {
                Debug.LogError("[NetworkSessionManager] NetworkManager missing.");
                return false;
            }

            var utp = Utp;
            if (utp == null)
            {
                Debug.LogError("[NetworkSessionManager] UnityTransport missing or not UTP.");
                return false;
            }

            // Ya somos cliente conectado: NO hacer Shutdown (eso rompía el Join al pulsar dos veces)
            if (networkManager.IsClient && networkManager.IsConnectedClient)
            {
                Debug.Log("[NetworkSessionManager] StartClientWithPassword ignored: already connected as client.");
                SetState(SessionState.Client);
                return true;
            }

            if (configureEndpoint)
            {
                if (networkManager.IsListening)
                    networkManager.Shutdown();
                utp.SetConnectionData(address, port);
            }

            string pw = password ?? "";
            var bytes = Encoding.UTF8.GetBytes(pw);

            // Only set payload here
            networkManager.NetworkConfig.ConnectionData = bytes;

            Debug.Log(
                configureEndpoint
                    ? $"[NetworkSessionManager] Client payload bytes len={bytes.Length} pw='{pw}' -> {address}:{port}"
                    : $"[NetworkSessionManager] Client payload bytes len={bytes.Length} pw='{pw}' -> Relay");

            bool ok = networkManager.StartClient();
            Debug.Log($"[NetworkSessionManager] StartClientWithPassword -> {ok}");

            if (ok) SetState(SessionState.Client);
            return ok;
        }

        // Mantengo tu firma anterior para no romper llamadas existentes (si aún quedan)
        public bool StartClientWithPassword(string password)
        {
            return StartClientWithPassword(password, "127.0.0.1", 7777);
        }

        public void Shutdown()
        {
            if (networkManager != null && networkManager.IsListening)
                networkManager.Shutdown();

            _hostPassword = "";
            SetState(SessionState.Offline);
        }

        private void ApprovalCheck(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            // ✅ Aprobar siempre al host/local para evitar warnings y payload vacío
            if (request.ClientNetworkId == NetworkManager.ServerClientId)
            {
                response.Approved = true;
                response.CreatePlayerObject = false;
                response.Pending = false;
                return;
            }

            string clientPw = "";
            try { clientPw = Encoding.UTF8.GetString(request.Payload); } catch { }

            bool approved = string.Equals(clientPw, _hostPassword, StringComparison.Ordinal);

            response.Approved = approved;
            response.CreatePlayerObject = false;
            response.Pending = false;

            if (!approved)
                response.Reason = "Invalid password";

            Debug.Log($"[NetworkSessionManager] ApprovalCheck payload='{clientPw}' approved={approved} hostPw='{_hostPassword}'");
        }

        private void SetState(SessionState s)
        {
            if (state == s) return;
            state = s;
            OnStateChanged?.Invoke(state);
        }
        private void OnDestroy()
        {
            if (networkManager == null) return;

            networkManager.OnClientConnectedCallback -= OnClientConnected;
            networkManager.OnClientDisconnectCallback -= OnClientDisconnected;

            if (networkManager.SceneManager != null)
            {
                networkManager.SceneManager.OnSceneEvent -= OnSceneEvent;
                networkManager.SceneManager.OnLoadEventCompleted -= OnLoadEventCompleted;
            }
        }

        private void OnClientConnected(ulong clientId)
        {
            Debug.Log($"[NSM] ClientConnected id={clientId} IsServer={networkManager.IsServer} IsClient={networkManager.IsClient} IsHost={networkManager.IsHost} scene={SceneManager.GetActiveScene().name}");
        }

        private void OnClientDisconnected(ulong clientId)
        {
            Debug.Log($"[NSM] ClientDisconnected id={clientId} IsServer={networkManager.IsServer} IsClient={networkManager.IsClient} IsHost={networkManager.IsHost} scene={SceneManager.GetActiveScene().name}");
        }

        private void OnSceneEvent(SceneEvent e)
        {
            Debug.Log($"[NSM] SceneEvent type={e.SceneEventType} scene={e.SceneName} clientId={e.ClientId} IsServer={networkManager.IsServer} IsClient={networkManager.IsClient}");
        }

        private void OnLoadEventCompleted(string sceneName, LoadSceneMode mode, List<ulong> clientsCompleted, List<ulong> clientsTimedOut)
        {
            Debug.Log($"[NSM] LoadCompleted scene={sceneName} completed=[{string.Join(",", clientsCompleted)}] timedOut=[{string.Join(",", clientsTimedOut)}] IsServer={networkManager.IsServer} IsClient={networkManager.IsClient}");
        }
    }
}