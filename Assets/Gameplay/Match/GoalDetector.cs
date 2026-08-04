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

    public bool TryRegisterGoal(Team team, Rigidbody ballRb)
    {
        Debug.Log($"GOAL DETECTADO: {team}");
        if (goalLocked) return false;

        goalLocked = true;
        OnGoalScored?.Invoke(team);
        return true;
    }

    public void ResetLock()
    {
        goalLocked = false;
    }
}
