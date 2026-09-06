using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.Networking.Runtime;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Presentador de interfaz que muestra un banner de notificaciÃ³n flotante al regresar al menÃº
    /// principal si la partida online terminÃ³ abruptamente (ej. abandono voluntario, host desconectado,
    /// o pÃ©rdida de conexiÃ³n). Consume mensajes pendientes en OnlineLeaveFeedback y oculta
    /// el banner automÃ¡ticamente tras unos segundos.
    /// 
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se ubica en un GameObject dentro de la escena Scene_MainMenu o se auto-genera un Canvas
    /// mÃ­nimo en runtime si no se encuentra en la jerarquÃ­a.
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - bannerRoot: Contenedor visual del banner de notificaciÃ³n.
    /// - messageText: Texto TMP donde se plasma la causa del abandono.
    /// - dismissButton: BotÃ³n opcional para cerrar el banner manualmente.
    /// - autoHideSeconds: DuraciÃ³n en segundos reales antes de auto-ocultarse (6s por defecto).
    /// - OnlineLeaveFeedback: AlmacÃ©n estÃ¡tico que guarda el mensaje entre cambios de escena.
    /// </summary>
    public sealed class OnlineLeaveBannerPresenter : MonoBehaviour
    {
        [Header("Referencias Visuales")]
        [Tooltip("GameObject raÃ­z del banner flotante.")]
        [SerializeField] private GameObject bannerRoot;
        [Tooltip("Componente TMP_Text donde se escribe el mensaje explicativo.")]
        [SerializeField] private TMP_Text messageText;
        [Tooltip("BotÃ³n opcional para cerrar el banner.")]
        [SerializeField] private Button dismissButton;
        [Tooltip("Tiempo en segundos antes de que el banner desaparezca automÃ¡ticamente.")]
        [SerializeField] private float autoHideSeconds = 6f;

        private float _hideAt = -1f;

        /// <summary>
        /// Vincula el botÃ³n de cierre y asegura que el banner inicie oculto.
        /// </summary>
        private void Awake()
        {
            if (dismissButton != null)
                dismissButton.onClick.AddListener(Hide);

            if (bannerRoot != null)
                bannerRoot.SetActive(false);
        }

        /// <summary>
        /// Al arrancar el menÃº principal, comprueba si hay notificaciones pendientes en OnlineLeaveFeedback.
        /// </summary>
        private void Start()
        {
            TryShowPending();
        }

        /// <summary>
        /// Al reactivar el GameObject, vuelve a comprobar si quedÃ³ algÃºn mensaje pendiente.
        /// </summary>
        private void OnEnable()
        {
            TryShowPending();
        }

        /// <summary>
        /// EvalÃºa el tiempo transcurrido con Time.unscaledTime para auto-ocultar el banner.
        /// </summary>
        private void Update()
        {
            if (_hideAt > 0f && Time.unscaledTime >= _hideAt)
                Hide();
        }

        /// <summary>
        /// Consume el mensaje en OnlineLeaveFeedback y lo proyecta en el banner si existe.
        /// </summary>
        public void TryShowPending()
        {
            if (!OnlineLeaveFeedback.HasPending)
                return;

            string msg = OnlineLeaveFeedback.Consume();
            Show(msg);
        }

        /// <summary>
        /// Muestra el mensaje en el banner y programa el temporizador de auto-ocultaciÃ³n.
        /// Si falta la interfaz, invoca EnsureUi() para construir un banner de contingencia.
        /// </summary>
        /// <param name="message">Texto a proyectar al jugador.</param>
        public void Show(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            EnsureUi();

            if (messageText != null)
                messageText.text = message;

            if (bannerRoot != null)
                bannerRoot.SetActive(true);

            _hideAt = autoHideSeconds > 0f ? Time.unscaledTime + autoHideSeconds : -1f;
            Debug.Log($"[OnlineLeaveBanner] {message}");
        }

        /// <summary>
        /// Oculta el banner y desactiva el temporizador.
        /// </summary>
        public void Hide()
        {
            _hideAt = -1f;
            if (bannerRoot != null)
                bannerRoot.SetActive(false);
        }

        /// <summary>
        /// Construye un Canvas y un banner con TextMeshPro en runtime como fallback si no existe en la escena.
        /// </summary>
        private void EnsureUi()
        {
            if (bannerRoot != null && messageText != null)
                return;

            // Fallback runtime (si no estÃ¡ cableado en la escena)
            var canvasGo = new GameObject("OnlineLeaveBannerCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();

            bannerRoot = new GameObject("Banner");
            bannerRoot.transform.SetParent(canvasGo.transform, false);
            var rt = bannerRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.1f, 0.75f);
            rt.anchorMax = new Vector2(0.9f, 0.92f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = bannerRoot.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.75f);

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(bannerRoot.transform, false);
            var textRt = textGo.AddComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(20, 10);
            textRt.offsetMax = new Vector2(-20, -10);
            messageText = textGo.AddComponent<TextMeshProUGUI>();
            messageText.alignment = TextAlignmentOptions.Center;
            messageText.fontSize = 36;
            messageText.color = Color.white;
        }
    }
}