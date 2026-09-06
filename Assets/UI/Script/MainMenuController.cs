/*using UnityEngine;

public class MainMenuController : MonoBehaviour
{
    [Header("Root donde buscar (Canvas recomendado)")]
    [SerializeField] private Transform uiRoot;

    [Header("Panel names")]
    [SerializeField] private string panelMainMenuName = "PanelMainMenu";
    [SerializeField] private string panelCreationName = "PanelGameCreation";
    [SerializeField] private string panelConfirmExitName = "PanelConfirmExit";

    [Header("Panels (auto-found)")]
    [SerializeField] private GameObject panelMainMenu;
    [SerializeField] private GameObject panelCreationPanel;
    [SerializeField] private GameObject panelConfirmExit;

    [Header("Block MainMenu when ConfirmExit is open")]
    [SerializeField] private float blockedAlpha = 0.6f;

    private CanvasGroup mainMenuCanvasGroup;
    private MatchCreationController matchCreationController;

    private void Awake()
    {
        // 1) Root
        if (uiRoot == null)
        {
            var canvas = FindFirstObjectByType<Canvas>();
            if (canvas != null) uiRoot = canvas.transform;
        }

        if (uiRoot == null)
        {
            Debug.LogError("[MainMenuController] uiRoot es null. No se encontró Canvas.");
            return;
        }

        // 2) Panels
        panelMainMenu = FindGOInChildren(uiRoot, panelMainMenuName);
        panelCreationPanel = FindGOInChildren(uiRoot, panelCreationName);
        panelConfirmExit = FindGOInChildren(uiRoot, panelConfirmExitName);

        if (panelCreationPanel != null)
            matchCreationController = panelCreationPanel.GetComponentInChildren<MatchCreationController>(true);

        // 3) CanvasGroup para bloquear interacción del MainMenu
        if (panelMainMenu != null)
        {
            mainMenuCanvasGroup = panelMainMenu.GetComponent<CanvasGroup>();
            if (mainMenuCanvasGroup == null)
                mainMenuCanvasGroup = panelMainMenu.AddComponent<CanvasGroup>();
        }

        // 4) Estado inicial
        if (panelMainMenu != null) panelMainMenu.SetActive(true);
        if (panelCreationPanel != null) panelCreationPanel.SetActive(false);
        if (panelConfirmExit != null) panelConfirmExit.SetActive(false);

        SetMainMenuBlocked(false);
    }

    // ---------------- Navegación ----------------

    public void OpenCreation()
    {
        // Si está abierto el confirm exit, no permitimos navegar
        if (panelConfirmExit != null && panelConfirmExit.activeSelf)
            return;

        if (panelMainMenu != null) panelMainMenu.SetActive(false);
        if (panelCreationPanel != null) panelCreationPanel.SetActive(true);

        matchCreationController?.ResetState();
    }

    public void ReturnToMainMenu()
    {
        // Cierra confirm por si acaso (estado consistente)
        ClosePanelConfirmExit();

        matchCreationController?.ResetState();

        if (panelCreationPanel != null) panelCreationPanel.SetActive(false);
        if (panelMainMenu != null) panelMainMenu.SetActive(true);
    }

    // ---------------- Confirm Exit ----------------

    public void OpenPanelConfirmExit()
    {
        if (panelConfirmExit != null)
            panelConfirmExit.SetActive(true);

        SetMainMenuBlocked(true);
    }

    public void ClosePanelConfirmExit()
    {
        if (panelConfirmExit != null)
            panelConfirmExit.SetActive(false);

        SetMainMenuBlocked(false);
    }

    // Mantengo tu nombre para no romper OnClick ya asignados
    public void returMainMenu()
    {
        ClosePanelConfirmExit();
    }

    public void ExitGame()
    {
        Application.Quit();
    }

    // ---------------- Bloqueo de interacción ----------------

    private void SetMainMenuBlocked(bool blocked)
    {
        if (mainMenuCanvasGroup == null) return;

        mainMenuCanvasGroup.interactable = !blocked;
        mainMenuCanvasGroup.blocksRaycasts = !blocked;
        mainMenuCanvasGroup.alpha = blocked ? blockedAlpha : 1f;
    }

    // ---------------- Helpers ----------------

    private static GameObject FindGOInChildren(Transform root, string name)
    {
        var t = FindTransformDeep(root, name);
        if (t == null)
        {
            Debug.LogError($"[MainMenuController] No se encontró '{name}' dentro de '{root.name}'.");
            return null;
        }
        return t.gameObject;
    }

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
}*/
using UnityEngine;
using CapsuleArena.UI;
using CapsuleArena.UI.Menus.Rankings;
using CapsuleArena.UI.Menus.Configuration;

public class MainMenuController : MonoBehaviour
{
    

    [Header("Root donde buscar (Canvas recomendado)")]
    [SerializeField] private Transform uiRoot;

    [Header("Panel names")]
    [SerializeField] private string panelMainMenuName = "PanelMainMenu";
    [SerializeField] private string panelCreationName = "PanelGameCreation";
    [SerializeField] private string panelConfirmExitName = "PanelConfirmExit";

    [Header("Panels (auto-found)")]
    [SerializeField] private GameObject panelMainMenu;
    [SerializeField] private GameObject panelCreationPanel;
    [SerializeField] private GameObject panelConfirmExit;

    [Header("Block MainMenu when ConfirmExit is open")]
    [SerializeField] private float blockedAlpha = 0.6f;

    private CanvasGroup mainMenuCanvasGroup;
    private MatchCreationController matchCreationController;

    private void Awake()
    {
        // Tras partida online el cursor puede quedar Locked; el menú siempre necesita ratón.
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

    private void Start()
    {
        // Login → MainMenu (o vuelta desde partida): aclara desde negro.
        PanelTransitionController.EnsureInstance().ConsumePendingSceneFadeIn();
    }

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

        Debug.LogError("[MainMenuController] No hay ningún Canvas con PanelMainMenu.");
    }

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

    public void ReturnToMainMenu()
    {
        if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
            return;

        PanelTransitionController.EnsureInstance().Transition(() =>
        {
            matchCreationController?.ResetState();
            if (panelCreationPanel != null) panelCreationPanel.SetActive(false);
            if (panelMainMenu != null) panelMainMenu.SetActive(true);
            CloseConfirmExit();
        });
    }

    // --- Confirm Exit ---

    public void OpenConfirmExit()
    {
        if (panelConfirmExit == null) return;

        panelConfirmExit.SetActive(true);
        SetMainMenuBlocked(true);
    }

    public void CloseConfirmExit()
    {
        if (panelConfirmExit != null) panelConfirmExit.SetActive(false);
        SetMainMenuBlocked(false);
    }

    private void SetMainMenuBlocked(bool blocked)
    {
        if (mainMenuCanvasGroup == null) return;

        mainMenuCanvasGroup.interactable = !blocked;
        mainMenuCanvasGroup.blocksRaycasts = !blocked;
        mainMenuCanvasGroup.alpha = blocked ? blockedAlpha : 1f;
    }

    public void ExitGame()
    {
        Application.Quit();
    }

    // --- Helpers seguros (no usan root.name si root es null) ---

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
            Debug.LogError($"[MainMenuController] No se encontró '{name}' dentro de '{root.name}'.");
            return null;
        }
        return t.gameObject;
    }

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
