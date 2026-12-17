namespace Gameplay.Match
{
    /// <summary>
    /// Estados del flujo y ciclo de vida de un partido en CapsuleArena.
    /// Administrado por <see cref="GameStateManager"/>.
    /// </summary>
    public enum MatchState
    {
        /// <summary>Fase de juego activa: física, controles y temporizador en marcha.</summary>
        Playing,
        /// <summary>Pausa momentánea tras la anotación de un gol para celebración o visualización.</summary>
        GoalPause,
        /// <summary>Fase de saque neutral (Kickoff) reposicionando a los jugadores y el balón en el centro.</summary>
        Kickoff,
        /// <summary>Cuenta atrás cinemática previa al silbato inicial (3, 2, 1... ¡GO!).</summary>
        IntroCountdown,
        /// <summary>Partido concluido por tiempo reglamentario o abandono; entradas de juego bloqueadas.</summary>
        PostMatch
    }
}