using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Gestor estÃ¡tico de secuencias cinemÃ¡ticas textuales a pantalla completa con velo oscurecedor.
    /// Crea en tiempo de ejecuciÃ³n un Canvas superpuesto en el nivel mÃ¡s alto de renderizado (<see cref="Canvas.sortingOrder"/> = 5300)
    /// marcado con <see cref="Object.DontDestroyOnLoad"/> para mostrar rÃ³tulos impactantes y bloquear la vista:
    /// - Cuenta atrÃ¡s e inicio: "Ready!" y "Go!".
    /// - Cierre de partido: "GAME OVER!".
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// No se aÃ±ade manualmente a ningÃºn GameObject. Se genera procedimentalmente en tiempo de ejecuciÃ³n
    /// la primera vez que se invoca cualquiera de sus mÃ©todos estÃ¡ticos (<see cref="ShowReady"/>, etc.).
    ///
    /// DEPENDENCIAS:
    /// - <see cref="TextMeshProUGUI"/> para tipografÃ­a de gran tamaÃ±o y contorno de alto contraste.
    /// - <see cref="Image"/> como velo semitransparente u opaco con raycast bloqueador.
    /// </summary>
    public static class MatchCinematicOverlay
    {
        private static GameObject _root;
        private static Image _veil;
        private static TextMeshProUGUI _label;

        /// <summary>Muestra el rÃ³tulo cinemÃ¡tico "Ready!" con velo negro al 92% de opacidad.</summary>
        public static void ShowReady() => Show("Ready!", new Color(0f, 0f, 0f, 0.92f));

        /// <summary>Muestra el rÃ³tulo cinemÃ¡tico "Go!" con velo negro al 88% de opacidad.</summary>
        public static void ShowGo() => Show("Go!", new Color(0f, 0f, 0f, 0.88f));

        /// <summary>Muestra el rÃ³tulo cinemÃ¡tico "GAME OVER!" con pantalla en negro absoluto.</summary>
        public static void ShowGameOver() => Show("GAME OVER!", Color.black);

        /// <summary>
        /// Oculta el rÃ³tulo cinemÃ¡tico y devuelve la visibilidad al juego.
        /// </summary>
        public static void Hide()
        {
            if (_root != null)
                _root.SetActive(false);
        }

        /// <summary>Indica si el overlay cinemÃ¡tico se encuentra visible actualmente en pantalla.</summary>
        public static bool IsVisible => _root != null && _root.activeInHierarchy;

        /// <summary>
        /// Construye el overlay si aÃºn no existe, asigna el texto y color del velo y lo activa.
        /// </summary>
        private static void Show(string text, Color veil)
        {
            EnsureBuilt();
            if (_veil != null)
                _veil.color = veil;
            if (_label != null)
                _label.text = text ?? "";
            _root.SetActive(true);
        }

        /// <summary>
        /// Instancia procedimentalmente la jerarquÃ­a de UI completa:
        /// GameObject raÃ­z inmortal -> Canvas en espacio de pantalla con sorting order 5300 -> CanvasScaler 1080p ->
        /// Panel Image 'Veil' -> TextMeshProUGUI 'Headline' centrado de 120pt con borde grueso.
        /// </summary>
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