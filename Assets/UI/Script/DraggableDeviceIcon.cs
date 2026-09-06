using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PROPÃ“SITO:
/// Permite arrastrar un perifÃ©rico de control (Teclado o Mando) desde la paleta central
/// hasta los slots de los jugadores (InputSlot). Crea un clon visual flotante ("ghost")
/// mientras se arrastra y gestiona el bloqueo de raycasts para permitir el evento Drop.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se coloca en los iconos de la paleta en PanelInputSelection ("KeyboardIcon", "GamepadIcon").
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - deviceType: Tipo de perifÃ©rico que representa este icono arrastrable.
/// - ghostScale / ghostAlpha: Escala y opacidad del clon visual que sigue al cursor durante el arrastre.
/// - CanvasGroup: Requerido para alternar interactividad y permitir que los raycasts pasen al slot receptor.
/// </summary>
public class DraggableDeviceIcon : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Device Type")]
    [Tooltip("Tipo de dispositivo de entrada que representa este icono.")]
    [SerializeField] private InputDeviceType deviceType = InputDeviceType.None;
    public InputDeviceType DeviceType => deviceType;

    [Header("Ghost Visual")]
    [Tooltip("Escala relativa del icono clonado durante el arrastre.")]
    [SerializeField] private float ghostScale = 0.5f;
    [Tooltip("Nivel de transparencia del icono clonado durante el arrastre.")]
    [SerializeField] private float ghostAlpha = 0.85f;

    private RectTransform rectTransform;
    private Canvas rootCanvas;
    private Image sourceImage;
    private CanvasGroup cg;

    private GameObject ghost;

    /// <summary>
    /// Obtiene componentes necesarios y asegura la presencia de CanvasGroup.
    /// </summary>
    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        rootCanvas = GetComponentInParent<Canvas>();
        sourceImage = GetComponent<Image>();

        cg = GetComponent<CanvasGroup>();
        if (cg == null) cg = gameObject.AddComponent<CanvasGroup>();
    }

    /// <summary>
    /// Activa o desactiva la capacidad de arrastre del icono y ajusta su color de tinte.
    /// Invocado por InputSelectionController cuando un dispositivo (ej. Teclado) ya estÃ¡ agotado.
    /// </summary>
    public void SetInteractable(bool interactable, Color tint)
    {
        if (cg == null) cg = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();

        cg.interactable = interactable;
        cg.blocksRaycasts = interactable;

        if (sourceImage != null)
            sourceImage.color = tint;
    }

    /// <summary>
    /// Se dispara al iniciar el arrastre. Crea el objeto fantasma y desactiva blocksRaycasts
    /// para permitir que los slots inferiores detecten el evento OnDrop.
    /// </summary>
    public void OnBeginDrag(PointerEventData eventData)
    {
        if (cg == null || !cg.interactable) return;
        if (deviceType == InputDeviceType.None) return;

        CreateGhost();
        cg.blocksRaycasts = false;
    }

    /// <summary>
    /// Actualiza la posiciÃ³n del fantasma siguiendo el cursor del ratÃ³n o el dedo.
    /// </summary>
    public void OnDrag(PointerEventData eventData)
    {
        if (ghost != null)
            ghost.transform.position = eventData.position;
    }

    /// <summary>
    /// Se dispara al soltar el arrastre en cualquier parte. Restablece el raycast y destruye el fantasma.
    /// </summary>
    public void OnEndDrag(PointerEventData eventData)
    {
        if (cg != null) cg.blocksRaycasts = cg.interactable;
        DestroyGhost();
    }

    /// <summary>
    /// NotificaciÃ³n explÃ­cita invocada por InputSlot tras un Drop exitoso para limpiar el fantasma.
    /// </summary>
    public void NotifyDropped()
    {
        if (cg != null) cg.blocksRaycasts = cg.interactable;
        DestroyGhost();
    }

    /// <summary>
    /// Instancia una copia visual temporal del icono como hijo directo del Canvas raÃ­z.
    /// </summary>
    private void CreateGhost()
    {
        if (rootCanvas == null || sourceImage == null || rectTransform == null) return;

        DestroyGhost();

        ghost = new GameObject("DragGhost_" + name);
        ghost.transform.SetParent(rootCanvas.transform, false);

        var ghostRect = ghost.AddComponent<RectTransform>();
        var ghostImage = ghost.AddComponent<Image>();

        ghostImage.sprite = sourceImage.sprite;
        ghostImage.raycastTarget = false;
        ghostImage.color = new Color(1f, 1f, 1f, ghostAlpha);

        ghostRect.sizeDelta = rectTransform.sizeDelta;
        ghostRect.localScale = Vector3.one * ghostScale;
        ghostRect.position = rectTransform.position;
    }

    /// <summary>
    /// Destruye el objeto fantasma temporal si existe.
    /// </summary>
    private void DestroyGhost()
    {
        if (ghost != null) Destroy(ghost);
        ghost = null;
    }
}