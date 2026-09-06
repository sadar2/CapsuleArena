using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Capa de presentaciÃ³n superpuesta (Overlay) para el fin de partida en partidas online.
    /// Despliega el resultado final (victoria, derrota o empate) e inhabilita entradas de gameplay.
    /// Permite al usuario cerrar la pantalla y retornar al menÃº principal mediante un clic de ratÃ³n,
    /// pulsaciÃ³n de barra espaciadora o tecla Intro.
    ///
    /// DÃ“NDE SE COLOCA:
    /// Clase estÃ¡tica que construye su Canvas persistente mediante <see cref="Object.DontDestroyOnLoad"/>
    /// en tiempo de ejecuciÃ³n. Invocada por <see cref="OnlineLobbyService2"/> y <see cref="NetworkMatchBootstrapOnline"/>.
    /// </summary>
    public static class OnlineMatchEndOverlay
    {
        private static GameObject _root;
        private static OnlineMatchEndDismissDriver _driver;

        /// <summary>
        /// Muestra el overlay de fin de partida con titular y mensaje explicativo.
        /// </summary>
        /// <param name="headline">Encabezado principal (e.g. "Â¡Victoria!", "Â¡Derrota!").</param>
        /// <param name="detail">Detalle de puntuaciÃ³n o motivo de fin.</param>
        public static void Show(string headline, string detail)
        {
            EnsureBuilt();
            var texts = _root.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length > 0)
                texts[0].text = headline;
            if (texts.Length > 1)
                texts[1].text = detail;

            OnlineLobbyService2.RestoreMenuCursor();
            _root.SetActive(true);
            if (_driver != null)
                _driver.Arm();
        }

        /// <summary>Oculta el overlay visual.</summary>
        public static void Hide()
        {
            if (_root != null)
                _root.SetActive(false);
        }

        /// <summary>
        /// Construye el Canvas y panel UI en runtime si aÃºn no existen.
        /// </summary>
        private static void EnsureBuilt()
        {
            if (_root != null)
                return;

            _root = new GameObject("OnlineMatchEndOverlay");
            Object.DontDestroyOnLoad(_root);
            _driver = _root.AddComponent<OnlineMatchEndDismissDriver>();

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(_root.transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();

            var panel = new GameObject("Panel");
            panel.transform.SetParent(canvasGo.transform, false);
            var panelRt = panel.AddComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;
            var img = panel.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.72f);
            img.raycastTarget = false;

            CreateTmp(panel.transform, "Headline", "Â¡Fin del Juego!", 56, new Vector2(0.5f, 0.62f));
            CreateTmp(panel.transform, "Detail", "", 36, new Vector2(0.5f, 0.48f));
            CreateTmp(
                panel.transform,
                "Hint",
                "Click â€¢ Espacio â€¢ Intro para volver al menÃº",
                24,
                new Vector2(0.5f, 0.28f));
        }

        private static void CreateTmp(Transform parent, string name, string text, float size, Vector2 anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(1100f, 140f);
            rt.anchoredPosition = Vector2.zero;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
        }
    }

    /// <summary>
    /// PROPÃ“SITO:
    /// Controlador mono-comportamiento que escucha eventos de entrada del nuevo Input System
    /// mientras el overlay de fin de partida estÃ¡ desplegado en pantalla.
    /// </summary>
    public sealed class OnlineMatchEndDismissDriver : MonoBehaviour
    {
        private bool _armed;
        private bool _dismissed;
        private float _armAt = -1f;

        /// <summary>
        /// Arma el disparador con un retardo de gracia (0.35s) para evitar que pulsaciones residuales cierren el menÃº instantÃ¡neamente.
        /// </summary>
        public void Arm()
        {
            _dismissed = false;
            _armed = true;
            _armAt = Time.unscaledTime + 0.35f;
        }

        /// <summary>
        /// Detecta clics o teclas de escape para abandonar hacia el menÃº principal.
        /// </summary>
        private void Update()
        {
            if (!_armed || _dismissed)
                return;

            if (Time.unscaledTime < _armAt)
                return;

            bool click = false;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                click =
                    mouse.leftButton.wasPressedThisFrame ||
                    mouse.rightButton.wasPressedThisFrame;
            }

            bool key = false;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                key =
                    keyboard.spaceKey.wasPressedThisFrame ||
                    keyboard.enterKey.wasPressedThisFrame ||
                    keyboard.numpadEnterKey.wasPressedThisFrame;
            }

            if (!click && !key)
                return;

            _dismissed = true;
            _armed = false;
            DismissToMainMenu();
        }

        /// <summary>
        /// Oculta el overlay, restablece el cursor y solicita el retorno limpio a la escena de menÃº principal.
        /// </summary>
        private static void DismissToMainMenu()
        {
            Debug.Log("[OnlineMatchEndOverlay] Dismiss -> MainMenu");
            OnlineMatchEndOverlay.Hide();
            OnlineLobbyService2.RestoreMenuCursor();

            var exit = Object.FindFirstObjectByType<ExitToMenuHandler>();
            if (exit != null)
            {
                exit.ExitToMenu();
                return;
            }

            if (OnlineLobbyService2.Instance != null)
            {
                OnlineLobbyService2.Instance.RequestLeave();
                return;
            }

            UnityEngine.SceneManagement.SceneManager.LoadScene("Scene_MainMenu");
        }
    }
}