using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PROPÃ“SITO:
/// Proporciona retroalimentaciÃ³n visual interactiva (hover y presiÃ³n) para elementos UI
/// que posean un componente Graphic (Image o RawImage). Al pasar el cursor por encima (hover),
/// interpola la escala suavemente hacia un factor ampliado. Al mantener pulsado (press),
/// aplica un tinte oscuro, restableciendo los valores originales al liberar o retirar el cursor.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se adjunta directamente a cualquier elemento grÃ¡fico interactivo de la interfaz (botones,
/// pestaÃ±as, iconos) en los Canvas de menÃºs.
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - Graphic: Requiere un componente derivado de Graphic (Image o RawImage) en el mismo GameObject.
/// - scaleMultiplier: Factor de escala al pasar el ratÃ³n (por defecto 1.2x).
/// - scaleSpeed: Velocidad de interpolaciÃ³n Lerp para el cambio de tamaÃ±o.
/// - pressedTint: Color de atenuaciÃ³n al presionar el elemento.
/// </summary>
public class UIHoverScaleAndPressTintLegacy : MonoBehaviour,
    IPointerEnterHandler,
    IPointerExitHandler,
    IPointerDownHandler,
    IPointerUpHandler
{
    [Header("Scale")]
    [Tooltip("Multiplicador de escala al posicionar el cursor sobre el elemento.")]
    [SerializeField] private float scaleMultiplier = 1.2f;
    [Tooltip("Velocidad de interpolaciÃ³n hacia la escala objetivo.")]
    [SerializeField] private float scaleSpeed = 12f;

    [Header("Tint")]
    [Tooltip("Color de tinte aplicado mientras se mantiene presionado el elemento.")]
    [SerializeField] private Color pressedTint = new Color(0.65f, 0.65f, 0.65f, 1f);

    private Graphic graphic;
    private Vector3 originalScale;
    private Vector3 targetScale;
    private Color originalColor;

    /// <summary>
    /// Cachea el componente grÃ¡fico y almacena la escala y color iniciales.
    /// Si no existe un Graphic, deshabilita el componente para prevenir errores.
    /// </summary>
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

    /// <summary>
    /// Interpola la escala local de manera continua hacia targetScale.
    /// </summary>
    private void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.deltaTime * scaleSpeed);
    }

    /// <summary>
    /// Al entrar el puntero, amplÃ­a la escala objetivo manteniendo el color original.
    /// </summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (graphic == null) return;
        targetScale = originalScale * scaleMultiplier;
        graphic.color = originalColor;
    }

    /// <summary>
    /// Al salir el puntero, restaura la escala y el color originales.
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        if (graphic == null) return;
        targetScale = originalScale;
        graphic.color = originalColor;
    }

    /// <summary>
    /// Al presionar, aplica el tinte oscuro de presiÃ³n.
    /// </summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (graphic == null) return;
        graphic.color = pressedTint;
    }

    /// <summary>
    /// Al soltar la pulsaciÃ³n, restaura el color base del elemento grÃ¡fico.
    /// </summary>
    public void OnPointerUp(PointerEventData eventData)
    {
        if (graphic == null) return;
        graphic.color = originalColor;
    }
}