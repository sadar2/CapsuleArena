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
using UnityEngine.UI;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// Cablea el PanelReportEndGame creado en el Editor (nombres fijos).
    /// Preservar el panel al entrar en partida (DontDestroyOnLoad) para poder
    /// mostrarlo al acabar en SceneOnlineMatch.
    /// </summary>
    public sealed class OnlineMatchReportEndPanelController : MonoBehaviour
    {
        public static OnlineMatchReportEndPanelController Instance { get; private set; }

        [Header("Root")]
        [SerializeField] private GameObject panelRoot;

        [Header("Fondo / resultado equipo")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Graphic teamAImage;
        [SerializeField] private Graphic teamBImage;

        [Header("Goles de equipo")]
        [SerializeField] private TMP_Text teamAGoalsText;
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
        [SerializeField] private Graphic returnButton;

        [Header("Chat opcional")]
        [SerializeField] private TMP_Text chatLogText;
        [SerializeField] private TMP_InputField chatInput;
        [SerializeField] private Graphic sendChatImage;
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

        public GameObject PanelRoot => panelRoot;
        public bool IsOpen => _open && panelRoot != null && panelRoot.activeInHierarchy;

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
        /// True si MainMenu aún tiene PanelReportEndGame (p. ej. no destruido tras partida anterior).
        /// </summary>
        public static bool IsPanelAvailableInScene()
        {
            return ResolvePanelReportEndGame() != null;
        }

        /// <summary>
        /// Llamar al volver a MainMenu: destruye el panel DDOL y el helper efímero
        /// para no bloquear raycasts ni pisar el UIController de la escena.
        /// </summary>
        public static void ReleasePreservedPanel()
        {
            MatchHudController.ReleasePreserved();

            if (_preservedPanel != null)
            {
                Destroy(_preservedPanel);
                _preservedPanel = null;
            }

            // Por si quedó un PanelReportEndGame huérfano con Canvas propio.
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
        /// Llamar justo antes de cargar SceneOnlineMatch para no perder el panel del MainMenu.
        /// </summary>
        public static void PreservePanelAcrossMatch()
        {
            MatchHudController.PreserveAcrossMatch();

            var panel = ResolvePanelReportEndGame();
            if (panel == null)
            {
                Debug.LogWarning(
                    "[OnlineMatchReportEndPanel] PanelReportEndGame no encontrado al preservar " +
                    "(incluye inactivos). El reporte no se podrá mostrar al final.");
                return;
            }

            _preservedPanel = panel;
            panel.transform.SetParent(null, true);
            EnsureCanvasOnPanel(panel);
            panel.SetActive(false);
            DontDestroyOnLoad(panel);
            Debug.Log("[OnlineMatchReportEndPanel] PanelReportEndGame preservado (DontDestroyOnLoad).");

            // Usar helper DDOL, nunca promover el UIController del menú.
            var ctrl = EnsureHelperInstance();
            ctrl.BindPanelRoot(panel);
        }

        /// <summary>
        /// GameObject.Find ignora inactivos; el panel nace desactivado en MainMenu.
        /// </summary>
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

            // Si Instance es el del UIController de escena, no lo reutilizamos para DDOL.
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
                // El controlador de escena gana; nunca destruir UIController entero.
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

            // Nunca DontDestroyOnLoad(UIController): solo el helper efímero.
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

            bool click = false;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                click =
                    mouse.leftButton.wasPressedThisFrame ||
                    mouse.rightButton.wasPressedThisFrame;
            }

            if (!key && !click)
                return;

            if (click && IsPointerOverInteractiveControls())
                return;

            CloseAndReturnToMenu();
        }

        public void Show(int teamAScore, int teamBScore, int durationMinutes)
        {
            if (_showRoutine != null)
                StopCoroutine(_showRoutine);
            _showRoutine = StartCoroutine(ShowAfterGameOver(teamAScore, teamBScore, durationMinutes));
        }

        private IEnumerator ShowAfterGameOver(int teamAScore, int teamBScore, int durationMinutes)
        {
            Gameplay.Match.MatchCinematicOverlay.ShowGameOver();
            CapsuleArena.Core.Audio.MusicService.EnsureInstance().PausePlayback();
            CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayEndGame();
            yield return new WaitForSecondsRealtime(GameOverStingSeconds);
            Gameplay.Match.MatchCinematicOverlay.Hide();
            ShowReportPanel(teamAScore, teamBScore, durationMinutes);
            _showRoutine = null;
        }

        private void ShowReportPanel(int teamAScore, int teamBScore, int durationMinutes)
        {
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
                    "[OnlineMatchReportEndPanel] panelRoot null al Show — uso overlay de fallback.");
                string detail = draw
                    ? $"Empate {teamAScore}-{teamBScore} · {durationMinutes} min"
                    : teamAWins
                        ? $"Gana Team A {teamAScore}-{teamBScore} · {durationMinutes} min"
                        : $"Gana Team B {teamBScore}-{teamAScore} · {durationMinutes} min";
                OnlineMatchEndOverlay.Show("¡Fin del Juego!", detail);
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

        public void Close()
        {
            _open = false;
            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        /// <summary>
        /// Tras la 1ª partida ReleasePreservedPanel destruye el panel DDOL; en la 2ª hay que
        /// volver a enlazarlo desde MainMenu o desde _preservedPanel.
        /// </summary>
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
                // Evita dejar el sprite de victoria de una partida anterior o del prefab.
                backgroundImage.sprite = null;
                backgroundImage.color = new Color(0.35f, 0.35f, 0.4f, 0.92f);
            }
        }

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
                // Misma lógica que el spawn: jugadores ocupados en orden (ids ordenados → slots 0..n).
                // OJO: Roster.Count es siempre 4; hay que usar el índice entre ocupados.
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

            // Aún no hay goles por jugador en ScoreManager.
            // 1v1: el único jugador lleva los goles del equipo.
            // 2v2: goles individuales "-" hasta que se trackeen.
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

            // Siempre re-resolver fondo (puede quedar sprite de victoria de partida anterior).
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

            // Nombres reales del Editor + alias legacy del cableado inicial.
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

        private bool IsPointerOverInteractiveControls()
        {
            if (EventSystem.current == null)
                return false;

            var ped = new PointerEventData(EventSystem.current)
            {
                position = Mouse.current != null
                    ? Mouse.current.position.ReadValue()
                    : Vector2.zero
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
                if (returnButton != null && (go == returnButton.gameObject || go.transform.IsChildOf(returnButton.transform)))
                    return true;
            }

            return false;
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
