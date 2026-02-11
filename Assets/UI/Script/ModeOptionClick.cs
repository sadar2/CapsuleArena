using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ModeOptionClick : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Image targetImage;

    private MatchCreationController controller;
    private MatchCreationController.MatchMode mode;

    private Color nativeColor;
    private Color disabledTint;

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

    public void OnPointerClick(PointerEventData eventData)
    {
        controller.NotifySelected(mode);
    }

    public void SetSelected(bool selected)
    {
        if (targetImage == null) return;
        targetImage.color = selected ? nativeColor : disabledTint;
    }
}
