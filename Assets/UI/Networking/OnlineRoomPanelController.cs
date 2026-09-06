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

        // Cache de rooms para mapear dropdown index -> RoomDescriptor
        private readonly List<RoomDescriptor> cachedRooms = new();

        // Evita mostrar "No rooms available" antes del primer refresh real
        private bool hasRefreshedOnce = false;

        // Solo letras, nÃºmeros y espacios.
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

            if (hostTabButton) hostTabButton.onClick.AddListener(OpenHostTab);
            if (joinTabButton) joinTabButton.onClick.AddListener(OpenJoinTab);

            if (createButton) createButton.onClick.AddListener(OnCreateClicked);
            if (cancelCreateButton) cancelCreateButton.onClick.AddListener(OnCancelCreateClicked);

            if (refreshButton) refreshButton.onClick.AddListener(OnRefreshClicked);
            if (joinButton) joinButton.onClick.AddListener(OnJoinClicked);

            if (roomsDropdown) roomsDropdown.onValueChanged.AddListener(OnRoomSelected);

            if (cancelButton) cancelButton.onClick.AddListener(ClosePanel);

            // Estado inicial: cerrado
            ForceClosedState();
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
        /// Abre el panel en la modalidad especificada con transiciÃ³n de fundido.
        /// </summary>
        /// <param name="mode">Modalidad de cola online (1vs1 o 2vs2).</param>
        public void Open(OnlineQueueMode mode)
        {
            Open(mode, useTransition: true);
        }

        /// <summary>
        /// Abre el panel permitiendo omitir o incluir la transiciÃ³n visual.
        /// </summary>
        /// <param name="mode">Modalidad de juego online.</param>
        /// <param name="useTransition">True para ejecutar fade con PanelTransitionController.</param>
        public void Open(OnlineQueueMode mode, bool useTransition)
        {
            void Apply()
            {
                currentMode = mode;

                matchCreation?.HideCreationContent();

                if (panelOnlineRoom) panelOnlineRoom.SetActive(true);
                gameObject.SetActive(true);

                SetError("");
                SetStatus("");

                hasRefreshedOnce = false;
                ClearDropdownUI();

                if (autoOpenJoin)
                    OpenJoinTab();
                else
                    OpenHostTab();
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
        /// Abre la pestaÃ±a de creaciÃ³n y alojamiento de salas (Host).
        /// </summary>
        private void OpenHostTab()
        {
            panelHostingCreation?.SetActive(true);
            panelJoiningMatch?.SetActive(false);

            ClearDropdownUI();
            hasRefreshedOnce = false;

            SetError("");
            SetStatus("Host: configure match and create room.");
        }

        /// <summary>
        /// Abre la pestaÃ±a de bÃºsqueda y uniÃ³n a salas existentes (Join).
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
                SetStatus(hasRefreshedOnce ? "No rooms available." : "Join: press Refresh to load rooms.");
            }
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

            SetError("");
            SetStatus("Creando sala en el servidor...");
            svc.CreateAndHost(name, currentMode, pw);
        }

        /// <summary>
        /// Limpia los campos de texto de creaciÃ³n.
        /// </summary>
        private void OnCancelCreateClicked()
        {
            if (matchNameInput) matchNameInput.text = "";
            if (matchPasswordInput) matchPasswordInput.text = "";
            SetError("");
            SetStatus("Host: configure match and create room.");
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
        /// Activa el campo de contraseÃ±a si la sala lo requiere.
        /// </summary>
        /// <param name="index">Ãndice en el desplegable.</param>
        private void OnRoomSelected(int index)
        {
            bool valid = index >= 0 && index < cachedRooms.Count;
            if (joinButton) joinButton.interactable = valid;

            if (!valid || joinPasswordInput == null)
                return;

            var room = cachedRooms[index];

            joinPasswordInput.gameObject.SetActive(room.requiresPassword);

            if (!room.requiresPassword)
                joinPasswordInput.text = "";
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
        }

        /// <summary>
        /// Cierra el panel de sala online y regresa a la selecciÃ³n de creaciÃ³n de partida.
        /// </summary>
        private void ClosePanel()
        {
            ForceClosedState();
        }

        /// <summary>
        /// Restablece el panel a su estado completamente cerrado y muestra de nuevo el menÃº de creaciÃ³n.
        /// </summary>
        private void ForceClosedState()
        {
            panelHostingCreation?.SetActive(false);
            panelJoiningMatch?.SetActive(false);

            cachedRooms.Clear();
            hasRefreshedOnce = false;

            ClearDropdownUI();
            SetError("");
            SetStatus("");

            if (panelOnlineRoom) panelOnlineRoom.SetActive(false);
            else gameObject.SetActive(false);

            matchCreation?.ShowCreationContent();
        }

        /// <summary>
        /// Vuelca la lista en cachÃ© al control TMP_Dropdown.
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

            if (joinButton) joinButton.interactable = cachedRooms.Count > 0;
        }

        /// <summary>
        /// Limpia las opciones visibles en el desplegable y desactiva el botÃ³n de unirse.
        /// </summary>
        private void ClearDropdownUI()
        {
            if (roomsDropdown != null)
                roomsDropdown.ClearOptions();

            if (joinButton != null)
                joinButton.interactable = false;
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