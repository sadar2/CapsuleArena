using UnityEngine;
using UnityEngine.Serialization;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// ScriptableObject de configuraciÃ³n centralizada para la conectividad con el backend CapsuleArena-Server (Fase 8.3+).
    /// Define los parÃ¡metros de red esenciales: direcciÃ³n del host (IP en LAN, Docker en Linux Mint o dominio pÃºblico),
    /// puertos HTTP y HTTPS (Nginx con TLS), ruta del WebSocket de sesiÃ³n Ãºnica (/ws), polÃ­tica de cifrado TLS (useTls),
    /// tiempos lÃ­mite de espera HTTP y generadores de URLs dinÃ¡micas para todos los endpoints REST del Canal 1.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Es un asset ubicado exactamente en: "Assets/Resources/BackendConfig.asset".
    /// Se carga en memoria mediante el mÃ©todo estÃ¡tico BackendConfig.LoadDefault() utilizando Resources.Load.
    /// Puede editarse directamente en el Inspector o a travÃ©s de la ventana personalizada BackendConfigEditor.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - Exponibles: host, httpPort, httpsPort, webSocketPath, useTls, httpTimeoutSeconds, customHttpBaseUrl, customWebSocketUrl.
    /// - Consumido por: AccountApiClient, AccountSessionWebSocketClient, OnlineLobbyService2, OnlineMatchReportBridge.
    /// =================================================================================================
    /// </summary>
    [CreateAssetMenu(
        fileName = "BackendConfig",
        menuName = "CapsuleArena/Auth/Backend Config")]
    public sealed class BackendConfig : ScriptableObject
    {
        /// <summary>Ruta relativa dentro de la carpeta Resources para su carga automÃ¡tica sin referencias directas.</summary>
        public const string ResourcesPath = "BackendConfig";

        [Header("Servidor (VM Linux / Docker)")]
        [Tooltip("IP o hostname alcanzable por los clientes. LAN: 192.168.1.73. Internet (Fase 13): IP pÃºblica o dominio; el router debe reenviar TCP 8443 a la VM.")]
        [SerializeField] private string host = "192.168.1.73";

        [Tooltip("Puerto HTTP (API directa Node). Ejemplo dev: 3000")]
        [FormerlySerializedAs("port")]
        [SerializeField] private int httpPort = 3000;

        [Tooltip("Puerto HTTPS (Nginx TLS en el host). Ejemplo: 8443 si Apache ocupa 443")]
        [SerializeField] private int httpsPort = 8443;

        [Tooltip("Ruta WebSocket de sesiÃ³n Ãºnica (Fase 8.2).")]
        [SerializeField] private string webSocketPath = "/ws";

        [Tooltip("Si estÃ¡ marcado usa https/wss con HTTPS Port. Si no, http/ws con HTTP Port.")]
        [SerializeField] private bool useTls;

        [Header("Tiempos")]
        [Tooltip("Timeout de UnityWebRequest en segundos. El login puede esperar un challenge de 20 s.")]
        [SerializeField] private int httpTimeoutSeconds = 30;

        [Header("Override opcional")]
        [Tooltip("Si estÃ¡ marcado, ignora Host/Puertos y usa las URLs de abajo.")]
        [SerializeField] private bool useCustomUrls;

        [SerializeField] private string customHttpBaseUrl = "";
        [SerializeField] private string customWebSocketUrl = "";

        /// <summary>Instancia singleton en cachÃ© tras la primera carga de Resources.</summary>
        private static BackendConfig _cached;

        /// <summary>DirecciÃ³n de host o IP configurada.</summary>
        public string Host => string.IsNullOrWhiteSpace(host) ? "" : host.Trim();

        /// <summary>Puerto HTTP sin cifrar (mÃ­nimo 1).</summary>
        public int HttpPort => httpPort < 1 ? 3000 : httpPort;

        /// <summary>Puerto HTTPS con cifrado TLS (mÃ­nimo 1).</summary>
        public int HttpsPort => httpsPort < 1 ? 8443 : httpsPort;

        /// <summary>Indica si las conexiones deben emplear TLS (HTTPS / WSS).</summary>
        public bool UseTls => useTls;

        /// <summary>Puerto activo segÃºn la directiva UseTls (mantenido por compatibilidad con cÃ³digo heredado).</summary>
        public int Port => ActivePort;

        /// <summary>Puerto de conexiÃ³n activo seleccionado dinÃ¡micamente segÃºn UseTls.</summary>
        public int ActivePort => useTls ? HttpsPort : HttpPort;

        /// <summary>Tiempo lÃ­mite de espera en segundos para peticiones HTTP (mÃ­nimo 5).</summary>
        public int HttpTimeoutSeconds => httpTimeoutSeconds < 5 ? 5 : httpTimeoutSeconds;

        /// <summary>
        /// URL base HTTP construida dinÃ¡micamente segÃºn el esquema y puerto activos (ejemplo: http://192.168.1.73:3000 o https://192.168.1.73:8443).
        /// </summary>
        public string HttpBaseUrl
        {
            get
            {
                if (useCustomUrls && !string.IsNullOrWhiteSpace(customHttpBaseUrl))
                    return customHttpBaseUrl.Trim().TrimEnd('/');

                return BuildHttpBase();
            }
        }

        /// <summary>
        /// URL completa para la conexiÃ³n WebSocket (ejemplo: ws://192.168.1.73:3000/ws o wss://192.168.1.73:8443/ws).
        /// </summary>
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

        /// <summary>URL del endpoint de estado del servidor: GET /health.</summary>
        public string HealthUrl => Combine(HttpBaseUrl, "/health");

        /// <summary>URL del endpoint de registro: POST /auth/register.</summary>
        public string RegisterUrl => Combine(HttpBaseUrl, "/auth/register");

        /// <summary>URL del endpoint de autenticaciÃ³n: POST /auth/login.</summary>
        public string LoginUrl => Combine(HttpBaseUrl, "/auth/login");

        /// <summary>URL del endpoint de consulta de identidad y sesiÃ³n: GET /me.</summary>
        public string MeUrl => Combine(HttpBaseUrl, "/me");

        /// <summary>URL del endpoint de actualizaciÃ³n de perfil: PUT /me/profile.</summary>
        public string MeProfileUrl => Combine(HttpBaseUrl, "/me/profile");

        /// <summary>URL del endpoint de cierre de sesiÃ³n: POST /auth/logout.</summary>
        public string LogoutUrl => Combine(HttpBaseUrl, "/auth/logout");

        /// <summary>URL del endpoint de solicitud de recuperaciÃ³n de contraseÃ±a: POST /auth/forgot-password.</summary>
        public string ForgotPasswordUrl => Combine(HttpBaseUrl, "/auth/forgot-password");

        /// <summary>URL del endpoint de confirmaciÃ³n de nueva contraseÃ±a: POST /auth/reset-password.</summary>
        public string ResetPasswordUrl => Combine(HttpBaseUrl, "/auth/reset-password");

        /// <summary>URL del endpoint de consulta y creaciÃ³n de salas: GET /rooms y POST /rooms.</summary>
        public string RoomsUrl => Combine(HttpBaseUrl, "/rooms");

        /// <summary>URL del endpoint de reporte de fin de partido: POST /matches/report.</summary>
        public string MatchReportUrl => Combine(HttpBaseUrl, "/matches/report");

        /// <summary>URL del endpoint de ranking global: GET /rankings/international.</summary>
        public string RankingsInternationalUrl => Combine(HttpBaseUrl, "/rankings/international");

        /// <summary>URL del endpoint de ranking por continente: GET /rankings/regional.</summary>
        public string RankingsRegionalUrl => Combine(HttpBaseUrl, "/rankings/regional");

        /// <summary>URL del endpoint para obtener o modificar una sala especÃ­fica: /rooms/{roomId}.</summary>
        public string RoomUrl(string roomId) => Combine(HttpBaseUrl, "/rooms/" + roomId);

        /// <summary>URL del endpoint para unirse a una sala: POST /rooms/{roomId}/join.</summary>
        public string RoomJoinUrl(string roomId) => Combine(HttpBaseUrl, "/rooms/" + roomId + "/join");

        /// <summary>URL del endpoint para abandonar una sala: POST /rooms/{roomId}/leave.</summary>
        public string RoomLeaveUrl(string roomId) => Combine(HttpBaseUrl, "/rooms/" + roomId + "/leave");

        /// <summary>URL del endpoint de latido de la sala: POST /rooms/{roomId}/heartbeat.</summary>
        public string RoomHeartbeatUrl(string roomId) => Combine(HttpBaseUrl, "/rooms/" + roomId + "/heartbeat");

        /// <summary>
        /// Carga el activo BackendConfig ubicado en la carpeta Resources del proyecto.
        /// Almacena el objeto en cachÃ© para evitar lecturas de disco redundantes en ejecuciones posteriores.
        /// </summary>
        /// <returns>La instancia del ScriptableObject cargado, o null si no se encuentra el asset.</returns>
        public static BackendConfig LoadDefault()
        {
            if (_cached != null)
                return _cached;

            _cached = Resources.Load<BackendConfig>(ResourcesPath);
            if (_cached == null)
            {
                AuthTrace.Error("No se encontrÃ³ Resources/BackendConfig.asset");
                return null;
            }

            AuthTrace.Info(
                $"Config cargada â†’ Host={_cached.Host} HTTP={_cached.HttpPort} HTTPS={_cached.HttpsPort} " +
                $"TLS={_cached.UseTls} activePort={_cached.ActivePort} " +
                $"timeout={_cached.HttpTimeoutSeconds}s REST={_cached.HttpBaseUrl} WS={_cached.WebSocketUrl}");
            return _cached;
        }

        /// <summary>
        /// Limpia la referencia en cachÃ© para forzar una recarga desde Resources en la prÃ³xima consulta.
        /// </summary>
        public static void ClearCache()
        {
            _cached = null;
        }

        /// <summary>
        /// Construye la URL base HTTP/HTTPS segÃºn el protocolo useTls y el puerto activo.
        /// </summary>
        private string BuildHttpBase()
        {
            string scheme = useTls ? "https" : "http";
            return $"{scheme}://{Host}:{ActivePort}";
        }

        /// <summary>
        /// Concatena una URL base y una ruta relativa asegurando la barra inclinada de separaciÃ³n.
        /// </summary>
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

        /// <summary>
        /// Valida en el editor de Unity que los puertos y timeouts posean valores admisibles mÃ­nimos.
        /// </summary>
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