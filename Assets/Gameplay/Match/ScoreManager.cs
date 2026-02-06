using UnityEngine;

namespace Gameplay.Match
{
    public class ScoreManager : MonoBehaviour
    {
        [SerializeField] private int scoreTeamA;
        [SerializeField] private int scoreTeamB;

        public int ScoreTeamA => scoreTeamA;
        public int ScoreTeamB => scoreTeamB;

        private void Start()
        {
            if (GoalDetector.Instance == null)
            {
                Debug.LogError("[ScoreManager] GoalDetector.Instance es null.", this);
                return;
            }

            GoalDetector.Instance.OnGoalScored += HandleGoal;
        }

        private void OnDisable()
        {
            if (GoalDetector.Instance != null)
                GoalDetector.Instance.OnGoalScored -= HandleGoal;
        }

        private void HandleGoal(Team team)
        {
            if (team == Team.TeamA) scoreTeamA++;
            else scoreTeamB++;

            Debug.Log($"[ScoreManager] Marcador -> A: {scoreTeamA} | B: {scoreTeamB}");
        }
    }
}
