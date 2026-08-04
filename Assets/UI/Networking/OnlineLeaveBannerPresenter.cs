using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.Networking.Runtime;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// Muestra el mensaje de abandono / host perdido al volver al menú.
    /// Ponlo en Scene_MainMenu (o se crea uno mínimo en runtime si falta UI).
    /// </summary>
    public sealed class OnlineLeaveBannerPresenter : MonoBehaviour
    {
        [SerializeField] private GameObject bannerRoot;
        [SerializeField] private TMP_Text messageText;
        [SerializeField] private Button dismissButton;
        [SerializeField] private float autoHideSeconds = 6f;

        private float _hideAt = -1f;

        private void Awake()
        {
            if (dismissButton != null)
                dismissButton.onClick.AddListener(Hide);

            if (bannerRoot != null)
                bannerRoot.SetActive(false);
        }

        private void Start()
        {
            TryShowPending();
        }

        private void OnEnable()
        {
            TryShowPending();
        }

        private void Update()
        {
            if (_hideAt > 0f && Time.unscaledTime >= _hideAt)
                Hide();
        }

        public void TryShowPending()
        {
            if (!OnlineLeaveFeedback.HasPending)
                return;

            string msg = OnlineLeaveFeedback.Consume();
            Show(msg);
        }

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

        public void Hide()
        {
            _hideAt = -1f;
            if (bannerRoot != null)
                bannerRoot.SetActive(false);
        }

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
