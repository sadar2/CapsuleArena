/*using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DraggableDeviceIcon : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Device Type")]
    [SerializeField] private InputDeviceType deviceType = InputDeviceType.None;
    public InputDeviceType DeviceType => deviceType;

    [Header("Ghost Visual")]
    [SerializeField] private float ghostScale = 0.5f;
    [SerializeField] private float ghostAlpha = 0.85f;

    private RectTransform _rect;
    private Canvas _rootCanvas;
    private Image _sourceImage;
    private CanvasGroup _cg;

    private GameObject _ghost;

    private void Awake()
    {
        Cache();
    }

    private void Cache()
    {
        if (_rect == null) _rect = GetComponent<RectTransform>();
        if (_sourceImage == null) _sourceImage = GetComponent<Image>();
        if (_rootCanvas == null) _rootCanvas = GetComponentInParent<Canvas>();

        if (_cg == null)
        {
            _cg = GetComponent<CanvasGroup>();
            if (_cg == null) _cg = gameObject.AddComponent<CanvasGroup>();
        }
    }

    public void SetInteractable(bool interactable, Color tint)
    {
        Cache();

        _cg.interactable = interactable;
        _cg.blocksRaycasts = interactable;

        if (_sourceImage != null)
            _sourceImage.color = tint;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        Cache();

        if (!_cg.interactable) return;
        if (deviceType == InputDeviceType.None) return;

        CreateGhost();
        _cg.blocksRaycasts = false; // permitir drop
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_ghost != null)
            _ghost.transform.position = eventData.position;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        Cache();
        _cg.blocksRaycasts = _cg.interactable;
        DestroyGhost();
    }

    // Compatibilidad con InputSlot
    public void NotifyDropped()
    {
        Cache();
        _cg.blocksRaycasts = _cg.interactable;
        DestroyGhost();
    }

    private void CreateGhost()
    {
        if (_rootCanvas == null || _sourceImage == null || _rect == null) return;

        DestroyGhost();

        _ghost = new GameObject("DragGhost_" + name);
        _ghost.transform.SetParent(_rootCanvas.transform, false);

        var ghostRect = _ghost.AddComponent<RectTransform>();
        var ghostImage = _ghost.AddComponent<Image>();

        ghostImage.sprite = _sourceImage.sprite;
        ghostImage.raycastTarget = false;
        ghostImage.color = new Color(1f, 1f, 1f, ghostAlpha);

        ghostRect.sizeDelta = _rect.sizeDelta;
        ghostRect.localScale = Vector3.one * ghostScale;
        ghostRect.position = _rect.position;
    }

    private void DestroyGhost()
    {
        if (_ghost != null) Destroy(_ghost);
        _ghost = null;
    }
}*/
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DraggableDeviceIcon : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [SerializeField] private InputDeviceType deviceType = InputDeviceType.None;
    public InputDeviceType DeviceType => deviceType;

    [Header("Ghost Visual")]
    [SerializeField] private float ghostScale = 0.5f;
    [SerializeField] private float ghostAlpha = 0.85f;

    private RectTransform rectTransform;
    private Canvas rootCanvas;
    private Image sourceImage;
    private CanvasGroup cg;

    private GameObject ghost;

    private void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        rootCanvas = GetComponentInParent<Canvas>();
        sourceImage = GetComponent<Image>();

        cg = GetComponent<CanvasGroup>();
        if (cg == null) cg = gameObject.AddComponent<CanvasGroup>();
    }

    public void SetInteractable(bool interactable, Color tint)
    {
        if (cg == null) cg = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();

        cg.interactable = interactable;
        cg.blocksRaycasts = interactable;

        if (sourceImage != null)
            sourceImage.color = tint;
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (cg == null || !cg.interactable) return;
        if (deviceType == InputDeviceType.None) return;

        CreateGhost();
        cg.blocksRaycasts = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (ghost != null)
            ghost.transform.position = eventData.position;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (cg != null) cg.blocksRaycasts = cg.interactable;
        DestroyGhost();
    }

    public void NotifyDropped()
    {
        if (cg != null) cg.blocksRaycasts = cg.interactable;
        DestroyGhost();
    }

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

    private void DestroyGhost()
    {
        if (ghost != null) Destroy(ghost);
        ghost = null;
    }
}

