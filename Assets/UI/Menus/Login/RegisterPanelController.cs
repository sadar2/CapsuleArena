using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using CapsuleArena.Core.Auth;
using CapsuleArena.Core.Profile;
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
    /// Controlador del formulario de registro de nueva cuenta en Scene_Login (Fase 13.1).
    /// Gestiona la validaciÃ³n exhaustiva de los campos del formulario antes del envÃ­o al backend:
    /// - Nombre pÃºblico (Public Name): Entre 3 y 24 caracteres alfanumÃ©ricos vÃ¡lidos.
    /// - Correo electrÃ³nico: ValidaciÃ³n de sintaxis mediante expresiÃ³n regular estÃ¡ndar.
    /// - ContraseÃ±a: MÃ­nimo 8 caracteres con requerimiento de letras, dÃ­gitos y sÃ­mbolos.
    /// - ConfirmaciÃ³n de contraseÃ±a: Coincidencia exacta con el campo principal.
    /// - Fecha de nacimiento: Entrada en formato visual local (dd/mm/yyyy), verificaciÃ³n de no futuridad
    ///   y conversiÃ³n transparente al estÃ¡ndar ISO (yyyy-MM-dd) exigido por PostgreSQL.
    /// - TelÃ©fono: ValidaciÃ³n de formato numÃ©rico internacional.
    /// - PaÃ­s y RegiÃ³n (Continente): SelecciÃ³n obligatoria para la segmentaciÃ³n de rankings territoriales.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se ubica en el GameObject "RegisterPanel" hijo del Canvas "LoginCanvas" en Scene_Login.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - panelRoot / loginPanel: Referencias a los contenedores GameObject que se muestran/ocultan alternativamente.
    /// - Campos de entrada TMP_InputField para cada dato solicitado.
    /// - Desplegables TMP_Dropdown para paÃ­s y continente.
    /// - GrÃ¡ficos acceptButton y quitButton con escucha de eventos de clic.
    /// - Etiquetas de estado y error para retroalimentaciÃ³n visual al usuario.
    /// =================================================================================================
    /// </summary>
    public sealed class RegisterPanelController : MonoBehaviour
    {
        public const string PanelObjectName = "RegisterPanel";
        public const string LoginPanelName = "LoginPanel";

        /// <summary>
        /// Entrada de paÃ­s en el catÃ¡logo configurable desde el Inspector de Unity.
        /// </summary>
        [Serializable]
        public sealed class CountryOption
        {
            public string displayName = "Spain";
            public string code = "ES";
        }

        [Header("Panels")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private GameObject loginPanel;

        [Header("Inputs")]
        [SerializeField] private TMP_InputField publicNameInput;
        [SerializeField] private TMP_InputField emailInput;
        [SerializeField] private TMP_InputField passwordInput;
        [SerializeField] private TMP_InputField passwordConfirmationInput;
        [SerializeField] private TMP_InputField telephoneInput;
        [SerializeField] private TMP_InputField birthDateInput;
        [SerializeField] private TMP_Dropdown countryCodeDropdown;
        [SerializeField] private TMP_Dropdown regionDropdown;
        [SerializeField] private Graphic acceptButton;
        [SerializeField] private Graphic quitButton;
        [SerializeField] private TMP_Text errorText;
        [SerializeField] private TMP_Text errorLabel;

        [Header("Country codes (aÃ±ade filas aquÃ­)")]
        [SerializeField] private CountryOption[] countries = DefaultCountries();

        private static readonly string[] RegionLabels =
        {
            "America", "Europe", "Africa", "Asia", "Oceania"
        };

        private static readonly string[] RegionValues =
        {
            "america", "europe", "africa", "asia", "oceania"
        };

        private bool _wired;
        private bool _busy;
        private int _requestId;

        /// <summary>Indica si el panel de registro se encuentra visible actualmente.</summary>
        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        /// <summary>
        /// Garantiza la existencia del controlador en la escena buscando o instanciÃ¡ndolo en el Canvas de Login.
        /// </summary>
        public static RegisterPanelController EnsureInstance()
        {
            var existing = FindFirstObjectByType<RegisterPanelController>(FindObjectsInactive.Include);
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
                Debug.LogError("[RegisterPanel] No hay Canvas para aÃ±adir el controlador.");
                return null;
            }

            return loginCanvas.gameObject.AddComponent<RegisterPanelController>();
        }

        /// <summary>
        /// Inicializa bindings, desplegables y asegura que el panel inicie cerrado.
        /// </summary>
        private void Awake()
        {
            ResolveBindings();
            WireClicks();
            FillDropdowns();
            if (panelRoot != null)
                panelRoot.SetActive(false);
            if (loginPanel != null)
                loginPanel.SetActive(true);
            HideSharedError(true);
            ClearMessages();
        }

        /// <summary>
        /// Despliega el panel de registro sobre el Canvas ocultando el panel de login.
        /// </summary>
        public void Open()
        {
            ResolveBindings();
            WireClicks();
            FillDropdowns();
            if (panelRoot == null)
            {
                Debug.LogError("[RegisterPanel] No encuentro RegisterPanel.");
                return;
            }

            var recovery = FindFirstObjectByType<PasswordRecoveryPanelController>(FindObjectsInactive.Include);
            if (recovery != null && recovery.IsOpen)
                recovery.CloseWithoutShowingLogin();

            if (loginPanel != null)
                loginPanel.SetActive(false);

            ClearInputs();
            ClearMessages();
            panelRoot.SetActive(true);
            panelRoot.transform.SetAsLastSibling();
            HideSharedError(false);
            if (errorText != null)
                errorText.transform.SetAsLastSibling();
            if (errorLabel != null && errorLabel != errorText)
                errorLabel.transform.SetAsLastSibling();
        }

        /// <summary>Cierra el panel y vuelve a mostrar el formulario de login.</summary>
        public void Close()
        {
            CloseInternal(showLogin: true);
        }

        /// <summary>Cierra el panel sin reactivar el formulario de login (por ejemplo al cambiar a recuperaciÃ³n).</summary>
        public void CloseWithoutShowingLogin()
        {
            CloseInternal(showLogin: false);
        }

        /// <summary>Cierre interno del panel.</summary>
        private void CloseInternal(bool showLogin)
        {
            _requestId++;
            _busy = false;
            ClearMessages();
            HideSharedError(true);
            if (panelRoot != null)
                panelRoot.SetActive(false);
            if (showLogin && loginPanel != null)
                loginPanel.SetActive(true);
        }

        /// <summary>
        /// Valida los campos ingresados y envÃ­a la solicitud de registro a AccountApiClient.Register.
        /// </summary>
        private void OnAccept()
        {
            if (_busy)
                return;

            ClearMessages();

            string publicName = TextOf(publicNameInput);
            string email = TextOf(emailInput).Trim();
            string password = passwordInput != null ? passwordInput.text : "";
            string confirm = passwordConfirmationInput != null ? passwordConfirmationInput.text : "";
            string phone = TextOf(telephoneInput).Trim();
            string birthRaw = TextOf(birthDateInput).Trim();

            if (!UserDataManager.ValidateDisplayNameFormat(publicName, out _))
            {
                SetError("try another Public Name", useLabel: true);
                return;
            }

            if (!IsValidEmail(email))
            {
                SetError("Enter a valid email.");
                return;
            }

            if (!IsStrongPassword(password))
            {
                SetError("Password needs letters, numbers and symbols (8+ characters).");
                return;
            }

            if (password != confirm)
            {
                SetError("both passwords are different");
                return;
            }

            if (!TryParseBirthDate(birthRaw, out DateTime birthDate, out string isoDate))
            {
                SetError("Birth date must be dd/mm/yyyy.");
                return;
            }

            if (birthDate > DateTime.Today)
            {
                SetError("Birth date cannot be in the future.");
                return;
            }

            if (!IsValidPhone(phone))
            {
                SetError("Enter a valid phone number.");
                return;
            }

            if (!TryGetSelectedCountry(out string countryCode))
            {
                SetError("Select a country.");
                return;
            }

            if (!TryGetSelectedRegion(out string continent))
            {
                SetError("Select a region.");
                return;
            }

            var body = new RegisterRequestDto
            {
                email = email,
                password = password,
                displayName = publicName.Trim(),
                phone = phone.Replace(" ", "").Replace("-", ""),
                birthDate = isoDate,
                countryCode = countryCode,
                continent = continent
            };

            _busy = true;
            SetError("Creating account...");
            int id = ++_requestId;
            AccountApiClient.EnsureInstance().Register(body, result =>
            {
                if (id != _requestId)
                    return;
                _busy = false;

                if (result == null || !result.ok)
                {
                    bool nameTaken = result != null &&
                        result.errorCode == "DISPLAY_NAME_ALREADY_EXISTS";
                    if (nameTaken)
                    {
                        SetError("try another Public Name", useLabel: true);
                        return;
                    }

                    SetError(result != null ? result.userMessage : "Could not create the account.");
                    return;
                }

                AuthFeedback.Set("Account created. Sign in.");
                Close();
            });
        }

        /// <summary>Puebla los desplegables de paÃ­s y regiÃ³n y ajusta formatos de entrada.</summary>
        private void FillDropdowns()
        {
            if (countries == null || countries.Length == 0)
                countries = DefaultCountries();

            if (countryCodeDropdown != null)
            {
                var options = new List<string> { "Select country" };
                if (countries != null)
                {
                    for (int i = 0; i < countries.Length; i++)
                    {
                        var c = countries[i];
                        if (c == null || string.IsNullOrWhiteSpace(c.displayName))
                            continue;
                        string code = string.IsNullOrWhiteSpace(c.code) ? "" : c.code.Trim().ToUpperInvariant();
                        options.Add(string.IsNullOrEmpty(code)
                            ? c.displayName
                            : $"{c.displayName} ({code})");
                    }
                }

                countryCodeDropdown.ClearOptions();
                countryCodeDropdown.AddOptions(options);
                countryCodeDropdown.value = 0;
                countryCodeDropdown.RefreshShownValue();
            }

            if (regionDropdown != null)
            {
                var options = new List<string> { "Select region" };
                options.AddRange(RegionLabels);
                regionDropdown.ClearOptions();
                regionDropdown.AddOptions(options);
                regionDropdown.value = 0;
                regionDropdown.RefreshShownValue();
            }

            if (birthDateInput != null)
            {
                birthDateInput.contentType = TMP_InputField.ContentType.Standard;
                birthDateInput.characterLimit = 10;
                if (birthDateInput.placeholder is TMP_Text placeholder)
                    placeholder.text = "dd/mm/yyyy";
            }

            if (passwordInput != null)
                passwordInput.contentType = TMP_InputField.ContentType.Password;
            if (passwordConfirmationInput != null)
                passwordConfirmationInput.contentType = TMP_InputField.ContentType.Password;
            if (emailInput != null)
                emailInput.contentType = TMP_InputField.ContentType.EmailAddress;
            if (publicNameInput != null)
                publicNameInput.characterLimit = 24;
        }

        /// <summary>Obtiene el cÃ³digo ISO del paÃ­s seleccionado en el menÃº desplegable.</summary>
        private bool TryGetSelectedCountry(out string code)
        {
            code = null;
            if (countryCodeDropdown == null || countries == null)
                return false;

            int visual = countryCodeDropdown.value;
            if (visual <= 0)
                return false;

            int dataIndex = 0;
            for (int i = 0; i < countries.Length; i++)
            {
                if (countries[i] == null || string.IsNullOrWhiteSpace(countries[i].displayName))
                    continue;
                dataIndex++;
                if (dataIndex != visual)
                    continue;
                code = (countries[i].code ?? "").Trim().ToUpperInvariant();
                return code.Length >= 2;
            }

            return false;
        }

        /// <summary>Obtiene el identificador del continente seleccionado.</summary>
        private bool TryGetSelectedRegion(out string continent)
        {
            continent = null;
            if (regionDropdown == null)
                return false;
            int i = regionDropdown.value - 1;
            if (i < 0 || i >= RegionValues.Length)
                return false;
            continent = RegionValues[i];
            return true;
        }

        /// <summary>Valida que el correo cumpla con el formato estÃ¡ndar.</summary>
        private static bool IsValidEmail(string email)
        {
            if (string.IsNullOrWhiteSpace(email) || email.Length > 120)
                return false;
            return Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
        }

        /// <summary>Valida que la contraseÃ±a posea al menos 8 caracteres, combinando letras, nÃºmeros y sÃ­mbolos.</summary>
        private static bool IsStrongPassword(string password)
        {
            if (string.IsNullOrEmpty(password) || password.Length < 8)
                return false;
            bool letter = false;
            bool digit = false;
            bool symbol = false;
            for (int i = 0; i < password.Length; i++)
            {
                char c = password[i];
                if (char.IsLetter(c)) letter = true;
                else if (char.IsDigit(c)) digit = true;
                else symbol = true;
            }

            return letter && digit && symbol;
        }

        /// <summary>Valida que el telÃ©fono tenga entre 8 y 15 dÃ­gitos.</summary>
        private static bool IsValidPhone(string phone)
        {
            if (string.IsNullOrWhiteSpace(phone))
                return false;
            string compact = phone.Replace(" ", "").Replace("-", "");
            return Regex.IsMatch(compact, @"^\+?[0-9]{8,15}$");
        }

        /// <summary>Parsea la fecha de nacimiento en formatos dd/MM/yyyy y la convierte a ISO yyyy-MM-dd.</summary>
        private static bool TryParseBirthDate(string raw, out DateTime date, out string iso)
        {
            date = default;
            iso = null;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string[] formats = { "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "yyyy-MM-dd" };
            if (!DateTime.TryParseExact(
                    raw.Trim(),
                    formats,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out date))
                return false;

            iso = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            return true;
        }

        /// <summary>Resuelve las referencias a los componentes de interfaz por nombre si no estÃ¡n asignados.</summary>
        private void ResolveBindings()
        {
            if (panelRoot == null)
                panelRoot = FindNamed(PanelObjectName);
            if (loginPanel == null)
                loginPanel = FindNamed(LoginPanelName);

            Transform root = panelRoot != null ? panelRoot.transform : null;
            if (root == null)
                return;

            if (publicNameInput == null)
                publicNameInput = FindInput(root, "PublicNameInput");
            if (emailInput == null)
                emailInput = FindInput(root, "EmailInput");
            if (passwordInput == null)
                passwordInput = FindInput(root, "PasswordInput");
            if (passwordConfirmationInput == null)
                passwordConfirmationInput = FindInput(root, "PasswordConfirmationInput");
            if (telephoneInput == null)
                telephoneInput = FindInput(root, "TelephoneInput");
            if (birthDateInput == null)
                birthDateInput = FindInput(root, "BirthDateInput");
            if (countryCodeDropdown == null)
                countryCodeDropdown = FindDropdown(root, "CountryCodeDropdown");
            if (regionDropdown == null)
                regionDropdown = FindDropdown(root, "RegionDropdown");
            if (acceptButton == null)
                acceptButton = FindGraphic(root, "AcceptButton");
            if (quitButton == null)
                quitButton = FindGraphic(root, "QuitButton");

            if (errorText == null)
                errorText = FindTmp(root, "ErrorText") ?? FindCanvasTmp("ErrorText");
            if (errorLabel == null)
                errorLabel = FindTmp(root, "ErrorLabel") ?? FindCanvasTmp("ErrorLabel");

            if (errorText != null)
                errorText.raycastTarget = false;
            if (errorLabel != null)
                errorLabel.raycastTarget = false;
        }

        /// <summary>Vincula los eventos de clic a los botones Accept y Quit.</summary>
        private void WireClicks()
        {
            if (_wired)
                return;

            WireGraphicClick(acceptButton, OnAccept);
            WireGraphicClick(quitButton, Close);
            _wired = acceptButton != null || quitButton != null;
        }

        /// <summary>Configura un componente Graphic para responder a eventos de clic de interfaz.</summary>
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

        /// <summary>Limpia todos los campos de texto del formulario.</summary>
        private void ClearInputs()
        {
            if (publicNameInput != null) publicNameInput.text = "";
            if (emailInput != null) emailInput.text = "";
            if (passwordInput != null) passwordInput.text = "";
            if (passwordConfirmationInput != null) passwordConfirmationInput.text = "";
            if (telephoneInput != null) telephoneInput.text = "";
            if (birthDateInput != null) birthDateInput.text = "";
            if (countryCodeDropdown != null) countryCodeDropdown.value = 0;
            if (regionDropdown != null) regionDropdown.value = 0;
        }

        /// <summary>Establece un mensaje de error o estado en las etiquetas designadas.</summary>
        private void SetError(string msg, bool useLabel = false)
        {
            string text = msg ?? "";
            TMP_Text target = useLabel && errorLabel != null ? errorLabel : errorText;
            if (errorLabel != null && errorText != null && errorLabel != errorText)
            {
                if (useLabel)
                {
                    errorLabel.text = text;
                    errorText.text = "";
                }
                else
                {
                    errorText.text = text;
                    errorLabel.text = "";
                }

                return;
            }

            if (target != null)
                target.text = text;
        }

        /// <summary>Borra los textos de error.</summary>
        private void ClearMessages()
        {
            if (errorText != null)
                errorText.text = "";
            if (errorLabel != null)
                errorLabel.text = "";
        }

        /// <summary>Oculta el texto de error compartido si estÃ¡ presente.</summary>
        private void HideSharedError(bool hide)
        {
            var shared = FindCanvasTmp("ErrorText");
            if (shared != null && (errorText == shared || errorLabel == shared || errorText == null))
            {
                if (hide)
                    shared.text = "";
            }
        }

        private static string TextOf(TMP_InputField input) => input != null ? input.text : "";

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

        private static TMP_Dropdown FindDropdown(Transform root, string exactName)
        {
            foreach (var dropdown in root.GetComponentsInChildren<TMP_Dropdown>(true))
            {
                if (dropdown != null && dropdown.gameObject.name.Trim() == exactName)
                    return dropdown;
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

        private static TMP_Text FindCanvasTmp(string exactName)
        {
            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null)
                    continue;
                foreach (var tmp in canvases[i].GetComponentsInChildren<TMP_Text>(true))
                {
                    if (tmp == null || tmp.gameObject.name.Trim() != exactName)
                        continue;
                    if (tmp.transform.parent != null &&
                        (tmp.transform.parent.name == LoginPanelName ||
                         tmp.transform.parent.name == "PanelPasswordRecovery"))
                        continue;
                    return tmp;
                }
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

        /// <summary>Lista de paÃ­ses por defecto incorporada en la configuraciÃ³n.</summary>
        private static CountryOption[] DefaultCountries()
        {
            return new[]
            {
                new CountryOption { displayName = "Spain", code = "ES" },
                new CountryOption { displayName = "France", code = "FR" },
                new CountryOption { displayName = "Italy", code = "IT" },
                new CountryOption { displayName = "Germany", code = "DE" },
                new CountryOption { displayName = "UK", code = "GB" },
                new CountryOption { displayName = "Portugal", code = "PT" },
                new CountryOption { displayName = "Netherlands", code = "NL" },
                new CountryOption { displayName = "Belgium", code = "BE" },
                new CountryOption { displayName = "Poland", code = "PL" },
                new CountryOption { displayName = "Sweden", code = "SE" },
                new CountryOption { displayName = "Greece", code = "GR" },
                new CountryOption { displayName = "Ireland", code = "IE" },
                new CountryOption { displayName = "USA", code = "US" },
                new CountryOption { displayName = "Mexico", code = "MX" },
                new CountryOption { displayName = "Brazil", code = "BR" },
                new CountryOption { displayName = "Argentina", code = "AR" },
                new CountryOption { displayName = "Canada", code = "CA" },
                new CountryOption { displayName = "Chile", code = "CL" },
                new CountryOption { displayName = "Colombia", code = "CO" },
                new CountryOption { displayName = "South Africa", code = "ZA" },
                new CountryOption { displayName = "Egypt", code = "EG" },
                new CountryOption { displayName = "Morocco", code = "MA" },
                new CountryOption { displayName = "Nigeria", code = "NG" },
                new CountryOption { displayName = "Kenya", code = "KE" },
                new CountryOption { displayName = "Japan", code = "JP" },
                new CountryOption { displayName = "China", code = "CN" },
                new CountryOption { displayName = "South Korea", code = "KR" },
                new CountryOption { displayName = "India", code = "IN" },
                new CountryOption { displayName = "Indonesia", code = "ID" },
                new CountryOption { displayName = "Thailand", code = "TH" },
                new CountryOption { displayName = "Australia", code = "AU" },
                new CountryOption { displayName = "New Zealand", code = "NZ" }
            };
        }
    }
}