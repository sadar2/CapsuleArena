using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class UIImageClick : MonoBehaviour, IPointerClickHandler
{
    private System.Action _onClick;
    private Image _img;

    private void Awake()
    {
        _img = GetComponent<Image>();
        if (_img != null) _img.raycastTarget = true;
    }

    public void Bind(System.Action onClick)
    {
        _onClick = onClick;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        _onClick?.Invoke();
    }
}
