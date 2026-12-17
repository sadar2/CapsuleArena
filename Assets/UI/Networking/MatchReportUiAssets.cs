using UnityEngine;

namespace CapsuleArena.UI.Networking
{
    /// <summary>
    /// PROPÓSITO:
    /// ScriptableObject centralizado que contiene los recursos gráficos y sprites del panel
    /// de final de partido (PanelReportEndGame). Agrupa los fondos temáticos según el resultado
    /// (victoria o empate), los iconos representativos (corona de victoria, icono de derrota,
    /// churro con chocolate para empate) y botones auxiliares.
    /// 
    /// DÓNDE SE COLOCA (UNITY):
    /// Se almacena como un archivo de asset ScriptableObject en la ruta "Assets/Resources/MatchReportUiAssets.asset".
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - victoryBackground / evenBackground: Sprites de fondo para victorias o empates.
    /// - coronaSprite / loserSprite / churroChocolateSprite: Sprites de estado para cada equipo.
    /// - titleSprite / sendChatSprite / returnSprite: Sprites opcionales para la botonera y títulos.
    /// - Método Load(): Carga estática desde la carpeta Resources.
    /// </summary>
    [CreateAssetMenu(
        fileName = "MatchReportUiAssets",
        menuName = "CapsuleArena/UI/Match Report UI Assets")]
    public sealed class MatchReportUiAssets : ScriptableObject
    {
        [Header("Fondos del panel")]
        [Tooltip("Sprite de fondo utilizado cuando un equipo resulta ganador.")]
        public Sprite victoryBackground;
        [Tooltip("Sprite de fondo utilizado cuando el partido finaliza en empate.")]
        public Sprite evenBackground;

        [Header("Resultado por equipo")]
        [Tooltip("Sprite de la corona que se muestra junto al equipo vencedor.")]
        public Sprite coronaSprite;
        [Tooltip("Sprite indicativo para el equipo derrotado.")]
        public Sprite loserSprite;
        [Tooltip("Sprite de churro con chocolate mostrado para ambos equipos en caso de empate.")]
        public Sprite churroChocolateSprite;

        [Header("Opcional")]
        [Tooltip("Sprite decorativo para el título del informe.")]
        public Sprite titleSprite;
        [Tooltip("Sprite para el botón de envío de chat post-partida.")]
        public Sprite sendChatSprite;
        [Tooltip("Sprite para el botón de retorno al menú principal.")]
        public Sprite returnSprite;

        /// <summary>
        /// Carga el asset desde la carpeta Resources del proyecto.
        /// </summary>
        /// <returns>Instancia cargada de MatchReportUiAssets o null si no se encuentra.</returns>
        public static MatchReportUiAssets Load()
        {
            return Resources.Load<MatchReportUiAssets>("MatchReportUiAssets");
        }
    }
}