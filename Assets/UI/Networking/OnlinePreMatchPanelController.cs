using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using CapsuleArena.Core.Networking.Runtime.PreMatch;
using CapsuleArena.Core.Profile;
using CapsuleArena.Core.Profile.Models;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// Panel UI de sala PRE-PARTIDA (Fase C).
    ///
    /// DÓNDE PONERLO:
    /// - Script en UIController (objeto ACTIVO), igual que ClosetPanelController.
    /// - panelRoot = PanelPreMatch (desactivado por defecto).
    ///
    /// REFERENCIAS (Images / textos):
    /// - playerPortraitImages[4] : imagen fija de cápsula por hueco (luego modelId)
    /// - playerNameLabels[4]     : displayName encima de cada cápsula
    /// - emptySlotLabels[4]      : opcional "Esperando..." si el hueco está vacío
    /// - chatLogText             : TMP_Text (o usar chatLogTMP + Scroll)
    /// - chatInput               : TMP_InputField
    /// - sendChatImage           : Image clicable para enviar
    /// - startMatchImage         : Image SOLO HOST ("Iniciar partida")
    /// - waitingHostText         : texto para clientes ("Esperando al host...")
    /// - close/leaveImage        : opcional
    ///
    /// FLUJO:
    /// OnlinePreMatchService.OnPreMatchStarted → Open()
    /// RosterChanged → pinta nombres/slots
    /// ChatMessage → añade línea al log
    /// Host pulsa Start → RequestStartMatch()
    /// </summary>
    public sealed class OnlinePreMatchPanelController : MonoBehaviour
    {
        private const int SlotCount = 4;

        [Header("Panel overlay")]
        [SerializeField] private GameObject panelRoot;

        [Header("Player slots (hasta 4)")]
        [Tooltip("Images fijas de cápsula. Más adelante se cambiarán según modelId.")]
        [SerializeField] private Image[] playerPortraitImages = new Image[SlotCount];

        [Tooltip("Nombre encima de cada cápsula (displayName).")]
        [SerializeField] private TMP_Text[] playerNameLabels = new TMP_Text[SlotCount];

        [Tooltip("Opcional: objetos que se muestran si el hueco está vacío.")]
        [SerializeField] private GameObject[] emptySlotMarkers = new GameObject[SlotCount];

        [Header("Chat")]
        [SerializeField] private TMP_Text chatLogText;
        [SerializeField] private TMP_InputField chatInput;
        [SerializeField] private Image sendChatImage;
        [SerializeField] private int maxChatLines = 40;

        [Header("Host / Start")]
        [Tooltip("Image visible solo para el host: lanza SceneOnlineMatch.")]
        [SerializeField] private Image startMatchImage;

        [Tooltip("Texto para clientes mientras esperan al host.")]
        [SerializeField] private TMP_Text waitingHostText;

        [Header("Optional leave")]
        [SerializeField] private Image leaveImage;

        [Header("Feedback")]
        [SerializeField] private TMP_Text statusText;

        private readonly StringBuilder _chatBuilder = new StringBuilder(2048);
        private int _chatLineCount;
        private CapsuleModelCatalog _catalog;

        private void Awake()
        {
            if (panelRoot == null)
            {
                Debug.LogError(
                    "[OnlinePreMatchPanelController] panelRoot no asignado. Arrastra PanelPreMatch.");
            }

            _catalog = CapsuleModelCatalog.LoadDefault();

            WireImageClick(sendChatImage, OnSendChatClicked);
            WireImageClick(startMatchImage, OnStartMatchClicked);
            WireImageClick(leaveImage, OnLeaveClicked);

            if (chatInput != null)
                chatInput.onSubmit.AddListener(_ => OnSendChatClicked());

            if (panelRoot != null)
                panelRoot.SetActive(false);

            SetStatus("");
        }

        private void OnEnable()
        {
            var svc = OnlinePreMatchService.EnsureInstance();
            svc.OnPreMatchStarted += HandlePreMatchStarted;
            svc.OnRosterChanged += HandleRosterChanged;
            svc.OnChatMessage += HandleChatMessage;
            svc.OnMatchStarting += HandleMatchStarting;

            // Si el servicio ya estaba activo (race), abre ya
            if (svc.IsActive)
                Open();
        }

        private void OnDisable()
        {
            if (OnlinePreMatchService.Instance == null) return;

            var svc = OnlinePreMatchService.Instance;
            svc.OnPreMatchStarted -= HandlePreMatchStarted;
            svc.OnRosterChanged -= HandleRosterChanged;
            svc.OnChatMessage -= HandleChatMessage;
            svc.OnMatchStarting -= HandleMatchStarting;
        }

        // =====================================================================
        // Open / Close
        // =====================================================================

        public void Open()
        {
            if (panelRoot == null)
            {
                Debug.LogError("[OnlinePreMatchPanelController] No se puede abrir: panelRoot null.");
                return;
            }

            ClearChatUi();
            RefreshHostControls();
            PaintRoster(OnlinePreMatchService.EnsureInstance().Roster);

            panelRoot.SetActive(true);

            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
            SetStatus(isHost
                ? "Sala de espera. Chatea o pulsa Iniciar partida."
                : "Sala de espera. Chatea o espera al host.");

            Debug.Log("[OnlinePreMatchPanelController] Open PanelPreMatch");
        }

        public void Close()
        {
            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        // =====================================================================
        // Events from service
        // =====================================================================

        private void HandlePreMatchStarted()
        {
            Open();
        }

        private void HandleRosterChanged(IReadOnlyList<PreMatchPlayerSlot> roster)
        {
            PaintRoster(roster);
            RefreshHostControls();
        }

        private void HandleChatMessage(string displayName, string message)
        {
            AppendChatLine($"{displayName}: {message}");
        }

        private void HandleMatchStarting()
        {
            SetStatus("Cargando partida...");
            // El panel se irá con el cambio de escena (Single).
        }

        // =====================================================================
        // UI handlers
        // =====================================================================

        private void OnSendChatClicked()
        {
            if (chatInput == null) return;

            string msg = chatInput.text;
            chatInput.text = "";
            chatInput.ActivateInputField();

            OnlinePreMatchService.EnsureInstance().SendChat(msg);
        }

        private void OnStartMatchClicked()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer)
            {
                SetStatus("Solo el host puede iniciar la partida.");
                return;
            }

            SetStatus("Iniciando partida...");
            OnlinePreMatchService.EnsureInstance().RequestStartMatch();
        }

        private void OnLeaveClicked()
        {
            Close();
            // Fase 7.5: host DeleteRoom / guest notifica abandono → menú
            if (CapsuleArena.Core.Networking.Runtime.OnlineLobbyService2.Instance != null)
                CapsuleArena.Core.Networking.Runtime.OnlineLobbyService2.Instance.RequestLeave();
            else
                OnlinePreMatchService.EnsureInstance().EndPreMatchLocal();
        }

        // =====================================================================
        // Paint
        // =====================================================================

        private void PaintRoster(IReadOnlyList<PreMatchPlayerSlot> roster)
        {
            if (_catalog == null)
                _catalog = CapsuleModelCatalog.LoadDefault();

            for (int i = 0; i < SlotCount; i++)
            {
                bool occupied = roster != null &&
                                i < roster.Count &&
                                roster[i] != null &&
                                roster[i].occupied;

                string name = occupied ? roster[i].displayName : "";
                string modelId = occupied
                    ? (string.IsNullOrWhiteSpace(roster[i].modelId)
                        ? UserProfile.DefaultModelId
                        : roster[i].modelId)
                    : UserProfile.DefaultModelId;

                if (playerNameLabels != null && i < playerNameLabels.Length && playerNameLabels[i] != null)
                    playerNameLabels[i].text = occupied ? name : "";

                if (playerPortraitImages != null && i < playerPortraitImages.Length && playerPortraitImages[i] != null)
                {
                    var img = playerPortraitImages[i];
                    if (_catalog != null && _catalog.TryGetPreviewSprite(modelId, out var sprite) && sprite != null)
                        img.sprite = sprite;

                    var c = img.color;
                    c.a = occupied ? 1f : 0.35f;
                    // Mantén color blanco para no teñir el sprite de captura
                    c.r = c.g = c.b = 1f;
                    img.color = c;
                }

                if (emptySlotMarkers != null && i < emptySlotMarkers.Length && emptySlotMarkers[i] != null)
                    emptySlotMarkers[i].SetActive(!occupied);
            }
        }

        private void RefreshHostControls()
        {
            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;

            if (startMatchImage != null)
                startMatchImage.gameObject.SetActive(isHost);

            if (waitingHostText != null)
            {
                waitingHostText.gameObject.SetActive(!isHost);
                if (!isHost)
                    waitingHostText.text = "Esperando a que el host inicie la partida...";
            }
        }

        private void AppendChatLine(string line)
        {
            if (chatLogText == null) return;

            if (_chatLineCount >= maxChatLines)
            {
                // Recorta por arriba de forma simple
                string current = _chatBuilder.ToString();
                int idx = current.IndexOf('\n');
                if (idx >= 0 && idx + 1 < current.Length)
                {
                    _chatBuilder.Length = 0;
                    _chatBuilder.Append(current.Substring(idx + 1));
                    _chatLineCount = Mathf.Max(0, _chatLineCount - 1);
                }
            }

            if (_chatBuilder.Length > 0)
                _chatBuilder.Append('\n');
            _chatBuilder.Append(line);
            _chatLineCount++;

            chatLogText.text = _chatBuilder.ToString();
        }

        private void ClearChatUi()
        {
            _chatBuilder.Length = 0;
            _chatLineCount = 0;
            if (chatLogText != null)
                chatLogText.text = "";
            if (chatInput != null)
                chatInput.text = "";
        }

        private void SetStatus(string msg)
        {
            if (statusText != null)
                statusText.text = msg ?? "";
        }

        /// <summary>
        /// Misma técnica que Closet: Image clicable sin convertirla a Button a mano.
        /// </summary>
        private static void WireImageClick(Image image, UnityAction onClick)
        {
            if (image == null || onClick == null) return;

            if (!image.raycastTarget)
            {
                image.raycastTarget = true;
                Debug.Log($"[OnlinePreMatchPanelController] Raycast Target ON en '{image.name}'.");
            }

            var button = image.GetComponent<Button>();
            if (button == null)
            {
                button = image.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = image;
            }

            button.onClick.AddListener(onClick);
        }
    }
}
