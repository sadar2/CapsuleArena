using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PROPÃ“SITO:
/// Convierte un elemento grÃ¡fico de UI (Image) en una opciÃ³n seleccionable dentro del menÃº
/// de creaciÃ³n de partida. Detecta clicks del puntero (IPointerClickHandler) y notifica
/// a MatchCreationController, actualizando visualmente el tinte para indicar si estÃ¡ seleccionada.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se adjunta dinÃ¡micamente o por Inspector a los GameObjects que representan los modos de juego:
/// "Image1vsComputer", "Image1vs1", "Image1vs1Online", "Image2vs2Online".
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - targetImage: Componente Image cuyo color cambia entre activo y tintado.
/// - MatchCreationController: Propietario al que se notifica la selecciÃ³n.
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
    /// Inicializa la opciÃ³n de modo con su controlador propietario, el modo que representa,
    /// la imagen objetivo y el color atenuado cuando no estÃ¡ seleccionado.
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
    /// Detecta el clic del usuario y notifica a MatchCreationController para cambiar la selecciÃ³n.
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
    /// Modifica el color de la imagen segÃºn si la opciÃ³n estÃ¡ activa o deseleccionada.
    /// </summary>
    /// <param name="selected">True para aplicar el color original, False para aplicar el tinte desactivado.</param>
    public void SetSelected(bool selected)
    {
        if (targetImage == null) return;
        targetImage.color = selected ? nativeColor : disabledTint;
    }
}