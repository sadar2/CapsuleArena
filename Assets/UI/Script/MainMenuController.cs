using UnityEngine;
using CapsuleArena.UI;
using CapsuleArena.UI.Menus.Rankings;
using CapsuleArena.UI.Menus.Configuration;

/// <summary>
/// PROPÃ“SITO:
/// Controlador principal del menÃº de inicio (PanelMainMenu). Gobierna la navegaciÃ³n hacia
/// los paneles de creaciÃ³n de partida, rankings, configuraciÃ³n de usuario/audio y la salida
/// del juego. Gestiona la visibilidad y bloqueo del cursor, transiciones de pantalla oscuras
/// (PanelTransitionController) y garantiza la inicializaciÃ³n de la mÃºsica de menÃºs.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se adjunta al GameObject raÃ­z del Canvas de interfaz de usuario en la escena de menÃºs
/// ("Menu" o "MainMenu"), tÃ­picamente denominado "MainMenuController" o "Canvas_UI".
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - uiRoot: Transform raÃ­z donde buscar los paneles hijos (generalmente el Canvas).
/// - panelMainMenuName / panelCreationName / panelConfirmExitName: Nombres de los subpaneles.
/// - ConfigurationPanelController: Asegura su existencia en el GameObject para gestionar ajustes.
/// - PanelTransitionController: Singleton de fundidos de pantalla para navegaciÃ³n suave.
/// - AccountLogoutPresenter: Presentador global de cierre de sesiÃ³n persistente.
/// - MusicService: Singleton de audio para arrancar la pista musical de menÃºs.
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Root donde buscar (Canvas recomendado)")]
    [Tooltip("Transform raÃ­z que contiene la jerarquÃ­a de paneles del menÃº principal.")]
    [SerializeField] private Transform uiRoot;

    [Header("Panel names")]
    [Tooltip("Nombre del GameObject del panel principal del menÃº.")]
    [SerializeField] private string panelMainMenuName = "PanelMainMenu";
    [Tooltip("Nombre del GameObject del panel de creaciÃ³n de partida.")]
    [SerializeField] private string panelCreationName = "PanelGameCreation";
    [Tooltip("Nombre del GameObject del modal de confirmaciÃ³n de salida.")]
    [SerializeField] private string panelConfirmExitName = "PanelConfirmExit";

    [Header("Panels (auto-found)")]
    [Tooltip("Referencia resuelta en runtime al panel principal.")]
    [SerializeField] private GameObject panelMainMenu;
    [Tooltip("Referencia resuelta en runtime al panel de creaciÃ³n.")]
    [SerializeField] private GameObject panelCreationPanel;
    [Tooltip("Referencia resuelta en runtime al modal de salida.")]
    [SerializeField] private GameObject panelConfirmExit;

    [Header("Block MainMenu when ConfirmExit is open")]
    [Tooltip("Nivel de transparencia (alpha) del menÃº cuando el modal de confirmaciÃ³n estÃ¡ activo.")]
    [SerializeField] private float blockedAlpha = 0.6f;

    /// <summary>CanvasGroup para inhabilitar clics en el menÃº principal cuando hay un popup modal.</summary>
    private CanvasGroup mainMenuCanvasGroup;
    /// <summary>Controlador hijo del panel de creaciÃ³n para resetear su estado al navegar.</summary>
    private MatchCreationController matchCreationController;

    /// <summary>
    /// Inicializa cursores, localiza paneles en la jerarquÃ­a, aÃ±ade controladores necesarios
    /// y arranca el estado inicial de la interfaz junto con la mÃºsica.
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// - Libera el cursor (CursorLockMode.None) porque tras volver de partida online puede estar bloqueado.
    /// - Llama a PanelTransitionController y AccountLogoutPresenter para asegurar sus singletons.
    /// - Asegura ConfigurationPanelController para responder a clicks en ajustes.
    /// - Desactiva el HUD de partido si estuviera presente en la jerarquÃ­a del Canvas.
    /// - Invoca MusicService.EnsureInstance().PlayMenus() para ambientar musicalmente el menÃº.
    /// </summary>
    private void Awake()
    {
        // Tras partida online el cursor puede quedar Locked; el menÃº siempre necesita ratÃ³n.
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        ResolveUiRoot();
        PanelTransitionController.EnsureInstance();
        CapsuleArena.UI.Menus.Login.AccountLogoutPresenter.EnsureInstance();

        panelMainMenu = FindGOInChildrenSafe(uiRoot, panelMainMenuName);
        panelCreationPanel = FindGOInChildrenSafe(uiRoot, panelCreationName);
        panelConfirmExit = FindGOInChildrenSafe(uiRoot, panelConfirmExitName);

        if (panelMainMenu != null)
        {
            mainMenuCanvasGroup = panelMainMenu.GetComponent<CanvasGroup>();
            if (mainMenuCanvasGroup == null)
                mainMenuCanvasGroup = panelMainMenu.AddComponent<CanvasGroup>();
        }

        if (panelCreationPanel != null)
            matchCreationController = panelCreationPanel.GetComponentInChildren<MatchCreationController>(true);

        if (GetComponent<ConfigurationPanelController>() == null)
            gameObject.AddComponent<ConfigurationPanelController>();

        if (GetComponent<CapsuleArena.UI.Menus.MainMenuTooltipController>() == null)
            gameObject.AddComponent<CapsuleArena.UI.Menus.MainMenuTooltipController>();

        // Estado inicial
        if (panelMainMenu != null) panelMainMenu.SetActive(true);
        if (panelCreationPanel != null) panelCreationPanel.SetActive(false);
        if (panelConfirmExit != null) panelConfirmExit.SetActive(false);

        var panelHud = FindGOInChildrenSafe(uiRoot, "PanelHUD");
        if (panelHud != null)
            panelHud.SetActive(false);

        SetMainMenuBlocked(false);
        CapsuleArena.Core.Audio.MusicService.EnsureInstance().PlayMenus();
    }

    /// <summary>
    /// Consume cualquier fade a negro pendiente tras venir de la pantalla de login o partida.
    /// </summary>
    private void Start()
    {
        // Login -> MainMenu (o vuelta desde partida): aclara desde negro.
        PanelTransitionController.EnsureInstance().ConsumePendingSceneFadeIn();
    }

    /// <summary>
    /// Localiza el Canvas que realmente contiene los paneles del menÃº de juego,
    /// evitando falsos positivos como Canvas de overlay DontDestroyOnLoad.
    /// </summary>
    private void ResolveUiRoot()
    {
        // Aunque el Inspector tenga un Canvas, puede ser el overlay de logout
        // (DontDestroyOnLoad). Solo vale un root que contenga PanelMainMenu.
        if (uiRoot != null && FindTransformDeep(uiRoot, panelMainMenuName) != null)
            return;

        uiRoot = null;

        var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            var canvas = canvases[i];
            if (canvas == null) continue;
            if (FindTransformDeep(canvas.transform, panelMainMenuName) == null)
                continue;

            uiRoot = canvas.transform;
            return;
        }

        Debug.LogError("[MainMenuController] No hay ningÃºn Canvas con PanelMainMenu.");
    }

    /// <summary>
    /// Abre el panel de creaciÃ³n de partida con transiciÃ³n de fundido.
    /// Resetea el estado de MatchCreationController al abrirlo.
    /// </summary>
    public void OpenCreation()
    {
        if (panelConfirmExit != null && panelConfirmExit.activeSelf)
            return;
        if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
            return;

        PanelTransitionController.EnsureInstance().Transition(() =>
        {
            if (panelMainMenu != null) panelMainMenu.SetActive(false);
            if (panelCreationPanel != null) panelCreationPanel.SetActive(true);
            matchCreationController?.ResetState();
        });
    }

    /// <summary>
    /// Abre el panel de clasificaciones y estadÃ­sticas del backend (RankingsPanelController).
    /// </summary>
    public void OpenRankings()
    {
        if (panelConfirmExit != null && panelConfirmExit.activeSelf)
            return;
        if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
            return;

        var rankings = GetComponent<RankingsPanelController>();
        if (rankings == null)
            rankings = FindFirstObjectByType<RankingsPanelController>(FindObjectsInactive.Include);

        if (rankings != null)
        {
            rankings.Open();
            return;
        }

        PanelTransitionController.EnsureInstance().Transition(() =>
        {
            var panel = FindGOInChildrenSafe(uiRoot, "PanelRankings");
            if (panel != null)
            {
                if (panelMainMenu != null) panelMainMenu.SetActive(false);
                panel.SetActive(true);
            }
            else
            {
                Debug.LogError("[MainMenuController] OpenRankings: no hay RankingsPanelController ni PanelRankings.");
            }
        });
    }

    /// <summary>
    /// Abre la ventana modal de configuraciÃ³n general (volÃºmenes de audio, controles, etc.).
    /// </summary>
    public void OpenConfiguration()
    {
        if (panelConfirmExit != null && panelConfirmExit.activeSelf)
            return;
        if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
            return;

        var config = GetComponent<ConfigurationPanelController>();
        if (config == null)
            config = FindFirstObjectByType<ConfigurationPanelController>(FindObjectsInactive.Include);

        if (config != null)
        {
            config.Open();
            return;
        }

        Debug.LogError("[MainMenuController] OpenConfiguration: no hay ConfigurationPanelController.");
    }

    /// <summary>
    /// Vuelve al panel principal desde cualquier subpanel abierto con fundido suave.
    /// </summary>
    public void ReturnToMainMenu()
    {
        if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
            return;

        PanelTransitionController.EnsureInstance().Transition(() =>
        {
            matchCreationController?.ResetState();
            if (panelCreationPanel != null) panelCreationPanel.SetActive(false);

            var rankings = GetComponent<RankingsPanelController>();
            if (rankings == null)
                rankings = FindFirstObjectByType<RankingsPanelController>(FindObjectsInactive.Include);
            if (rankings != null && rankings.IsOpen)
            {
                rankings.Close();
            }
            else
            {
                var panelRankings = FindGOInChildrenSafe(uiRoot, "PanelRankings");
                if (panelRankings != null) panelRankings.SetActive(false);
            }

            if (panelMainMenu != null) panelMainMenu.SetActive(true);
            CloseConfirmExit();
            CapsuleArena.Core.Audio.MusicService.EnsureInstance().PlayMenus();
        });
    }

    /// <summary>
    /// Cierra el panel de clasificaciones (RankingsPanelController) y regresa al menú principal.
    /// </summary>
    public void CloseRankings()
    {
        var rankings = GetComponent<RankingsPanelController>();
        if (rankings == null)
            rankings = FindFirstObjectByType<RankingsPanelController>(FindObjectsInactive.Include);

        if (rankings != null)
        {
            rankings.Close();
            return;
        }

        ReturnToMainMenu();
    }

    /// <summary>
    /// Abre la ventana modal para confirmar el cierre de la aplicaciÃ³n.
    /// Bloquea los raycasts del menÃº principal para evitar clicks accidentales de fondo.
    /// </summary>
    public void OpenConfirmExit()
    {
        if (panelConfirmExit == null) return;

        panelConfirmExit.SetActive(true);
        SetMainMenuBlocked(true);
    }

    /// <summary>
    /// Cierra la ventana modal de confirmaciÃ³n y restaura la interacciÃ³n del menÃº principal.
    /// </summary>
    public void CloseConfirmExit()
    {
        if (panelConfirmExit != null) panelConfirmExit.SetActive(false);
        SetMainMenuBlocked(false);
    }

    /// <summary>
    /// Configura el CanvasGroup del menÃº para bloquear o permitir interacciÃ³n visual y raycasts.
    /// </summary>
    /// <param name="blocked">True si se debe bloquear y atenuar el menÃº principal.</param>
    private void SetMainMenuBlocked(bool blocked)
    {
        if (mainMenuCanvasGroup == null) return;

        mainMenuCanvasGroup.interactable = !blocked;
        mainMenuCanvasGroup.blocksRaycasts = !blocked;
        mainMenuCanvasGroup.alpha = blocked ? blockedAlpha : 1f;
    }

    /// <summary>
    /// Cierra completamente la aplicaciÃ³n. Invocado al confirmar en el modal de salida.
    /// </summary>
    public void ExitGame()
    {
        Application.Quit();
    }

    /// <summary>
    /// Helper seguro para buscar GameObjects por nombre en la jerarquÃ­a de un Transform sin lanzar excepciones nulas.
    /// </summary>
    private static GameObject FindGOInChildrenSafe(Transform root, string name)
    {
        if (root == null)
        {
            Debug.LogError($"[MainMenuController] uiRoot es NULL al buscar '{name}'.");
            return null;
        }

        var t = FindTransformDeep(root, name);
        if (t == null)
        {
            Debug.LogError($"[MainMenuController] No se encontrÃ³ '{name}' dentro de '{root.name}'.");
            return null;
        }
        return t.gameObject;
    }

    /// <summary>
    /// BÃºsqueda recursiva en profundidad de un Transform por nombre exacto.
    /// </summary>
    private static Transform FindTransformDeep(Transform root, string targetName)
    {
        if (root.name == targetName) return root;

        for (int i = 0; i < root.childCount; i++)
        {
            var child = root.GetChild(i);
            var result = FindTransformDeep(child, targetName);
            if (result != null) return result;
        }
        return null;
    }
}