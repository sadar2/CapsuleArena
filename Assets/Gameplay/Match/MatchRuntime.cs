namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Registro estÃ¡tico del modo de juego activo en tiempo de ejecuciÃ³n.
    /// Permite a cualquier sistema de gameplay (spawns, cÃ¡maras, configuradores de arena)
    /// consultar rÃ¡pidamente si la partida se estÃ¡ disputando en formato 1vs1 o 2vs2.
    /// </summary>
    public static class MatchRuntime
    {
        /// <summary>Modo competitivo activo en la partida en curso.</summary>
        public static MatchMode Mode { get; set; } = MatchMode.OneVsOne;
    }
}