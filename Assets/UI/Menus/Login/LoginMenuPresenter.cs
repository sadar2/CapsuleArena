using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using CapsuleArena.Core.Auth;
using CapsuleArena.Core.Profile;
using CapsuleArena.UI;

namespace CapsuleArena.UI.Menus.Login
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Presentador de interfaz de usuario de la pantalla de acceso (Scene_Login).
    /// Controla el flujo completo de autenticaciÃ³n contra el backend de CapsuleArena (Canal 1):
    /// - Entrada y validaciÃ³n de credenciales (email y contraseÃ±a).
    /// - RestauraciÃ³n automÃ¡tica de sesiones previas en disco mediante AuthTokenStore y GET /me.
    /// - PeticiÃ³n de login HTTP (POST /auth/login) y almacenamiento de sesiÃ³n en memoria en AuthSession.
    /// - Apertura inmediata del canal WebSocket de sesiÃ³n concurrente Ãºnica (AccountSessionWebSocketClient).
    /// - SincronizaciÃ³n del perfil de usuario y ranuras cosmÃ©ticas en UserDataManager.
    /// - TransiciÃ³n fluida con fundido a negro (FadeOut) hacia el menÃº principal (Scene_MainMenu) mediante PanelTransitionController.
    /// - NavegaciÃ³n hacia los diÃ¡logos de Registro de cuenta y RecuperaciÃ³n de contraseÃ±a.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject "LoginPanel" o Canvas de login en la escena Scene_Login.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - emailInput / passwordInput: Campos de texto para credenciales.
    /// - acceptButton: BotÃ³n de confirmaciÃ³n de inicio de sesiÃ³n.
    /// - quitButton: BotÃ³n para salir de la aplicaciÃ³n.
    /// - registerButton: Abre el panel de registro (RegisterPanelController).
    /// - forgotPasswordButton: Abre el panel de recuperaciÃ³n (PasswordRecoveryPanelController).
    /// - errorText: Etiqueta de texto para presentar errores amigables o mensajes de estado.
    /// - panelBackground / sprites: GrÃ¡ficos de fondo de pantalla.
    /// - mainMenuSceneName: Nombre de la escena a cargar tras el login ("Scene_MainMenu").
    /// =================================================================================================
    /// </summary>
    public sealed class LoginMenuPresenter : MonoBehaviour
    {
        [Header("UI References")]
        [Tooltip("Campo de entrada para el correo electrÃ³nico del usuario.")]
        [SerializeField] private TMP_InputField emailInput;

        [Tooltip("Campo de entrada para la contraseÃ±a.")]
        [SerializeField] private TMP_InputField passwordInput;

        [Tooltip("BotÃ³n para procesar el formulario de inicio de sesiÃ³n.")]
        [SerializeField] private Button acceptButton;

        [Tooltip("BotÃ³n para cerrar la aplicaciÃ³n.")]
        [SerializeField] private Button quitButton;

        [Tooltip("BotÃ³n para desplegar el formulario de nuevo usuario.")]
        [SerializeField] private Button registerButton;

        [Tooltip("BotÃ³n para abrir el panel de restablecimiento de contraseÃ±a.")]
        [SerializeField] private Button forgotPasswordButton;

        [Tooltip("Texto para mostrar mensajes de error y estados.")]
        [SerializeField] private TMP_Text errorText;

        [Header("Fondos del panel")]
        [SerializeField] private Image panelBackground;
        [SerializeField] private Sprite loginBackground;
        [SerializeField] private Sprite registerBackground;

        [Header("Scenes")]
        [Tooltip("Nombre de la escena del menÃº principal a cargar tras la autenticaciÃ³n.")]
        [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";

        private bool _busy;
        private CapsulesDto _pendingCapsules;

        /// <summary>
        /// Inicializa los escuchadores de eventos, oculta etiquetas duplicadas y asegura controladores auxiliares.
        /// </summary>
        private void Awake()
        {
            if (errorText != null)
            {
                errorText.text = "";
                errorText.raycastTarget = false;
            }

            if (registerButton == null)
            {
                Transform reg = transform.Find("RegisterButton");
                if (reg != null)
                    registerButton = reg.GetComponent<Button>();
            }

            HideButtonOverlayTexts();
            RegisterPanelController.EnsureInstance();

            if (panelBackground == null)
                panelBackground = GetComponent<Image>();

            ApplyLoginBackgroundSprite();

            if (acceptButton != null) acceptButton.onClick.AddListener(OnAccept);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
            if (registerButton != null) registerButton.onClick.AddListener(OnOpenRegister);
            if (forgotPasswordButton != null) forgotPasswordButton.onClick.AddListener(OnForgotPassword);

            WireDisconnectButton();

            if (forgotPasswordButton != null)
                forgotPasswordButton.gameObject.SetActive(true);

            ShowPendingFeedback();
        }

        /// <summary>
        /// Comprueba si existe feedback pendiente de desconexiÃ³n y ensaya la restauraciÃ³n automÃ¡tica del token guardado.
        /// </summary>
        private void Start()
        {
            ShowPendingFeedback();
            TryRestoreStoredSession();
        }

        /// <summary>
        /// Muestra cualquier mensaje pendiente cada vez que el componente se activa.
        /// </summary>
        private void OnEnable()
        {
            ShowPendingFeedback();
        }

        /// <summary>
        /// Intenta restaurar una sesiÃ³n previa leyendo el token de disco mediante AuthTokenStore
        /// y verificÃ¡ndolo contra el servidor con GET /me.
        /// </summary>
        private void TryRestoreStoredSession()
        {
            if (_busy || AuthSession.Instance == null)
                return;
            if (AuthSession.Instance.IsAuthenticated)
                return;
            if (!AuthTokenStore.TryLoad(out var stored))
                return;

            SetBusy(true);
            errorText.text = "Restaurando sesiÃ³n...";
            AuthTrace.Info("UI restore â†’ GET /me");

            AccountApiClient.EnsureInstance().GetMe(stored.token, result =>
            {
                if (result == null || !result.ok)
                {
                    SetBusy(false);
                    bool network = result != null &&
                        (result.errorCode == AccountApiErrorMessages.Network ||
                         result.errorCode == AccountApiErrorMessages.Timeout);

                    if (network)
                    {
                        errorText.text = result.userMessage;
                        AuthTrace.Warn("Restore: red caÃ­da. Se conserva el token local.");
                        return;
                    }

                    AuthTokenStore.Clear();
                    errorText.text = "La sesiÃ³n guardada ya no es vÃ¡lida. Inicia sesiÃ³n.";
                    AuthTrace.Warn("Restore: token invÃ¡lido â†’ " + (result != null ? result.errorCode : "null"));
                    return;
                }

                if (!AuthSession.Instance.ApplyRestoredUser(result.data.user, stored.token, stored.expiresAt, out string applyError))
                {
                    SetBusy(false);
                    errorText.text = applyError;
                    return;
                }

                _pendingCapsules = result.data.capsules;
                ConnectWebSocketThenEnter(keepStoredTokenOnWsFail: true);
            });
        }

        /// <summary>
        /// Consume y muestra en pantalla mensajes pendientes transmitidos desde AuthFeedback (como session_replaced o logout).
        /// </summary>
        private void ShowPendingFeedback()
        {
            if (errorText == null || !AuthFeedback.HasPending)
                return;
            errorText.text = AuthFeedback.Consume();
        }

        /// <summary>Manejador del botÃ³n de aceptaciÃ³n de login.</summary>
        private void OnAccept()
        {
            if (_busy)
                return;

            OnLoginSubmit();
        }

        /// <summary>
        /// Valida los campos del formulario y despacha la solicitud de login al backend.
        /// </summary>
        private void OnLoginSubmit()
        {
            if (AuthSession.Instance == null)
            {
                errorText.text = "AuthSession no inicializada.";
                return;
            }

            string email = emailInput != null ? emailInput.text : "";
            string password = passwordInput != null ? passwordInput.text : "";

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                errorText.text = "Email y contraseÃ±a son obligatorios.";
                return;
            }

            if (password.Length < 8)
            {
                errorText.text = "La contraseÃ±a debe tener al menos 8 caracteres.";
                return;
            }

            SetBusy(true);
            errorText.text = "Iniciando sesiÃ³n...";
            AuthTrace.Info($"UI LOGIN email={email} â†’ POST /auth/login y luego /ws");

            AccountApiClient.EnsureInstance().Login(email, password, result =>
            {
                if (result == null || !result.ok)
                {
                    SetBusy(false);
                    errorText.text = result != null
                        ? result.userMessage
                        : "No se pudo iniciar sesiÃ³n.";
                    AuthTrace.Warn("UI LOGIN HTTP fallÃ³ â†’ " + (result != null ? result.errorCode + " " + result.userMessage : "sin resultado"));
                    return;
                }

                if (!AuthSession.Instance.ApplyLoginResponse(result.data, out string applyError))
                {
                    SetBusy(false);
                    errorText.text = applyError;
                    return;
                }

                errorText.text = "Conectando sesiÃ³n...";
                AuthTrace.Info("UI LOGIN HTTP OK â†’ abriendo WebSocket");
                _pendingCapsules = result.data.capsules;
                ConnectWebSocketThenEnter(keepStoredTokenOnWsFail: false);
            });
        }

        /// <summary>
        /// Abre el canal WebSocket en tiempo real tras un login HTTP exitoso.
        /// Si el socket conecta y autentica con Ã©xito, sincroniza el perfil y carga Scene_MainMenu.
        /// </summary>
        private void ConnectWebSocketThenEnter(bool keepStoredTokenOnWsFail)
        {
            AccountSessionWebSocketClient.EnsureInstance().ConnectAuthenticated(
                AuthSession.Instance.Token,
                (wsOk, wsError) =>
                {
                    if (!wsOk)
                    {
                        AuthSession.Instance.SignOut(clearStoredToken: !keepStoredTokenOnWsFail);
                        SetBusy(false);
                        AuthTrace.Warn("UI WS fallÃ³ â†’ " + wsError);
                        errorText.text = string.IsNullOrEmpty(wsError)
                            ? "No se pudo abrir la sesiÃ³n en tiempo real."
                            : wsError;
                        return;
                    }

                    var data = UserDataManager.EnsureInstance();
                    data.ApplyFromServer(
                        AuthSession.Instance.UserId,
                        AuthSession.Instance.DisplayName,
                        _pendingCapsules);
                    SessionChallengePresenter.EnsureInstance();
                    AccountLogoutPresenter.EnsureInstance();
                    AuthTrace.Info($"UI LOGIN completo. Carga {mainMenuSceneName} como {AuthSession.Instance.DisplayName}");
                    PanelTransitionController.EnsureInstance().FadeOutThen(() =>
                    {
                        SceneManager.LoadScene(mainMenuSceneName);
                    });
                });
        }

        /// <summary>Abre el panel de registro de nuevo usuario.</summary>
        private void OnOpenRegister()
        {
            if (_busy)
                return;

            var register = RegisterPanelController.EnsureInstance();
            if (register == null)
            {
                errorText.text = "No estÃ¡ disponible el panel de registro.";
                return;
            }

            if (errorText != null)
                errorText.text = "";
            register.Open();
        }

        /// <summary>Cierra la aplicaciÃ³n al presionar Salir.</summary>
        private void OnQuit()
        {
            Application.Quit();
        }

        /// <summary>Localiza y cablea el botÃ³n DisconnectButton para cerrar la aplicaciÃ³n.</summary>
        private void WireDisconnectButton()
        {
            Transform t = transform.Find("DisconnectButton");
            if (t == null)
            {
                var panel = transform.Find("LoginPanel");
                if (panel != null)
                    t = panel.Find("DisconnectButton");
            }
            if (t == null)
            {
                var go = GameObject.Find("DisconnectButton");
                if (go != null)
                    t = go.transform;
            }

            if (t != null)
            {
                var btn = t.GetComponent<Button>();
                if (btn == null)
                    btn = t.gameObject.AddComponent<Button>();

                btn.onClick.RemoveListener(OnQuit);
                btn.onClick.AddListener(OnQuit);
                AuthTrace.Info("[LoginMenuPresenter] DisconnectButton cableado a OnQuit.");
            }
        }

        /// <summary>Abre el panel de recuperaciÃ³n de contraseÃ±a olvidada.</summary>
        private void OnForgotPassword()
        {
            if (_busy)
                return;

            var recovery = PasswordRecoveryPanelController.EnsureInstance();
            if (recovery == null)
            {
                errorText.text = "No estÃ¡ disponible el panel de recuperaciÃ³n.";
                return;
            }

            recovery.Open();
        }

        /// <summary>Bloquea o desbloquea los controles de interfaz durante operaciones de red.</summary>
        private void SetBusy(bool busy)
        {
            _busy = busy;
            if (acceptButton != null) acceptButton.interactable = !busy;
            if (registerButton != null) registerButton.interactable = !busy;
            if (forgotPasswordButton != null) forgotPasswordButton.interactable = !busy;
            if (emailInput != null) emailInput.interactable = !busy;
            if (passwordInput != null) passwordInput.interactable = !busy;
        }

        /// <summary>
        /// Oculta textos superpuestos en botones cuyas texturas ya incluyen el texto tipografiado.
        /// </summary>
        private void HideButtonOverlayTexts()
        {
            HideButtonTexts(acceptButton);
            HideButtonTexts(registerButton);
            HideButtonTexts(forgotPasswordButton);
            HideButtonTexts(quitButton);
        }

        /// <summary>
        /// Garantiza que LoginPanel utilice siempre el sprite CapsuleArenaLoginNew,
        /// evitando que una referencia antigua serializada en loginBackground ("CapsulaLogeando") lo sobrescriba.
        /// </summary>
        private void ApplyLoginBackgroundSprite()
        {
            if (panelBackground == null)
                return;

            // Si en el componente Image ya está asignado CapsuleArenaLoginNew, sincronizamos loginBackground con él
            if (panelBackground.sprite != null &&
                panelBackground.sprite.name.IndexOf("CapsuleArenaLoginNew", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                loginBackground = panelBackground.sprite;
                return;
            }

            // Si loginBackground seguía apuntando al antiguo CapsulaLogeando, cargamos CapsuleArenaLoginNew
            if (loginBackground == null ||
                loginBackground.name.IndexOf("CapsulaLogeando", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
#if UNITY_EDITOR
                var newSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/UI/Images/Backgrounds/CapsuleArenaLoginNew.png");
                if (newSprite != null)
                    loginBackground = newSprite;
#endif
            }

            if (loginBackground != null &&
                loginBackground.name.IndexOf("CapsulaLogeando", System.StringComparison.OrdinalIgnoreCase) < 0)
            {
                panelBackground.sprite = loginBackground;
            }
        }

        /// <summary>Desactiva y borra textos de componentes TMP_Text hijos del botón especificado.</summary>
        private static void HideButtonTexts(Button button)
        {
            if (button == null)
                return;

            var labels = button.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                if (labels[i] == null)
                    continue;
                labels[i].text = "";
                labels[i].enabled = false;
            }
        }
    }
}