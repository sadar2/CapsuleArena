using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Arcade button FX compatible con Image y RawImage.
/// </summary>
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

    private Graphic graphic;
    private Vector3 originalScale;
    private Vector3 targetScale;
    private Color originalColor;
    private bool pointerInside;

    private void Awake()
    {
        graphic = GetComponent<Graphic>();
        if (graphic == null)
        {
            Debug.LogWarning(
                $"[{nameof(UIArcadeButtonFX)}] Sin Graphic (Image/RawImage) en '{name}'. Desactivado.",
                this);
            enabled = false;
            return;
        }

        originalScale = transform.localScale;
        targetScale = originalScale;
        originalColor = graphic.color;
    }

    private void Update()
    {
        transform.localScale = Vector3.Lerp(
            transform.localScale,
            targetScale,
            Time.deltaTime * scaleSpeed
        );
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (graphic == null) return;
        pointerInside = true;
        targetScale = originalScale * hoverScale;
        graphic.color = originalColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (graphic == null) return;
        pointerInside = false;
        targetScale = originalScale;
        graphic.color = originalColor;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (graphic == null) return;
        targetScale = originalScale * pressedScale;
        graphic.color = pressedTint;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (graphic == null) return;
        graphic.color = originalColor;
        targetScale = pointerInside ? originalScale * hoverScale : originalScale;
    }
}
