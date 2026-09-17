using System.Collections;
using System.Collections.Generic;
using System.Text;
using CapsuleArena.Core.Networking.Runtime;
using CapsuleArena.Core.Networking.Runtime.PreMatch;
using CapsuleArena.UI.HUD;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Controlador central de la pantalla de informe de final de partido (PanelReportEndGame).
    /// Se preserva entre escenas (DontDestroyOnLoad) para presentarse al concluir el encuentro
    /// (tras la cinemÃ¡tica de Game Over y la fanfarria de fin de juego).
    /// Muestra el resultado global (fondo y coronas/churros segÃºn victoria o empate), marcador
    /// de goles por equipo y desglose por jugador (consultando el Roster de OnlinePreMatchService),
    /// y gestiona el chat post-partida sincronizado en red y el retorno ordenado al menÃº principal.
    /// 
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject "PanelReportEndGame" en Scene_MainMenu o al GameObject auxiliar
    /// "OnlineMatchReportEndPanel" generado dinÃ¡micamente con DontDestroyOnLoad.
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - panelRoot: GameObject raÃ­z del panel de reporte de partido.
    /// - backgroundImage / teamAImage / teamBImage: Componentes grÃ¡ficos para fondo e insignias.
    /// - MatchReportUiAssets: ScriptableObject con las texturas y coronas.
    /// - OnlinePreMatchService: Proveedor del roster de jugadores y sus nombres.
    /// - NetworkMatchBootstrapOnline: Canal de transporte RPC para el chat post-partida.
    /// - MatchHudController: Ocultado y liberado al abrir el reporte.
    /// </summary>
    public sealed class OnlineMatchReportEndPanelController : MonoBehaviour
    {
        /// <summary>Instancia singleton activa del controlador de informe de final de partida.</summary>
        public static OnlineMatchReportEndPanelController Instance { get; private set; }

        [Header("Root")]
        [Tooltip("GameObject raÃ­z del panel de reporte.")]
        [SerializeField] private GameObject panelRoot;

        [Header("Fondo / resultado equipo")]
        [Tooltip("Imagen de fondo donde se proyecta el fondo temÃ¡tico de victoria o empate.")]
        [SerializeField] private Image backgroundImage;
        [Tooltip("GrÃ¡fico donde se proyecta la insignia del Equipo A (corona, perdedor o churro).")]
        [SerializeField] private Graphic teamAImage;
        [Tooltip("GrÃ¡fico donde se proyecta la insignia del Equipo B.")]
        [SerializeField] private Graphic teamBImage;

        [Header("Goles de equipo")]
        [Tooltip("Marcador de goles del Equipo A.")]
        [SerializeField] private TMP_Text teamAGoalsText;
        [Tooltip("Marcador de goles del Equipo B.")]
        [SerializeField] private TMP_Text teamBGoalsText;

        [Header("TEAM A jugadores")]
        [SerializeField] private TMP_Text teamAPlayer0NameText;
        [SerializeField] private TMP_Text teamAPlayer0GoalsText;
        [SerializeField] private TMP_Text teamAPlayer1NameText;
        [SerializeField] private TMP_Text teamAPlayer1GoalsText;

        [Header("TEAM B jugadores")]
        [SerializeField] private TMP_Text teamBPlayer0NameText;
        [SerializeField] private TMP_Text teamBPlayer0GoalsText;
        [SerializeField] private TMP_Text teamBPlayer1NameText;
        [SerializeField] private TMP_Text teamBPlayer1GoalsText;

        [Header("Volver")]
        [Tooltip("BotÃ³n o grÃ¡fico interactivo para regresar al menÃº principal.")]
        [SerializeField] private Graphic returnButton;

        [Header("Chat opcional")]
        [Tooltip("Registro de mensajes del chat post-partida.")]
        [SerializeField] private TMP_Text chatLogText;
        [Tooltip("Campo para escribir mensajes de chat tras el partido.")]
        [SerializeField] private TMP_InputField chatInput;
        [Tooltip("BotÃ³n para enviar el mensaje de chat.")]
        [SerializeField] private Graphic sendChatImage;
        [Tooltip("LÃ­mite de lÃ­neas retenidas en el chat.")]
        [SerializeField] private int maxChatLines = 40;

        private readonly StringBuilder _chatBuilder = new StringBuilder(2048);
        private int _chatLineCount;
        private bool _wired;
        private bool _open;
        private float _openedAt = -1f;
        private MatchReportUiAssets _assets;
        private static GameObject _preservedPanel;
        private Coroutine _showRoutine;
        private const float GameOverStingSeconds = 5f;

        private const string HelperObjectName = "OnlineMatchReportEndPanel";
        private const string PanelObjectName = "PanelReportEndGame";

        /// <summary>GameObject raÃ­z del panel de reporte.</summary>
        public GameObject PanelRoot => panelRoot;
        /// <summary>Indica si el panel de reporte estÃ¡ actualmente abierto y visible.</summary>
        public bool IsOpen => _open && panelRoot != null && panelRoot.activeInHierarchy;

        /// <summary>
        /// Garantiza la existencia de la instancia del controlador de reporte.
        /// </summary>
        public static OnlineMatchReportEndPanelController EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var existing = FindFirstObjectByType<OnlineMatchReportEndPanelController>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = new GameObject(HelperObjectName);
            DontDestroyOnLoad(go);
            return go.AddComponent<OnlineMatchReportEndPanelController>();
        }

        /// <summary>
        /// Comprueba si el GameObject PanelReportEndGame se encuentra disponible en la escena.
        /// </summary>
        public static bool IsPanelAvailableInScene()
        {
            return ResolvePanelReportEndGame() != null;
        }

        /// <summary>
        /// Destruye el panel preservado DDOL y helpers temporales al volver a MainMenu.
        /// </summary>
        public static void ReleasePreservedPanel()
        {
            MatchHudController.ReleasePreserved();

            if (_preservedPanel != null)
            {
                Destroy(_preservedPanel);
                _preservedPanel = null;
            }

            var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                var canvas = canvases[i];
                if (canvas == null || canvas.gameObject.name != PanelObjectName)
                    continue;
                if (canvas.transform.parent == null)
                    Destroy(canvas.gameObject);
            }

            if (Instance != null && IsEphemeralHelper(Instance))
            {
                var helper = Instance;
                Instance = null;
                Destroy(helper.gameObject);
            }
        }

        /// <summary>
        /// Preserva el PanelReportEndGame con DontDestroyOnLoad antes de cambiar de escena hacia el partido.
        /// </summary>
        public static void PreservePanelAcrossMatch()
        {
            MatchHudController.PreserveAcrossMatch();

            var panel = ResolvePanelReportEndGame();
            if (panel == null)
            {
                Debug.LogWarning(
                    "[OnlineMatchReportEndPanel] PanelReportEndGame no encontrado al preservar " +
                    "(incluye inactivos). El reporte no se podrÃ¡ mostrar al final.");
                return;
            }

            _preservedPanel = panel;
            panel.transform.SetParent(null, true);
            EnsureCanvasOnPanel(panel);
            panel.SetActive(false);
            DontDestroyOnLoad(panel);
            Debug.Log("[OnlineMatchReportEndPanel] PanelReportEndGame preservado (DontDestroyOnLoad).");

            var ctrl = EnsureHelperInstance();
            ctrl.BindPanelRoot(panel);
        }

        private static GameObject ResolvePanelReportEndGame()
        {
            if (_preservedPanel != null)
                return _preservedPanel;

            var controllers = FindObjectsByType<OnlineMatchReportEndPanelController>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < controllers.Length; i++)
            {
                var c = controllers[i];
                if (c != null && c.panelRoot != null)
                    return c.panelRoot;
            }

            var transforms = FindObjectsByType<Transform>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < transforms.Length; i++)
            {
                var t = transforms[i];
                if (t == null || t.name != PanelObjectName)
                    continue;
                if (!t.gameObject.scene.IsValid())
                    continue;
                return t.gameObject;
            }

            return null;
        }

        private static OnlineMatchReportEndPanelController EnsureHelperInstance()
        {
            if (Instance != null && IsEphemeralHelper(Instance))
                return Instance;

            if (Instance != null && !IsEphemeralHelper(Instance))
                Instance = null;

            var go = new GameObject(HelperObjectName);
            DontDestroyOnLoad(go);
            var ctrl = go.AddComponent<OnlineMatchReportEndPanelController>();
            return ctrl;
        }

        private static bool IsEphemeralHelper(OnlineMatchReportEndPanelController c)
        {
            return c != null && c.gameObject != null && c.gameObject.name == HelperObjectName;
        }

        private static void EnsureCanvasOnPanel(GameObject panel)
        {
            var canvas = panel.GetComponent<Canvas>();
            if (canvas == null)
                canvas = panel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 5200;

            if (panel.GetComponent<CanvasScaler>() == null)
            {
                var scaler = panel.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
            }

            if (panel.GetComponent<GraphicRaycaster>() == null)
                panel.AddComponent<GraphicRaycaster>();

            var rt = panel.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
        }

        /// <summary>
        /// Asocia el GameObject contenedor y re-conecta la jerarquÃ­a de UI.
        /// </summary>
        public void BindPanelRoot(GameObject root)
        {
            panelRoot = root;
            _wired = false;
            WireFromHierarchy();
            WireClicks();
            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                if (!IsEphemeralHelper(this) && IsEphemeralHelper(Instance))
                {
                    var old = Instance;
                    Instance = this;
                    Destroy(old.gameObject);
                }
                else if (IsEphemeralHelper(this))
                {
                    Destroy(gameObject);
                    return;
                }
                else
                {
                    Destroy(this);
                    return;
                }
            }
            else
            {
                Instance = this;
            }

            if (IsEphemeralHelper(this))
                DontDestroyOnLoad(gameObject);

            if (panelRoot == null && _preservedPanel != null)
                panelRoot = _preservedPanel;

            if (panelRoot == null)
                panelRoot = ResolvePanelReportEndGame();

            WireFromHierarchy();
            WireClicks();
            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        private void OnEnable()
        {
            NetworkMatchBootstrapOnline.OnPostMatchChat += HandlePostMatchChat;
        }

        private void OnDisable()
        {
            NetworkMatchBootstrapOnline.OnPostMatchChat -= HandlePostMatchChat;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Permite cerrar el panel y regresar al menú pulsando Espacio, Enter, toque en pantalla o clic fuera de controles interactivos.
        /// </summary>
        private void Update()
        {
            if (!_open || panelRoot == null || !panelRoot.activeInHierarchy)
                return;

            if (Time.unscaledTime < _openedAt + 0.4f)
                return;

            if (EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject != null &&
                chatInput != null &&
                EventSystem.current.currentSelectedGameObject == chatInput.gameObject)
            {
                return;
            }

            bool key = false;
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                key =
                    keyboard.spaceKey.wasPressedThisFrame ||
                    keyboard.enterKey.wasPressedThisFrame ||
                    keyboard.numpadEnterKey.wasPressedThisFrame;
            }

            bool touchTap = false;
            Vector2 pointerPos = Vector2.zero;
            var ts = Touchscreen.current;
            if (ts != null)
            {
                var primary = ts.primaryTouch;
                if (primary.press.wasPressedThisFrame)
                {
                    touchTap = true;
                    pointerPos = primary.position.ReadValue();
                }
            }

            bool click = false;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            {
                click = true;
                pointerPos = mouse.position.ReadValue();
            }

            if (key)
            {
                CloseAndReturnToMenu();
                return;
            }

            if (click || touchTap)
            {
                if (IsPointerOverChatControls(pointerPos))
                    return;

                CloseAndReturnToMenu();
            }
        }

        /// <summary>
        /// Inicia la secuencia de finalización: cinemática de Game Over seguida del panel de resultados.
        /// </summary>
        public void Show(int teamAScore, int teamBScore, int durationMinutes)
        {
            if (_showRoutine != null)
                StopCoroutine(_showRoutine);
            _showRoutine = StartCoroutine(ShowAfterGameOver(teamAScore, teamBScore, durationMinutes));
        }

        /// <summary>
        /// Corrutina que muestra la cinemática de Game Over y reproduce la fanfarria de fin de juego.
        /// </summary>
        private IEnumerator ShowAfterGameOver(int teamAScore, int teamBScore, int durationMinutes)
        {
            Gameplay.Match.MatchCinematicOverlay.ShowGameOver();
            CapsuleArena.Core.Audio.MusicService.EnsureInstance().StopPlayback();
            CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayEndGame();
            yield return new WaitForSecondsRealtime(GameOverStingSeconds);
            Gameplay.Match.MatchCinematicOverlay.Hide();
            ShowReportPanel(teamAScore, teamBScore, durationMinutes);
            _showRoutine = null;
        }

        /// <summary>
        /// Muestra el panel con el marcador, fondo de victoria/empate e insignias correspondientes.
        /// </summary>
        private void ShowReportPanel(int teamAScore, int teamBScore, int durationMinutes)
        {
            EnsureEventSystem();
            MatchHudController.Hide();
            EnsurePanelBound();

            WireFromHierarchy();
            WireClicks();
            _assets = MatchReportUiAssets.Load();

            OnlineLobbyService2.RestoreMenuCursor();
            ClearChatUi();

            bool draw = teamAScore == teamBScore;
            bool teamAWins = teamAScore > teamBScore;

            if (panelRoot == null)
            {
                Debug.LogError(
                    "[OnlineMatchReportEndPanel] panelRoot null al Show - uso overlay de fallback.");
                string detail = draw
                    ? $"Empate {teamAScore}-{teamBScore} Â· {durationMinutes} min"
                    : teamAWins
                        ? $"Gana Team A {teamAScore}-{teamBScore} Â· {durationMinutes} min"
                        : $"Gana Team B {teamBScore}-{teamAScore} Â· {durationMinutes} min";
                OnlineMatchEndOverlay.Show("Â¡Fin del Juego!", detail);
                CapsuleArena.Core.Audio.MusicService.EnsureInstance().PlayEndMatch();
                _open = false;
                return;
            }

            OnlineMatchEndOverlay.Hide();

            ApplyBackgroundForResult(draw);

            ApplyTeamResultIcon(teamAImage, draw, teamAWins);
            ApplyTeamResultIcon(teamBImage, draw, !teamAWins && !draw);

            if (teamAGoalsText != null)
                teamAGoalsText.text = teamAScore.ToString();
            if (teamBGoalsText != null)
                teamBGoalsText.text = teamBScore.ToString();

            PaintPlayers(teamAScore, teamBScore);

            panelRoot.SetActive(true);

            _open = true;
            _openedAt = Time.unscaledTime;
            CapsuleArena.Core.Audio.MusicService.EnsureInstance().PlayEndMatch();
            Debug.Log(
                $"[OnlineMatchReportEndPanel] Open score={teamAScore}-{teamBScore} duration={durationMinutes}min draw={draw}");
        }

        /// <summary>
        /// Cierra y oculta el panel de informe.
        /// </summary>
        public void Close()
        {
            _open = false;
            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        private void EnsurePanelBound()
        {
            if (panelRoot != null)
                return;

            panelRoot = ResolvePanelReportEndGame();
            if (panelRoot == null)
                return;

            _wired = false;
            BindPanelRoot(panelRoot);
        }

        /// <summary>
        /// Asigna el sprite de fondo temÃ¡tico para victoria o empate.
        /// </summary>
        private void ApplyBackgroundForResult(bool draw)
        {
            if (backgroundImage == null)
                return;

            Sprite sprite = null;
            if (_assets != null)
            {
                sprite = draw ? _assets.evenBackground : _assets.victoryBackground;
                if (draw && sprite == null)
                {
                    Debug.LogWarning(
                        "[OnlineMatchReportEndPanel] evenBackground no asignado en MatchReportUiAssets.");
                }
            }

            if (sprite != null)
            {
                backgroundImage.sprite = sprite;
                backgroundImage.color = Color.white;
                backgroundImage.enabled = true;
            }
            else if (draw)
            {
                backgroundImage.sprite = null;
                backgroundImage.color = new Color(0.35f, 0.35f, 0.4f, 0.92f);
            }
        }

        /// <summary>
        /// Aplica la insignia visual (corona, perdedor o churro) al grÃ¡fico de cada equipo.
        /// </summary>
        private void ApplyTeamResultIcon(Graphic graphic, bool draw, bool winner)
        {
            if (graphic == null || _assets == null)
                return;

            Sprite sprite;
            if (draw)
                sprite = _assets.churroChocolateSprite;
            else if (winner)
                sprite = _assets.coronaSprite;
            else
                sprite = _assets.loserSprite;

            ApplySpriteToGraphic(graphic, sprite);
        }

        private static void ApplySpriteToGraphic(Graphic graphic, Sprite sprite)
        {
            if (graphic == null)
                return;

            if (graphic is Image image)
            {
                image.sprite = sprite;
                image.color = Color.white;
                image.enabled = sprite != null;
                image.preserveAspect = true;
                return;
            }

            if (graphic is RawImage raw)
            {
                raw.texture = sprite != null ? sprite.texture : null;
                if (sprite != null && sprite.texture != null)
                {
                    var tex = sprite.texture;
                    var r = sprite.textureRect;
                    raw.uvRect = new Rect(
                        r.x / tex.width,
                        r.y / tex.height,
                        r.width / tex.width,
                        r.height / tex.height);
                }
                else
                {
                    raw.uvRect = new Rect(0f, 0f, 1f, 1f);
                }

                raw.color = Color.white;
                raw.enabled = raw.texture != null;
            }
        }

        /// <summary>
        /// Dibuja los nombres de los jugadores y sus goles en los paneles de cada equipo.
        /// </summary>
        private void PaintPlayers(int teamAScore, int teamBScore)
        {
            string a0 = "";
            string a1 = "";
            string b0 = "";
            string b1 = "";
            bool twoVsTwo = false;

            var pre = OnlinePreMatchService.Instance;
            if (pre != null && pre.Roster != null)
            {
                var occupied = new List<string>(4);
                for (int i = 0; i < pre.Roster.Count; i++)
                {
                    var slot = pre.Roster[i];
                    if (slot == null || !slot.occupied)
                        continue;

                    occupied.Add(string.IsNullOrWhiteSpace(slot.displayName)
                        ? $"Player {slot.clientId}"
                        : slot.displayName);
                }

                twoVsTwo = occupied.Count > 2;
                if (!twoVsTwo)
                {
                    if (occupied.Count > 0) a0 = occupied[0];
                    if (occupied.Count > 1) b0 = occupied[1];
                }
                else
                {
                    if (occupied.Count > 0) a0 = occupied[0];
                    if (occupied.Count > 1) a1 = occupied[1];
                    if (occupied.Count > 2) b0 = occupied[2];
                    if (occupied.Count > 3) b1 = occupied[3];
                }
            }

            if (string.IsNullOrEmpty(a0)) a0 = "Team A";
            if (string.IsNullOrEmpty(b0)) b0 = "Team B";

            SetText(teamAPlayer0NameText, a0);
            SetText(teamBPlayer0NameText, b0);
            SetText(teamAPlayer1NameText, a1);
            SetText(teamBPlayer1NameText, b1);

            if (!twoVsTwo)
            {
                SetText(teamAPlayer0GoalsText, teamAScore.ToString());
                SetText(teamBPlayer0GoalsText, teamBScore.ToString());
                SetText(teamAPlayer1GoalsText, "");
                SetText(teamBPlayer1GoalsText, "");
                SetActiveIfExists(teamAPlayer1NameText, false);
                SetActiveIfExists(teamAPlayer1GoalsText, false);
                SetActiveIfExists(teamBPlayer1NameText, false);
                SetActiveIfExists(teamBPlayer1GoalsText, false);
            }
            else
            {
                SetActiveIfExists(teamAPlayer1NameText, true);
                SetActiveIfExists(teamAPlayer1GoalsText, true);
                SetActiveIfExists(teamBPlayer1NameText, true);
                SetActiveIfExists(teamBPlayer1GoalsText, true);
                SetText(teamAPlayer0GoalsText, "-");
                SetText(teamAPlayer1GoalsText, "-");
                SetText(teamBPlayer0GoalsText, "-");
                SetText(teamBPlayer1GoalsText, "-");
            }
        }

        private static void SetText(TMP_Text tmp, string value)
        {
            if (tmp != null)
                tmp.text = value ?? "";
        }

        private static void SetActiveIfExists(TMP_Text tmp, bool active)
        {
            if (tmp != null)
                tmp.gameObject.SetActive(active);
        }

        private void HandlePostMatchChat(string displayName, string message)
        {
            if (!_open)
                return;
            AppendChatLine($"{displayName}: {message}");
        }

        private void OnSendChatClicked()
        {
            if (chatInput == null)
                return;

            string msg = chatInput.text;
            chatInput.text = "";
            chatInput.ActivateInputField();
            NetworkMatchBootstrapOnline.Instance?.SendPostMatchChat(msg);
        }

        /// <summary>
        /// Cierra el reporte, reproduce la mÃºsica de menÃº y orquesta la salida de la partida.
        /// </summary>
        private void CloseAndReturnToMenu()
        {
            if (!_open)
                return;

            Close();
            Gameplay.Match.MatchCinematicOverlay.Hide();
            CapsuleArena.Core.Audio.MusicService.EnsureInstance().PlayMenus();
            ReleasePreservedPanel();
            OnlineLobbyService2.RestoreMenuCursor();

            var exit = FindFirstObjectByType<ExitToMenuHandler>();
            if (exit != null)
            {
                exit.ExitToMenu();
                return;
            }

            if (OnlineLobbyService2.Instance != null)
            {
                OnlineLobbyService2.Instance.RequestLeave();
                return;
            }

            UnityEngine.SceneManagement.SceneManager.LoadScene("Scene_MainMenu");
        }

        private void AppendChatLine(string line)
        {
            if (chatLogText == null)
                return;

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

        private void ClearChatUi()
        {
            _chatBuilder.Length = 0;
            _chatLineCount = 0;
            if (chatLogText != null)
                chatLogText.text = "";
            if (chatInput != null)
                chatInput.text = "";
        }

        private void WireClicks()
        {
            if (_wired)
                return;

            WireGraphicClick(returnButton, CloseAndReturnToMenu);
            WireGraphicClick(sendChatImage, OnSendChatClicked);
            if (chatInput != null)
            {
                chatInput.onSubmit.RemoveAllListeners();
                chatInput.onSubmit.AddListener(_ => OnSendChatClicked());
            }

            _wired = true;
        }

        private void WireFromHierarchy()
        {
            if (panelRoot == null)
                return;

            var root = panelRoot.transform;

            backgroundImage = panelRoot.GetComponent<Image>();
            if (backgroundImage == null)
                backgroundImage = FindGraphic(root, "BackgroundImage", "Background", "PanelBackground") as Image;
            if (backgroundImage == null)
            {
                foreach (var img in root.GetComponentsInChildren<Image>(true))
                {
                    if (img != null && img.gameObject != panelRoot)
                    {
                        backgroundImage = img;
                        break;
                    }
                }
            }
            teamAImage = FindGraphic(root, "TeamAImage");
            teamBImage = FindGraphic(root, "TeamBImage");

            teamAGoalsText = FindTmp(root, "TeamAGoalsText", "Team_AGoalsText");
            teamBGoalsText = FindTmp(root, "TeamBGoalsText", "Team_BGoalsText");

            teamAPlayer0NameText = FindTmp(root, "TEAM_APlayer0NameText");
            teamAPlayer0GoalsText = FindTmp(root, "TEAM_APlayer0GoalsText", "TEAM_APlayer0GoaslsText");
            teamAPlayer1NameText = FindTmp(root, "TEAM_APlayer1NameText");
            teamAPlayer1GoalsText = FindTmp(root, "TEAM_APlayer1GoalsText", "TEAM_APlayer1GoaslsText");

            teamBPlayer0NameText = FindTmp(root, "TEAM_BPlayer0NameText");
            teamBPlayer0GoalsText = FindTmp(root, "TEAM_BPlayer0GoalsText", "TEAM_BPlayer0GoaslsText");
            teamBPlayer1NameText = FindTmp(root, "TEAM_BPlayer1NameText");
            teamBPlayer1GoalsText = FindTmp(root, "TEAM_BPlayer1GoalsText", "TEAM_BPlayer1GoaslsText");

            returnButton = FindGraphic(root, "ReturnButton");
            chatLogText = FindTmp(root, "ChatLogText");
            chatInput = root.GetComponentInChildren<TMP_InputField>(true);
            sendChatImage = FindGraphic(root, "SendChatImage", "EnviarButton", "SendButton");

            Debug.Log(
                "[OnlineMatchReportEndPanel] Cableado hierarchy. " +
                $"AGoals={teamAGoalsText != null} BGoals={teamBGoalsText != null} " +
                $"TeamAImg={teamAImage != null} ({teamAImage?.GetType().Name}) " +
                $"TeamBImg={teamBImage != null} ({teamBImage?.GetType().Name}) " +
                $"Return={returnButton != null} " +
                $"A0={teamAPlayer0NameText != null} B0={teamBPlayer0NameText != null} " +
                $"A0G={teamAPlayer0GoalsText != null} B0G={teamBPlayer0GoalsText != null}");
        }

        private bool IsPointerOverChatControls(Vector2 pointerPos)
        {
            if (EventSystem.current == null)
                return false;

            var ped = new PointerEventData(EventSystem.current)
            {
                position = pointerPos
            };

            var results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(ped, results);
            for (int i = 0; i < results.Count; i++)
            {
                var go = results[i].gameObject;
                if (go == null)
                    continue;
                if (chatInput != null && (go == chatInput.gameObject || go.transform.IsChildOf(chatInput.transform)))
                    return true;
                if (sendChatImage != null && (go == sendChatImage.gameObject || go.transform.IsChildOf(sendChatImage.transform)))
                    return true;
            }

            return false;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null || Object.FindFirstObjectByType<EventSystem>() != null)
                return;

            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            var uiModule = esGo.AddComponent<InputSystemUIInputModule>();
            uiModule.AssignDefaultActions();
            Debug.Log("[OnlineMatchReportEndPanel] EventSystem creado para reporte final.");
        }

        private static Graphic FindGraphic(Transform root, params string[] exactNames)
        {
            foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic == null || graphic is TMP_Text)
                    continue;
                string n = graphic.gameObject.name.Trim();
                for (int i = 0; i < exactNames.Length; i++)
                {
                    if (n == exactNames[i].Trim())
                        return graphic;
                }
            }
            return null;
        }

        private static TMP_Text FindTmp(Transform root, params string[] exactNames)
        {
            foreach (var tmp in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (tmp == null)
                    continue;
                string n = tmp.gameObject.name.Trim();
                for (int i = 0; i < exactNames.Length; i++)
                {
                    if (n == exactNames[i].Trim())
                        return tmp;
                }
            }
            return null;
        }

        private static void WireGraphicClick(Graphic graphic, UnityAction onClick)
        {
            if (graphic == null || onClick == null)
                return;

            graphic.raycastTarget = true;

            var btn = graphic.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(onClick);
            }

            var trigger = graphic.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = graphic.gameObject.AddComponent<EventTrigger>();

            trigger.triggers.RemoveAll(e => e.eventID == EventTriggerType.PointerClick);
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => onClick.Invoke());
            trigger.triggers.Add(entry);
        }
    }
}