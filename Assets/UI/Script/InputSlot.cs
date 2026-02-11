using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;


public class InputSlot : MonoBehaviour, IDropHandler
{
    [SerializeField] private Image targetImage;

    public InputDeviceType Current { get; private set; } = InputDeviceType.None;

    private InputSelectionController controller;

    private void Awake()
    {
        if (targetImage == null) targetImage = GetComponent<Image>();
        if (targetImage != null) targetImage.raycastTarget = true;
    }

    public void Initialize(InputSelectionController owner)
    {
        controller = owner;
    }

    public void SetDevice(InputDeviceType device, Sprite sprite)
    {
        Current = device;

        if (targetImage == null)
            targetImage = GetComponent<Image>();

        if (targetImage != null && sprite != null)
            targetImage.sprite = sprite;
    }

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
