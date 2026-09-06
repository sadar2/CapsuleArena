namespace Gameplay.Match
{
    /// <summary>
    /// Estados del flujo y ciclo de vida de un partido en CapsuleArena.
    /// Administrado por <see cref="GameStateManager"/>.
    /// </summary>
    public enum MatchState
    {
        /// <summary>Fase de juego activa: fÃ­sica, controles y temporizador en marcha.</summary>
        Playing,
        /// <summary>Pausa momentÃ¡nea tras la anotaciÃ³n de un gol para celebraciÃ³n o visualizaciÃ³n.</summary>
        GoalPause,
        /// <summary>Fase de saque neutral (Kickoff) reposicionando a los jugadores y el balÃ³n en el centro.</summary>
        Kickoff,
        /// <summary>Cuenta atrÃ¡s cinemÃ¡tica previa al silbato inicial (3, 2, 1... Â¡GO!).</summary>
        IntroCountdown,
        /// <summary>Partido concluido por tiempo reglamentario o abandono; entradas de juego bloqueadas.</summary>
        PostMatch
    }
}