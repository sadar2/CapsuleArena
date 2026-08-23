using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hover/press FX para botones con Image o RawImage.
/// </summary>
public class UIHoverScaleAndPressTintLegacy : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("Scale")]
    [SerializeField] private float scaleMultiplier = 1.2f;
    [SerializeField] private float scaleSpeed = 12f;

    [Header("Tint")]
    [SerializeField] private Color pressedTint = new Color(0.65f, 0.65f, 0.65f, 1f);

    private Graphic graphic;
    private Vector3 originalScale;
    private Vector3 targetScale;
    private Color originalColor;

    private void Awake()
    {
        graphic = GetComponent<Graphic>();
        if (graphic == null)
        {
            Debug.LogWarning(
                $"[{nameof(UIHoverScaleAndPressTintLegacy)}] Sin Graphic (Image/RawImage) en '{name}'. Desactivado.",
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
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.deltaTime * scaleSpeed);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (graphic == null) return;
        targetScale = originalScale * scaleMultiplier;
        graphic.color = originalColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (graphic == null) return;
        targetScale = originalScale;
        graphic.color = originalColor;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (graphic == null) return;
        graphic.color = pressedTint;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (graphic == null) return;
        graphic.color = originalColor;
    }
}
