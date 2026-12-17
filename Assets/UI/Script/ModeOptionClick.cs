using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PROPÓSITO:
/// Convierte un elemento gráfico de UI (Image) en una opción seleccionable dentro del menú
/// de creación de partida. Detecta clicks del puntero (IPointerClickHandler) y notifica
/// a MatchCreationController, actualizando visualmente el tinte para indicar si está seleccionada.
/// 
/// DÓNDE SE COLOCA (UNITY):
/// Se adjunta dinámicamente o por Inspector a los GameObjects que representan los modos de juego:
/// "Image1vsComputer", "Image1vs1", "Image1vs1Online", "Image2vs2Online".
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - targetImage: Componente Image cuyo color cambia entre activo y tintado.
/// - MatchCreationController: Propietario al que se notifica la selección.
/// </summary>
public class ModeOptionClick : MonoBehaviour, IPointerClickHandler
{
    [Tooltip("Componente Image que recibe el cambio de color.")]
    [SerializeField] private Image targetImage;

    private MatchCreationController controller;
    private MatchCreationController.MatchMode mode;

    private Color nativeColor;
    private Color disabledTint;

    /// <summary>
    /// Inicializa la opción de modo con su controlador propietario, el modo que representa,
    /// la imagen objetivo y el color atenuado cuando no está seleccionado.
    /// </summary>
    public void Initialize(MatchCreationController owner,
                           MatchCreationController.MatchMode m,
                           Image img,
                           Color tint)
    {
        controller = owner;
        mode = m;
        targetImage = img;
        disabledTint = tint;

        nativeColor = targetImage != null ? targetImage.color : Color.white;
        SetSelected(false);
    }

    /// <summary>
    /// Detecta el clic del usuario y notifica a MatchCreationController para cambiar la selección.
    /// </summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (controller == null)
        {
            Debug.LogError($"[ModeOptionClick] Sin MatchCreationController en '{name}'.");
            return;
        }

        controller.NotifySelected(mode);
    }

    /// <summary>
    /// Modifica el color de la imagen según si la opción está activa o deseleccionada.
    /// </summary>
    /// <param name="selected">True para aplicar el color original, False para aplicar el tinte desactivado.</param>
    public void SetSelected(bool selected)
    {
        if (targetImage == null) return;
        targetImage.color = selected ? nativeColor : disabledTint;
    }
}