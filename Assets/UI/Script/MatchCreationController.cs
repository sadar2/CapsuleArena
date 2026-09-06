using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.Networking.Models;
using CapsuleArena.UI;
using CapsuleArena.UI.Networking;
using CapsuleArena.Core.Platform;

public class MatchCreationController : MonoBehaviour
{
    public enum MatchMode
    {
        None,
        Local_1vComputer,
        Local_1v1,
        Online_1v1,
        Online_2v2
    }

    [Header("Root donde buscar (PanelGameCreation recomendado)")]
    [SerializeField] private Transform uiRoot;

    [Header("UI Containers (names)")]
    [SerializeField] private string creationContentName = "PanelCreationContent";
    [SerializeField] private string blockerName = "PanelBlocker";
    [SerializeField] private string panelInputSelectionName = "PanelInputSelection";

    [Header("Buttons (names)")]
    [SerializeField] private string creationButtonName = "CreationButton";
    [SerializeField] private string returnInputButtonName = "ReturnPanelInputButton";

    [Header("Mode panels (names)")]
    [SerializeField] private string panelLocalName = "PanelCreationLocal";
    [SerializeField] private string panelOnlineName = "PanelCreationOnline";

    [Header("Mode images (names)")]
    [SerializeField] private string img1vComputerName = "Image1vsComputer";
    [SerializeField] private string imgLocal1v1Name = "Image1vs1";
    [SerializeField] private string imgOnline1v1Name = "Image1vs1Online";
    [SerializeField] private string imgOnline2v2Name = "Image2vs2Online";

    [Header("Tint")]
    [SerializeField] private Color disabledTint = new Color(0.5f, 0.5f, 0.5f, 1f);

    // ✅ NUEVO: Online Room Panel
    [Header("Online Room Panel")]
    [SerializeField] private OnlineRoomPanelController onlineRoomPanelController;
    [SerializeField] private string panelOnlineRoomName = "PanelOnlineRoom";

    // Containers
    private GameObject creationContent;
    private GameObject blocker;
    private GameObject panelInputSelection;

    // Panels
    private GameObject panelLocal;
    private GameObject panelOnline;

    // Buttons
    private Button creationButton;
    private Image creationButtonImage;
    private Color creationNativeColor;

    private Button returnInputButton;

    // Options (clickables)
    private ModeOptionClick opt1vComputer;
    private ModeOptionClick optLocal1v1;
    private ModeOptionClick optOnline1v1;
    private ModeOptionClick optOnline2v2;

    private MatchMode selectedMode = MatchMode.None;

    private void Awake()
    {
        if (uiRoot == null) uiRoot = transform;

        // Containers
        creationContent = FindGO(creationContentName, errorIfMissing: true);
        blocker = FindGO(blockerName, errorIfMissing: false);
        panelInputSelection = FindGO(panelInputSelectionName, errorIfMissing: true);

        if (blocker != null) blocker.SetActive(false);
        if (panelInputSelection != null) panelInputSelection.SetActive(false);

        // Panels inside content
        panelLocal = FindGO(panelLocalName, errorIfMissing: true);
        panelOnline = FindGO(panelOnlineName, errorIfMissing: true);

        // ✅ NUEVO: localizar OnlineRoomPanelController si no está asignado
        if (onlineRoomPanelController == null)
        {
            var panelOnlineRoomGO = FindGO(panelOnlineRoomName, errorIfMissing: false);
            if (panelOnlineRoomGO != null)
                onlineRoomPanelController = panelOnlineRoomGO.GetComponent<OnlineRoomPanelController>();
        }

        // Creation button (must have Button)
        var creationGO = FindGO(creationButtonName, errorIfMissing: true);
        if (creationGO != null)
        {
            creationButton = creationGO.GetComponent<Button>();
            creationButtonImage = creationGO.GetComponent<Image>();

            if (creationButton == null)
                Debug.LogError($"[MatchCreationController] '{creationButtonName}' NO tiene Button. Añádelo en el Inspector.");
            if (creationButtonImage == null)
                Debug.LogError($"[MatchCreationController] '{creationButtonName}' no tiene Image.");

            if (creationButtonImage != null)
                creationNativeColor = creationButtonImage.color;

            if (creationButton != null)
            {
                creationButton.onClick.RemoveAllListeners();
                creationButton.onClick.AddListener(OnCreationPressed);
            }
        }

        // Return image inside InputSelection (Image click, no Button)
        var returnGO = FindGO(returnInputButtonName, errorIfMissing: false);
        if (returnGO != null)
        {
            var img = returnGO.GetComponent<UnityEngine.UI.Image>();
            if (img == null)
            {
                Debug.LogError($"[MatchCreationController] '{returnInputButtonName}' no tiene Image.");
            }
            else
            {
                img.raycastTarget = true;

                var click = returnGO.GetComponent<UIImageClick>();
                if (click == null) click = returnGO.AddComponent<UIImageClick>();

                click.Bind(CloseInputSelectionPanel);
            }
        }
        else
        {
            Debug.LogWarning($"[MatchCreationController] No se encontró '{returnInputButtonName}'.");
        }

        // Mode options
        // 1vsComputer: Desactivado y en gris para todos (Windows y Android) hasta después del TFG
        DisableOptionElement(img1vComputerName);
        opt1vComputer = null;

        // 1vs1 Local: Desactivado y en gris SOLO en Android / Móvil
        if (MobilePlay.IsTouchPlay)
        {
            DisableOptionElement(imgLocal1v1Name);
            optLocal1v1 = null;
        }
        else
        {
            optLocal1v1 = CreateOption(imgLocal1v1Name, MatchMode.Local_1v1);
        }

        optOnline1v1 = CreateOption(imgOnline1v1Name, MatchMode.Online_1v1);
        optOnline2v2 = CreateOption(imgOnline2v2Name, MatchMode.Online_2v2);

        ResetState();
    }

    // ---------------- Public API ----------------

    public void ResetState()
    {
        selectedMode = MatchMode.None;

        opt1vComputer?.SetSelected(false);
        optLocal1v1?.SetSelected(false);
        optOnline1v1?.SetSelected(false);
        optOnline2v2?.SetSelected(false);

        if (panelInputSelection != null) panelInputSelection.SetActive(false);
        if (blocker != null) blocker.SetActive(false);
        if (creationContent != null) creationContent.SetActive(true);
        if (panelOnline != null) panelOnline.SetActive(true);
        if (panelLocal != null) panelLocal.SetActive(true);

        // Asegurar que las opciones deshabilitadas conserven su aspecto gris
        ApplyDisabledVisual(img1vComputerName);
        if (MobilePlay.IsTouchPlay)
            ApplyDisabledVisual(imgLocal1v1Name);

        // ✅ NUEVO: asegurar OnlineRoom cerrado al resetear
        if (onlineRoomPanelController != null && onlineRoomPanelController.gameObject.activeSelf)
            onlineRoomPanelController.gameObject.SetActive(false);

        SetCreationEnabled(false);
    }

    internal void NotifySelected(MatchMode mode)
    {
        if (mode == MatchMode.Local_1vComputer)
            return;
        if (mode == MatchMode.Local_1v1 && MobilePlay.IsTouchPlay)
            return;

        selectedMode = mode;

        opt1vComputer?.SetSelected(mode == MatchMode.Local_1vComputer);
        optLocal1v1?.SetSelected(mode == MatchMode.Local_1v1);
        optOnline1v1?.SetSelected(mode == MatchMode.Online_1v1);
        optOnline2v2?.SetSelected(mode == MatchMode.Online_2v2);

        SetCreationEnabled(true);

        // Misma UX que Image1vs1Online (EventTrigger): un clic abre el siguiente panel.
        if (mode == MatchMode.Local_1v1)
            OpenInputSelectionPanel();
    }

    /// <summary>
    /// Entry point para EventTrigger de Image1vs1 (PanelCreationLocal).
    /// </summary>
    public void OpenLocal1v1()
    {
        if (MobilePlay.IsTouchPlay)
            return;

        NotifySelected(MatchMode.Local_1v1);
    }

    /// <summary>
    /// Entry point para EventTrigger de Image1vs1Online / Image2vs2Online.
    /// Oculta PanelCreationContent antes de abrir la sala online.
    /// </summary>
    public void OpenOnlineFromEntry(OnlineQueueMode mode)
    {
        selectedMode = mode == OnlineQueueMode.OneVsOne
            ? MatchMode.Online_1v1
            : MatchMode.Online_2v2;

        opt1vComputer?.SetSelected(false);
        optLocal1v1?.SetSelected(false);
        optOnline1v1?.SetSelected(selectedMode == MatchMode.Online_1v1);
        optOnline2v2?.SetSelected(selectedMode == MatchMode.Online_2v2);

        SetCreationEnabled(true);
        OpenOnlineRoom(mode);
    }

    public void ShowCreationContent()
    {
        if (creationContent != null)
            creationContent.SetActive(true);
        if (panelOnline != null)
            panelOnline.SetActive(true);
    }

    public void HideCreationContent()
    {
        if (creationContent != null)
            creationContent.SetActive(false);
    }

    // ---------------- Flow ----------------

    private void OnCreationPressed()
    {
        if (selectedMode == MatchMode.None) return;

        switch (selectedMode)
        {
            case MatchMode.Local_1v1:
                OpenInputSelectionPanel();
                break;

            case MatchMode.Local_1vComputer:
                Debug.LogWarning("[MatchCreationController] 1vsComputer aún no implementado.");
                break;

            case MatchMode.Online_1v1:
                OpenOnlineRoom(OnlineQueueMode.OneVsOne);
                break;

            case MatchMode.Online_2v2:
                OpenOnlineRoom(OnlineQueueMode.TwoVsTwo);
                break;
        }
    }

    private void OpenOnlineRoom(OnlineQueueMode mode)
    {
        if (onlineRoomPanelController == null)
        {
            Debug.LogError("[MatchCreationController] OnlineRoomPanelController no asignado/no encontrado.");
            return;
        }

        if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
            return;

        PanelTransitionController.EnsureInstance().Transition(() =>
        {
            if (creationContent != null) creationContent.SetActive(false);
            if (blocker != null) blocker.SetActive(false);
            if (panelInputSelection != null) panelInputSelection.SetActive(false);
            onlineRoomPanelController.Open(mode, useTransition: false);
        });
    }

    private void OpenInputSelectionPanel()
    {
        if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
            return;

        PanelTransitionController.EnsureInstance().Transition(() =>
        {
            if (creationContent != null) creationContent.SetActive(true);
            if (panelOnline != null) panelOnline.SetActive(false);
            if (blocker != null) blocker.SetActive(true);
            if (panelInputSelection != null) panelInputSelection.SetActive(true);
        });
    }

    public void CloseInputSelectionPanel()
    {
        if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
            return;

        PanelTransitionController.EnsureInstance().Transition(() =>
        {
            if (panelInputSelection != null) panelInputSelection.SetActive(false);
            if (blocker != null) blocker.SetActive(false);
            if (creationContent != null) creationContent.SetActive(true);
            if (panelOnline != null) panelOnline.SetActive(true);
        });
    }

    // ---------------- Helpers ----------------

    private void SetCreationEnabled(bool enabled)
    {
        if (creationButton != null) creationButton.interactable = enabled;
        if (creationButtonImage != null) creationButtonImage.color = enabled ? creationNativeColor : disabledTint;
    }

    private void DisableOptionElement(string goName)
    {
        var go = FindGO(goName, errorIfMissing: false);
        if (go == null) return;

        ApplyDisabledVisual(goName);

        var opt = go.GetComponent<ModeOptionClick>();
        if (opt != null) Destroy(opt);

        var trigger = go.GetComponent<UnityEngine.EventSystems.EventTrigger>();
        if (trigger != null) trigger.enabled = false;

        var fx = go.GetComponent<UIArcadeButtonFX>();
        if (fx != null) fx.enabled = false;

        var hover = go.GetComponent<UIHoverScaleAndPressTintLegacy>();
        if (hover != null) hover.enabled = false;
    }

    private void ApplyDisabledVisual(string goName)
    {
        var go = FindGO(goName, errorIfMissing: false);
        if (go == null) return;

        var img = go.GetComponent<Image>();
        if (img != null)
        {
            img.raycastTarget = false;
            img.color = new Color(0.35f, 0.35f, 0.35f, 0.55f);
        }
    }

    private ModeOptionClick CreateOption(string goName, MatchMode mode)
    {
        var go = FindGO(goName, errorIfMissing: true);
        if (go == null) return null;

        var img = go.GetComponent<Image>();
        if (img == null)
        {
            Debug.LogError($"[MatchCreationController] '{goName}' no tiene Image.");
            return null;
        }

        img.raycastTarget = true;

        var opt = go.GetComponent<ModeOptionClick>();
        if (opt == null) opt = go.AddComponent<ModeOptionClick>();

        opt.Initialize(this, mode, img, disabledTint);
        return opt;
    }

    private GameObject FindGO(string name, bool errorIfMissing)
    {
        var t = FindTransformDeep(uiRoot, name);
        if (t == null)
        {
            if (errorIfMissing)
                Debug.LogError($"[MatchCreationController] No se encontró '{name}' dentro de '{uiRoot.name}'.");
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