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
    /// PROPÃ“SITO:
    /// Constructor e inyector en tiempo de ejecuciÃ³n del menÃº de pausa / desconexiÃ³n para la escena de juego online (<c>SceneOnlineMatch</c>).
    /// Asegura que la tecla Escape o el botÃ³n de pausa mÃ³vil abran una interfaz limpia que permita:
    /// 1. Continuar jugando (cerrar el menÃº sin congelar la partida, ya que el partido online sigue corriendo en tiempo real).
    /// 2. Abandonar la partida de manera controlada invocando el flujo de <see cref="ExitToMenuHandler"/> y <see cref="OnlineLobbyService2.RequestLeave"/>.
    /// 3. Garantizar la presencia de un <see cref="EventSystem"/> con <see cref="InputSystemUIInputModule"/> funcional en la escena.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Adjunto a un GameObject en la escena de juego en red (<c>SceneOnlineMatch</c>) o instanciado durante el arranque de partida.
    /// </summary>
    public sealed class OnlineMatchPauseBootstrap : MonoBehaviour
    {
        /// <summary>
        /// Comprueba si ya existe un presentador de pausa con UI en la escena; si no, construye la UI en runtime.
        /// </summary>
        private void Awake()
        {
            EnsureEventSystem();

            if (FindFirstObjectByType<PauseMenuPresenter>() != null)
                return;

            BuildRuntimePauseUi();
        }

        /// <summary>
        /// Ensambla programáticamente la jerarquía completa del Canvas de pausa online y sus botones.
        /// </summary>
        private static void BuildRuntimePauseUi()
        {
            EnsureEventSystem();

            var root = new GameObject("OnlinePauseSystem");

            var pause = FindFirstObjectByType<LocalPauseController>();
            if (pause == null)
                pause = root.AddComponent<LocalPauseController>();

            var pauseInput = FindFirstObjectByType<SessionPauseInputHandler>();
            if (pauseInput == null)
                root.AddComponent<SessionPauseInputHandler>();

            var exit = FindFirstObjectByType<ExitToMenuHandler>();
            if (exit == null)
                exit = root.AddComponent<ExitToMenuHandler>();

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

            Debug.Log("[OnlineMatchPauseBootstrap] MenÃº Escape online + EventSystem listos.");
        }

        /// <summary>
        /// Comprueba la presencia de un EventSystem activo en la escena; si falta, crea uno configurado con el nuevo Input System.
        /// </summary>
        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || Object.FindFirstObjectByType<EventSystem>() != null)
                return;

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();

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
            tmp.raycastTarget = false;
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