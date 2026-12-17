namespace Gameplay.Match
{
    /// <summary>
    /// PROPÓSITO:
    /// Registro estático del modo de juego activo en tiempo de ejecución.
    /// Permite a cualquier sistema de gameplay (spawns, cámaras, configuradores de arena)
    /// consultar rápidamente si la partida se está disputando en formato 1vs1 o 2vs2.
    /// </summary>
    public static class MatchRuntime
    {
        /// <summary>Modo competitivo activo en la partida en curso.</summary>
        public static MatchMode Mode { get; set; } = MatchMode.OneVsOne;
    }
}