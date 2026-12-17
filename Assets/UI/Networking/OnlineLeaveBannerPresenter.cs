using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.Networking.Runtime;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// PROPÓSITO:
    /// Presentador de interfaz que muestra un banner de notificación flotante al regresar al menú
    /// principal si la partida online terminó abruptamente (ej. abandono voluntario, host desconectado,
    /// o pérdida de conexión). Consume mensajes pendientes en OnlineLeaveFeedback y oculta
    /// el banner automáticamente tras unos segundos.
    /// 
    /// DÓNDE SE COLOCA (UNITY):
    /// Se ubica en un GameObject dentro de la escena Scene_MainMenu o se auto-genera un Canvas
    /// mínimo en runtime si no se encuentra en la jerarquía.
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - bannerRoot: Contenedor visual del banner de notificación.
    /// - messageText: Texto TMP donde se plasma la causa del abandono.
    /// - dismissButton: Botón opcional para cerrar el banner manualmente.
    /// - autoHideSeconds: Duración en segundos reales antes de auto-ocultarse (6s por defecto).
    /// - OnlineLeaveFeedback: Almacén estático que guarda el mensaje entre cambios de escena.
    /// </summary>
    public sealed class OnlineLeaveBannerPresenter : MonoBehaviour
    {
        [Header("Referencias Visuales")]
        [Tooltip("GameObject raíz del banner flotante.")]
        [SerializeField] private GameObject bannerRoot;
        [Tooltip("Componente TMP_Text donde se escribe el mensaje explicativo.")]
        [SerializeField] private TMP_Text messageText;
        [Tooltip("Botón opcional para cerrar el banner.")]
        [SerializeField] private Button dismissButton;
        [Tooltip("Tiempo en segundos antes de que el banner desaparezca automáticamente.")]
        [SerializeField] private float autoHideSeconds = 6f;

        private float _hideAt = -1f;

        /// <summary>
        /// Vincula el botón de cierre y asegura que el banner inicie oculto.
        /// </summary>
        private void Awake()
        {
            if (dismissButton != null)
                dismissButton.onClick.AddListener(Hide);

            if (bannerRoot != null)
                bannerRoot.SetActive(false);
        }

        /// <summary>
        /// Al arrancar el menú principal, comprueba si hay notificaciones pendientes en OnlineLeaveFeedback.
        /// </summary>
        private void Start()
        {
            TryShowPending();
        }

        /// <summary>
        /// Al reactivar el GameObject, vuelve a comprobar si quedó algún mensaje pendiente.
        /// </summary>
        private void OnEnable()
        {
            TryShowPending();
        }

        /// <summary>
        /// Evalúa el tiempo transcurrido con Time.unscaledTime para auto-ocultar el banner.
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
        /// Muestra el mensaje en el banner y programa el temporizador de auto-ocultación.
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

            // Fallback runtime (si no está cableado en la escena)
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