using System.Collections;
using UnityEngine;
using System;

namespace Gameplay.Match
{
    public class GameStateManager : MonoBehaviour
    {
        public static event Action<bool> OnGameplayPauseChanged;
        public bool IsPaused => state != MatchState.Playing;

        [Header("References")]
        [SerializeField] private ScoreManager scoreManager;
        [SerializeField] private BallRespawnManager ballRespawnManager;
        [SerializeField] private PlayerRespawnManager playerRespawnManager;

        [Header("Timings")]
        [SerializeField] private float goalPauseSeconds = 0.75f;
        [SerializeField] private float kickoffSeconds = 0.5f;

        [Header("Runtime")]
        [SerializeField] private MatchState state = MatchState.Playing;

        private Coroutine flowRoutine;

        
        private void Start()
        {
            if (GoalDetector.Instance == null)
            {
                Debug.LogError("[GameStateManager] GoalDetector.Instance es null.", this);
                return;
            }

            GoalDetector.Instance.OnGoalScored += HandleGoalScored;

            SetState(MatchState.Playing); // emite paused=false
        }

        private void OnDisable()
        {
            if (GoalDetector.Instance != null)
                GoalDetector.Instance.OnGoalScored -= HandleGoalScored;
        }

        private void HandleGoalScored(Team scoringTeam)
        {
            // Evita doble flujo si por lo que sea llega otro evento
            if (flowRoutine != null) return;

            flowRoutine = StartCoroutine(GoalFlow(scoringTeam));
        }

        private IEnumerator GoalFlow(Team scoringTeam)
        {
            // 1) GoalPause
            SetState(MatchState.GoalPause);

            // 2) Actualizar marcador
            if (scoreManager != null)
                scoreManager.RegisterGoal(scoringTeam);

            // 3) Pausa breve (aquí luego bloquearemos inputs)
            if (goalPauseSeconds > 0f)
                yield return new WaitForSeconds(goalPauseSeconds);

            // 4) Kickoff: respawn jugadores + pelota
            SetState(MatchState.Kickoff);

            if (playerRespawnManager != null)
                playerRespawnManager.RespawnAllPlayers(MatchRuntime.Mode);

            if (ballRespawnManager != null)
                ballRespawnManager.RespawnNow();

            // Importante: desbloquea el detector tras recolocar todo
            GoalDetector.Instance.ResetLock();

            if (kickoffSeconds > 0f)
                yield return new WaitForSeconds(kickoffSeconds);

            // 5) Volver a Playing
            SetState(MatchState.Playing);

            flowRoutine = null;
        }
        private void SetState(MatchState newState)
        {
            state = newState;

            bool paused = state != MatchState.Playing;

            Debug.Log($"[GameStateManager] State -> {state}");
            Debug.Log($"[GameStateManager] Invoking pause event: {paused}");

            OnGameplayPauseChanged?.Invoke(paused);
        }


        public MatchState CurrentState => state;


        public void EndMatch()
        {
            // Detiene cualquier flujo en curso (goal flow)
            if (flowRoutine != null)
            {
                StopCoroutine(flowRoutine);
                flowRoutine = null;
            }

            // Evita que entren más goles durante cierre (opcional pero recomendable)
            if (GoalDetector.Instance != null)
                GoalDetector.Instance.ResetLock();

            SetState(MatchState.PostMatch);
        }

    }


}
