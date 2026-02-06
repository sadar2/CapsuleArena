using UnityEngine;

namespace Gameplay.Match
{
    public class ScoreManager : MonoBehaviour
    {
        [SerializeField] private int scoreTeamA;
        [SerializeField] private int scoreTeamB;

        public int ScoreTeamA => scoreTeamA;
        public int ScoreTeamB => scoreTeamB;

        public void RegisterGoal(Team team)
        {
            if (team == Team.TeamA) scoreTeamA++;
            else scoreTeamB++;

            Debug.Log($"[ScoreManager] A: {scoreTeamA} | B: {scoreTeamB}");
        }

        public void ResetScore()
        {
            scoreTeamA = 0;
            scoreTeamB = 0;
        }
    }
}
