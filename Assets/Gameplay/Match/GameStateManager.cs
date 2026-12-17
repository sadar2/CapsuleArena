using System.Collections;
using UnityEngine;
using System;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÓSITO:
    /// Máquina de estados central del desarrollo de un partido en CapsuleArena.
    /// Gobierna las transiciones entre fases:
    /// 1. Cuenta atrás inicial cinemática (<see cref="MatchState.IntroCountdown"/>: Ready -> Go!).
    /// 2. Juego en curso activo (<see cref="MatchState.Playing"/>).
    /// 3. Pausa momentánea por gol (<see cref="MatchState.GoalPause"/>), actualizando el marcador con <see cref="ScoreManager"/>.
    /// 4. Saque neutral (<see cref="MatchState.Kickoff"/>), reubicando jugadores y balón mediante <see cref="PlayerRespawnManager"/> y <see cref="BallRespawnManager"/>.
    /// 5. Conclusión reglamentaria (<see cref="MatchState.PostMatch"/>), bloqueando entradas y congelando el partido.
    /// Notifica los cambios de congelación de gameplay mediante el evento global <see cref="OnGameplayPauseChanged"/>.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Adjunto al GameObject gestor de partido (<c>GameStateManager</c>) presente en escenas de juego
    /// (<c>Training2Players</c>, <c>SceneOnlineMatch</c>).
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="ScoreManager"/>: Registro de puntuación de goles.
    /// - <see cref="BallRespawnManager"/>: Recolocación del balón en el centro de la arena.
    /// - <see cref="PlayerRespawnManager"/>: Reposicionamiento de los jugadores en sus marcas de spawn.
    /// - <see cref="GoalDetector"/>: Detector de balones en portería.
    /// </summary>
    public class GameStateManager : MonoBehaviour
    {
        public static GameStateManager Instance { get; private set; }

        /// <summary>Evento global que notifica si la jugabilidad está congelada por cinemáticas, gol o fin de juego.</summary>
        public static event Action<bool> OnGameplayPauseChanged;

        /// <summary>Indica si el partido se encuentra en cualquier estado distinto a Playing.</summary>
        public bool IsPaused => state != MatchState.Playing;

        [Header("References")]
        [SerializeField] private ScoreManager scoreManager;
        [SerializeField] private BallRespawnManager ballRespawnManager;
        [SerializeField] private PlayerRespawnManager playerRespawnManager;

        [Header("Timings")]
        [Tooltip("Duración en segundos de la pausa de celebración tras un gol.")]
        [SerializeField] private float goalPauseSeconds = 0.75f;

        [Tooltip("Tiempo de gracia en segundos tras el saque neutral antes de reanudar el juego.")]
        [SerializeField] private float kickoffSeconds = 0.5f;

        [Tooltip("Tiempo en segundos del letrero 'READY' en la cuenta atrás.")]
        [SerializeField] private float introReadySeconds = 2f;

        [Tooltip("Tiempo en segundos del letrero 'GO!' en la cuenta atrás.")]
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

        /// <summary>
        /// Resuelve referencias a los gestores de puntuación y respawn en la jerarquía si no están asignados en el Inspector.
        /// </summary>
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
        /// Fuerza la re-suscripción al detector de goles tras un intercambio de tema de arena dinámico.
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

        /// <summary>
        /// Corrutina de cuenta atrás cinemática previa al silbato inicial (Ready -> Go! -> Playing).
        /// </summary>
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
        /// Activa la secuencia de kickoff tras gol sincronizada desde la red en clientes.
        /// </summary>
        public void TriggerGoalKickoffFromNetwork(Team scoringTeam)
        {
            if (flowRoutine != null)
            {
                Debug.LogWarning($"[GameStateManager] Kickoff red ignorado (flow en curso). team={scoringTeam}");
                return;
            }

            GoalLightningEffect.TriggerForTeam(scoringTeam);
            flowRoutine = StartCoroutine(GoalFlow(scoringTeam));
        }

        /// <summary>
        /// Corrutina que ejecuta la pausa por gol, actualiza el marcador y efectúa el saque neutral.
        /// </summary>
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

        /// <summary>Estado actual de la partida.</summary>
        public MatchState CurrentState => state;

        /// <summary>
        /// Indica si la simulación debe congelar la locomoción y controles (intro, gol o post-partido).
        /// </summary>
        public bool IsGameplayFrozen =>
            state == MatchState.GoalPause ||
            state == MatchState.IntroCountdown ||
            state == MatchState.PostMatch;

        /// <summary>Consulta estática del estado de congelación de gameplay.</summary>
        public static bool IsFrozenNow => Instance != null && Instance.IsGameplayFrozen;

        /// <summary>
        /// Finaliza el partido de forma definitiva bloqueando entradas y deteniendo corrutinas en curso.
        /// </summary>
        public void EndMatch()
        {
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