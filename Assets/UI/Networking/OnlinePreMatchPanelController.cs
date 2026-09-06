using System.Collections.Generic;
using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using CapsuleArena.Core.Networking.Runtime;
using CapsuleArena.Core.Networking.Runtime.PreMatch;
using CapsuleArena.Core.Profile;
using CapsuleArena.Core.Profile.Models;
using CapsuleArena.UI;
using Gameplay.Match.Arenas;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Controlador del panel de sala PRE-PARTIDA (Fase C / PanelPreMatch).
    /// Muestra el roster de jugadores conectados (hasta 4 slots con retrato de cÃ¡psula
    /// segÃºn su modelo en CapsuleModelCatalog y sus nombres de usuario), chat bidireccional
    /// en tiempo real, controles de configuraciÃ³n exclusivos del Host (sliders de duraciÃ³n
    /// y de selecciÃ³n/previsualizaciÃ³n de estadio con ArenaCatalog) y el botÃ³n de inicio de partido.
    /// 
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject UIController en Scene_MainMenu o directamente sobre PanelPreMatch.
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - panelRoot: GameObject PanelPreMatch (desactivado por defecto).
    /// - playerPortraitImages / playerNameLabels / emptySlotMarkers: Elementos de los slots de jugador.
    /// - startMatchImage: BotÃ³n visible exclusivamente para el Host para arrancar el encuentro.
    /// - gameDurationSlider / gameStageSlider: Sliders para duraciÃ³n y estadio.
    /// - OnlinePreMatchService: Servicio singleton que gestiona el estado y RPCs de la sala.
    /// - CapsuleModelCatalog: CatÃ¡logo para obtener el sprite miniatura de cada modelo de cÃ¡psula.
    /// </summary>
    public sealed class OnlinePreMatchPanelController : MonoBehaviour
    {
        private const int SlotCount = 4;
        private const int MinDurationMinutes = 2;
        private const int MaxDurationMinutes = 15;
        private const int MaxStageIndex = 2;

        [Header("Panel overlay")]
        [Tooltip("GameObject raÃ­z del panel pre-partida.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Player slots (hasta 4)")]
        [Tooltip("ImÃ¡genes de los retratos de las cÃ¡psulas de cada slot.")]
        [SerializeField] private Image[] playerPortraitImages = new Image[SlotCount];

        [Tooltip("Etiquetas de texto con el nombre de usuario de cada jugador.")]
        [SerializeField] private TMP_Text[] playerNameLabels = new TMP_Text[SlotCount];

        [Tooltip("Objetos indicadores visuales para los huecos vacÃ­os.")]
        [SerializeField] private GameObject[] emptySlotMarkers = new GameObject[SlotCount];

        [Header("Chat")]
        [Tooltip("Registro de mensajes del chat de la sala.")]
        [SerializeField] private TMP_Text chatLogText;
        [Tooltip("Campo de entrada de texto para escribir mensajes.")]
        [SerializeField] private TMP_InputField chatInput;
        [Tooltip("BotÃ³n para enviar el mensaje escrito.")]
        [SerializeField] private Image sendChatImage;
        [Tooltip("NÃºmero mÃ¡ximo de lÃ­neas retenidas en el chat.")]
        [SerializeField] private int maxChatLines = 40;

        [Header("Host / Start")]
        [Tooltip("BotÃ³n interactivo reservado para el Host para iniciar la partida.")]
        [SerializeField] private Image startMatchImage;

        [Tooltip("Mensaje de espera mostrado a los clientes mientras el Host no inicie.")]
        [SerializeField] private TMP_Text waitingHostText;

        [Header("Optional leave")]
        [Tooltip("BotÃ³n opcional para abandonar la sala de espera.")]
        [SerializeField] private Image leaveImage;

        [Header("Feedback")]
        [Tooltip("Texto informativo del estado actual de la sala.")]
        [SerializeField] private TMP_Text statusText;

        [Header("Duration (Host editable)")]
        [Tooltip("Slider de duraciÃ³n del partido (editable solo por el Host).")]
        [SerializeField] private Slider gameDurationSlider;
        [Tooltip("Etiqueta numÃ©rica que indica los minutos seleccionados.")]
        [SerializeField] private TMP_Text durationSliderTextLabel;

        [Header("Stage (Host editable)")]
        [Tooltip("Slider de selecciÃ³n de estadio (editable solo por el Host).")]
        [SerializeField] private Slider gameStageSlider;
        [Tooltip("Imagen que muestra la captura miniatura de la arena seleccionada.")]
        [SerializeField] private RawImage stageImageMiniature;
        [Tooltip("PrevisualizaciÃ³n de castillo chino (fallback).")]
        [SerializeField] private Texture2D chineseCastlePreview;
        [Tooltip("PrevisualizaciÃ³n de barrio japonÃ©s (fallback).")]
        [SerializeField] private Texture2D japaneseHoodPreview;
        [Tooltip("PrevisualizaciÃ³n de estadio placeholder (fallback).")]
        [SerializeField] private Texture2D placeholderStagePreview;

        private readonly StringBuilder _chatBuilder = new StringBuilder(2048);
        private int _chatLineCount;
        private CapsuleModelCatalog _catalog;
        private ArenaCatalog _arenaCatalog;
        private MatchCreationController _matchCreation;
        private bool _suppressSliderEvents;

        /// <summary>
        /// Inicializa catÃ¡logos, resuelve la jerarquÃ­a y enlaza los eventos de clicks y sliders.
        /// </summary>
        private void Awake()
        {
            if (panelRoot == null)
                panelRoot = ResolvePanelPreMatch();

            if (panelRoot == null)
            {
                Debug.LogError(
                    "[OnlinePreMatchPanelController] panelRoot no asignado. Arrastra PanelPreMatch.");
            }

            _catalog = CapsuleModelCatalog.LoadDefault();
            _arenaCatalog = ArenaCatalog.Load();
            _matchCreation = FindFirstObjectByType<MatchCreationController>(FindObjectsInactive.Include);
            TryAutoWireFromHierarchy();

            WireImageClick(sendChatImage, OnSendChatClicked);
            WireImageClick(startMatchImage, OnStartMatchClicked);
            WireImageClick(leaveImage, OnLeaveClicked);
            WireSliders();

            if (chatInput != null)
                chatInput.onSubmit.AddListener(_ => OnSendChatClicked());

            if (panelRoot != null)
                panelRoot.SetActive(false);

            SetStatus("");
        }

        /// <summary>
        /// Suscribe eventos de OnlinePreMatchService y OnlineLobbyService2.
        /// </summary>
        private void OnEnable()
        {
            var svc = OnlinePreMatchService.EnsureInstance();
            svc.OnPreMatchStarted += HandlePreMatchStarted;
            svc.OnRosterChanged += HandleRosterChanged;
            svc.OnChatMessage += HandleChatMessage;
            svc.OnMatchStarting += HandleMatchStarting;
            svc.OnSettingsChanged += HandleSettingsChanged;

            var lobby = OnlineLobbyService2.Instance;
            if (lobby != null)
                lobby.OnStateChanged += HandleLobbyStateChanged;

            if (svc.IsActive || (lobby != null && lobby.State == OnlineLobbyState2.PreMatch))
                Open();
        }

        /// <summary>
        /// Desuscribe eventos para prevenir referencias huÃ©rfanas al desactivarse.
        /// </summary>
        private void OnDisable()
        {
            if (OnlinePreMatchService.Instance != null)
            {
                var svc = OnlinePreMatchService.Instance;
                svc.OnPreMatchStarted -= HandlePreMatchStarted;
                svc.OnRosterChanged -= HandleRosterChanged;
                svc.OnChatMessage -= HandleChatMessage;
                svc.OnMatchStarting -= HandleMatchStarting;
                svc.OnSettingsChanged -= HandleSettingsChanged;
            }

            if (OnlineLobbyService2.Instance != null)
                OnlineLobbyService2.Instance.OnStateChanged -= HandleLobbyStateChanged;
        }

        /// <summary>
        /// Abre el panel pre-partida y actualiza los componentes con datos del servicio.
        /// </summary>
        public void Open()
        {
            if (panelRoot == null)
                panelRoot = ResolvePanelPreMatch();

            if (panelRoot == null)
            {
                Debug.LogError("[OnlinePreMatchPanelController] No se puede abrir: panelRoot null.");
                return;
            }

            if (panelRoot.activeSelf)
            {
                RefreshHostControls();
                PaintRoster(OnlinePreMatchService.EnsureInstance().Roster);
                PaintSettingsFromService();
                return;
            }

            void ApplyOpen()
            {
                _matchCreation?.HideCreationContent();

                var onlineRoom = FindFirstObjectByType<OnlineRoomPanelController>(FindObjectsInactive.Include);
                if (onlineRoom != null && onlineRoom.gameObject.activeSelf)
                    onlineRoom.gameObject.SetActive(false);

                ClearChatUi();
                RefreshHostControls();
                PaintRoster(OnlinePreMatchService.EnsureInstance().Roster);
                PaintSettingsFromService();
                panelRoot.SetActive(true);

                bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
                SetStatus(isHost
                    ? "Sala de espera. Chatea o pulsa Iniciar partida."
                    : "Sala de espera. Chatea o espera al host.");

                Debug.Log("[OnlinePreMatchPanelController] Open PanelPreMatch");
            }

            var fade = PanelTransitionController.EnsureInstance();
            if (fade != null && !fade.IsBusy)
                fade.Transition(ApplyOpen);
            else
                ApplyOpen();
        }

        /// <summary>
        /// Cierra y desactiva el panel pre-partida.
        /// </summary>
        public void Close()
        {
            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        /// <summary>Comprueba si el panel pre-partida estÃ¡ actualmente visible.</summary>
        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        private void HandlePreMatchStarted()
        {
            Open();
        }

        private void HandleLobbyStateChanged(OnlineLobbyState2 state)
        {
            if (state == OnlineLobbyState2.PreMatch)
                Open();
        }

        private void HandleRosterChanged(IReadOnlyList<PreMatchPlayerSlot> roster)
        {
            PaintRoster(roster);
            RefreshHostControls();
        }

        private void HandleSettingsChanged()
        {
            PaintSettingsFromService();
        }

        private void HandleChatMessage(string displayName, string message)
        {
            AppendChatLine($"{displayName}: {message}");
        }

        private void HandleMatchStarting()
        {
            SetStatus("Cargando partida...");
        }

        /// <summary>
        /// Callback del botÃ³n de enviar chat: extrae el texto y lo remite al servicio.
        /// </summary>
        private void OnSendChatClicked()
        {
            if (chatInput == null) return;

            string msg = chatInput.text;
            chatInput.text = "";
            chatInput.ActivateInputField();

            OnlinePreMatchService.EnsureInstance().SendChat(msg);
        }

        /// <summary>
        /// Callback del botÃ³n de iniciar partida: invocado exclusivamente por el Host.
        /// </summary>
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

        /// <summary>
        /// Callback del botÃ³n de abandono de la sala de espera.
        /// </summary>
        private void OnLeaveClicked()
        {
            Close();
            if (OnlineLobbyService2.Instance != null)
                OnlineLobbyService2.Instance.RequestLeave();
            else
                OnlinePreMatchService.EnsureInstance().EndPreMatchLocal();
        }

        /// <summary>
        /// Callback del slider de duraciÃ³n: notifica el cambio al servicio de pre-match.
        /// </summary>
        private void OnDurationSliderChanged(float value)
        {
            if (_suppressSliderEvents)
                return;

            int minutes = Mathf.RoundToInt(value);
            RefreshDurationLabel(minutes);

            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer)
                return;

            OnlinePreMatchService.EnsureInstance().SetMatchDurationMinutes(minutes);
        }

        /// <summary>
        /// Callback del slider de selecciÃ³n de estadio: notifica la arena elegida al servicio.
        /// </summary>
        private void OnStageSliderChanged(float value)
        {
            if (_suppressSliderEvents)
                return;

            int stage = Mathf.RoundToInt(value);
            ApplyStagePreview(stage);

            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsServer)
                return;

            OnlinePreMatchService.EnsureInstance().SetStageIndex(stage);
        }

        /// <summary>
        /// Dibuja los retratos y nombres de los jugadores conectados en los 4 slots.
        /// </summary>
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
                    c.r = c.g = c.b = 1f;
                    img.color = c;
                }

                if (emptySlotMarkers != null && i < emptySlotMarkers.Length && emptySlotMarkers[i] != null)
                    emptySlotMarkers[i].SetActive(!occupied);
            }
        }

        /// <summary>
        /// Sincroniza los sliders visuales con la configuraciÃ³n almacenada en el servicio.
        /// </summary>
        private void PaintSettingsFromService()
        {
            var svc = OnlinePreMatchService.Instance;
            int duration = svc != null ? svc.MatchDurationMinutes : MinDurationMinutes;
            int stage = svc != null ? svc.StageIndex : 0;

            _suppressSliderEvents = true;
            try
            {
                if (gameDurationSlider != null)
                    gameDurationSlider.SetValueWithoutNotify(duration);
                if (gameStageSlider != null)
                    gameStageSlider.SetValueWithoutNotify(stage);
            }
            finally
            {
                _suppressSliderEvents = false;
            }

            RefreshDurationLabel(duration);
            ApplyStagePreview(stage);
            RefreshHostControls();
        }

        private void RefreshDurationLabel(int minutes)
        {
            if (durationSliderTextLabel != null)
                durationSliderTextLabel.text = $"{minutes} min";
        }

        /// <summary>
        /// Proyecta la miniatura del estadio segÃºn ArenaCatalog o miniaturas de respaldo.
        /// </summary>
        private void ApplyStagePreview(int stageIndex)
        {
            if (stageImageMiniature == null)
                return;

            if (_arenaCatalog == null)
                _arenaCatalog = ArenaCatalog.Load();

            Texture2D tex = _arenaCatalog != null
                ? _arenaCatalog.GetPreviewByIndex(stageIndex)
                : null;

            if (tex == null)
            {
                tex = stageIndex switch
                {
                    0 => chineseCastlePreview,
                    1 => japaneseHoodPreview,
                    _ => placeholderStagePreview
                };
            }

            if (tex == null)
                tex = placeholderStagePreview;

            stageImageMiniature.texture = tex;
            stageImageMiniature.color = Color.white;
            stageImageMiniature.enabled = tex != null;
        }

        /// <summary>
        /// Modifica la interactividad de los controles segÃºn si el usuario actual es Host o Cliente.
        /// </summary>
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

            if (gameDurationSlider != null)
                gameDurationSlider.interactable = isHost;

            if (gameStageSlider != null)
                gameStageSlider.interactable = isHost;
        }

        /// <summary>
        /// Agrega una lÃ­nea al cuadro de texto de chat respetando el lÃ­mite mÃ¡ximo.
        /// </summary>
        private void AppendChatLine(string line)
        {
            if (chatLogText == null) return;

            if (_chatLineCount >= maxChatLines)
            {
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

        /// <summary>
        /// Limpia el contenido visual y buffers de texto del chat.
        /// </summary>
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
        /// Configura los rangos y listeners para los sliders de duraciÃ³n y estadio.
        /// </summary>
        private void WireSliders()
        {
            if (gameDurationSlider != null)
            {
                gameDurationSlider.minValue = MinDurationMinutes;
                gameDurationSlider.maxValue = MaxDurationMinutes;
                gameDurationSlider.wholeNumbers = true;
                gameDurationSlider.onValueChanged.RemoveListener(OnDurationSliderChanged);
                gameDurationSlider.onValueChanged.AddListener(OnDurationSliderChanged);
                gameDurationSlider.SetValueWithoutNotify(MinDurationMinutes);
            }

            if (gameStageSlider != null)
            {
                gameStageSlider.minValue = 0;
                gameStageSlider.maxValue = MaxStageIndex;
                gameStageSlider.wholeNumbers = true;
                gameStageSlider.onValueChanged.RemoveListener(OnStageSliderChanged);
                gameStageSlider.onValueChanged.AddListener(OnStageSliderChanged);
                gameStageSlider.SetValueWithoutNotify(0);
            }

            RefreshDurationLabel(MinDurationMinutes);
            ApplyStagePreview(0);
        }

        private static GameObject ResolvePanelPreMatch()
        {
            const string panelName = "PanelPreMatch";
            var transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < transforms.Length; i++)
            {
                var t = transforms[i];
                if (t == null || t.name != panelName)
                    continue;
                if (!t.gameObject.scene.IsValid())
                    continue;
                return t.gameObject;
            }

            return null;
        }

        private void TryAutoWireFromHierarchy()
        {
            if (panelRoot == null)
                panelRoot = ResolvePanelPreMatch();

            if (panelRoot == null)
                return;

            var root = panelRoot.transform;

            if (gameDurationSlider == null)
            {
                var t = FindDeepChild(root, "GameDurationSlider");
                if (t != null)
                    gameDurationSlider = t.GetComponent<Slider>();
            }

            if (durationSliderTextLabel == null)
            {
                var t = FindDeepChild(root, "DurationSliderTextLabel");
                if (t != null)
                    durationSliderTextLabel = t.GetComponent<TMP_Text>();
            }

            if (gameStageSlider == null)
            {
                var t = FindDeepChild(root, "GameStageSlider");
                if (t != null)
                    gameStageSlider = t.GetComponent<Slider>();
            }

            if (stageImageMiniature == null)
            {
                var t = FindDeepChild(root, "StageImageMiniature");
                if (t != null)
                    stageImageMiniature = t.GetComponent<RawImage>();
            }
        }

        private static Transform FindDeepChild(Transform parent, string exactName)
        {
            if (parent == null || string.IsNullOrEmpty(exactName))
                return null;

            if (parent.name == exactName)
                return parent;

            for (int i = 0; i < parent.childCount; i++)
            {
                var found = FindDeepChild(parent.GetChild(i), exactName);
                if (found != null)
                    return found;
            }

            return null;
        }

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