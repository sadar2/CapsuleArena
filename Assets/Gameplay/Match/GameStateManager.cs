using System.Collections;
using UnityEngine;
using System;

namespace Gameplay.Match
{
    public class GameStateManager : MonoBehaviour
    {
        public static GameStateManager Instance { get; private set; }
        public static event Action<bool> OnGameplayPauseChanged;
        public bool IsPaused => state != MatchState.Playing;

        [Header("References")]
        [SerializeField] private ScoreManager scoreManager;
        [SerializeField] private BallRespawnManager ballRespawnManager;
        [SerializeField] private PlayerRespawnManager playerRespawnManager;

        [Header("Timings")]
        [SerializeField] private float goalPauseSeconds = 0.75f;
        [SerializeField] private float kickoffSeconds = 0.5f;
        [SerializeField] private float introReadySeconds = 2f;
        [SerializeField] private float introGoSeconds = 1f;

        [Header("Runtime")]
        [SerializeField] private MatchState state = MatchState.IntroCountdown;

        private Coroutine flowRoutine;
        private GoalDetector _subscribedDetector;

        private void Awake()
        {
            Instance = this;
            ResolveReferences();
            SetState(MatchState.IntroCountdown);
        }

        private void OnEnable()
        {
            TrySubscribeGoals();
        }

        private void Start()
        {
            ResolveReferences();
            TrySubscribeGoals();
            if (flowRoutine == null)
                flowRoutine = StartCoroutine(IntroCountdownFlow());
        }

        private void OnDisable()
        {
            UnsubscribeGoals();
            if (Instance == this)
                Instance = null;
        }

        public void ResolveReferences()
        {
            if (scoreManager == null)
                scoreManager = GetComponentInChildren<ScoreManager>(true);
            if (ballRespawnManager == null)
                ballRespawnManager = GetComponentInChildren<BallRespawnManager>(true);
            if (playerRespawnManager == null)
                playerRespawnManager = GetComponentInChildren<PlayerRespawnManager>(true);
        }

        /// <summary>
        /// Re-suscribe tras swap de tema o si GoalDetector tardó en inicializarse.
        /// </summary>
        public void ForceSubscribeGoals(GoalDetector detector = null)
        {
            UnsubscribeGoals();
            if (detector != null)
            {
                _subscribedDetector = detector;
                _subscribedDetector.OnGoalScored += HandleGoalScored;
                return;
            }

            TrySubscribeGoals();
        }

        private void TrySubscribeGoals()
        {
            if (_subscribedDetector != null)
                return;

            var detector = GetComponent<GoalDetector>();
            if (detector == null)
                detector = GetComponentInChildren<GoalDetector>(true);
            if (detector == null)
                detector = GoalDetector.Instance;
            if (detector == null)
                detector = FindFirstObjectByType<GoalDetector>();

            if (detector == null)
            {
                Debug.LogError("[GameStateManager] GoalDetector no encontrado.", this);
                return;
            }

            _subscribedDetector = detector;
            _subscribedDetector.OnGoalScored += HandleGoalScored;
        }

        private void UnsubscribeGoals()
        {
            if (_subscribedDetector == null)
                return;

            _subscribedDetector.OnGoalScored -= HandleGoalScored;
            _subscribedDetector = null;
        }

        private IEnumerator IntroCountdownFlow()
        {
            SetState(MatchState.IntroCountdown);
            MatchCinematicOverlay.ShowReady();
            if (introReadySeconds > 0f)
                yield return new WaitForSecondsRealtime(introReadySeconds);

            MatchCinematicOverlay.ShowGo();
            if (introGoSeconds > 0f)
                yield return new WaitForSecondsRealtime(introGoSeconds);

            MatchCinematicOverlay.Hide();
            flowRoutine = null;
            SetState(MatchState.Playing);
        }

        private void HandleGoalScored(Team scoringTeam)
        {
            Debug.Log($"[GameStateManager] Gol recibido team={scoringTeam}", this);
            if (flowRoutine != null)
            {
                Debug.LogWarning(
                    $"[GameStateManager] Gol ignorado (flujo en curso). team={scoringTeam}",
                    this);
                return;
            }

            flowRoutine = StartCoroutine(GoalFlow(scoringTeam));
        }

        /// <summary>
        /// Kickoff en clientes cuando el host detecta un gol (ClientRpc).
        /// No pasa por GoalDetector.TryRegisterGoal para evitar goalLocked bloqueado.
        /// </summary>
        public void TriggerGoalKickoffFromNetwork(Team scoringTeam)
        {
            if (flowRoutine != null)
            {
                Debug.LogWarning($"[GameStateManager] Kickoff red ignorado (flow en curso). team={scoringTeam}");
                return;
            }

            flowRoutine = StartCoroutine(GoalFlow(scoringTeam));
        }

        private IEnumerator GoalFlow(Team scoringTeam)
        {
            try
            {
                SetState(MatchState.GoalPause);

                if (scoreManager != null)
                    scoreManager.RegisterGoal(scoringTeam);

                if (goalPauseSeconds > 0f)
                    yield return new WaitForSecondsRealtime(goalPauseSeconds);

                SetState(MatchState.Kickoff);

                if (playerRespawnManager != null)
                {
                    playerRespawnManager.RefreshPlayers();
                    playerRespawnManager.RespawnAllPlayers(MatchRuntime.Mode);
                }

                if (ballRespawnManager != null)
                    ballRespawnManager.RespawnNow();

                if (kickoffSeconds > 0f)
                    yield return new WaitForSecondsRealtime(kickoffSeconds);

                SetState(MatchState.Playing);
            }
            finally
            {
                ResetGoalLock();
                flowRoutine = null;
            }
        }

        private void ResetGoalLock()
        {
            if (_subscribedDetector != null)
                _subscribedDetector.ResetLock();
            else if (GoalDetector.Instance != null)
                GoalDetector.Instance.ResetLock();
        }
        private void SetState(MatchState newState)
        {
            state = newState;

            if (newState == MatchState.Playing)
                ResetGoalLock();

            bool paused = IsGameplayFrozen;

            Debug.Log($"[GameStateManager] State -> {state}");
            Debug.Log($"[GameStateManager] Invoking pause event: {paused}");

            OnGameplayPauseChanged?.Invoke(paused);
        }


        public MatchState CurrentState => state;

        /// <summary>
        /// Congela timer y locomoción: intro Ready/Go, gol y post-partido.
        /// Kickoff sigue siendo una transición corta jugable.
        /// </summary>
        public bool IsGameplayFrozen =>
            state == MatchState.GoalPause ||
            state == MatchState.IntroCountdown ||
            state == MatchState.PostMatch;

        public static bool IsFrozenNow => Instance != null && Instance.IsGameplayFrozen;


        public void EndMatch()
        {
            // Detiene cualquier flujo en curso (goal flow / intro)
            if (flowRoutine != null)
            {
                StopCoroutine(flowRoutine);
                flowRoutine = null;
            }

            MatchCinematicOverlay.Hide();
            ResetGoalLock();

            SetState(MatchState.PostMatch);
        }

    }


}
