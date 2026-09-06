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
    /// Cliente WebSocket de sesión única (Fase 8.3.5).
    ///
    /// Flujo: conectar /ws → esperar connected → enviar auth+token → esperar auth_ok.
    /// ClientWebSocket responde ping/pong del servidor (KeepAliveInterval).
    /// Challenge Accept/Deny: evento listo; UI en 8.3.6.
    /// Cierre 4001 SESSION_REPLACED → SignOut y Scene_Login.
    /// </summary>
    public sealed class AccountSessionWebSocketClient : MonoBehaviour
    {
        public const int SessionReplacedCloseCode = 4001;

        public static AccountSessionWebSocketClient Instance { get; private set; }

        public bool IsAuthenticatedSocket { get; private set; }

        public event Action<AccountWsMessage> OnSessionChallenge;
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

        public static AccountSessionWebSocketClient EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("AccountSessionWebSocket");
            return go.AddComponent<AccountSessionWebSocketClient>();
        }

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

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            DisconnectInternal();
        }

        public void ConnectAuthenticated(string token, Action<bool, string> onDone)
        {
            AuthTrace.Info($"WS connect requested token={AuthTrace.MaskToken(token)}");
            StartCoroutine(ConnectRoutine(token, onDone));
        }

        public void Disconnect()
        {
            DisconnectInternal();
        }

        public void SendChallengeResponse(string challengeId, bool accept)
        {
            var msg = new AccountWsMessage
            {
                type = AccountWsTypes.SessionChallengeResponse,
                challengeId = challengeId,
                decision = accept ? "accept" : "deny"
            };
            _ = SendTextAsync(JsonUtility.ToJson(msg));
            AuthTrace.Info($"WS → session_challenge_response id={challengeId} decision={(accept ? "accept" : "deny")}");
        }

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
                onDone?.Invoke(false, "No hay token de sesión.");
                yield break;
            }

            AuthTrace.Info($"WS → conectar {_config.WebSocketUrl} timeout={Mathf.Max(8f, _config.HttpTimeoutSeconds)}s");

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
                onDone?.Invoke(false, "Tiempo agotado al abrir la sesión WebSocket.");
                yield break;
            }

            if (task.IsFaulted)
            {
                string err = task.Exception != null
                    ? task.Exception.GetBaseException().Message
                    : "Error WebSocket.";
                AuthTrace.Warn("WS Connect fault: " + err);
                DisconnectInternal();
                onDone?.Invoke(false, "No se pudo abrir el WebSocket. ¿Está la API en marcha?");
                yield break;
            }

            AuthTrace.Info(_handshakeOk
                ? "WS handshake OK (auth_ok)"
                : "WS handshake FAIL → " + _handshakeError);
            onDone?.Invoke(_handshakeOk, _handshakeError);
        }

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
            AuthTrace.Info("WS ← " + AuthTrace.RedactJson(first));
            var hello = JsonUtility.FromJson<AccountWsMessage>(first);
            if (hello == null || hello.type != AccountWsTypes.Connected)
            {
                _handshakeOk = false;
                _handshakeError = "El servidor WebSocket no envió connected.";
                AuthTrace.Warn("WS primer mensaje inesperado: " + first);
                return;
            }

            var auth = new AccountWsMessage
            {
                type = AccountWsTypes.Auth,
                token = token
            };
            string authJson = JsonUtility.ToJson(auth);
            AuthTrace.Info("WS → " + AuthTrace.RedactJson(authJson));
            await SendTextAsync(authJson);

            string second = await ReceiveTextAsync(ct);
            AuthTrace.Info("WS ← " + AuthTrace.RedactJson(second));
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

        private void Update()
        {
            while (_incoming.TryDequeue(out string item))
                HandleIncoming(item);
        }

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
                    AuthTrace.Info($"WS ← session_challenge id={msg.challengeId} expiresAt={msg.expiresAt}");
                    OnSessionChallenge?.Invoke(msg);
                    break;
                case AccountWsTypes.SessionReplaced:
                    AuthTrace.Warn("WS ← session_replaced");
                    HandleSessionReplaced();
                    break;
                default:
                    AuthTrace.Info("WS ← type=" + msg.type);
                    break;
            }
        }

        private void HandleClose(int code, string reason)
        {
            IsAuthenticatedSocket = false;
            if (code == SessionReplacedCloseCode || reason == "SESSION_REPLACED")
                HandleSessionReplaced();
        }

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
                AuthTrace.Warn($"WS session_replaced → SignOut y carga {_loginSceneName}");
                if (SceneManager.GetActiveScene().name != _loginSceneName)
                    SceneManager.LoadScene(_loginSceneName);
            }
            finally
            {
                _handlingReplace = false;
            }
        }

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
