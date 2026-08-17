using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// Overlay de fin de partida online.
    /// Click izq/der, Espacio o Intro → oculta y vuelve al menú principal.
    /// </summary>
    public static class OnlineMatchEndOverlay
    {
        private static GameObject _root;
        private static OnlineMatchEndDismissDriver _driver;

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

        public static void Hide()
        {
            if (_root != null)
                _root.SetActive(false);
        }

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

            CreateTmp(panel.transform, "Headline", "¡Fin del Juego!", 56, new Vector2(0.5f, 0.62f));
            CreateTmp(panel.transform, "Detail", "", 36, new Vector2(0.5f, 0.48f));
            CreateTmp(
                panel.transform,
                "Hint",
                "Click · Espacio · Intro para volver al menú",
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
    /// Escucha input (Input System) mientras el overlay está visible.
    /// </summary>
    public sealed class OnlineMatchEndDismissDriver : MonoBehaviour
    {
        private bool _armed;
        private bool _dismissed;
        private float _armAt = -1f;

        public void Arm()
        {
            _dismissed = false;
            _armed = true;
            // Evita que el mismo frame / click residual cierre al instante.
            _armAt = Time.unscaledTime + 0.35f;
        }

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

        private static void DismissToMainMenu()
        {
            Debug.Log("[OnlineMatchEndOverlay] Dismiss → MainMenu");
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
