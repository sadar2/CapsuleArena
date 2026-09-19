using CapsuleArena.Core.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapsuleArena.UI.Menus.Login
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Controlador del formulario de restablecimiento de contraseÃ±a en Scene_Login (Fase 9.3).
    /// Permite al usuario recuperar el acceso a su cuenta en dos pasos:
    /// 1. Solicitud de cÃ³digo: EnvÃ­a el email a POST /auth/forgot-password.
    /// 2. ConfirmaciÃ³n de nueva contraseÃ±a: EnvÃ­a email, cÃ³digo de verificaciÃ³n y la nueva clave
    ///    a POST /auth/reset-password.
    /// Para el entorno de desarrollo y pruebas de TFG, utiliza el cÃ³digo mock 1983 sin envÃ­o de email.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se ubica en el GameObject "PanelPasswordRecovery" hijo del Canvas en Scene_Login.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - emailInput, codeInput, newPasswordInput, confirmPasswordInput: Campos de texto del formulario.
    /// - sendCodeButton, confirmButton, returnButton: Botones interactivos.
    /// - statusText / errorText: Etiquetas de estado y mensajes de error.
    /// =================================================================================================
    /// </summary>
    public sealed class PasswordRecoveryPanelController : MonoBehaviour
    {
        /// <summary>CÃ³digo mock de recuperaciÃ³n utilizado en el backend durante el desarrollo del TFG.</summary>
        public const string MockResetCode = "1983";

        private const string PanelObjectName = "PanelPasswordRecovery";
        private const string LoginPanelName = "LoginPanel";

        [SerializeField] private GameObject panelRoot;
        [SerializeField] private GameObject loginPanel;
        [SerializeField] private TMP_InputField emailInput;
        [SerializeField] private TMP_InputField codeInput;
        [SerializeField] private TMP_InputField newPasswordInput;
        [SerializeField] private TMP_InputField confirmPasswordInput;
        [SerializeField] private Graphic sendCodeButton;
        [SerializeField] private Graphic confirmButton;
        [SerializeField] private Graphic returnButton;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text errorText;

        private bool _wired;
        private bool _busy;
        private int _requestId;

        /// <summary>Inicializa bindings y asegura que el panel arranque cerrado.</summary>
        private void Awake()
        {
            ResolveBindings();
            WireClicks();
            if (panelRoot != null)
                panelRoot.SetActive(false);
            if (loginPanel != null)
                loginPanel.SetActive(true);
            ClearMessages();
        }

        /// <summary>Indica si el panel de recuperaciÃ³n estÃ¡ actualmente abierto.</summary>
        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        /// <summary>
        /// Garantiza la existencia del controlador en la escena buscÃ¡ndolo o agregÃ¡ndolo al Canvas de Login.
        /// </summary>
        public static PasswordRecoveryPanelController EnsureInstance()
        {
            var existing = FindFirstObjectByType<PasswordRecoveryPanelController>(FindObjectsInactive.Include);
            if (existing != null)
                return existing;

            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Canvas loginCanvas = null;
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].name == "LoginCanvas")
                {
                    loginCanvas = canvases[i];
                    break;
                }
            }

            if (loginCanvas == null && canvases.Length > 0)
                loginCanvas = canvases[0];

            if (loginCanvas == null)
            {
                Debug.LogError("[PasswordRecovery] No hay Canvas para aÃ±adir el controlador.");
                return null;
            }

            return loginCanvas.gameObject.AddComponent<PasswordRecoveryPanelController>();
        }

        /// <summary>
        /// Despliega el panel de recuperaciÃ³n ocultando el panel de login.
        /// </summary>
        public void Open()
        {
            ResolveBindings();
            WireClicks();
            if (panelRoot == null)
            {
                Debug.LogError("[PasswordRecovery] No encuentro PanelPasswordRecovery.");
                return;
            }

            var register = FindFirstObjectByType<RegisterPanelController>(FindObjectsInactive.Include);
            if (register != null && register.IsOpen)
                register.CloseWithoutShowingLogin();

            if (loginPanel != null)
                loginPanel.SetActive(false);

            ClearInputs();
            ClearMessages();
            panelRoot.SetActive(true);
            panelRoot.transform.SetAsLastSibling();
            SetStatus("Introduce tu email y pulsa enviar cÃ³digo.");
        }

        /// <summary>Cierra el panel y restaura la vista del login.</summary>
        public void Close()
        {
            CloseInternal(showLogin: true);
        }

        /// <summary>Cierra el panel sin restaurar la vista del login.</summary>
        public void CloseWithoutShowingLogin()
        {
            CloseInternal(showLogin: false);
        }

        private void CloseInternal(bool showLogin)
        {
            _requestId++;
            _busy = false;
            ClearMessages();
            if (panelRoot != null)
                panelRoot.SetActive(false);
            if (showLogin && loginPanel != null)
                loginPanel.SetActive(true);
        }

        /// <summary>
        /// EnvÃ­a la peticiÃ³n para solicitar el cÃ³digo de recuperaciÃ³n al backend.
        /// </summary>
        private void OnSendCode()
        {
            if (_busy)
                return;

            ClearMessages();
            string email = emailInput != null ? emailInput.text.Trim() : "";
            if (string.IsNullOrWhiteSpace(email))
            {
                SetError("Escribe el email de la cuenta.");
                return;
            }

            _busy = true;
            SetStatus("Enviando...");
            int id = ++_requestId;
            AccountApiClient.EnsureInstance().ForgotPassword(email, result =>
            {
                if (id != _requestId)
                    return;
                _busy = false;
                if (result == null || !result.ok)
                {
                    SetError(result != null ? result.userMessage : "No se pudo pedir el cÃ³digo.");
                    return;
                }

                SetStatus($"CÃ³digo temporal (sin email): {MockResetCode}");
            });
        }

        /// <summary>
        /// Valida y confirma la nueva contraseÃ±a junto con el cÃ³digo recibido.
        /// </summary>
        private void OnConfirm()
        {
            if (_busy)
                return;

            ClearMessages();
            string email = emailInput != null ? emailInput.text.Trim() : "";
            string code = codeInput != null ? codeInput.text.Trim() : "";
            string password = newPasswordInput != null ? newPasswordInput.text : "";
            string confirm = confirmPasswordInput != null ? confirmPasswordInput.text : "";

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
            {
                SetError("Email y cÃ³digo son obligatorios.");
                return;
            }

            if (string.IsNullOrEmpty(password) || password.Length < 8)
            {
                SetError("La contraseÃ±a debe tener al menos 8 caracteres.");
                return;
            }

            if (password != confirm)
            {
                SetError("Las contraseÃ±as no coinciden.");
                return;
            }

            _busy = true;
            SetStatus("Guardando...");
            int id = ++_requestId;
            AccountApiClient.EnsureInstance().ResetPassword(email, code, password, result =>
            {
                if (id != _requestId)
                    return;
                _busy = false;
                if (result == null || !result.ok)
                {
                    SetError(result != null ? result.userMessage : "No se pudo cambiar la contraseÃ±a.");
                    return;
                }

                AuthFeedback.Set("ContraseÃ±a actualizada. Inicia sesiÃ³n.");
                Close();
            });
        }

        /// <summary>Resuelve las referencias de la UI por nombre dentro del panel.</summary>
        private void ResolveBindings()
        {
            if (panelRoot == null)
                panelRoot = FindNamed(PanelObjectName);
            if (loginPanel == null)
                loginPanel = FindNamed(LoginPanelName);

            Transform root = panelRoot != null ? panelRoot.transform : null;
            if (root == null)
                return;

            if (emailInput == null)
                emailInput = FindInput(root, "EmailInput");
            if (codeInput == null)
                codeInput = FindInput(root, "CodeInput");
            ResolvePasswordInputs(root);
            if (sendCodeButton == null)
                sendCodeButton = FindGraphic(root, "SendCodeButton");
            if (confirmButton == null)
                confirmButton = FindGraphic(root, "ConfirmButton");
            if (returnButton == null)
                returnButton = FindGraphic(root, "ReturnButton");
            if (statusText == null)
                statusText = FindTmp(root, "StatusText");
            if (errorText == null)
                errorText = FindTmp(root, "ErrorText");
        }

        /// <summary>Resuelve los campos de entrada de contraseÃ±as por posiciÃ³n vertical si comparten nombre.</summary>
        private void ResolvePasswordInputs(Transform root)
        {
            if (newPasswordInput != null && confirmPasswordInput != null)
                return;

            var confirm = FindInput(root, "ConfirmPasswordInput");
            var namedNew = FindInput(root, "NewPasswordInput");

            if (confirm != null && namedNew != null && confirm != namedNew)
            {
                newPasswordInput = namedNew;
                confirmPasswordInput = confirm;
                return;
            }

            var inputs = root.GetComponentsInChildren<TMP_InputField>(true);
            TMP_InputField first = null;
            TMP_InputField second = null;
            float firstY = float.MinValue;
            float secondY = float.MinValue;

            for (int i = 0; i < inputs.Length; i++)
            {
                var input = inputs[i];
                if (input == null || input.gameObject.name != "NewPasswordInput")
                    continue;
                float y = input.GetComponent<RectTransform>().anchoredPosition.y;
                if (first == null || y > firstY)
                {
                    second = first;
                    secondY = firstY;
                    first = input;
                    firstY = y;
                }
                else if (second == null || y > secondY)
                {
                    second = input;
                    secondY = y;
                }
            }

            if (newPasswordInput == null)
                newPasswordInput = namedNew != null ? namedNew : first;
            if (confirmPasswordInput == null)
                confirmPasswordInput = confirm != null ? confirm : second;
        }

        /// <summary>Vincula los eventos de clic a los botones interactivos.</summary>
        private void WireClicks()
        {
            if (_wired)
                return;

            WireGraphicClick(sendCodeButton, OnSendCode);
            WireGraphicClick(confirmButton, OnConfirm);
            WireGraphicClick(returnButton, Close);
            _wired = sendCodeButton != null || confirmButton != null || returnButton != null;
        }

        private static void WireGraphicClick(Graphic graphic, UnityAction onClick)
        {
            if (graphic == null || onClick == null)
                return;

            graphic.raycastTarget = true;
            var button = graphic.GetComponent<Button>();
            if (button != null)
            {
                button.onClick.AddListener(onClick);
                return;
            }

            var trigger = graphic.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = graphic.gameObject.AddComponent<EventTrigger>();

            trigger.triggers.RemoveAll(e => e.eventID == EventTriggerType.PointerClick);
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => onClick.Invoke());
            trigger.triggers.Add(entry);
        }

        private void ClearInputs()
        {
            if (emailInput != null) emailInput.text = "";
            if (codeInput != null) codeInput.text = "";
            if (newPasswordInput != null) newPasswordInput.text = "";
            if (confirmPasswordInput != null) confirmPasswordInput.text = "";
        }

        private void SetStatus(string msg)
        {
            if (statusText != null)
                statusText.text = msg ?? "";
        }

        private void SetError(string msg)
        {
            if (statusText != null)
                statusText.text = "";
            if (errorText != null)
                errorText.text = msg ?? "";
        }

        private void ClearMessages()
        {
            if (statusText != null)
                statusText.text = "";
            if (errorText != null)
                errorText.text = "";
        }

        private static GameObject FindNamed(string exactName)
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null)
                    continue;
                var found = FindChildByName(canvases[i].transform, exactName);
                if (found != null)
                    return found.gameObject;
            }

            return null;
        }

        private static TMP_InputField FindInput(Transform root, string exactName)
        {
            foreach (var input in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                if (input != null && input.gameObject.name.Trim() == exactName)
                    return input;
            }

            return null;
        }

        private static Graphic FindGraphic(Transform root, string exactName)
        {
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic == null || graphic is TMP_Text)
                    continue;
                if (graphic.gameObject.name.Trim() == exactName)
                    return graphic;
            }

            return null;
        }

        private static TMP_Text FindTmp(Transform root, string exactName)
        {
            foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp != null && tmp.gameObject.name.Trim() == exactName)
                    return tmp;
            }

            return null;
        }

        private static Transform FindChildByName(Transform root, string exactName)
        {
            if (root.name == exactName)
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildByName(root.GetChild(i), exactName);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}