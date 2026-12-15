using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PROPÃ“SITO:
/// Efecto de botÃ³n tipo arcade para elementos de menÃº (Image o RawImage). Al posar el cursor,
/// agranda el botÃ³n (hoverScale); al presionar, encoge el botÃ³n (pressedScale) y aplica un tinte
/// oscuro. Al soltar, comprueba si el puntero sigue dentro para volver a la escala de hover
/// o restablecer la escala original en reposo.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se asigna en los GameObjects de botones o selecciones de modo en los menÃºs de CapsuleArena
/// (ej. "Image1vs1", "Image1vs1Online", etc.).
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - Graphic: Requiere un componente Image o RawImage en el mismo GameObject.
/// - hoverScale: Escala al posar el cursor (1.2x por defecto).
/// - pressedScale: Escala al apretar el botÃ³n (0.9x por defecto).
/// - scaleSpeed: Velocidad de transiciÃ³n Lerp.
/// - pressedTint: Color de sombreado durante la pulsaciÃ³n.
/// </summary>
public class UIArcadeButtonFX : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("Scale")]
    [Tooltip("Escala alcanzada al posar el cursor sobre el botÃ³n.")]
    [SerializeField] private float hoverScale = 1.2f;
    [Tooltip("Escala alcanzada al mantener presionado el botÃ³n.")]
    [SerializeField] private float pressedScale = 0.9f;
    [Tooltip("Velocidad de interpolaciÃ³n Lerp para la animaciÃ³n de tamaÃ±o.")]
    [SerializeField] private float scaleSpeed = 15f;

    [Header("Color")]
    [Tooltip("Tinte de sombreado aplicado durante la pulsaciÃ³n.")]
    [SerializeField] private Color pressedTint = new Color(0.6f, 0.6f, 0.6f, 1f);

    private Graphic graphic;
    private Vector3 originalScale;
    private Vector3 targetScale;
    private Color originalColor;
    private bool pointerInside;

    /// <summary>
    /// Cachea el componente grÃ¡fico y las referencias base de tamaÃ±o y color.
    /// </summary>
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

    /// <summary>
    /// Interpola la escala local de forma fluida hacia targetScale en cada fotograma.
    /// </summary>
    private void Update()
    {
        transform.localScale = Vector3.Lerp(
            transform.localScale,
            targetScale,
            Time.unscaledDeltaTime * scaleSpeed
        );
    }

    /// <summary>
    /// Al entrar el puntero, marca pointerInside como true y fija la escala de hover.
    /// </summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (graphic == null) return;
        pointerInside = true;
        targetScale = originalScale * hoverScale;
        graphic.color = originalColor;
    }

    /// <summary>
    /// Al salir el puntero, restablece la escala normal de reposo.
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        if (graphic == null) return;
        pointerInside = false;
        targetScale = originalScale;
        graphic.color = originalColor;
    }

    /// <summary>
    /// Al presionar con el ratÃ³n o toque, encoge el elemento y aplica el color de presiÃ³n.
    /// </summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (graphic == null) return;
        targetScale = originalScale * pressedScale;
        graphic.color = pressedTint;
    }

    /// <summary>
    /// Al levantar la pulsaciÃ³n, restaura el color y ajusta la escala segÃºn si el cursor sigue dentro.
    /// </summary>
    public void OnPointerUp(PointerEventData eventData)
    {
        if (graphic == null) return;
        graphic.color = originalColor;
        targetScale = pointerInside ? originalScale * hoverScale : originalScale;
    }
}