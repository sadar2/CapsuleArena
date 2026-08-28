using Gameplay.Match;
using CapsuleArena.Core.Match.Timing;
using CapsuleArena.Core.Networking.Runtime;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CapsuleArena.UI.HUD
{
    /// <summary>
    /// PanelHUD del MainMenu: marcador y tiempo restante durante la partida
    /// (local y online, todos los jugadores). Se preserva al cambiar de escena
    /// y se oculta cuando aparece el reporte de fin.
    /// </summary>
    public sealed class MatchHudController : MonoBehaviour
    {
        public static MatchHudController Instance { get; private set; }

        private const string PanelObjectName = "PanelHUD";
        private const string CanvasObjectName = "MatchHudCanvas";
        private const int SortingOrder = 5350;

        [Header("Root")]
        [SerializeField] private GameObject panelRoot;

        [Header("UpperFrame")]
        [SerializeField] private TMP_Text teamAGoalsText;
        [SerializeField] private TMP_Text teamBGoalsText;
        [SerializeField] private TMP_Text timerText;

        private static GameObject _preservedCanvas;
        private static GameObject _preservedPanel;
        private bool _booted;
        private bool _visible;
        private ScoreManager _score;
        private int _lastShownA = int.MinValue;
        private int _lastShownB = int.MinValue;
        private int _lastShownSeconds = int.MinValue;

        public static void PreserveAcrossMatch()
        {
            var panel = ResolvePanelHud();
            if (panel == null)
            {
                Debug.LogWarning(
                    "[MatchHud] PanelHUD no encontrado al preservar (incluye inactivos).");
                return;
            }

            EnsureHudCanvas();
            panel.transform.SetParent(_preservedCanvas.transform, false);
            _preservedPanel = panel;

            var hud = panel.GetComponent<MatchHudController>();
            if (hud == null)
                hud = panel.AddComponent<MatchHudController>();

            hud.BindPanelRoot(panel);
            hud.Boot();
            panel.SetActive(false);
            Debug.Log("[MatchHud] PanelHUD preservado (DontDestroyOnLoad).");
        }

        public static void ReleasePreserved()
        {
            Hide();

            if (_preservedCanvas != null)
            {
                Object.Destroy(_preservedCanvas);
                _preservedCanvas = null;
                _preservedPanel = null;
            }
            else if (_preservedPanel != null)
            {
                Object.Destroy(_preservedPanel);
                _preservedPanel = null;
            }

            var leftover = GameObject.Find(CanvasObjectName);
            if (leftover != null)
                Object.Destroy(leftover);
        }

        public static void Hide()
        {
            if (Instance != null)
                Instance.SetVisible(false);
            else if (_preservedPanel != null)
                _preservedPanel.SetActive(false);
        }

        public static void TryShowForCurrentScene()
        {
            if (!IsMatchScene(SceneManager.GetActiveScene().name))
                return;

            if (Instance == null)
            {
                var panel = ResolvePanelHud();
                if (panel != null)
                {
                    var hud = panel.GetComponent<MatchHudController>();
                    hud?.Boot();
                }
            }

            Instance?.SetVisible(true);
        }

        public void BindPanelRoot(GameObject root)
        {
            panelRoot = root;
            WireFromHierarchy();
        }

        private void Awake()
        {
            Boot();
            if (!IsMatchScene(SceneManager.GetActiveScene().name))
                SetVisible(false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void Update()
        {
            if (!_visible)
                return;

            RefreshScore();
            RefreshTimer();
        }

        private void Boot()
        {
            if (_booted)
                return;

            _booted = true;
            Instance = this;

            if (panelRoot == null)
                panelRoot = gameObject;

            WireFromHierarchy();
            DisableRaycasts();

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsMatchScene(scene.name))
            {
                SetVisible(true);
                return;
            }

            SetVisible(false);
            if (scene.name == "Scene_MainMenu")
                ReleasePreserved();
        }

        private void SetVisible(bool visible)
        {
            _visible = visible;
            var root = panelRoot != null ? panelRoot : gameObject;
            if (root != null && root.activeSelf != visible)
                root.SetActive(visible);

            if (!visible)
                return;

            _score = null;
            _lastShownA = int.MinValue;
            _lastShownB = int.MinValue;
            _lastShownSeconds = int.MinValue;
            RefreshScore();
            RefreshTimer();
        }

        private void RefreshScore()
        {
            if (_score == null)
                _score = FindFirstObjectByType<ScoreManager>();

            int a = _score != null ? _score.ScoreTeamA : 0;
            int b = _score != null ? _score.ScoreTeamB : 0;
            if (a == _lastShownA && b == _lastShownB)
                return;

            _lastShownA = a;
            _lastShownB = b;
            if (teamAGoalsText != null)
                teamAGoalsText.text = a.ToString();
            if (teamBGoalsText != null)
                teamBGoalsText.text = b.ToString();
        }

        private void RefreshTimer()
        {
            float remaining = ReadRemainingSeconds();
            int total = Mathf.CeilToInt(Mathf.Max(0f, remaining));
            if (total == _lastShownSeconds)
                return;

            _lastShownSeconds = total;
            if (timerText != null)
                timerText.text = FormatClock(total);
        }

        private static float ReadRemainingSeconds()
        {
            var online = NetworkMatchBootstrapOnline.Instance;
            var nm = NetworkManager.Singleton;
            if (online != null && nm != null && nm.IsListening)
                return online.HudRemainingSeconds;

            var runner = FindFirstObjectByType<LocalMatchTimerRunner>();
            if (runner != null && runner.Service != null && runner.Service.IsInitialized)
                return runner.Service.RemainingSeconds;

            return FallbackDurationSeconds();
        }

        private static float FallbackDurationSeconds()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return Mathf.Clamp(MatchConfigStore.Current.matchDurationMinutes, 2, 15) * 60f;

            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                return Mathf.Clamp(MatchConfigReceiver.Instance.Config.matchDurationMinutes, 2, 15) * 60f;

            return 2f * 60f;
        }

        private static string FormatClock(int totalSeconds)
        {
            int m = totalSeconds / 60;
            int s = totalSeconds % 60;
            return $"{m:00}:{s:00}";
        }

        private void WireFromHierarchy()
        {
            var root = panelRoot != null ? panelRoot.transform : transform;
            if (teamAGoalsText == null)
                teamAGoalsText = FindTmp(root, "TeamAGoalsText");
            if (teamBGoalsText == null)
                teamBGoalsText = FindTmp(root, "TeamBGoalsText");
            if (timerText == null)
                timerText = FindTmp(root, "TimerText");
        }

        private void DisableRaycasts()
        {
            var images = GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                if (images[i] != null)
                    images[i].raycastTarget = false;
            }

            var tmps = GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i] != null)
                    tmps[i].raycastTarget = false;
            }
        }

        private static TMP_Text FindTmp(Transform root, string objectName)
        {
            if (root == null)
                return null;

            var tmps = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                if (tmps[i] != null && tmps[i].gameObject.name == objectName)
                    return tmps[i];
            }

            return null;
        }

        private static GameObject ResolvePanelHud()
        {
            if (_preservedPanel != null)
                return _preservedPanel;

            var controllers = FindObjectsByType<MatchHudController>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < controllers.Length; i++)
            {
                var c = controllers[i];
                if (c == null)
                    continue;
                if (c.panelRoot != null)
                    return c.panelRoot;
                if (c.gameObject.name == PanelObjectName)
                    return c.gameObject;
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

        private static void EnsureHudCanvas()
        {
            if (_preservedCanvas != null)
                return;

            var canvasGo = new GameObject(CanvasObjectName);
            Object.DontDestroyOnLoad(canvasGo);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            _preservedCanvas = canvasGo;
        }

        private static bool IsMatchScene(string sceneName)
        {
            return sceneName == "Training2players" || sceneName == "SceneOnlineMatch";
        }
    }
}
