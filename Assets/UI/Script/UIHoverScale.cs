using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PROPÃ“SITO:
/// Proporciona retroalimentaciÃ³n visual interactiva (hover y presiÃ³n) para elementos UI
/// que posean un componente Graphic (Image o RawImage). Al pasar el cursor por encima (hover),
/// interpola la escala suavemente hacia un factor ampliado. Al retirar el cursor, vuelve al
/// tamaño original. Al mantener pulsado (press), aplica un tinte oscuro y lo retira al soltar,
/// sin pisar el color de selección que otros paneles cambian en runtime.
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
    private Color colorBeforePress;
    private bool pressed;
    private bool ready;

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
        colorBeforePress = graphic.color;
        ready = true;
    }

    /// <summary>
    /// Interpola la escala local de manera continua hacia targetScale.
    /// Usa tiempo no escalado para que el feedback siga visible con la partida en pausa.
    /// </summary>
    private void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * scaleSpeed);
    }

    /// <summary>
    /// Si el control se desactiva a media animación, devuelve tamaño y color de antes de pulsar.
    /// </summary>
    private void OnDisable()
    {
        if (!ready) return;
        targetScale = originalScale;
        transform.localScale = originalScale;
        if (pressed && graphic != null)
        {
            graphic.color = colorBeforePress;
            pressed = false;
        }
    }

    /// <summary>
    /// Al entrar el puntero, amplía la escala objetivo. No pisa el color de selección del botón.
    /// </summary>
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (graphic == null) return;
        targetScale = originalScale * scaleMultiplier;
    }

    /// <summary>
    /// Al salir el puntero, restaura la escala. El color solo vuelve si la pulsación sigue activa.
    /// </summary>
    public void OnPointerExit(PointerEventData eventData)
    {
        if (graphic == null) return;
        targetScale = originalScale;
        if (!pressed) return;
        graphic.color = colorBeforePress;
        pressed = false;
    }

    /// <summary>
    /// Al presionar, aplica el tinte oscuro de presión guardando el color previo.
    /// </summary>
    public void OnPointerDown(PointerEventData eventData)
    {
        if (graphic == null) return;
        colorBeforePress = graphic.color;
        pressed = true;
        graphic.color = pressedTint;
    }

    /// <summary>
    /// Al soltar la pulsación, restaura el color que tenía el gráfico justo antes de pulsar.
    /// </summary>
    public void OnPointerUp(PointerEventData eventData)
    {
        if (graphic == null) return;
        if (!pressed) return;
        graphic.color = colorBeforePress;
        pressed = false;
    }
}