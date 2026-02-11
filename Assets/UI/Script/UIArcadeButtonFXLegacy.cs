using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class UIArcadeButtonFX : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("Scale")]
    [SerializeField] private float hoverScale = 1.2f;
    [SerializeField] private float pressedScale = 0.9f;
    [SerializeField] private float scaleSpeed = 15f;

    [Header("Color")]
    [SerializeField] private Color pressedTint = new Color(0.6f, 0.6f, 0.6f, 1f);

    private Image image;
    private Vector3 originalScale;
    private Vector3 targetScale;
    private Color originalColor;

    private bool pointerInside;

    void Awake()
    {
        image = GetComponent<Image>();
        originalScale = transform.localScale;
        targetScale = originalScale;
        originalColor = image.color;
    }

    void Update()
    {
        transform.localScale = Vector3.Lerp(
            transform.localScale,
            targetScale,
            Time.deltaTime * scaleSpeed
        );
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
        targetScale = originalScale * hoverScale;
        image.color = originalColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        targetScale = originalScale;
        image.color = originalColor;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        targetScale = originalScale * pressedScale;
        image.color = pressedTint;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        image.color = originalColor;

        if (pointerInside)
            targetScale = originalScale * hoverScale;
        else
            targetScale = originalScale;
    }
}
