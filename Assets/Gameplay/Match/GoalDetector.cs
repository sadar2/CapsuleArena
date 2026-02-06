using System;
using UnityEngine;
using Gameplay.Match;

public class GoalDetector : MonoBehaviour
{
    public static GoalDetector Instance { get; private set; }

    private bool goalLocked;

    public event Action<Team> OnGoalScored;

    private void Awake()
    {
        Instance = this;
    }

    public void TryRegisterGoal(Team team, Rigidbody ballRb)
    {
        Debug.Log($"GOAL DETECTADO: {team}");
        if (goalLocked) return;

        goalLocked = true;
        OnGoalScored?.Invoke(team);
    }

    public void ResetLock()
    {
        goalLocked = false;
    }
}
