using UnityEngine;
using UnityEngine.EventSystems; // Para detectar eventos del puntero (mouse)
using UnityEngine.UI;   // Para acceder al componente Image del botón

[RequireComponent(typeof(Image))]
public class UIHoverScaleAndPressTintLegacy : MonoBehaviour,
    IPointerEnterHandler,   // Para detectar cuando el puntero entra en el área del botón
    IPointerExitHandler,    // Para detectar cuando el puntero sale del área del botón
    IPointerDownHandler,    // Para detectar cuando se pulsa el botón
    IPointerUpHandler       // Para detectar cuando se suelta el botón  
{
    [Header("Scale")]
    [SerializeField] private float scaleMultiplier = 1.2f;  // Cuánto aumentar el tamaño al pasar el ratón por encima
    [SerializeField] private float scaleSpeed = 12f;    // Velocidad de la animación de escala

    [Header("Tint")]
    [SerializeField] private Color pressedTint = new Color(0.65f, 0.65f, 0.65f, 1f); // Gris claro para el tintado al pulsar

    private Image img;  //  Referencia al componente Image del botón
    private Vector3 originalScale;  // Escala original del botón
    private Vector3 targetScale;    // Escala a la que animar (puede ser original o aumentada)

    private Color originalColor;    //  Color original del botón
    private bool isPointerInside;   // Para saber si el puntero sigue dentro al soltar

    void Awake()
    {
        img = GetComponent<Image>();

        originalScale = transform.localScale;   // Guardamos la escala original
        targetScale = originalScale; // Guardamos la escala original

        originalColor = img.color; // Guardamos el color original
    }

    void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.deltaTime * scaleSpeed); // Animamos suavemente hacia la escala objetivo
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isPointerInside = true;
        targetScale = originalScale * scaleMultiplier;

        // Asegura que al entrar vuelve al color normal si no está pulsado
        img.color = originalColor;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isPointerInside = false;
        targetScale = originalScale;

        // Al salir SIEMPRE recupera el color original
        img.color = originalColor;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        // Solo tintamos si el click ocurre encima
        img.color = pressedTint;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        // Si el ratón sigue encima, vuelve al color normal
        // (si prefieres que se quede gris un momento, se puede animar)
        if (isPointerInside)
            img.color = originalColor;
        else
            img.color = originalColor;
    }
}
