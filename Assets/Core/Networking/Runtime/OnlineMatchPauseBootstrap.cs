using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;
using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.Core.Input.Session;
using CapsuleArena.UI.Menus.Pause;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// Asegura menú Escape en SceneOnlineMatch (no congela la partida).
    /// Continuar / Abandonar → RequestLeave vía ExitToMenuHandler.
    /// </summary>
    public sealed class OnlineMatchPauseBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            if (FindFirstObjectByType<LocalPauseController>() != null)
            {
                EnsureEventSystem();
                return;
            }

            BuildRuntimePauseUi();
        }

        private static void BuildRuntimePauseUi()
        {
            EnsureEventSystem();

            var root = new GameObject("OnlinePauseSystem");

            var pause = root.AddComponent<LocalPauseController>();
            root.AddComponent<SessionPauseInputHandler>();
            var exit = root.AddComponent<ExitToMenuHandler>();

            var canvasGo = new GameObject("PauseCanvas");
            canvasGo.transform.SetParent(root.transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 4000;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();
            canvasGo.SetActive(false);

            var panel = new GameObject("Panel");
            panel.transform.SetParent(canvasGo.transform, false);
            var panelRt = panel.AddComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;
            var panelImg = panel.AddComponent<Image>();
            panelImg.color = new Color(0f, 0f, 0f, 0.65f);
            panelImg.raycastTarget = true;

            CreateTmp(panel.transform, "Title", "PAUSA", 48, new Vector2(0.5f, 0.72f));
            CreateTmp(panel.transform, "Hint",
                "La partida ONLINE sigue en curso.\nContinuar o Abandonar.", 28, new Vector2(0.5f, 0.58f));

            var btnContinue = CreateButton(panel.transform, "BtnContinue", "CONTINUAR", new Vector2(0.5f, 0.42f));
            var btnExit = CreateButton(panel.transform, "BtnExit", "ABANDONAR", new Vector2(0.5f, 0.28f));

            var presenter = root.AddComponent<PauseMenuPresenter>();
            presenter.WireRuntime(pause, canvasGo, btnContinue, btnExit, exit);

            Debug.Log("[OnlineMatchPauseBootstrap] Menú Escape online + EventSystem listos.");
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || Object.FindFirstObjectByType<EventSystem>() != null)
                return;

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();

            // Proyecto usa New Input System
            var uiModule = esGo.AddComponent<InputSystemUIInputModule>();
            uiModule.AssignDefaultActions();

            Debug.Log("[OnlineMatchPauseBootstrap] EventSystem creado (faltaba en SceneOnlineMatch).");
        }

        private static TMP_Text CreateTmp(Transform parent, string name, string text, float size, Vector2 anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(900, 120);
            rt.anchoredPosition = Vector2.zero;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false; // no robe clics a los botones
            return tmp;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(360, 70);
            rt.anchoredPosition = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.15f, 0.15f, 0.18f, 0.95f);
            img.raycastTarget = true;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);
            var textRt = textGo.AddComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 32;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            return btn;
        }
    }
}
