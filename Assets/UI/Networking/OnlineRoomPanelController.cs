using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.Networking.Models;
using CapsuleArena.Core.Networking.Runtime;
using CapsuleArena.UI;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Controlador principal del panel de salas online (PanelOnlineRoom). Gestiona dos pestaÃ±as
    /// de interacciÃ³n: "Host" (creaciÃ³n de sala con nombre validado por regex, contraseÃ±a opcional
    /// y modalidad 1vs1 o 2vs2) y "Join" (bÃºsqueda y listado de salas disponibles mediante
    /// OnlineLobbyService2, filtrado por modo, selecciÃ³n en dropdown y uniÃ³n con clave).
    /// 
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject "PanelOnlineRoom" en la jerarquÃ­a del Canvas de menÃºs.
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - OnlineLobbyService2: Servicio de comunicaciÃ³n con backend y Relay para salas.
    /// - MatchCreationController: Controlador padre para coordinar transiciones y retorno.
    /// - PanelTransitionController: Transiciones de fundido suave al abrir y cerrar.
    /// - Inputs TMP y botones para creaciÃ³n y uniÃ³n.
    /// </summary>
    public sealed class OnlineRoomPanelController : MonoBehaviour
    {
        [Header("Root")]
        [Tooltip("GameObject raÃ­z del panel de sala online.")]
        [SerializeField] private GameObject panelOnlineRoom;

        [Header("Mode Buttons")]
        [Tooltip("PestaÃ±a para acceder a la creaciÃ³n y hosting de salas.")]
        [SerializeField] private Button hostTabButton;
        [Tooltip("PestaÃ±a para acceder al listado y uniÃ³n a salas existentes.")]
        [SerializeField] private Button joinTabButton;

        [Header("Subpanels")]
        [Tooltip("Contenedor de la vista de creaciÃ³n de sala.")]
        [SerializeField] private GameObject panelHostingCreation;
        [Tooltip("Contenedor de la vista de unirse a sala.")]
        [SerializeField] private GameObject panelJoiningMatch;

        [Header("Hosting UI")]
        [Tooltip("Campo de texto para el nombre de la partida.")]
        [SerializeField] private TMP_InputField matchNameInput;
        [Tooltip("Campo de texto opcional para la contraseÃ±a de la partida.")]
        [SerializeField] private TMP_InputField matchPasswordInput;
        [Tooltip("BotÃ³n para confirmar la creaciÃ³n de la sala.")]
        [SerializeField] private Button createButton;
        [Tooltip("BotÃ³n para limpiar los campos de creaciÃ³n.")]
        [SerializeField] private Button cancelCreateButton;

        [Header("Joining UI")]
        [Tooltip("BotÃ³n para refrescar la lista de salas desde el backend.")]
        [SerializeField] private Button refreshButton;
        [Tooltip("Desplegable que enumera las salas pÃºblicas disponibles.")]
        [SerializeField] private TMP_Dropdown roomsDropdown;
        [Tooltip("BotÃ³n para unirse a la sala seleccionada en el desplegable.")]
        [SerializeField] private Button joinButton;
        [Tooltip("Campo de texto para introducir la contraseÃ±a de la sala si estÃ¡ protegida.")]
        [SerializeField] private TMP_InputField joinPasswordInput;

        [Header("General")]
        [Tooltip("BotÃ³n general de cancelaciÃ³n o retroceso.")]
        [SerializeField] private Button cancelButton;
        [Tooltip("Etiqueta de texto para mensajes de estado informativos.")]
        [SerializeField] private TMP_Text statusText;
        [Tooltip("Etiqueta de texto para mensajes de error.")]
        [SerializeField] private TMP_Text errorText;

        [Header("Validation")]
        [Tooltip("Longitud mÃ­nima permitida para el nombre de la sala.")]
        [SerializeField] private int minNameLen = 3;
        [Tooltip("Longitud mÃ¡xima permitida para el nombre de la sala.")]
        [SerializeField] private int maxNameLen = 24;

        [Header("Behaviour")]
        [Tooltip("Si estÃ¡ ON, al abrir el panel se abre la pestaÃ±a Join por defecto.")]
        [SerializeField] private bool autoOpenJoin = false;

        [Header("Creation flow")]
        [Tooltip("Referencia al controlador de creaciÃ³n del menÃº principal.")]
        [SerializeField] private MatchCreationController matchCreation;

        private OnlineQueueMode currentMode = OnlineQueueMode.OneVsOne;
        private bool _isHostingRequested = false;
        private bool _isOpening = false;

        // Cache de rooms para mapear dropdown index -> RoomDescriptor
        private readonly List<RoomDescriptor> cachedRooms = new();

        // Evita mostrar "No rooms available" antes del primer refresh real
        private bool hasRefreshedOnce = false;

        // Solo letras, números y espacios.
        private static readonly Regex NameRegex = new Regex(@"^[A-Za-z0-9 ]+$", RegexOptions.Compiled);

        /// <summary>
        /// Resuelve referencias y suscribe los listeners de botones y desplegables.
        /// </summary>
        private void Awake()
        {
            if (panelOnlineRoom == null)
                panelOnlineRoom = gameObject;

            if (matchCreation == null)
                matchCreation = FindFirstObjectByType<MatchCreationController>(FindObjectsInactive.Include);

            if (joinTabButton == null && panelOnlineRoom != null)
            {
                var jb = panelOnlineRoom.transform.Find("JoinButton")?.GetComponent<Button>();
                if (jb != null) joinTabButton = jb;
            }

            if (panelHostingCreation != null)
            {
                var innerCancel = panelHostingCreation.transform.Find("CancelCreateButton")?.GetComponent<Button>();
                if (innerCancel != null)
                {
                    cancelCreateButton = innerCancel;
                }
            }

            if (hostTabButton) hostTabButton.onClick.AddListener(OpenHostTab);
            if (joinTabButton) joinTabButton.onClick.AddListener(OpenJoinTab);

            if (createButton)
            {
                createButton.onClick.RemoveListener(OnCreateClicked);
                createButton.onClick.AddListener(OnCreateClicked);
            }

            if (cancelCreateButton)
            {
                cancelCreateButton.onClick.RemoveListener(OnCancelCreateClicked);
                cancelCreateButton.onClick.AddListener(OnCancelCreateClicked);
                cancelCreateButton.gameObject.SetActive(false);
            }

            if (refreshButton) refreshButton.onClick.AddListener(OnRefreshClicked);
            if (joinButton) joinButton.onClick.AddListener(OnJoinClicked);

            if (roomsDropdown) roomsDropdown.onValueChanged.AddListener(_ => RefreshJoinButtonVisibility());
            if (joinPasswordInput) joinPasswordInput.onValueChanged.AddListener(_ => RefreshJoinButtonVisibility());

            if (matchNameInput) matchNameInput.onValueChanged.AddListener(_ => RefreshCreateButtonVisibility());
            if (matchPasswordInput) matchPasswordInput.onValueChanged.AddListener(_ => RefreshCreateButtonVisibility());

            if (cancelButton) cancelButton.onClick.AddListener(ClosePanel);

            if (statusText != null) statusText.raycastTarget = false;
            if (errorText != null) errorText.raycastTarget = false;

            WireReturnButton();

            // Estado inicial: cerrado (salvo que Awake se dispare dentro de Open)
            if (!_isOpening)
                ForceClosedState();
        }

        /// <summary>
        /// Localiza y enlaza el objeto ReturnButton dentro de PanelOnlineRoom para que al pulsarlo
        /// cierre este panel y regrese a PanelGameCreation.
        /// </summary>
        private void WireReturnButton()
        {
            if (panelOnlineRoom == null)
                return;

            var returnTransform = panelOnlineRoom.transform.Find("ReturnButton");
            if (returnTransform == null)
                return;

            GameObject returnGo = returnTransform.gameObject;

            var graphic = returnGo.GetComponent<Graphic>();
            if (graphic != null)
                graphic.raycastTarget = true;

            var btn = returnGo.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveListener(ClosePanel);
                btn.onClick.AddListener(ClosePanel);
            }

            var trigger = returnGo.GetComponent<UnityEngine.EventSystems.EventTrigger>();
            if (trigger == null)
                trigger = returnGo.AddComponent<UnityEngine.EventSystems.EventTrigger>();

            trigger.triggers.RemoveAll(e => e.eventID == UnityEngine.EventSystems.EventTriggerType.PointerClick);
            var entry = new UnityEngine.EventSystems.EventTrigger.Entry
            {
                eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick
            };
            entry.callback.AddListener(_ => ClosePanel());
            trigger.triggers.Add(entry);
        }

        /// <summary>
        /// Suscribe eventos de OnlineLobbyService2 y restablece la UI limpia al activarse.
        /// </summary>
        private void OnEnable()
        {
            var svc = OnlineLobbyService2.Instance;
            if (svc != null)
            {
                svc.OnRoomListChanged += HandleRoomsChanged;
                svc.OnStateChanged += HandleStateChanged;
                svc.OnError += HandleError;
            }

            // Estado consistente al activarse
            SetError("");
            SetStatus("");

            panelHostingCreation?.SetActive(false);
            panelJoiningMatch?.SetActive(false);

            hasRefreshedOnce = false;

            ClearDropdownUI();
        }

        /// <summary>
        /// Desuscribe eventos para prevenir fugas de memoria al desactivar el panel.
        /// </summary>
        private void OnDisable()
        {
            var svc = OnlineLobbyService2.Instance;
            if (svc != null)
            {
                svc.OnRoomListChanged -= HandleRoomsChanged;
                svc.OnStateChanged -= HandleStateChanged;
                svc.OnError -= HandleError;
            }
        }

        /// <summary>
        /// Abre el panel en la modalidad especificada con transición de fundido.
        /// </summary>
        /// <param name="mode">Modalidad de cola online (1vs1 o 2vs2).</param>
        public void Open(OnlineQueueMode mode)
        {
            Open(mode, useTransition: true, openJoin: false);
        }

        /// <summary>
        /// Abre el panel permitiendo omitir o incluir la transición visual.
        /// </summary>
        /// <param name="mode">Modalidad de juego online.</param>
        /// <param name="useTransition">True para ejecutar fade con PanelTransitionController.</param>
        public void Open(OnlineQueueMode mode, bool useTransition)
        {
            Open(mode, useTransition, openJoin: false);
        }

        /// <summary>
        /// Abre el panel permitiendo especificar si debe abrir la pestaña Join directamente.
        /// </summary>
        /// <param name="mode">Modalidad de juego online.</param>
        /// <param name="useTransition">True para ejecutar fade con PanelTransitionController.</param>
        /// <param name="openJoin">Si es true, abre automáticamente la pestaña Join.</param>
        public void Open(OnlineQueueMode mode, bool useTransition, bool openJoin)
        {
            void Apply()
            {
                currentMode = mode;

                _isOpening = true;
                try
                {
                    if (panelOnlineRoom) panelOnlineRoom.SetActive(true);
                    gameObject.SetActive(true);
                }
                finally
                {
                    _isOpening = false;
                }

                if (matchCreation == null)
                    matchCreation = FindFirstObjectByType<MatchCreationController>(FindObjectsInactive.Include);
                matchCreation?.HideCreationContent();

                SetError("");
                SetStatus($"Mode: {ModeLabel()}");

                hasRefreshedOnce = false;
                ClearDropdownUI();

                _isHostingRequested = false;
                if (cancelCreateButton) cancelCreateButton.gameObject.SetActive(false);
                if (joinTabButton) joinTabButton.gameObject.SetActive(true);

                // Por defecto, tanto PanelHostingCreation como PanelJoiningMatch permanecen desactivados
                panelHostingCreation?.SetActive(false);
                panelJoiningMatch?.SetActive(false);

                if (openJoin || autoOpenJoin)
                    OpenJoinTab();
            }

            if (!useTransition)
            {
                Apply();
                return;
            }

            if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
                return;

            PanelTransitionController.EnsureInstance().Transition(Apply);
        }

        /// <summary>
        /// Abre la pestaña de creación y alojamiento de salas (Host).
        /// </summary>
        private void OpenHostTab()
        {
            panelHostingCreation?.SetActive(true);
            panelJoiningMatch?.SetActive(false);

            ClearDropdownUI();
            hasRefreshedOnce = false;

            SetError("");
            SetStatus($"Host ({ModeLabel()}): configure match and create room.");

            if (!_isHostingRequested)
            {
                if (cancelCreateButton) cancelCreateButton.gameObject.SetActive(false);
                if (joinTabButton) joinTabButton.gameObject.SetActive(true);
                RefreshCreateButtonVisibility();
            }
            else
            {
                if (createButton) createButton.gameObject.SetActive(false);
                if (cancelCreateButton) cancelCreateButton.gameObject.SetActive(true);
                if (joinTabButton) joinTabButton.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Abre la pestaña de búsqueda y unión a salas existentes (Join) y refresca automáticamente las salas.
        /// </summary>
        private void OpenJoinTab()
        {
            panelHostingCreation?.SetActive(false);
            panelJoiningMatch?.SetActive(true);

            SetError("");
            ClearDropdownUI();

            if (cachedRooms.Count > 0)
            {
                PaintDropdownFromCache();
                SetStatus("Select a room to join.");
            }
            else
            {
                SetStatus(hasRefreshedOnce ? "No rooms available." : "Join: loading rooms...");
            }

            // Refresco automático de las salas existentes al abrir la pestaña Join
            OnRefreshClicked();
        }

        /// <summary>
        /// Callback al pulsar crear sala: valida nombre y solicita creaciÃ³n a OnlineLobbyService2.
        /// </summary>
        private void OnCreateClicked()
        {
            var svc = OnlineLobbyService2.Instance;
            if (svc == null)
            {
                SetError("OnlineLobbyService not available.");
                return;
            }

            string rawName = matchNameInput ? matchNameInput.text : "";
            string name = NormalizeName(rawName);

            if (!ValidateName(name, out string err))
            {
                SetError(err);
                return;
            }

            string pw = matchPasswordInput ? (matchPasswordInput.text ?? "") : "";
            pw = pw.Trim();

            _isHostingRequested = true;
            if (createButton) createButton.gameObject.SetActive(false);
            if (joinTabButton) joinTabButton.gameObject.SetActive(false);
            if (cancelCreateButton) cancelCreateButton.gameObject.SetActive(true);

            SetError("");
            SetStatus("Creando sala en el servidor...");
            svc.CreateAndHost(name, currentMode, pw);
        }

        /// <summary>
        /// Cancela la creación de sala en curso, oculta CancelCreateButton y reactiva JoinButton y CreateButton según validación.
        /// </summary>
        private void OnCancelCreateClicked()
        {
            _isHostingRequested = false;

            var svc = OnlineLobbyService2.Instance;
            if (svc != null && (svc.State == OnlineLobbyState2.Hosting || svc.State == OnlineLobbyState2.InLobby))
            {
                svc.RequestLeave();
            }

            if (cancelCreateButton) cancelCreateButton.gameObject.SetActive(false);
            if (joinTabButton) joinTabButton.gameObject.SetActive(true);

            SetError("");
            SetStatus("");

            RefreshCreateButtonVisibility();
        }

        /// <summary>
        /// Solicita a OnlineLobbyService2 que refresque el listado de salas para la modalidad actual.
        /// </summary>
        private void OnRefreshClicked()
        {
            var svc = OnlineLobbyService2.Instance;
            if (svc == null)
            {
                SetError("OnlineLobbyService not available.");
                return;
            }

            hasRefreshedOnce = true;
            SetError("");
            SetStatus("Refreshing rooms...");
            svc.RefreshRooms(currentMode);
        }

        /// <summary>
        /// Callback al seleccionar una sala en el desplegable.
        /// Activa el campo de contraseña si la sala lo requiere y reevalúa la visibilidad del botón Join.
        /// </summary>
        /// <param name="index">Índice en el desplegable.</param>
        private void OnRoomSelected(int index)
        {
            bool valid = index >= 0 && index < cachedRooms.Count;

            if (!valid || joinPasswordInput == null)
            {
                RefreshJoinButtonVisibility();
                return;
            }

            var room = cachedRooms[index];
            joinPasswordInput.gameObject.SetActive(room.requiresPassword);

            if (!room.requiresPassword)
                joinPasswordInput.text = "";

            RefreshJoinButtonVisibility();
        }

        /// <summary>
        /// Callback al pulsar unirse: verifica la selecciÃ³n y envÃ­a la peticiÃ³n a OnlineLobbyService2.
        /// </summary>
        private void OnJoinClicked()
        {
            var svc = OnlineLobbyService2.Instance;
            if (svc == null)
            {
                SetError("OnlineLobbyService not available.");
                return;
            }

            int idx = roomsDropdown ? roomsDropdown.value : -1;
            if (idx < 0 || idx >= cachedRooms.Count)
            {
                SetError("Select a room first.");
                return;
            }

            var room = cachedRooms[idx];
            string pw = joinPasswordInput ? joinPasswordInput.text.Trim() : "";

            if (room.requiresPassword && string.IsNullOrEmpty(pw))
            {
                SetError("Password required.");
                return;
            }

            SetError("");
            SetStatus("Uniendo a la sala...");
            svc.JoinSelectedRoom(room, pw);
        }

        /// <summary>
        /// Recibe la lista actualizada de salas desde el servicio y actualiza la cachÃ© y la UI.
        /// </summary>
        private void HandleRoomsChanged(IReadOnlyList<RoomDescriptor> rooms)
        {
            cachedRooms.Clear();
            if (rooms != null) cachedRooms.AddRange(rooms);

            if (panelJoiningMatch == null || !panelJoiningMatch.activeInHierarchy)
                return;

            ClearDropdownUI();
            if (cachedRooms.Count > 0)
            {
                PaintDropdownFromCache();
                SetStatus("Select a room to join.");
            }
            else
            {
                SetStatus(hasRefreshedOnce ? "No rooms available." : "Join: press Refresh to load rooms.");
            }
        }

        /// <summary>
        /// Actualiza los mensajes de estado segÃºn las transiciones del lobby online.
        /// </summary>
        private void HandleStateChanged(OnlineLobbyState2 st)
        {
            if (st == OnlineLobbyState2.InLobby)
                SetStatus("Sala lista. Esperando jugadores...");
            else if (st == OnlineLobbyState2.Hosting)
                SetStatus("Creando sala en el servidor...");
            else if (st == OnlineLobbyState2.Joining)
                SetStatus("Uniendo a la sala...");
        }

        /// <summary>
        /// Muestra mensajes de error enviados por el servicio.
        /// </summary>
        private void HandleError(string msg)
        {
            SetError(msg);
            if (_isHostingRequested)
            {
                _isHostingRequested = false;
                if (cancelCreateButton) cancelCreateButton.gameObject.SetActive(false);
                if (joinTabButton) joinTabButton.gameObject.SetActive(true);
                RefreshCreateButtonVisibility();
            }
        }

        /// <summary>
        /// Cierra el panel de sala online y regresa a la selecciÃ³n de creaciÃ³n de partida.
        /// Destruye o abandona la sala actual si habÃ­a alguna creada.
        /// </summary>
        private void ClosePanel()
        {
            var svc = OnlineLobbyService2.Instance;
            if (svc != null && (svc.State == OnlineLobbyState2.Hosting || svc.State == OnlineLobbyState2.InLobby))
            {
                svc.RequestLeave();
            }

            if (PanelTransitionController.Instance != null && !PanelTransitionController.Instance.IsBusy)
            {
                PanelTransitionController.EnsureInstance().Transition(ForceClosedState);
                return;
            }

            ForceClosedState();
        }

        /// <summary>
        /// Restablece el panel a su estado completamente cerrado y muestra de nuevo el menú de creación.
        /// </summary>
        private void ForceClosedState()
        {
            _isHostingRequested = false;
            if (cancelCreateButton) cancelCreateButton.gameObject.SetActive(false);
            if (joinTabButton) joinTabButton.gameObject.SetActive(true);

            panelHostingCreation?.SetActive(false);
            panelJoiningMatch?.SetActive(false);

            cachedRooms.Clear();
            hasRefreshedOnce = false;

            ClearDropdownUI();
            SetError("");
            SetStatus("");

            if (panelOnlineRoom) panelOnlineRoom.SetActive(false);
            else gameObject.SetActive(false);

            if (matchCreation == null)
                matchCreation = FindFirstObjectByType<MatchCreationController>(FindObjectsInactive.Include);

            if (matchCreation != null)
            {
                if (!matchCreation.gameObject.activeSelf)
                    matchCreation.gameObject.SetActive(true);
                matchCreation.ShowCreationContent();
            }
        }

        /// <summary>
        /// Vuelca la lista en caché al control TMP_Dropdown.
        /// </summary>
        private void PaintDropdownFromCache()
        {
            if (roomsDropdown == null) return;

            roomsDropdown.ClearOptions();

            var options = new List<string>(cachedRooms.Count);
            foreach (var r in cachedRooms)
                options.Add(r.ToString());

            roomsDropdown.AddOptions(options);

            roomsDropdown.value = 0;
            roomsDropdown.RefreshShownValue();

            RefreshJoinButtonVisibility();
        }

        /// <summary>
        /// Limpia las opciones visibles en el desplegable y oculta el botón de unirse.
        /// </summary>
        private void ClearDropdownUI()
        {
            if (roomsDropdown != null)
                roomsDropdown.ClearOptions();

            RefreshJoinButtonVisibility();
        }

        /// <summary>
        /// Escribe el texto de estado.
        /// </summary>
        private void SetStatus(string msg)
        {
            if (statusText) statusText.text = msg ?? "";
        }

        /// <summary>
        /// Escribe el texto de error.
        /// </summary>
        private void SetError(string msg)
        {
            if (errorText) errorText.text = msg ?? "";
        }

        /// <summary>
        /// Reevalúa si el botón JoinButton debe mostrarse u ocultarse.
        /// Condición: el dropdown tiene al menos una sala Y el campo de contraseña tiene 1 o más caracteres.
        /// </summary>
        private void RefreshJoinButtonVisibility()
        {
            if (joinButton == null) return;

            bool hasRooms = roomsDropdown != null && roomsDropdown.options.Count > 0;
            bool hasPassword = joinPasswordInput != null && joinPasswordInput.text.Length >= 1;
            bool show = hasRooms && hasPassword;

            joinButton.gameObject.SetActive(show);
        }

        /// <summary>
        /// Reevalúa si el botón CreateButton debe mostrarse u ocultarse.
        /// Condición: MatchNameInput y MatchPasswordInput tienen cada uno 4 o más caracteres y no hay creación en curso.
        /// </summary>
        private void RefreshCreateButtonVisibility()
        {
            if (createButton == null) return;

            if (_isHostingRequested)
            {
                createButton.gameObject.SetActive(false);
                return;
            }

            bool nameOk = matchNameInput != null && matchNameInput.text.Length >= 4;
            bool passOk = matchPasswordInput != null && matchPasswordInput.text.Length >= 4;
            bool show = nameOk && passOk;

            createButton.gameObject.SetActive(show);
        }

        private string ModeLabel() => currentMode == OnlineQueueMode.TwoVsTwo ? "2vs2" : "1vs1";

        /// <summary>
        /// Normaliza espacios redundantes en el nombre de la sala.
        /// </summary>
        private string NormalizeName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string trimmed = raw.Trim();
            while (trimmed.Contains("  "))
                trimmed = trimmed.Replace("  ", " ");
            return trimmed;
        }

        /// <summary>
        /// Valida que el nombre de la sala cumpla las restricciones de longitud y caracteres alfanumÃ©ricos.
        /// </summary>
        private bool ValidateName(string name, out string error)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                error = "Match name is required.";
                return false;
            }

            if (name.Length < minNameLen || name.Length > maxNameLen)
            {
                error = $"Match name must be {minNameLen}-{maxNameLen} chars.";
                return false;
            }

            if (!NameRegex.IsMatch(name))
            {
                error = "Match name: only letters, numbers and spaces.";
                return false;
            }

            error = "";
            return true;
        }
    }
}