using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.Networking.Models;
using CapsuleArena.UI;
using CapsuleArena.UI.Networking;
using CapsuleArena.Core.Platform;

/// <summary>
/// PROPÃ“SITO:
/// Orquestador del flujo de selecciÃ³n y creaciÃ³n de partidas dentro de PanelGameCreation.
/// Permite al jugador alternar y elegir modalidades (1vsComputer, 1vs1 Local, 1vs1 Online, 2vs2 Online),
/// gestionando restricciones por plataforma (ej. 1vs1 Local deshabilitado en tÃ¡ctil segÃºn Fase 13.2/13.3,
/// y 1vsComputer deshabilitado para todos temporalmente). Conduce a la selecciÃ³n de perifÃ©ricos locales
/// (PanelInputSelection) o a las salas multijugador online (OnlineRoomPanelController).
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se coloca en el GameObject "PanelGameCreation" dentro de la jerarquÃ­a de UI de la escena de menÃº.
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - uiRoot: Transform raÃ­z de bÃºsqueda (usualmente el propio PanelGameCreation).
/// - onlineRoomPanelController: Referencia al panel de gestiÃ³n de salas multijugador online.
/// - ModeOptionClick: Componentes auxiliares creados o vinculados sobre las imÃ¡genes de cada modo.
/// - MobilePlay: Consulta estÃ¡tica para detectar si la plataforma es mÃ³vil o tÃ¡ctil.
/// </summary>
public class MatchCreationController : MonoBehaviour
{
    /// <summary>
    /// Tipos de partida seleccionables desde el menÃº de creaciÃ³n.
    /// </summary>
    public enum MatchMode
    {
        None,
        Local_1vComputer,
        Local_1v1,
        Online_1v1,
        Online_2v2
    }

    [Header("Root donde buscar (PanelGameCreation recomendado)")]
    [Tooltip("Transform raÃ­z para la resoluciÃ³n automÃ¡tica de contenedores.")]
    [SerializeField] private Transform uiRoot;

    [Header("UI Containers (names)")]
    [Tooltip("Nombre del contenedor con los paneles de selecciÃ³n local y online.")]
    [SerializeField] private string creationContentName = "PanelCreationContent";
    [Tooltip("Nombre del bloqueador de fondo cuando se abre la selecciÃ³n de inputs.")]
    [SerializeField] private string blockerName = "PanelBlocker";
    [Tooltip("Nombre del panel de configuraciÃ³n de perifÃ©ricos locales.")]
    [SerializeField] private string panelInputSelectionName = "PanelInputSelection";

    [Header("Buttons (names)")]
    [Tooltip("Nombre del botÃ³n para confirmar y avanzar con la creaciÃ³n.")]
    [SerializeField] private string creationButtonName = "CreationButton";
    [Tooltip("Nombre del botÃ³n para retroceder desde la selecciÃ³n de inputs.")]
    [SerializeField] private string returnInputButtonName = "ReturnPanelInputButton";

    [Header("Mode panels (names)")]
    [Tooltip("Nombre del subpanel que agrupa las opciones de juego local.")]
    [SerializeField] private string panelLocalName = "PanelCreationLocal";
    [Tooltip("Nombre del subpanel que agrupa las opciones de juego online.")]
    [SerializeField] private string panelOnlineName = "PanelCreationOnline";

    [Header("Mode images (names)")]
    [Tooltip("Nombre del GameObject de la opciÃ³n 1 vs MÃ¡quina.")]
    [SerializeField] private string img1vComputerName = "Image1vsComputer";
    [Tooltip("Nombre del GameObject de la opciÃ³n 1 vs 1 Local.")]
    [SerializeField] private string imgLocal1v1Name = "Image1vs1";
    [Tooltip("Nombre del GameObject de la opciÃ³n 1 vs 1 Online.")]
    [SerializeField] private string imgOnline1v1Name = "Image1vs1Online";
    [Tooltip("Nombre del GameObject de la opciÃ³n 2 vs 2 Online.")]
    [SerializeField] private string imgOnline2v2Name = "Image2vs2Online";

    [Header("Tint")]
    [Tooltip("Tinte de color aplicado a las opciones deshabilitadas o no seleccionadas.")]
    [SerializeField] private Color disabledTint = new Color(0.5f, 0.5f, 0.5f, 1f);

    [Header("Online Room Panel")]
    [Tooltip("Referencia al controlador del panel de sala online.")]
    [SerializeField] private OnlineRoomPanelController onlineRoomPanelController;
    [Tooltip("Nombre del GameObject del panel de sala online para resoluciÃ³n automÃ¡tica.")]
    [SerializeField] private string panelOnlineRoomName = "PanelOnlineRoom";

    // Contenedores UI
    private GameObject creationContent;
    private GameObject blocker;
    private GameObject panelInputSelection;

    // Paneles de modo
    private GameObject panelLocal;
    private GameObject panelOnline;

    // BotÃ³n de creaciÃ³n
    private Button creationButton;
    private Image creationButtonImage;
    private Color creationNativeColor;

    private Button returnInputButton;

    // Opciones clickeables de modo
    private ModeOptionClick opt1vComputer;
    private ModeOptionClick optLocal1v1;
    private ModeOptionClick optOnline1v1;
    private ModeOptionClick optOnline2v2;

    private MatchMode selectedMode = MatchMode.None;

    /// <summary>
    /// Resuelve las referencias a los subpaneles, botones y opciones de modo.
    /// Aplica las reglas de deshabilitaciÃ³n de plataformas (1vsComputer desactivado globalmente,
    /// 1vs1 Local desactivado exclusivamente en tÃ¡ctil/mÃ³vil).
    /// </summary>
    private void Awake()
    {
        if (uiRoot == null) uiRoot = transform;

        // Contenedores
        creationContent = FindGO(creationContentName, errorIfMissing: true);
        blocker = FindGO(blockerName, errorIfMissing: false);
        panelInputSelection = FindGO(panelInputSelectionName, errorIfMissing: true);

        if (blocker != null) blocker.SetActive(false);
        if (panelInputSelection != null) panelInputSelection.SetActive(false);

        // Paneles dentro del contenido
        panelLocal = FindGO(panelLocalName, errorIfMissing: true);
        panelOnline = FindGO(panelOnlineName, errorIfMissing: true);

        // Localizar OnlineRoomPanelController si no estÃ¡ asignado en Inspector
        if (onlineRoomPanelController == null)
        {
            var panelOnlineRoomGO = FindGO(panelOnlineRoomName, errorIfMissing: false);
            if (panelOnlineRoomGO != null)
                onlineRoomPanelController = panelOnlineRoomGO.GetComponent<OnlineRoomPanelController>();
        }

        // BotÃ³n de creaciÃ³n principal
        var creationGO = FindGO(creationButtonName, errorIfMissing: true);
        if (creationGO != null)
        {
            creationButton = creationGO.GetComponent<Button>();
            creationButtonImage = creationGO.GetComponent<Image>();

            if (creationButton == null)
                Debug.LogError($"[MatchCreationController] '{creationButtonName}' NO tiene Button. AÃ±Ã¡delo en el Inspector.");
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

        // BotÃ³n de retorno desde selecciÃ³n de perifÃ©ricos (usa UIImageClick)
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
            Debug.LogWarning($"[MatchCreationController] No se encontrÃ³ '{returnInputButtonName}'.");
        }

        // Opciones de modo:
        // 1vsComputer: Desactivado y en gris para todos (Windows y Android) hasta despuÃ©s del TFG
        DisableOptionElement(img1vComputerName);
        opt1vComputer = null;

        // 1vs1 Local: Desactivado y en gris SOLO en Android / MÃ³vil (Fase 13.2)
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

    /// <summary>
    /// Restablece el estado de selecciÃ³n a ninguno, oculta paneles secundarios y desactiva el botÃ³n de creaciÃ³n.
    /// </summary>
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

        // Asegurar OnlineRoom cerrado al resetear
        if (onlineRoomPanelController != null && onlineRoomPanelController.gameObject.activeSelf)
            onlineRoomPanelController.gameObject.SetActive(false);

        SetCreationEnabled(false);
    }

    /// <summary>
    /// Invocado por un ModeOptionClick al pulsar sobre una imagen de modo.
    /// Valida que el modo estÃ© habilitado y abre el panel correspondiente si procede.
    /// </summary>
    /// <param name="mode">Modo de juego seleccionado.</param>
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
    /// Punto de entrada para EventTrigger directo en Image1vs1 (PanelCreationLocal).
    /// </summary>
    public void OpenLocal1v1()
    {
        if (MobilePlay.IsTouchPlay)
            return;

        NotifySelected(MatchMode.Local_1v1);
    }

    /// <summary>
    /// Punto de entrada para EventTrigger de Image1vs1Online / Image2vs2Online.
    /// Oculta PanelCreationContent antes de abrir la sala online.
    /// </summary>
    /// <param name="mode">Modalidad de cola online (1vs1 o 2vs2).</param>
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

    /// <summary>
    /// Muestra el contenido de selecciÃ³n de partidas.
    /// </summary>
    public void ShowCreationContent()
    {
        if (creationContent != null)
            creationContent.SetActive(true);
        if (panelOnline != null)
            panelOnline.SetActive(true);
    }

    /// <summary>
    /// Oculta el contenedor de selecciÃ³n de partidas al abrir un subpanel como salas online.
    /// </summary>
    public void HideCreationContent()
    {
        if (creationContent != null)
            creationContent.SetActive(false);
    }

    /// <summary>
    /// Callback del botÃ³n principal de creaciÃ³n cuando se pulsa.
    /// </summary>
    private void OnCreationPressed()
    {
        if (selectedMode == MatchMode.None) return;

        switch (selectedMode)
        {
            case MatchMode.Local_1v1:
                OpenInputSelectionPanel();
                break;

            case MatchMode.Local_1vComputer:
                Debug.LogWarning("[MatchCreationController] 1vsComputer aÃºn no implementado.");
                break;

            case MatchMode.Online_1v1:
                OpenOnlineRoom(OnlineQueueMode.OneVsOne);
                break;

            case MatchMode.Online_2v2:
                OpenOnlineRoom(OnlineQueueMode.TwoVsTwo);
                break;
        }
    }

    /// <summary>
    /// Abre la sala online configurada con la modalidad seleccionada utilizando transiciones suaves.
    /// </summary>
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

    /// <summary>
    /// Abre el panel de selecciÃ³n de perifÃ©ricos para partido local 1vs1.
    /// </summary>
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

    /// <summary>
    /// Cierra el panel de selecciÃ³n de inputs y regresa a la vista de selecciÃ³n de modo de juego.
    /// </summary>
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

    /// <summary>
    /// Habilita o deshabilita el botÃ³n de confirmaciÃ³n de creaciÃ³n y actualiza su color.
    /// </summary>
    private void SetCreationEnabled(bool enabled)
    {
        if (creationButton != null) creationButton.interactable = enabled;
        if (creationButtonImage != null) creationButtonImage.color = enabled ? creationNativeColor : disabledTint;
    }

    /// <summary>
    /// Desactiva todos los componentes interactivos de una opciÃ³n de modo (ModeOptionClick, EventTrigger, FX).
    /// </summary>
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

    /// <summary>
    /// Aplica el tinte grisÃ¡ceo y desactiva el raycastTarget para una opciÃ³n inhabilitada.
    /// </summary>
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

    /// <summary>
    /// Fabrica y configura el componente ModeOptionClick sobre la imagen de una modalidad.
    /// </summary>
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

    /// <summary>
    /// Encuentra un GameObject hijo por nombre recursivamente bajo uiRoot.
    /// </summary>
    private GameObject FindGO(string name, bool errorIfMissing)
    {
        var t = FindTransformDeep(uiRoot, name);
        if (t == null)
        {
            if (errorIfMissing)
                Debug.LogError($"[MatchCreationController] No se encontrÃ³ '{name}' dentro de '{uiRoot.name}'.");
            return null;
        }
        return t.gameObject;
    }

    /// <summary>
    /// BÃºsqueda recursiva en profundidad por nombre de Transform.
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