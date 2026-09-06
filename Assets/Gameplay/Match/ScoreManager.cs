using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Contador autoritativo de goles y marcador competitivo del partido.
    /// Registra los tantos convertidos por cada bando (<see cref="ScoreTeamA"/> y <see cref="ScoreTeamB"/>)
    /// y suministra los mÃ©todos de reinicio para nuevas partidas.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Adjunto al GameObject gestor de partido o marcador en la escena de juego.
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        [SerializeField] private int scoreTeamA;
        [SerializeField] private int scoreTeamB;

        /// <summary>Goles anotados por el Equipo A (Rojo).</summary>
        public int ScoreTeamA => scoreTeamA;

        /// <summary>Goles anotados por el Equipo B (Azul).</summary>
        public int ScoreTeamB => scoreTeamB;

        /// <summary>
        /// Incrementa en uno el marcador del equipo que convirtiÃ³ el gol.
        /// </summary>
        /// <param name="team">Equipo que anotÃ³ el tanto.</param>
        public void RegisterGoal(Team team)
        {
            if (team == Team.TeamA) scoreTeamA++;
            else scoreTeamB++;

            Debug.Log($"[ScoreManager] A: {scoreTeamA} | B: {scoreTeamB}");
        }

        /// <summary>
        /// Restablece ambos marcadores a cero.
        /// </summary>
        public void ResetScore()
        {
            scoreTeamA = 0;
            scoreTeamB = 0;
        }
    }
}