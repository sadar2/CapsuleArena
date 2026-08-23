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
    public sealed class OnlineRoomPanelController : MonoBehaviour
    {
        [Header("Root")]
        [SerializeField] private GameObject panelOnlineRoom;

        [Header("Mode Buttons")]
        [SerializeField] private Button hostTabButton;
        [SerializeField] private Button joinTabButton;

        [Header("Subpanels")]
        [SerializeField] private GameObject panelHostingCreation;
        [SerializeField] private GameObject panelJoiningMatch;

        [Header("Hosting UI")]
        [SerializeField] private TMP_InputField matchNameInput;
        [SerializeField] private TMP_InputField matchPasswordInput;
        [SerializeField] private Button createButton;
        [SerializeField] private Button cancelCreateButton;

        [Header("Joining UI")]
        [SerializeField] private Button refreshButton;
        [SerializeField] private TMP_Dropdown roomsDropdown;
        [SerializeField] private Button joinButton;
        [SerializeField] private TMP_InputField joinPasswordInput;

        [Header("General")]
        [SerializeField] private Button cancelButton;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text errorText;

        [Header("Validation")]
        [SerializeField] private int minNameLen = 3;
        [SerializeField] private int maxNameLen = 24;

        [Header("Behaviour")]
        [Tooltip("Si está ON, al abrir el panel se abre la pestaña Join. (NO refresca automáticamente).")]
        [SerializeField] private bool autoOpenJoin = false;

        [Header("Creation flow")]
        [SerializeField] private MatchCreationController matchCreation;

        private OnlineQueueMode currentMode = OnlineQueueMode.OneVsOne;

        // Cache de rooms para mapear dropdown index -> RoomDescriptor
        private readonly List<RoomDescriptor> cachedRooms = new();

        // Evita mostrar “No rooms available” antes del primer refresh real
        private bool hasRefreshedOnce = false;

        // Solo letras, números y espacios.
        private static readonly Regex NameRegex = new Regex(@"^[A-Za-z0-9 ]+$", RegexOptions.Compiled);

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

            // ✅ NO borrar cachedRooms aquí; solo limpiar UI
            ClearDropdownUI();
        }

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

        // --- API externa ---
        public void Open(OnlineQueueMode mode)
        {
            Open(mode, useTransition: true);
        }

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

        // --- Tabs ---
        private void OpenHostTab()
        {
            panelHostingCreation?.SetActive(true);
            panelJoiningMatch?.SetActive(false);

            // ✅ No tocar cache al ir a Host
            ClearDropdownUI();
            hasRefreshedOnce = false;

            SetError("");
            SetStatus("Host: configure match and create room.");
        }

        private void OpenJoinTab()
        {
            panelHostingCreation?.SetActive(false);
            panelJoiningMatch?.SetActive(true);

            SetError("");

            // ✅ No borrar cache aquí. Solo limpiar UI y pintar lo que ya haya.
            ClearDropdownUI();

            if (cachedRooms.Count > 0)
            {
                // Ya hay rooms cacheadas de un Refresh anterior
                PaintDropdownFromCache();
                SetStatus("Select a room to join.");
            }
            else
            {
                // Aún no se ha hecho refresh o no hay rooms
                SetStatus(hasRefreshedOnce ? "No rooms available." : "Join: press Refresh to load rooms.");
            }
        }

        // --- Hosting ---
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

        private void OnCancelCreateClicked()
        {
            if (matchNameInput) matchNameInput.text = "";
            if (matchPasswordInput) matchPasswordInput.text = "";
            SetError("");
            SetStatus("Host: configure match and create room.");
        }

        // --- Joining ---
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

            // 🟢 Leer password del input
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

        // --- Service events ---
        private void HandleRoomsChanged(IReadOnlyList<RoomDescriptor> rooms)
        {
            // ✅ Cachear SIEMPRE
            cachedRooms.Clear();
            if (rooms != null) cachedRooms.AddRange(rooms);

            // ✅ Si no estás en Join tab, no pintes aún
            if (panelJoiningMatch == null || !panelJoiningMatch.activeInHierarchy)
                return;

            // Pintar según resultado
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

        private void HandleStateChanged(OnlineLobbyState2 st)
        {
            if (st == OnlineLobbyState2.InLobby)
                SetStatus("Sala lista. Esperando jugadores...");
            else if (st == OnlineLobbyState2.Hosting)
                SetStatus("Creando sala en el servidor...");
            else if (st == OnlineLobbyState2.Joining)
                SetStatus("Uniendo a la sala...");
        }

        private void HandleError(string msg)
        {
            SetError(msg);
        }

        // --- Close / Back ---
        private void ClosePanel()
        {
            ForceClosedState();
        }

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

        // --- UI helpers ---
        private void PaintDropdownFromCache()
        {
            if (roomsDropdown == null) return;

            roomsDropdown.ClearOptions();

            var options = new List<string>(cachedRooms.Count);
            foreach (var r in cachedRooms)
                options.Add(r.ToString());

            roomsDropdown.AddOptions(options);

            // Selección inicial coherente
            roomsDropdown.value = 0;
            roomsDropdown.RefreshShownValue();

            if (joinButton) joinButton.interactable = cachedRooms.Count > 0;
        }

        private void ClearDropdownUI()
        {
            if (roomsDropdown != null)
                roomsDropdown.ClearOptions();

            if (joinButton != null)
                joinButton.interactable = false;
        }

        private void SetStatus(string msg)
        {
            if (statusText) statusText.text = msg ?? "";
        }

        private void SetError(string msg)
        {
            if (errorText) errorText.text = msg ?? "";
        }

        // --- Validation helpers ---
        private string NormalizeName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string trimmed = raw.Trim();
            while (trimmed.Contains("  "))
                trimmed = trimmed.Replace("  ", " ");
            return trimmed;
        }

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