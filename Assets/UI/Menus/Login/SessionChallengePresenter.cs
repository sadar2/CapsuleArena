using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using CapsuleArena.Core.Auth;

namespace CapsuleArena.UI.Menus.Login
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Presentador de interfaz de usuario para el diÃ¡logo modal de desafÃ­o de sesiÃ³n concurrente (session_challenge).
    /// Forma parte del sistema de sesiÃ³n Ãºnica activa (Fase 8.3.6).
    /// Cuando otro dispositivo intenta iniciar sesiÃ³n con la misma cuenta del jugador, el backend emite
    /// una advertencia al cliente activo. Este componente muestra una ventana emergente de alta prioridad
    /// visual con una cuenta regresiva que refleja exactamente el tiempo lÃ­mite dictado por el servidor
    /// (~20 segundos), permitiendo:
    /// - Aceptar: Cede la sesiÃ³n al nuevo dispositivo, desconectando este cliente.
    /// - Denegar: Rechaza la peticiÃ³n del intruso y conserva la sesiÃ³n en este dispositivo.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Singleton persistente en el GameObject "SessionChallengePresenter" creado dinÃ¡micamente mediante
    /// EnsureInstance(). Permanece activo entre escenas mediante DontDestroyOnLoad y genera su propio Canvas
    /// en tiempo de ejecuciÃ³n con sortingOrder 6000.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - AccountSessionWebSocketClient: Se suscribe al evento OnSessionChallenge y despacha la respuesta
    ///   mediante SendChallengeResponse(challengeId, accept).
    /// =================================================================================================
    /// </summary>
    public sealed class SessionChallengePresenter : MonoBehaviour
    {
        /// <summary>Instancia singleton accesible globalmente.</summary>
        public static SessionChallengePresenter Instance { get; private set; }

        private GameObject _root;
        private TMP_Text _message;
        private Button _accept;
        private Button _deny;
        private string _challengeId;
        private DateTime _expiresAtUtc;
        private bool _open;

        /// <summary>Garantiza la existencia del singleton en memoria.</summary>
        public static SessionChallengePresenter EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("SessionChallengePresenter");
            return go.AddComponent<SessionChallengePresenter>();
        }

        /// <summary>Inicializa el singleton y construye la interfaz grÃ¡fica programÃ¡tica.</summary>
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureUi();
            Hide();
        }

        private void OnEnable()
        {
            TryBindWs();
        }

        private void OnDisable()
        {
            if (AccountSessionWebSocketClient.Instance != null)
                AccountSessionWebSocketClient.Instance.OnSessionChallenge -= HandleChallenge;
        }

        /// <summary>
        /// Actualiza la cuenta regresiva visual y cierra automÃ¡ticamente el diÃ¡logo si vence el tiempo lÃ­mite.
        /// </summary>
        private void Update()
        {
            TryBindWs();

            if (!_open)
                return;

            double remain = (_expiresAtUtc - DateTime.UtcNow).TotalSeconds;
            if (remain <= 0)
            {
                AuthTrace.Info("Challenge UI: timeout local (el servidor aplica TIMEOUT).");
                Hide();
                return;
            }

            RefreshText(remain);
        }

        /// <summary>Vincula los eventos de desafÃ­o procedentes del cliente WebSocket.</summary>
        private void TryBindWs()
        {
            var ws = AccountSessionWebSocketClient.Instance;
            if (ws == null)
                return;

            ws.OnSessionChallenge -= HandleChallenge;
            ws.OnSessionChallenge += HandleChallenge;
        }

        /// <summary>Manejador disparado cuando el backend emite un desafÃ­o de concurrencia.</summary>
        private void HandleChallenge(AccountWsMessage msg)
        {
            if (msg == null || string.IsNullOrEmpty(msg.challengeId))
                return;

            _challengeId = msg.challengeId;
            _expiresAtUtc = ParseExpiresAt(msg.expiresAt);
            _open = true;
            if (_root != null)
                _root.SetActive(true);

            AuthTrace.Info($"Challenge UI abierto id={_challengeId} expiresAt={msg.expiresAt}");
            RefreshText((_expiresAtUtc - DateTime.UtcNow).TotalSeconds);
        }

        private void OnAccept() => Respond(true);
        private void OnDeny() => Respond(false);

        /// <summary>Transmite la decisiÃ³n del usuario al servidor a travÃ©s del WebSocket y cierra el diÃ¡logo.</summary>
        private void Respond(bool accept)
        {
            if (!_open || string.IsNullOrEmpty(_challengeId))
                return;

            var ws = AccountSessionWebSocketClient.Instance;
            if (ws != null)
                ws.SendChallengeResponse(_challengeId, accept);

            AuthTrace.Info($"Challenge UI â†’ {(accept ? "accept" : "deny")} id={_challengeId}");
            Hide();
        }

        /// <summary>Oculta el modal de desafÃ­o.</summary>
        private void Hide()
        {
            _open = false;
            _challengeId = null;
            if (_root != null)
                _root.SetActive(false);
        }

        /// <summary>Actualiza el texto descriptivo y los segundos restantes en el panel.</summary>
        private void RefreshText(double remainSeconds)
        {
            if (_message == null)
                return;

            int sec = Mathf.Max(0, Mathf.CeilToInt((float)remainSeconds));
            _message.text =
                "Alguien estÃ¡ intentando iniciar sesiÃ³n con tu cuenta.\n" +
                "Si aceptas, se te desconectarÃ¡.\n\n" +
                $"Tiempo para decidir: {sec}s";
        }

        /// <summary>Parsea la fecha de expiraciÃ³n en formato ISO-8601 a DateTime UTC.</summary>
        private static DateTime ParseExpiresAt(string iso)
        {
            if (DateTime.TryParse(iso, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
            {
                if (dt.Kind == DateTimeKind.Unspecified)
                    dt = DateTime.SpecifyKind(dt, DateTimeKind.Utc);
                return dt.ToUniversalTime();
            }

            return DateTime.UtcNow.AddSeconds(20);
        }

        /// <summary>Construye la jerarquÃ­a visual del modal y sus botones dinÃ¡micamente si no existen.</summary>
        private void EnsureUi()
        {
            if (_root != null)
                return;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var canvasGo = new GameObject("SessionChallengeCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 6000;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();

            _root = new GameObject("Panel");
            _root.transform.SetParent(canvasGo.transform, false);
            var panelRt = _root.AddComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.2f, 0.3f);
            panelRt.anchorMax = new Vector2(0.8f, 0.7f);
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;
            _root.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.08f, 0.94f);

            var textGo = new GameObject("Message");
            textGo.transform.SetParent(_root.transform, false);
            var textRt = textGo.AddComponent<RectTransform>();
            textRt.anchorMin = new Vector2(0.05f, 0.38f);
            textRt.anchorMax = new Vector2(0.95f, 0.92f);
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            _message = textGo.AddComponent<TextMeshProUGUI>();
            _message.alignment = TextAlignmentOptions.Center;
            _message.fontSize = 28;
            _message.color = Color.white;

            _accept = CreateButton(_root.transform, "Accept", "Aceptar (desconectar)", new Vector2(0.08f, 0.08f), new Vector2(0.48f, 0.32f), new Color(0.2f, 0.55f, 0.25f));
            _deny = CreateButton(_root.transform, "Deny", "Denegar", new Vector2(0.52f, 0.08f), new Vector2(0.92f, 0.32f), new Color(0.55f, 0.2f, 0.2f));
            _accept.onClick.AddListener(OnAccept);
            _deny.onClick.AddListener(OnDeny);
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 min, Vector2 max, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.AddComponent<Image>().color = color;
            var btn = go.AddComponent<Button>();

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);
            var trt = textGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 24;
            tmp.color = Color.white;
            return btn;
        }
    }
}