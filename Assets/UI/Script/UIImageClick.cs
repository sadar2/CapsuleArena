using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// PROPÃ“SITO:
/// Componente utilitario ligero que convierte cualquier imagen UI (Image) en un elemento clickeable
/// sin requerir un componente Button completo ni transiciones pesadas.
/// Implementa IPointerClickHandler y ejecuta una acciÃ³n delegada Action.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se aÃ±ade dinÃ¡micamente en cÃ³digo o mediante el Inspector a imÃ¡genes que funcionan como botones
/// (ej. "Launch1vs1LocalButton", "ReturnPanelInputButton").
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - Image: Componente en el mismo GameObject cuyo raycastTarget se activa automÃ¡ticamente.
/// </summary>
public class UIImageClick : MonoBehaviour, IPointerClickHandler
{
    private System.Action _onClick;
    private Graphic _graphic;

    /// <summary>
    /// Asegura que el componente Graphic (Image o RawImage) tenga habilitado raycastTarget para recibir clics.
    /// </summary>
    private void Awake()
    {
        _graphic = GetComponent<Graphic>();
        if (_graphic != null) _graphic.raycastTarget = true;
    }

    /// <summary>
    /// Enlaza la acción que se ejecutará al hacer clic sobre la imagen.
    /// </summary>
    /// <param name="onClick">Acción o callback delegado a ejecutar.</param>
    public void Bind(System.Action onClick)
    {
        _onClick = onClick;
        if (_graphic == null) _graphic = GetComponent<Graphic>();
        if (_graphic != null) _graphic.raycastTarget = true;
    }

    /// <summary>
    /// Invocado por EventSystem de Unity al hacer clic sobre el elemento.
    /// </summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        _onClick?.Invoke();
    }
}