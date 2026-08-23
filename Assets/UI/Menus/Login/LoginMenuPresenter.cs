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
    /// Pantalla de arranque (Scene_Login): Login o Registro contra CapsuleArena-Server.
    /// </summary>
    public sealed class LoginMenuPresenter : MonoBehaviour
    {
        private enum Mode
        {
            Login,
            Register
        }

        [Header("UI References")]
        [SerializeField] private TMP_InputField emailInput;
        [SerializeField] private TMP_InputField passwordInput;
        [SerializeField] private Button acceptButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button registerButton;
        [SerializeField] private Button forgotPasswordButton;
        [SerializeField] private TMP_Text errorText;

        [Header("Fondos del panel")]
        [SerializeField] private Image panelBackground;
        [SerializeField] private Sprite loginBackground;
        [SerializeField] private Sprite registerBackground;

        [Header("Scenes")]
        [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";

        private Mode _mode = Mode.Login;
        private bool _busy;
        private CapsulesDto _pendingCapsules;
        private TMP_InputField _displayNameInput;
        private GameObject _displayNameLabel;
        private Vector2 _passwordOriginalPos;
        private Vector2 _passwordLabelOriginalPos;
        private RectTransform _passwordLabelRect;

        private void Awake()
        {
            if (errorText != null)
                errorText.text = "";

            BuildDisplayNameField();
            HideButtonOverlayTexts();

            if (panelBackground == null)
                panelBackground = GetComponent<Image>();

            if (passwordInput != null)
                _passwordOriginalPos = passwordInput.GetComponent<RectTransform>().anchoredPosition;

            acceptButton.onClick.AddListener(OnAccept);
            quitButton.onClick.AddListener(OnQuit);
            registerButton.onClick.AddListener(OnToggleRegister);
            forgotPasswordButton.onClick.AddListener(OnForgotPassword);

            SetMode(Mode.Login);
            ShowPendingFeedback();
        }

        private void Start()
        {
            ShowPendingFeedback();
            TryRestoreStoredSession();
        }

        private void OnEnable()
        {
            ShowPendingFeedback();
        }

        private void TryRestoreStoredSession()
        {
            if (_busy || AuthSession.Instance == null)
                return;
            if (AuthSession.Instance.IsAuthenticated)
                return;
            if (!AuthTokenStore.TryLoad(out var stored))
                return;

            SetBusy(true);
            errorText.text = "Restaurando sesión...";
            AuthTrace.Info("UI restore → GET /me");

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
                        AuthTrace.Warn("Restore: red caída. Se conserva el token local.");
                        return;
                    }

                    AuthTokenStore.Clear();
                    errorText.text = "La sesión guardada ya no es válida. Inicia sesión.";
                    AuthTrace.Warn("Restore: token inválido → " + (result != null ? result.errorCode : "null"));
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

        private void ShowPendingFeedback()
        {
            if (errorText == null || !AuthFeedback.HasPending)
                return;
            errorText.text = AuthFeedback.Consume();
        }

        private void OnAccept()
        {
            if (_busy)
                return;

            if (_mode == Mode.Register)
            {
                OnRegisterSubmit();
                return;
            }

            OnLoginSubmit();
        }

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
                errorText.text = "Email y contraseña son obligatorios.";
                return;
            }

            if (password.Length < 8)
            {
                errorText.text = "La contraseña debe tener al menos 8 caracteres.";
                return;
            }

            SetBusy(true);
            errorText.text = "Iniciando sesión...";
            AuthTrace.Info($"UI LOGIN email={email} → POST /auth/login y luego /ws");

            AccountApiClient.EnsureInstance().Login(email, password, result =>
            {
                if (result == null || !result.ok)
                {
                    SetBusy(false);
                    errorText.text = result != null
                        ? result.userMessage
                        : "No se pudo iniciar sesión.";
                    AuthTrace.Warn("UI LOGIN HTTP falló → " + (result != null ? result.errorCode + " " + result.userMessage : "sin resultado"));
                    return;
                }

                if (!AuthSession.Instance.ApplyLoginResponse(result.data, out string applyError))
                {
                    SetBusy(false);
                    errorText.text = applyError;
                    return;
                }

                errorText.text = "Conectando sesión...";
                AuthTrace.Info("UI LOGIN HTTP OK → abriendo WebSocket");
                _pendingCapsules = result.data.capsules;
                ConnectWebSocketThenEnter(keepStoredTokenOnWsFail: false);
            });
        }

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
                        AuthTrace.Warn("UI WS falló → " + wsError);
                        errorText.text = string.IsNullOrEmpty(wsError)
                            ? "No se pudo abrir la sesión en tiempo real."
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

        private void OnRegisterSubmit()
        {
            string email = emailInput != null ? emailInput.text : "";
            string password = passwordInput != null ? passwordInput.text : "";
            string displayName = _displayNameInput != null ? _displayNameInput.text : "";

            if (string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(password) ||
                string.IsNullOrWhiteSpace(displayName))
            {
                errorText.text = "Email, contraseña y nombre son obligatorios.";
                return;
            }

            if (password.Length < 8)
            {
                errorText.text = "La contraseña debe tener al menos 8 caracteres.";
                return;
            }

            SetBusy(true);
            errorText.text = "Creando cuenta...";
            AuthTrace.Info($"UI REGISTER email={email} displayName={displayName}");

            AccountApiClient.EnsureInstance().Register(email, password, displayName, result =>
            {
                SetBusy(false);

                if (result == null || !result.ok)
                {
                    errorText.text = result != null
                        ? result.userMessage
                        : "No se pudo crear la cuenta.";
                    AuthTrace.Warn("UI REGISTER falló → " + (result != null ? result.errorCode + " " + result.userMessage : "sin resultado"));
                    return;
                }

                string createdName = result.data != null && result.data.user != null
                    ? result.data.user.displayName
                    : displayName;
                AuthTrace.Info($"UI REGISTER OK user={createdName} → vuelve a login");
                SetMode(Mode.Login);
                errorText.text = "Cuenta creada. Inicia sesión.";
            });
        }

        private void OnToggleRegister()
        {
            if (_busy)
                return;

            SetMode(_mode == Mode.Login ? Mode.Register : Mode.Login);
        }

        private void OnQuit()
        {
            Application.Quit();
        }

        private void OnForgotPassword()
        {
            if (_busy)
                return;

            var recovery = PasswordRecoveryPanelController.EnsureInstance();
            if (recovery == null)
            {
                errorText.text = "No está disponible el panel de recuperación.";
                return;
            }

            recovery.Open();
        }

        private void SetMode(Mode mode)
        {
            _mode = mode;
            bool register = mode == Mode.Register;

            if (_displayNameInput != null)
                _displayNameInput.gameObject.SetActive(register);
            if (_displayNameLabel != null)
                _displayNameLabel.SetActive(register);

            ShiftPassword(register);

            if (forgotPasswordButton != null)
                forgotPasswordButton.gameObject.SetActive(!register);

            // Las imágenes de Accept/Register/Forgot/Quit ya llevan el texto;
            // no sobrescribir TMP hijos.

            AuthTrace.Info("UI modo=" + (register ? "REGISTER" : "LOGIN"));

            if (errorText != null && (errorText.text == "Creando cuenta..." || string.IsNullOrEmpty(errorText.text)))
                errorText.text = "";
        }

        private void ApplyBackground(bool registerMode)
        {
            if (panelBackground == null)
                return;

            Sprite sprite = registerMode ? registerBackground : loginBackground;
            if (sprite != null)
                panelBackground.sprite = sprite;
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            if (acceptButton != null) acceptButton.interactable = !busy;
            if (registerButton != null) registerButton.interactable = !busy;
            if (emailInput != null) emailInput.interactable = !busy;
            if (passwordInput != null) passwordInput.interactable = !busy;
            if (_displayNameInput != null) _displayNameInput.interactable = !busy;
        }

        /// <summary>
        /// Las sprites de botón ya incluyen el texto. Oculta TMP hijos para no duplicarlo.
        /// </summary>
        private void HideButtonOverlayTexts()
        {
            HideButtonTexts(acceptButton);
            HideButtonTexts(registerButton);
            HideButtonTexts(forgotPasswordButton);
            HideButtonTexts(quitButton);

            var passwordLabel = FindNamedUnderPanel("PasswordText");
            if (passwordLabel != null)
            {
                _passwordLabelRect = passwordLabel.GetComponent<RectTransform>();
                if (_passwordLabelRect != null)
                    _passwordLabelOriginalPos = _passwordLabelRect.anchoredPosition;
            }
        }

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

        /// <summary>
        /// Clona el campo de email para no rediseñar Scene_Login a mano.
        /// Solo se muestra en modo registro.
        /// </summary>
        private void BuildDisplayNameField()
        {
            if (emailInput == null)
                return;

            var clone = Instantiate(emailInput.gameObject, emailInput.transform.parent);
            clone.name = "DisplayNameInput";

            var emailRect = emailInput.GetComponent<RectTransform>();
            var cloneRect = clone.GetComponent<RectTransform>();
            cloneRect.anchoredPosition = emailRect.anchoredPosition + new Vector2(0f, -70f);

            _displayNameInput = clone.GetComponent<TMP_InputField>();
            _displayNameInput.contentType = TMP_InputField.ContentType.Standard;
            _displayNameInput.characterLimit = 24;
            _displayNameInput.text = "";
            if (_displayNameInput.placeholder is TMP_Text placeholder)
                placeholder.text = "Nombre público";

            var emailLabel = FindNamedUnderPanel("EmailText");
            if (emailLabel != null)
            {
                _displayNameLabel = Instantiate(emailLabel, emailLabel.transform.parent);
                _displayNameLabel.name = "DisplayNameText";
                var src = emailLabel.GetComponent<RectTransform>();
                var dst = _displayNameLabel.GetComponent<RectTransform>();
                dst.anchoredPosition = src.anchoredPosition + new Vector2(0f, -70f);
                var label = _displayNameLabel.GetComponent<TMP_Text>();
                if (label != null)
                    label.text = "Nombre";
            }

            clone.SetActive(false);
            if (_displayNameLabel != null)
                _displayNameLabel.SetActive(false);
        }

        private void ShiftPassword(bool registerMode)
        {
            const float extra = 70f;

            if (passwordInput != null)
            {
                var rt = passwordInput.GetComponent<RectTransform>();
                rt.anchoredPosition = _passwordOriginalPos + (registerMode ? new Vector2(0f, -extra) : Vector2.zero);
            }

            if (_passwordLabelRect != null)
            {
                _passwordLabelRect.anchoredPosition = _passwordLabelOriginalPos + (registerMode ? new Vector2(0f, -extra) : Vector2.zero);
            }
        }

        private GameObject FindNamedUnderPanel(string name)
        {
            Transform root = transform;
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name)
                    return all[i].gameObject;
            }

            return null;
        }
    }
}
