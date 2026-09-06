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
    private Image _img;

    /// <summary>
    /// Asegura que el componente Image tenga habilitado raycastTarget para recibir clics.
    /// </summary>
    private void Awake()
    {
        _img = GetComponent<Image>();
        if (_img != null) _img.raycastTarget = true;
    }

    /// <summary>
    /// Enlaza la acciÃ³n que se ejecutarÃ¡ al hacer clic sobre la imagen.
    /// </summary>
    /// <param name="onClick">AcciÃ³n o callback delegado a ejecutar.</param>
    public void Bind(System.Action onClick)
    {
        _onClick = onClick;
    }

    /// <summary>
    /// Invocado por EventSystem de Unity al hacer clic sobre el elemento.
    /// </summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        _onClick?.Invoke();
    }
}