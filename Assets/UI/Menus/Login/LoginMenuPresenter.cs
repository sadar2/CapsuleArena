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
    /// Pantalla de arranque (Scene_Login): login contra CapsuleArena-Server.
    /// El registro vive en RegisterPanel.
    /// </summary>
    public sealed class LoginMenuPresenter : MonoBehaviour
    {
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

        private bool _busy;
        private CapsulesDto _pendingCapsules;

        private void Awake()
        {
            if (errorText != null)
                errorText.text = "";

            HideButtonOverlayTexts();
            RegisterPanelController.EnsureInstance();

            if (panelBackground == null)
                panelBackground = GetComponent<Image>();

            if (panelBackground != null && loginBackground != null)
                panelBackground.sprite = loginBackground;

            if (acceptButton != null) acceptButton.onClick.AddListener(OnAccept);
            if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
            if (registerButton != null) registerButton.onClick.AddListener(OnOpenRegister);
            if (forgotPasswordButton != null) forgotPasswordButton.onClick.AddListener(OnForgotPassword);

            WireDisconnectButton();

            if (forgotPasswordButton != null)
                forgotPasswordButton.gameObject.SetActive(true);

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

        private void OnOpenRegister()
        {
            if (_busy)
                return;

            var register = RegisterPanelController.EnsureInstance();
            if (register == null)
            {
                errorText.text = "No está disponible el panel de registro.";
                return;
            }

            if (errorText != null)
                errorText.text = "";
            register.Open();
        }

        private void OnQuit()
        {
            Application.Quit();
        }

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
        /// Las sprites de botón ya incluyen el texto. Oculta TMP hijos para no duplicarlo.
        /// </summary>
        private void HideButtonOverlayTexts()
        {
            HideButtonTexts(acceptButton);
            HideButtonTexts(registerButton);
            HideButtonTexts(forgotPasswordButton);
            HideButtonTexts(quitButton);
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
    }
}
