using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// Configuración central del backend CapsuleArena-Server (Fase 8.3).
    ///
    /// PARA QUÉ SIRVE
    /// - Un único sitio para cambiar IP de la VM, puerto, WebSocket y timeout.
    /// - HTTP y WebSocket se construyen a partir de Host + Puerto (no hay que
    ///   copiar la IP en dos URLs distintas).
    ///
    /// CÓMO CAMBIARLO
    /// - Unity → Assets/Resources/BackendConfig
    /// - Inspector: Host, Port, Web Socket Path, Http Timeout Seconds
    ///
    /// QUIÉN LO USA (a partir de 8.3.2)
    /// - AccountApiClient (REST)
    /// - Cliente WebSocket de sesión (/ws)
    ///
    /// CÓMO SE CARGA
    /// - Resources.Load. El asset debe llamarse BackendConfig y estar en Resources.
    /// </summary>
    [CreateAssetMenu(
        fileName = "BackendConfig",
        menuName = "CapsuleArena/Auth/Backend Config")]
    public sealed class BackendConfig : ScriptableObject
    {
        public const string ResourcesPath = "BackendConfig";

        [Header("Servidor (VM Linux / Docker)")]
        [Tooltip("IP o hostname de la VM. Ejemplo: 192.168.1.73")]
        [SerializeField] private string host = "192.168.1.73";

        [Tooltip("Puerto publicado por Docker Compose (API + WebSocket).")]
        [SerializeField] private int port = 3000;

        [Tooltip("Ruta WebSocket de sesión única (Fase 8.2).")]
        [SerializeField] private string webSocketPath = "/ws";

        [Tooltip("Si está marcado usa https/wss. Dejarlo desmarcado en Fase 8 (API local HTTP). HTTPS se hará después de cerrar la fase.")]
        [SerializeField] private bool useTls;

        [Header("Tiempos")]
        [Tooltip("Timeout de UnityWebRequest en segundos. El login puede esperar un challenge de 20 s.")]
        [SerializeField] private int httpTimeoutSeconds = 30;

        [Header("Override opcional")]
        [Tooltip("Si está marcado, ignora Host/Puerto y usa las URLs de abajo.")]
        [SerializeField] private bool useCustomUrls;

        [SerializeField] private string customHttpBaseUrl = "";
        [SerializeField] private string customWebSocketUrl = "";

        private static BackendConfig _cached;

        public string Host => string.IsNullOrWhiteSpace(host) ? "" : host.Trim();
        public int Port => port < 1 ? 3000 : port;
        public bool UseTls => useTls;

        public int HttpTimeoutSeconds => httpTimeoutSeconds < 5 ? 5 : httpTimeoutSeconds;

        /// <summary>Ejemplo: http://192.168.1.73:3000</summary>
        public string HttpBaseUrl
        {
            get
            {
                if (useCustomUrls && !string.IsNullOrWhiteSpace(customHttpBaseUrl))
                    return customHttpBaseUrl.Trim().TrimEnd('/');

                return BuildHttpBase();
            }
        }

        /// <summary>Ejemplo: ws://192.168.1.73:3000/ws</summary>
        public string WebSocketUrl
        {
            get
            {
                if (useCustomUrls && !string.IsNullOrWhiteSpace(customWebSocketUrl))
                    return customWebSocketUrl.Trim();

                string path = string.IsNullOrWhiteSpace(webSocketPath) ? "/ws" : webSocketPath.Trim();
                if (!path.StartsWith("/"))
                    path = "/" + path;

                string scheme = useTls ? "wss" : "ws";
                return $"{scheme}://{Host}:{Port}{path}";
            }
        }

        public string HealthUrl => Combine(HttpBaseUrl, "/health");
        public string RegisterUrl => Combine(HttpBaseUrl, "/auth/register");
        public string LoginUrl => Combine(HttpBaseUrl, "/auth/login");
        public string MeUrl => Combine(HttpBaseUrl, "/me");
        public string MeProfileUrl => Combine(HttpBaseUrl, "/me/profile");
        public string LogoutUrl => Combine(HttpBaseUrl, "/auth/logout");
        public string RoomsUrl => Combine(HttpBaseUrl, "/rooms");
        public string MatchReportUrl => Combine(HttpBaseUrl, "/matches/report");
        public string RankingsInternationalUrl => Combine(HttpBaseUrl, "/rankings/international");
        public string RankingsRegionalUrl => Combine(HttpBaseUrl, "/rankings/regional");

        public string RoomUrl(string roomId) => Combine(HttpBaseUrl, "/rooms/" + roomId);
        public string RoomJoinUrl(string roomId) => Combine(HttpBaseUrl, "/rooms/" + roomId + "/join");
        public string RoomLeaveUrl(string roomId) => Combine(HttpBaseUrl, "/rooms/" + roomId + "/leave");
        public string RoomHeartbeatUrl(string roomId) => Combine(HttpBaseUrl, "/rooms/" + roomId + "/heartbeat");

        /// <summary>Carga el asset de Resources. Null si falta el archivo.</summary>
        public static BackendConfig LoadDefault()
        {
            if (_cached != null)
                return _cached;

            _cached = Resources.Load<BackendConfig>(ResourcesPath);
            if (_cached == null)
            {
                AuthTrace.Error("No se encontró Resources/BackendConfig.asset");
                return null;
            }

            AuthTrace.Info(
                $"Config cargada → Host={_cached.Host} Port={_cached.Port} TLS={_cached.UseTls} " +
                $"timeout={_cached.HttpTimeoutSeconds}s HTTP={_cached.HttpBaseUrl} WS={_cached.WebSocketUrl}");
            return _cached;
        }

        /// <summary>
        /// Invalida la caché (útil si en el futuro se recarga el asset en runtime).
        /// </summary>
        public static void ClearCache()
        {
            _cached = null;
        }

        private string BuildHttpBase()
        {
            string scheme = useTls ? "https" : "http";
            return $"{scheme}://{Host}:{Port}";
        }

        private static string Combine(string baseUrl, string path)
        {
            if (string.IsNullOrEmpty(baseUrl))
                return path ?? "";

            if (string.IsNullOrEmpty(path))
                return baseUrl;

            if (!path.StartsWith("/"))
                path = "/" + path;

            return baseUrl + path;
        }

        private void OnValidate()
        {
            if (port < 1)
                port = 3000;

            if (httpTimeoutSeconds < 5)
                httpTimeoutSeconds = 5;

            if (string.IsNullOrWhiteSpace(webSocketPath))
                webSocketPath = "/ws";
        }
    }
}
