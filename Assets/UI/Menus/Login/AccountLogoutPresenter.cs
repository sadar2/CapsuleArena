using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CapsuleArena.Core.Auth;

namespace CapsuleArena.UI.Menus.Login
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Controlador del menÃº y botÃ³n de cierre de sesiÃ³n (Logout) en el menÃº principal (Fase 8.3.7).
    /// Permite al jugador salir voluntariamente de su cuenta autenticada:
    /// - En Scene_MainMenu, pulsar la tecla Escape o hacer clic en DisconnectButton muestra/oculta el botÃ³n "Cerrar sesiÃ³n".
    /// - Al presionar "Cerrar sesiÃ³n", envÃ­a la revocaciÃ³n a POST /auth/logout en el backend.
    /// - Limpia las credenciales en memoria y disco (AuthSession.Instance.SignOut()), registra feedback y
    ///   carga inmediatamente la escena de inicio de sesiÃ³n (Scene_Login).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Singleton persistente en el GameObject "AccountLogoutPresenter" (DontDestroyOnLoad).
    /// Construye su propio Canvas de interfaz (AccountLogoutCanvas, sortingOrder 5500) en tiempo de diseÃ±o o ejecuciÃ³n.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - loginSceneName: Nombre de la escena de autenticaciÃ³n ("Scene_Login").
    /// - mainMenuSceneName: Nombre de la escena de menÃº principal ("Scene_MainMenu").
    /// - logoutHttpWaitSeconds: Tiempo mÃ¡ximo de espera para la respuesta HTTP antes de forzar el cierre local.
    /// =================================================================================================
    /// </summary>
    public sealed class AccountLogoutPresenter : MonoBehaviour
    {
        /// <summary>Instancia singleton accesible globalmente.</summary>
        public static AccountLogoutPresenter Instance { get; private set; }

        [SerializeField] private string loginSceneName = "Scene_Login";
        [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";
        [SerializeField] private float logoutHttpWaitSeconds = 3f;

        private GameObject _buttonRoot;
        private bool _busy;
        private bool _menuOpen;
        private bool _wiredDisconnectButton;

        /// <summary>Garantiza la existencia del singleton en memoria.</summary>
        public static AccountLogoutPresenter EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("AccountLogoutPresenter");
            return go.AddComponent<AccountLogoutPresenter>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildButton();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Start()
        {
            TryWireDisconnectButton();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _wiredDisconnectButton = false;
            SetMenuOpen(false);
            TryWireDisconnectButton();
        }

        /// <summary>Escucha la tecla Escape en el menÃº principal para alternar la visibilidad del botÃ³n de logout.</summary>
        private void Update()
        {
            bool inMainMenu = SceneManager.GetActiveScene().name == mainMenuSceneName;
            bool canToggle = !_busy
                && inMainMenu
                && AuthSession.Instance != null
                && AuthSession.Instance.IsAuthenticated;

            if (inMainMenu && !_wiredDisconnectButton)
            {
                TryWireDisconnectButton();
            }

            if (!canToggle)
            {
                if (_menuOpen)
                    SetMenuOpen(false);
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                ToggleMenu();
        }

        /// <summary>Alterna la visibilidad del botÃ³n de cierre de sesiÃ³n.</summary>
        public void ToggleMenu()
        {
            bool inMainMenu = SceneManager.GetActiveScene().name == mainMenuSceneName;
            bool canToggle = !_busy
                && inMainMenu
                && AuthSession.Instance != null
                && AuthSession.Instance.IsAuthenticated;

            if (canToggle)
                SetMenuOpen(!_menuOpen);
        }

        /// <summary>Busca el objeto DisconnectButton en Scene_MainMenu y le asocia ToggleMenu al hacer clic.</summary>
        private void TryWireDisconnectButton()
        {
            if (SceneManager.GetActiveScene().name != mainMenuSceneName)
                return;

            GameObject go = GameObject.Find("DisconnectButton");
            if (go == null)
            {
                var panel = GameObject.Find("PanelMainMenu");
                if (panel != null)
                {
                    var child = panel.transform.Find("DisconnectButton");
                    if (child != null)
                        go = child.gameObject;
                }
            }

            if (go == null)
                return;

            var btn = go.GetComponent<Button>();
            if (btn == null)
                btn = go.AddComponent<Button>();

            btn.onClick.RemoveListener(ToggleMenu);
            btn.onClick.AddListener(ToggleMenu);
            _wiredDisconnectButton = true;
            AuthTrace.Info("[AccountLogoutPresenter] DisconnectButton cableado exitosamente a ToggleMenu.");
        }

        private void SetMenuOpen(bool open)
        {
            _menuOpen = open;
            if (_buttonRoot != null)
                _buttonRoot.SetActive(open);

            if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                AuthTrace.Info("Logout UI visible (Escape en menÃº)");
            }
        }

        /// <summary>Manejador invocado al pulsar el botÃ³n de cierre de sesiÃ³n.</summary>
        public void LogoutClicked()
        {
            if (_busy)
                return;
            StartCoroutine(LogoutRoutine());
        }

        /// <summary>
        /// Corrutina que envÃ­a la peticiÃ³n POST /auth/logout, limpia la sesiÃ³n local y redirige a Scene_Login.
        /// </summary>
        private IEnumerator LogoutRoutine()
        {
            _busy = true;
            string token = AuthSession.Instance != null ? AuthSession.Instance.Token : null;
            AuthTrace.Info("Logout UI â†’ POST /auth/logout (mÃ¡x. " + logoutHttpWaitSeconds + "s)");

            bool httpDone = false;
            if (!string.IsNullOrEmpty(token))
            {
                AccountApiClient.EnsureInstance().Logout(token, result =>
                {
                    httpDone = true;
                    if (result != null && result.ok)
                        AuthTrace.Info("Logout HTTP OK (sesiÃ³n revocada en servidor)");
                    else
                        AuthTrace.Warn("Logout HTTP: " + (result != null ? result.errorCode : "sin respuesta"));
                });
            }
            else
            {
                httpDone = true;
            }

            float t = 0f;
            while (!httpDone && t < logoutHttpWaitSeconds)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!httpDone)
                AuthTrace.Warn("Logout: el servidor no respondiÃ³ a tiempo; se cierra igual en el cliente.");

            AuthFeedback.Set("Has cerrado sesiÃ³n.");
            if (AuthSession.Instance != null)
                AuthSession.Instance.SignOut();

            _busy = false;
            if (SceneManager.GetActiveScene().name != loginSceneName)
                SceneManager.LoadScene(loginSceneName);
        }

        /// <summary>Crea el botÃ³n y Canvas de Logout de forma dinÃ¡mica en tiempo de ejecuciÃ³n.</summary>
        private void BuildButton()
        {
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }

            var canvasGo = new GameObject("AccountLogoutCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5500;
            canvasGo.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasGo.AddComponent<GraphicRaycaster>();

            _buttonRoot = new GameObject("LogoutButton");
            _buttonRoot.transform.SetParent(canvasGo.transform, false);
            var rt = _buttonRoot.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, -24f);
            rt.sizeDelta = new Vector2(220f, 56f);

            _buttonRoot.AddComponent<Image>().color = new Color(0.15f, 0.12f, 0.12f, 0.9f);
            var btn = _buttonRoot.AddComponent<Button>();
            btn.onClick.AddListener(LogoutClicked);

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(_buttonRoot.transform, false);
            var trt = textGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = "Cerrar sesiÃ³n";
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 22;
            tmp.color = Color.white;

            _buttonRoot.SetActive(false);
            _menuOpen = false;
        }
    }
}