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
    /// PROPÃ“SITO:
    /// Controlador del HUD superior de partido (PanelHUD). Muestra de forma sincronizada
    /// el marcador de goles de ambos equipos (Team A y Team B) y el tiempo restante del partido
    /// (MM:SS), tanto en partidos locales como en partidas multijugador online.
    /// Se preserva entre escenas de juego y menÃº mediante DontDestroyOnLoad dentro de un Canvas
    /// dedicado con SortingOrder elevado (5350) y se oculta al finalizar el partido.
    /// 
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se ubica en el GameObject "PanelHUD" dentro del Canvas de menÃºs en Scene_MainMenu.
    /// Al iniciar un partido, se extrae a un Canvas raÃ­z persistente "MatchHudCanvas" mediante
    /// MatchHudController.PreserveAcrossMatch().
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - panelRoot: GameObject raÃ­z del panel HUD.
    /// - teamAGoalsText / teamBGoalsText: Etiquetas de texto TMP para goles.
    /// - timerText: Etiqueta de texto TMP para el cronÃ³metro regresivo.
    /// - ScoreManager: Fuente de datos para el marcador en tiempo real.
    /// - NetworkMatchBootstrapOnline / LocalMatchTimerRunner: Proveedores del tiempo restante.
    /// </summary>
    public sealed class MatchHudController : MonoBehaviour
    {
        /// <summary>Instancia singleton activa del controlador del HUD.</summary>
        public static MatchHudController Instance { get; private set; }

        private const string PanelObjectName = "PanelHUD";
        private const string CanvasObjectName = "MatchHudCanvas";
        private const int SortingOrder = 5350;

        [Header("Root")]
        [Tooltip("GameObject raÃ­z del contenedor del HUD.")]
        [SerializeField] private GameObject panelRoot;

        [Header("UpperFrame")]
        [Tooltip("Texto TMP para el conteo de goles del Equipo A.")]
        [SerializeField] private TMP_Text teamAGoalsText;
        [Tooltip("Texto TMP para el conteo de goles del Equipo B.")]
        [SerializeField] private TMP_Text teamBGoalsText;
        [Tooltip("Texto TMP para el minutero regresivo del partido.")]
        [SerializeField] private TMP_Text timerText;

        private static GameObject _preservedCanvas;
        private static GameObject _preservedPanel;
        private bool _booted;
        private bool _visible;
        private ScoreManager _score;
        private int _lastShownA = int.MinValue;
        private int _lastShownB = int.MinValue;
        private int _lastShownSeconds = int.MinValue;

        /// <summary>
        /// Preserva el PanelHUD a travÃ©s de la transiciÃ³n de escena hacia el partido de juego.
        /// Crea un Canvas DontDestroyOnLoad dedicado para garantizar que el HUD sobreviva.
        /// </summary>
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

        /// <summary>
        /// Libera y destruye el Canvas persistente y el PanelHUD al regresar a Scene_MainMenu.
        /// </summary>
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

        /// <summary>
        /// Oculta el HUD inmediatamente (ej. al mostrar el reporte de final de partido).
        /// </summary>
        public static void Hide()
        {
            if (Instance != null)
                Instance.SetVisible(false);
            else if (_preservedPanel != null)
                _preservedPanel.SetActive(false);
        }

        /// <summary>
        /// Muestra el HUD si la escena activa actual es una escena de partido de juego vÃ¡lida.
        /// </summary>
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

        /// <summary>
        /// Asocia el GameObject contenedor y resuelve los componentes hijos por jerarquÃ­a.
        /// </summary>
        public void BindPanelRoot(GameObject root)
        {
            panelRoot = root;
            WireFromHierarchy();
        }

        /// <summary>
        /// Inicializa el controlador y oculta el HUD si no estÃ¡ en una escena de partido.
        /// </summary>
        private void Awake()
        {
            Boot();
            if (!IsMatchScene(SceneManager.GetActiveScene().name))
                SetVisible(false);
        }

        /// <summary>
        /// Limpia la suscripciÃ³n a eventos de cambio de escena y referencias estÃ¡ticas.
        /// </summary>
        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        /// <summary>
        /// En cada frame, si estÃ¡ visible, refresca el marcador de goles y el temporizador.
        /// </summary>
        private void Update()
        {
            if (!_visible)
                return;

            RefreshScore();
            RefreshTimer();
        }

        /// <summary>
        /// Configura el estado inicial del HUD, desactiva raycasts molestos y suscribe carga de escenas.
        /// </summary>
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

        /// <summary>
        /// Manejador de evento al cargarse una nueva escena. Activa el HUD si es partida,
        /// o lo destruye si se retorna a la escena de menÃº principal.
        /// </summary>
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

        /// <summary>
        /// Modifica la visibilidad del HUD y fuerza la actualizaciÃ³n de valores al mostrarse.
        /// </summary>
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

        /// <summary>
        /// Consulta el ScoreManager de la escena y actualiza los textos de goles si hubo cambios.
        /// </summary>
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

        /// <summary>
        /// Consulta el tiempo restante de la partida y formatea los minutos y segundos.
        /// </summary>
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

        /// <summary>
        /// Lee los segundos restantes desde NetworkMatchBootstrapOnline (online)
        /// o desde LocalMatchTimerRunner (local).
        /// </summary>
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

        /// <summary>
        /// Obtiene la duraciÃ³n configurada de respaldo si no hay runner en escena.
        /// </summary>
        private static float FallbackDurationSeconds()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return Mathf.Clamp(MatchConfigStore.Current.matchDurationMinutes, 2, 15) * 60f;

            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                return Mathf.Clamp(MatchConfigReceiver.Instance.Config.matchDurationMinutes, 2, 15) * 60f;

            return 2f * 60f;
        }

        /// <summary>
        /// Formatea un valor total de segundos en formato "MM:SS".
        /// </summary>
        private static string FormatClock(int totalSeconds)
        {
            int m = totalSeconds / 60;
            int s = totalSeconds % 60;
            return $"{m:00}:{s:00}";
        }

        /// <summary>
        /// Localiza automÃ¡ticamente los componentes TMP de goles y tiempo por nombre.
        /// </summary>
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

        /// <summary>
        /// Desactiva raycastTarget en todos los elementos del HUD para que no bloqueen clics de juego.
        /// </summary>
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

        /// <summary>
        /// Busca un componente TMP_Text por nombre de GameObject en la jerarquÃ­a.
        /// </summary>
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

        /// <summary>
        /// Localiza el GameObject del PanelHUD incluso si estÃ¡ inactivo en la escena.
        /// </summary>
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

        /// <summary>
        /// Garantiza la existencia del Canvas MatchHudCanvas con DontDestroyOnLoad.
        /// </summary>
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

        /// <summary>
        /// Comprueba si el nombre de la escena corresponde a una escena de juego activa.
        /// </summary>
        private static bool IsMatchScene(string sceneName)
        {
            return sceneName == "Training2players" || sceneName == "SceneOnlineMatch";
        }
    }
}