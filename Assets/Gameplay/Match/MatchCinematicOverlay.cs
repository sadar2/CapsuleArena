using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Match
{
    /// <summary>
    /// Pantalla a negro a pantalla completa: intro Ready/Go y outro GAME OVER.
    /// </summary>
    public static class MatchCinematicOverlay
    {
        private static GameObject _root;
        private static Image _veil;
        private static TextMeshProUGUI _label;

        public static void ShowReady() => Show("Ready!", new Color(0f, 0f, 0f, 0.92f));
        public static void ShowGo() => Show("Go!", new Color(0f, 0f, 0f, 0.88f));
        public static void ShowGameOver() => Show("GAME OVER!", Color.black);

        public static void Hide()
        {
            if (_root != null)
                _root.SetActive(false);
        }

        public static bool IsVisible => _root != null && _root.activeInHierarchy;

        private static void Show(string text, Color veil)
        {
            EnsureBuilt();
            if (_veil != null)
                _veil.color = veil;
            if (_label != null)
                _label.text = text ?? "";
            _root.SetActive(true);
        }

        private static void EnsureBuilt()
        {
            if (_root != null)
                return;

            _root = new GameObject("MatchCinematicOverlay");
            Object.DontDestroyOnLoad(_root);

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(_root.transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5300;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            var panel = new GameObject("Veil");
            panel.transform.SetParent(canvasGo.transform, false);
            var panelRt = panel.AddComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;
            _veil = panel.AddComponent<Image>();
            _veil.color = Color.black;
            _veil.raycastTarget = true;

            var textGo = new GameObject("Headline");
            textGo.transform.SetParent(panel.transform, false);
            var rt = textGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _label = textGo.AddComponent<TextMeshProUGUI>();
            _label.alignment = TextAlignmentOptions.Center;
            _label.fontSize = 120;
            _label.fontStyle = FontStyles.Bold;
            _label.color = Color.white;
            _label.outlineWidth = 0.28f;
            _label.outlineColor = Color.black;
            _label.textWrappingMode = TextWrappingModes.NoWrap;
            _label.raycastTarget = false;

            _root.SetActive(false);
        }
    }
}
