using UnityEngine;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// Sprites del PanelReportEndGame (Resources/MatchReportUiAssets).
    /// </summary>
    [CreateAssetMenu(
        fileName = "MatchReportUiAssets",
        menuName = "CapsuleArena/UI/Match Report UI Assets")]
    public sealed class MatchReportUiAssets : ScriptableObject
    {
        [Header("Fondos del panel")]
        public Sprite victoryBackground;
        public Sprite evenBackground;

        [Header("Resultado por equipo")]
        public Sprite coronaSprite;
        public Sprite churroSprite;
        public Sprite churroChocolateSprite;

        [Header("Opcional")]
        public Sprite titleSprite;
        public Sprite sendChatSprite;
        public Sprite returnSprite;

        public static MatchReportUiAssets Load()
        {
            return Resources.Load<MatchReportUiAssets>("MatchReportUiAssets");
        }
    }
}
