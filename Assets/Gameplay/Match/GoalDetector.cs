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

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public bool TryRegisterGoal(Team team, Rigidbody ballRb)
    {
        if (goalLocked)
        {
            Debug.Log($"[GoalDetector] Gol bloqueado (lock activo): {team}");
            return false;
        }

        Debug.Log($"GOAL DETECTADO: {team}");

        if (OnGoalScored == null)
        {
            Debug.LogWarning("[GoalDetector] Gol detectado pero nadie está suscrito (GameStateManager).");
            return false;
        }

        goalLocked = true;
        OnGoalScored.Invoke(team);
        return true;
    }

    public void ResetLock()
    {
        goalLocked = false;
    }
}
