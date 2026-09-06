using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PROPÃ“SITO:
/// Representa el slot receptor de un jugador (Jugador 1 o Jugador 2) en la pantalla de
/// configuraciÃ³n local. Implementa IDropHandler para recibir el icono arrastrado desde la paleta
/// de dispositivos (DraggableDeviceIcon) y delega la asignaciÃ³n a InputSelectionController.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se coloca en los GameObjects "Player1Slot" y "Player2Slot" dentro del panel PanelInputSelection.
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - targetImage: Componente Image del slot donde se muestra el sprite del dispositivo asignado.
/// - InputSelectionController: Propietario que valida y coordina los dispositivos libres.
/// </summary>
public class InputSlot : MonoBehaviour, IDropHandler
{
    [Tooltip("Componente Image que muestra el sprite del dispositivo asignado.")]
    [SerializeField] private Image targetImage;

    /// <summary>Tipo de dispositivo actualmente ocupando este slot.</summary>
    public InputDeviceType Current { get; private set; } = InputDeviceType.None;

    /// <summary>Controlador de la pantalla de selecciÃ³n de inputs.</summary>
    private InputSelectionController controller;

    /// <summary>
    /// Asegura que el Image tenga activo raycastTarget para poder capturar eventos de Drop.
    /// </summary>
    private void Awake()
    {
        if (targetImage == null) targetImage = GetComponent<Image>();
        if (targetImage != null) targetImage.raycastTarget = true;
    }

    /// <summary>
    /// Vincula el slot a su controlador superior.
    /// </summary>
    public void Initialize(InputSelectionController owner)
    {
        controller = owner;
    }

    /// <summary>
    /// Asigna el tipo de dispositivo y actualiza el sprite visible en el slot.
    /// </summary>
    /// <param name="device">Dispositivo a vincular (Teclado, Mando o Ninguno).</param>
    /// <param name="sprite">Sprite grÃ¡fico representativo.</param>
    public void SetDevice(InputDeviceType device, Sprite sprite)
    {
        Current = device;

        if (targetImage == null)
            targetImage = GetComponent<Image>();

        if (targetImage != null && sprite != null)
            targetImage.sprite = sprite;
    }

    /// <summary>
    /// Callback de Unity EventSystem cuando un objeto que se arrastra se suelta sobre este slot.
    /// Identifica el DraggableDeviceIcon y solicita a InputSelectionController la asignaciÃ³n.
    /// </summary>
    public void OnDrop(PointerEventData eventData)
    {
        Debug.Log($"[InputSlot] OnDrop EN {name}");

        if (eventData.pointerDrag == null)
        {
            Debug.Log("[InputSlot] pointerDrag es NULL");
            return;
        }

        Debug.Log($"[InputSlot] pointerDrag = {eventData.pointerDrag.name}");

        var draggable = eventData.pointerDrag.GetComponent<DraggableDeviceIcon>();

        if (draggable == null)
        {
            Debug.Log("[InputSlot] pointerDrag NO tiene DraggableDeviceIcon");
            return;
        }

        Debug.Log($"[InputSlot] DeviceType = {draggable.DeviceType}");

        controller.TryAssignDevice(this, draggable.DeviceType);
        draggable.NotifyDropped();
    }
}