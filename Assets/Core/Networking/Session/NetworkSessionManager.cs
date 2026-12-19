using System;
using System.Text;
using UnityEngine;
using Unity.Netcode;
using UnityEngine.SceneManagement;
using Unity.Netcode.Transports.UTP;
using System.Collections.Generic;

namespace CapsuleArena.Core.Networking.Session
{
    /// <summary>
    /// PROPÓSITO:
    /// Gestor de ciclo de vida de sesiones de red de bajo nivel sobre Unity Netcode for GameObjects (NGO).
    /// Controla la transición de estados (<see cref="SessionState.Offline"/>, <see cref="SessionState.Hosting"/>, <see cref="SessionState.Client"/>),
    /// administra el protocolo de aprobación de conexión (<see cref="ApprovalCheck"/>) validando contraseñas,
    /// y configura los parámetros de escucha y transporte en <see cref="UnityTransport"/> (tanto para LAN como para Relay).
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Singleton persistente (<see cref="Object.DontDestroyOnLoad"/>) adjunto al GameObject raíz del subsistema de red
    /// (<c>NetworkManager</c> o <c>NetworkBootstrap</c>) en la escena inicial (<c>Scene_Startup</c> o <c>Scene_MainMenu</c>).
    ///
    /// DEPENDENCIAS:
    /// - <see cref="NetworkManager"/>: Singleton central de Netcode asignado o resuelto dinámicamente.
    /// - <see cref="UnityTransport"/>: Transporte UDP de red para configurar endpoints de socket o UGS Relay.
    /// </summary>
    public sealed class NetworkSessionManager : MonoBehaviour
    {
        public static NetworkSessionManager Instance { get; private set; }

        /// <summary>Estados operativos de la sesión de red.</summary>
        public enum SessionState { Offline, Hosting, Client }

        [SerializeField] private NetworkManager networkManager;

        [Header("Runtime")]
        [SerializeField] private SessionState state = SessionState.Offline;

        private string _hostPassword = "";

        /// <summary>Estado actual de la sesión de red.</summary>
        public SessionState State => state;

        /// <summary>Evento emitido al cambiar el estado de la sesión.</summary>
        public event Action<SessionState> OnStateChanged;

        private UnityTransport Utp => networkManager != null
            ? networkManager.NetworkConfig.NetworkTransport as UnityTransport
            : null;

        /// <summary>
        /// Inicializa el singleton, asegura la aprobación de conexiones y enlaza eventos de red y escena.
        /// </summary>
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

            // Fijar configuración base de aprobación (no alternar por cada arranque)
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.ConnectionApprovalCallback = ApprovalCheck;

            var nm = networkManager;

            nm.OnClientConnectedCallback += OnClientConnected;
            nm.OnClientDisconnectCallback += OnClientDisconnected;

            if (nm.SceneManager != null)
            {
                nm.SceneManager.OnSceneEvent += OnSceneEvent;
                nm.SceneManager.OnLoadEventCompleted += OnLoadEventCompleted;
            }
        }

        /// <summary>
        /// Inicia un Host con contraseña opcional y puerto LAN por defecto.
        /// </summary>
        public bool StartHostWithPassword(string password, ushort port = 7777)
        {
            return StartHostWithPassword(password, port, bindLan: true);
        }

        /// <summary>
        /// Inicia un Host con contraseña opcional, especificando si debe vincularse a la IP LAN o si ya fue configurado vía Unity Relay.
        /// </summary>
        /// <param name="password">Contraseña requerida a los clientes para conectarse.</param>
        /// <param name="port">Puerto de escucha UDP.</param>
        /// <param name="bindLan">True para escuchar en 0.0.0.0:port (LAN); False si el transporte ya fue configurado por Relay.</param>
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

            // El host no debe arrastrar payloads de cliente previos
            networkManager.NetworkConfig.ConnectionData = Array.Empty<byte>();

            if (bindLan)
            {
                // Escuchar en todas las interfaces: el directorio publica la IP LAN (192.168.x.x).
                utp.SetConnectionData("0.0.0.0", port);
            }

            bool ok = networkManager.StartHost();
            bool hasPw = !string.IsNullOrEmpty(_hostPassword);
            Debug.Log(
                bindLan
                    ? $"[NetworkSessionManager] StartHostWithPassword -> {ok} (hasPw={hasPw}, listen=0.0.0.0:{port})"
                    : $"[NetworkSessionManager] StartHostWithPassword -> {ok} (hasPw={hasPw}, transport=Relay)");

            if (ok) SetState(SessionState.Hosting);
            return ok;
        }

        /// <summary>
        /// Inicia la conexión de un Cliente hacia una dirección y puerto determinados con contraseña.
        /// </summary>
        public bool StartClientWithPassword(string password, string address, ushort port)
        {
            return StartClientWithPassword(password, address, port, configureEndpoint: true);
        }

        /// <summary>
        /// Inicia la conexión de un Cliente configurando o preservando los parámetros de transporte de red.
        /// </summary>
        /// <param name="password">Contraseña enviada en el ConnectionData payload para aprobación.</param>
        /// <param name="address">Dirección IP o nombre de host de destino.</param>
        /// <param name="port">Puerto UDP de destino.</param>
        /// <param name="configureEndpoint">True para asignar address:port; False si ya fue inicializado por Relay.</param>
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

            networkManager.NetworkConfig.ConnectionData = bytes;

            bool hasPw = !string.IsNullOrEmpty(pw);
            Debug.Log(
                configureEndpoint
                    ? $"[NetworkSessionManager] Client connection payload hasPw={hasPw} -> {address}:{port}"
                    : $"[NetworkSessionManager] Client connection payload hasPw={hasPw} -> Relay");

            bool ok = networkManager.StartClient();
            Debug.Log($"[NetworkSessionManager] StartClientWithPassword -> {ok}");

            if (ok) SetState(SessionState.Client);
            return ok;
        }

        /// <summary>
        /// Sobrecarga para conexión de cliente a loopback local (127.0.0.1:7777).
        /// </summary>
        public bool StartClientWithPassword(string password)
        {
            return StartClientWithPassword(password, "127.0.0.1", 7777);
        }

        /// <summary>
        /// Detiene la sesión activa de host o cliente y restablece el estado a Offline.
        /// </summary>
        public void Shutdown()
        {
            if (networkManager != null && networkManager.IsListening)
                networkManager.Shutdown();

            _hostPassword = "";
            SetState(SessionState.Offline);
        }

        /// <summary>
        /// Callback de ConnectionApproval ejecutado en el servidor para aprobar o rechazar clientes.
        /// </summary>
        private void ApprovalCheck(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            // El host local siempre se aprueba a sí mismo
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

            Debug.Log($"[NetworkSessionManager] ApprovalCheck hasPayload={!string.IsNullOrEmpty(clientPw)} approved={approved} hostHasPw={!string.IsNullOrEmpty(_hostPassword)}");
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