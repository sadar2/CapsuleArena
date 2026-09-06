using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Cliente WebSocket en tiempo real encargado de gestionar la sesiÃ³n concurrente Ãºnica del jugador
    /// en la ruta /ws del backend Node.js (Fase 8.2 y 8.3.5).
    /// 
    /// PROTOCOLO DE SESIÃ“N ÃšNICA:
    /// 1. ConexiÃ³n a /ws y espera del mensaje "connected" del servidor.
    /// 2. AutenticaciÃ³n inmediata enviando trama { "type": "auth", "token": "..." }.
    /// 3. Espera de confirmaciÃ³n "auth_ok".
    /// 4. Mantenimiento del socket con ping/pong automÃ¡tico en ClientWebSocket.
    /// 5. DesafÃ­o de concurrencia: Si se intenta iniciar sesiÃ³n con la misma cuenta desde otro dispositivo,
    ///    el backend emite "session_challenge". El usuario puede aceptar o rechazar la transferencia.
    /// 6. SustituciÃ³n de sesiÃ³n: Si se acepta la transferencia o vence el temporizador, el backend envÃ­a
    ///    "session_replaced" o cierra el socket con cÃ³digo 4001, provocando el cierre forzado de sesiÃ³n (SignOut)
    ///    y la redirecciÃ³n automÃ¡tica a la escena de autenticaciÃ³n (Scene_Login).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject global "AccountSessionWebSocket" creado dinÃ¡micamente mediante EnsureInstance()
    /// o presente en la escena de arranque. Permanece activo entre escenas mediante DontDestroyOnLoad.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - BackendConfig: Para obtener la URL completa WebSocket (ws:// o wss://) y el tiempo lÃ­mite.
    /// - LanSelfSignedTls: Para omitir la validaciÃ³n estricta de certificados en conexiones WSS en red local.
    /// - AuthSession: Para ejecutar SignOut() al recibir session_replaced.
    /// - AuthFeedback: Para registrar el mensaje que se mostrarÃ¡ al jugador al regresar a Scene_Login.
    /// =================================================================================================
    /// </summary>
    public sealed class AccountSessionWebSocketClient : MonoBehaviour
    {
        /// <summary>CÃ³digo de cierre personalizado utilizado por el backend al transferir la sesiÃ³n a otro cliente.</summary>
        public const int SessionReplacedCloseCode = 4001;

        /// <summary>Instancia singleton accesible globalmente en el juego.</summary>
        public static AccountSessionWebSocketClient Instance { get; private set; }

        /// <summary>Indica si el socket se encuentra actualmente conectado y autenticado con Ã©xito ante el backend.</summary>
        public bool IsAuthenticatedSocket { get; private set; }

        /// <summary>Evento disparado cuando otro dispositivo solicita acceder con esta misma cuenta.</summary>
        public event Action<AccountWsMessage> OnSessionChallenge;

        /// <summary>Evento disparado cuando la sesiÃ³n de este cliente ha sido revocada por apertura en otro cliente.</summary>
        public event Action OnSessionReplaced;

        private BackendConfig _config;
        private ClientWebSocket _ws;
        private CancellationTokenSource _sessionCts;
        private readonly ConcurrentQueue<string> _incoming = new ConcurrentQueue<string>();
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private string _loginSceneName = "Scene_Login";
        private bool _handshakeOk;
        private string _handshakeError;
        private bool _handlingReplace;

        /// <summary>
        /// Garantiza la existencia del singleton en la escena, creÃ¡ndolo como GameObject raÃ­z si fuese necesario.
        /// </summary>
        /// <returns>La instancia de AccountSessionWebSocketClient.</returns>
        public static AccountSessionWebSocketClient EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("AccountSessionWebSocket");
            return go.AddComponent<AccountSessionWebSocketClient>();
        }

        /// <summary>
        /// Inicializa el singleton, garantiza la persistencia entre cargas de escena y carga la configuraciÃ³n de red.
        /// </summary>
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            _config = BackendConfig.LoadDefault();
            AuthTrace.Info("WebSocket client listo (DontDestroyOnLoad).");
        }

        /// <summary>
        /// Limpia recursos y asegura la desconexiÃ³n del socket al destruirse el componente.
        /// </summary>
        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            DisconnectInternal();
        }

        /// <summary>
        /// Inicia la secuencia de conexiÃ³n y autenticaciÃ³n con el servidor WebSocket utilizando el token de sesiÃ³n.
        /// </summary>
        /// <param name="token">Token opaco de sesiÃ³n obtenido tras el login HTTP.</param>
        /// <param name="onDone">Callback con Ã©xito o fallo y mensaje explicativo.</param>
        public void ConnectAuthenticated(string token, Action<bool, string> onDone)
        {
            AuthTrace.Info($"WS connect requested token={AuthTrace.MaskToken(token)}");
            StartCoroutine(ConnectRoutine(token, onDone));
        }

        /// <summary>
        /// Cierra la conexiÃ³n del WebSocket de sesiÃ³n Ãºnica de forma ordenada o forzosa.
        /// </summary>
        public void Disconnect()
        {
            DisconnectInternal();
        }

        /// <summary>
        /// EnvÃ­a la decisiÃ³n del usuario frente a un desafÃ­o de concurrencia (aceptar o rechazar el inicio de sesiÃ³n del otro dispositivo).
        /// </summary>
        /// <param name="challengeId">Identificador del desafÃ­o recibido.</param>
        /// <param name="accept">True si se acepta desconectar este cliente; False si se rechaza la solicitud externa.</param>
        public void SendChallengeResponse(string challengeId, bool accept)
        {
            var msg = new AccountWsMessage
            {
                type = AccountWsTypes.SessionChallengeResponse,
                challengeId = challengeId,
                decision = accept ? "accept" : "deny"
            };
            _ = SendTextAsync(JsonUtility.ToJson(msg));
            AuthTrace.Info($"WS â†’ session_challenge_response id={challengeId} decision={(accept ? "accept" : "deny")}");
        }

        /// <summary>
        /// Corrutina de Unity que orquesta la conexiÃ³n asÃ­ncrona en un hilo secundario y monitoriza su tiempo lÃ­mite.
        /// </summary>
        private IEnumerator ConnectRoutine(string token, Action<bool, string> onDone)
        {
            DisconnectInternal();
            IsAuthenticatedSocket = false;
            _handshakeOk = false;
            _handshakeError = null;

            if (_config == null)
                _config = BackendConfig.LoadDefault();

            if (_config == null || string.IsNullOrEmpty(_config.WebSocketUrl))
            {
                AuthTrace.Error("WS: falta URL en BackendConfig.");
                onDone?.Invoke(false, "Falta la URL WebSocket en BackendConfig.");
                yield break;
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                AuthTrace.Error("WS: no hay token.");
                onDone?.Invoke(false, "No hay token de sesiÃ³n.");
                yield break;
            }

            AuthTrace.Info($"WS â†’ conectar {_config.WebSocketUrl} timeout={Mathf.Max(8f, _config.HttpTimeoutSeconds)}s");

            _sessionCts = new CancellationTokenSource();
            Task task = ConnectAndAuthAsync(_config.WebSocketUrl, token, _sessionCts.Token);

            float timeout = Mathf.Max(8f, _config.HttpTimeoutSeconds);
            float elapsed = 0f;
            while (!task.IsCompleted && elapsed < timeout)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!task.IsCompleted)
            {
                AuthTrace.Warn("WS handshake TIMEOUT");
                DisconnectInternal();
                onDone?.Invoke(false, "Tiempo agotado al abrir la sesiÃ³n WebSocket.");
                yield break;
            }

            if (task.IsFaulted)
            {
                string err = task.Exception != null
                    ? task.Exception.GetBaseException().Message
                    : "Error WebSocket.";
                AuthTrace.Warn("WS Connect fault: " + err);
                DisconnectInternal();
                onDone?.Invoke(false, "No se pudo abrir el WebSocket. Â¿EstÃ¡ la API en marcha?");
                yield break;
            }

            AuthTrace.Info(_handshakeOk
                ? "WS handshake OK (auth_ok)"
                : "WS handshake FAIL â†’ " + _handshakeError);
            onDone?.Invoke(_handshakeOk, _handshakeError);
        }

        /// <summary>
        /// Realiza las operaciones asÃ­ncronas de conexiÃ³n de socket, lectura del mensaje 'connected',
        /// transmisiÃ³n de credenciales y confirmaciÃ³n 'auth_ok' en segundo plano.
        /// </summary>
        private async Task ConnectAndAuthAsync(string url, string token, CancellationToken ct)
        {
            _ws = new ClientWebSocket();
            _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            if (_config != null && _config.UseTls)
                _ws.Options.RemoteCertificateValidationCallback = LanSelfSignedTls.Accept;

            AuthTrace.Info("WS ConnectAsync " + url);
            await _ws.ConnectAsync(new Uri(url), ct);
            AuthTrace.Info("WS socket OPEN state=" + _ws.State);

            string first = await ReceiveTextAsync(ct);
            AuthTrace.Info("WS â† " + AuthTrace.RedactJson(first));
            var hello = JsonUtility.FromJson<AccountWsMessage>(first);
            if (hello == null || hello.type != AccountWsTypes.Connected)
            {
                _handshakeOk = false;
                _handshakeError = "El servidor WebSocket no enviÃ³ connected.";
                AuthTrace.Warn("WS primer mensaje inesperado: " + first);
                return;
            }

            var auth = new AccountWsMessage
            {
                type = AccountWsTypes.Auth,
                token = token
            };
            string authJson = JsonUtility.ToJson(auth);
            AuthTrace.Info("WS â†’ " + AuthTrace.RedactJson(authJson));
            await SendTextAsync(authJson);

            string second = await ReceiveTextAsync(ct);
            AuthTrace.Info("WS â† " + AuthTrace.RedactJson(second));
            var reply = JsonUtility.FromJson<AccountWsMessage>(second);
            if (reply == null || reply.type != AccountWsTypes.AuthOk)
            {
                string code = reply != null && !string.IsNullOrEmpty(reply.error)
                    ? reply.error
                    : "UNAUTHORIZED";
                _handshakeOk = false;
                _handshakeError = AccountApiErrorMessages.ForCode(code);
                AuthTrace.Warn("WS auth FAIL type=" + (reply != null ? reply.type : "null") + " error=" + code);
                return;
            }

            IsAuthenticatedSocket = true;
            _handshakeOk = true;
            _handshakeError = null;
            AuthTrace.Info("WS LIVE (auth_ok). Heartbeat ping/pong lo gestiona ClientWebSocket.");
            _ = ReceiveLoopAsync(ct);
        }

        /// <summary>
        /// Bucle continuo de escucha en segundo plano que encola las tramas recibidas hacia el hilo principal de Unity.
        /// </summary>
        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && _ws != null && _ws.State == WebSocketState.Open)
                {
                    string json = await ReceiveTextAsync(ct);
                    if (string.IsNullOrEmpty(json))
                        continue;
                    _incoming.Enqueue(json);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                AuthTrace.Warn("WS receive ended: " + ex.Message);
            }
        }

        /// <summary>
        /// Lee fragmentos binarios del socket y los decodifica a una cadena de texto UTF-8 completa.
        /// </summary>
        private async Task<string> ReceiveTextAsync(CancellationToken ct)
        {
            var buffer = new byte[8192];
            var sb = new StringBuilder();

            while (true)
            {
                WebSocketReceiveResult result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    int code = result.CloseStatus.HasValue ? (int)result.CloseStatus.Value : 0;
                    string reason = result.CloseStatusDescription ?? "";
                    AuthTrace.Info($"WS closed by server code={code} reason={reason}");
                    _incoming.Enqueue("__CLOSE__|" + code + "|" + reason);
                    return null;
                }

                sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                if (result.EndOfMessage)
                    return sb.ToString();
            }
        }

        /// <summary>
        /// EnvÃ­a una trama de texto JSON sobre el socket abierto de forma segura frente a concurrencia.
        /// </summary>
        private async Task SendTextAsync(string json)
        {
            if (_ws == null || _ws.State != WebSocketState.Open)
                return;

            await _sendLock.WaitAsync();
            try
            {
                byte[] raw = Encoding.UTF8.GetBytes(json);
                await _ws.SendAsync(new ArraySegment<byte>(raw), WebSocketMessageType.Text, true, CancellationToken.None);
            }
            catch (Exception ex)
            {
                AuthTrace.Warn("WS send failed: " + ex.Message);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        /// <summary>
        /// Procesa periÃ³dicamente en el hilo principal las tramas y eventos encolados desde los hilos de red.
        /// </summary>
        private void Update()
        {
            while (_incoming.TryDequeue(out string item))
                HandleIncoming(item);
        }

        /// <summary>
        /// Deserializa y despacha los mensajes entrantes hacia los manejadores de desafÃ­os o de cierre de sesiÃ³n.
        /// </summary>
        private void HandleIncoming(string item)
        {
            if (item != null && item.StartsWith("__CLOSE__|"))
            {
                string[] parts = item.Split('|');
                int code = 0;
                if (parts.Length > 1)
                    int.TryParse(parts[1], out code);
                HandleClose(code, parts.Length > 2 ? parts[2] : "");
                return;
            }

            AccountWsMessage msg;
            try
            {
                msg = JsonUtility.FromJson<AccountWsMessage>(item);
            }
            catch
            {
                return;
            }

            if (msg == null || string.IsNullOrEmpty(msg.type))
                return;

            switch (msg.type)
            {
                case AccountWsTypes.SessionChallenge:
                    AuthTrace.Info($"WS â† session_challenge id={msg.challengeId} expiresAt={msg.expiresAt}");
                    OnSessionChallenge?.Invoke(msg);
                    break;
                case AccountWsTypes.SessionReplaced:
                    AuthTrace.Warn("WS â† session_replaced");
                    HandleSessionReplaced();
                    break;
                default:
                    AuthTrace.Info("WS â† type=" + msg.type);
                    break;
            }
        }

        /// <summary>
        /// EvalÃºa si el cÃ³digo o motivo de cierre del socket corresponde a una sustituciÃ³n forzada de sesiÃ³n.
        /// </summary>
        private void HandleClose(int code, string reason)
        {
            IsAuthenticatedSocket = false;
            if (code == SessionReplacedCloseCode || reason == "SESSION_REPLACED")
                HandleSessionReplaced();
        }

        /// <summary>
        /// Ejecuta las acciones necesarias cuando la cuenta ha sido abierta en otro dispositivo:
        /// Notifica observadores, registra feedback pendiente, cierra la sesiÃ³n en memoria y redirige a Scene_Login.
        /// </summary>
        private void HandleSessionReplaced()
        {
            if (_handlingReplace)
                return;
            _handlingReplace = true;
            try
            {
                OnSessionReplaced?.Invoke();
                AuthFeedback.Set("Tu cuenta se ha abierto en otro dispositivo.");
                if (AuthSession.Instance != null)
                    AuthSession.Instance.SignOut();
                AuthTrace.Warn($"WS session_replaced â†’ SignOut y carga {_loginSceneName}");
                if (SceneManager.GetActiveScene().name != _loginSceneName)
                    SceneManager.LoadScene(_loginSceneName);
            }
            finally
            {
                _handlingReplace = false;
            }
        }

        /// <summary>
        /// Cancela tareas asÃ­ncronas, aborta el socket y libera los descriptores de red.
        /// </summary>
        private void DisconnectInternal()
        {
            IsAuthenticatedSocket = false;
            try { _sessionCts?.Cancel(); } catch { /* ignore */ }
            _sessionCts = null;

            if (_ws == null)
                return;

            AuthTrace.Info("WS disconnect (Abort)");
            try { _ws.Abort(); } catch { /* ignore */ }
            try { _ws.Dispose(); } catch { /* ignore */ }
            _ws = null;
        }
    }
}