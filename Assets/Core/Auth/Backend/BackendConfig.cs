using UnityEngine;
using UnityEngine.Serialization;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// Configuración central del backend CapsuleArena-Server (Fase 8.3+).
    /// Host + puertos HTTP/HTTPS editables; UseTls elige el esquema activo.
    /// </summary>
    [CreateAssetMenu(
        fileName = "BackendConfig",
        menuName = "CapsuleArena/Auth/Backend Config")]
    public sealed class BackendConfig : ScriptableObject
    {
        public const string ResourcesPath = "BackendConfig";

        [Header("Servidor (VM Linux / Docker)")]
        [Tooltip("IP o hostname alcanzable por los clientes. LAN: 192.168.1.73. Internet (Fase 13): IP pública o dominio; el router debe reenviar TCP 8443 a la VM.")]
        [SerializeField] private string host = "192.168.1.73";

        [Tooltip("Puerto HTTP (API directa Node). Ejemplo dev: 3000")]
        [FormerlySerializedAs("port")]
        [SerializeField] private int httpPort = 3000;

        [Tooltip("Puerto HTTPS (Nginx TLS en el host). Ejemplo: 8443 si Apache ocupa 443")]
        [SerializeField] private int httpsPort = 8443;

        [Tooltip("Ruta WebSocket de sesión única (Fase 8.2).")]
        [SerializeField] private string webSocketPath = "/ws";

        [Tooltip("Si está marcado usa https/wss con HTTPS Port. Si no, http/ws con HTTP Port.")]
        [SerializeField] private bool useTls;

        [Header("Tiempos")]
        [Tooltip("Timeout de UnityWebRequest en segundos. El login puede esperar un challenge de 20 s.")]
        [SerializeField] private int httpTimeoutSeconds = 30;

        [Header("Override opcional")]
        [Tooltip("Si está marcado, ignora Host/Puertos y usa las URLs de abajo.")]
        [SerializeField] private bool useCustomUrls;

        [SerializeField] private string customHttpBaseUrl = "";
        [SerializeField] private string customWebSocketUrl = "";

        private static BackendConfig _cached;

        public string Host => string.IsNullOrWhiteSpace(host) ? "" : host.Trim();
        public int HttpPort => httpPort < 1 ? 3000 : httpPort;
        public int HttpsPort => httpsPort < 1 ? 8443 : httpsPort;
        public bool UseTls => useTls;

        /// <summary>Puerto activo según UseTls (compatibilidad con código que leía Port).</summary>
        public int Port => ActivePort;

        /// <summary>Puerto usado para construir URLs cuando no hay custom override.</summary>
        public int ActivePort => useTls ? HttpsPort : HttpPort;

        public int HttpTimeoutSeconds => httpTimeoutSeconds < 5 ? 5 : httpTimeoutSeconds;

        /// <summary>Ejemplo: http://192.168.1.73:3000 o https://192.168.1.73:8443</summary>
        public string HttpBaseUrl
        {
            get
            {
                if (useCustomUrls && !string.IsNullOrWhiteSpace(customHttpBaseUrl))
                    return customHttpBaseUrl.Trim().TrimEnd('/');

                return BuildHttpBase();
            }
        }

        /// <summary>Ejemplo: ws://192.168.1.73:3000/ws o wss://192.168.1.73:8443/ws</summary>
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
                return $"{scheme}://{Host}:{ActivePort}{path}";
            }
        }

        public string HealthUrl => Combine(HttpBaseUrl, "/health");
        public string RegisterUrl => Combine(HttpBaseUrl, "/auth/register");
        public string LoginUrl => Combine(HttpBaseUrl, "/auth/login");
        public string MeUrl => Combine(HttpBaseUrl, "/me");
        public string MeProfileUrl => Combine(HttpBaseUrl, "/me/profile");
        public string LogoutUrl => Combine(HttpBaseUrl, "/auth/logout");
        public string ForgotPasswordUrl => Combine(HttpBaseUrl, "/auth/forgot-password");
        public string ResetPasswordUrl => Combine(HttpBaseUrl, "/auth/reset-password");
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
                $"Config cargada → Host={_cached.Host} HTTP={_cached.HttpPort} HTTPS={_cached.HttpsPort} " +
                $"TLS={_cached.UseTls} activePort={_cached.ActivePort} " +
                $"timeout={_cached.HttpTimeoutSeconds}s REST={_cached.HttpBaseUrl} WS={_cached.WebSocketUrl}");
            return _cached;
        }

        public static void ClearCache()
        {
            _cached = null;
        }

        private string BuildHttpBase()
        {
            string scheme = useTls ? "https" : "http";
            return $"{scheme}://{Host}:{ActivePort}";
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
            if (httpPort < 1)
                httpPort = 3000;

            if (httpsPort < 1)
                httpsPort = 8443;

            if (httpTimeoutSeconds < 5)
                httpTimeoutSeconds = 5;

            if (string.IsNullOrWhiteSpace(webSocketPath))
                webSocketPath = "/ws";
        }
    }
}
