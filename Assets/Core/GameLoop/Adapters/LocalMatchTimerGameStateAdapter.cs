using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.Core.Match.Timing;
using Gameplay.Match;
using UnityEngine;

namespace CapsuleArena.Core.GameLoop.Adapters
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Adaptador puente entre el servicio de temporizador de partido (<see cref="MatchTimerService"/>)
    /// y la mÃ¡quina de estados de juego (<see cref="GameStateManager"/>):
    /// - Arranca y pausa el reloj en funciÃ³n de los estados de partido (<see cref="MatchState.Playing"/> vs pausa/intro).
    /// - Congela el temporizador cuando se abre el menÃº de pausa local (<see cref="LocalPauseController"/>).
    /// - Cuando el tiempo del cronÃ³metro expira (<see cref="MatchTimerService.OnMatchEnded"/>), invoca
    ///   <see cref="GameStateManager.EndMatch"/> para transicionar la partida a fase de post-partido.
    /// - Emite trazas periÃ³dicas en la consola cada 30 segundos de tiempo restante.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" de las escenas de partido locales ("Training2players").
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="gameStateManager"/>: MÃ¡quina de estados global de la partida.
    /// - <see cref="timerRunner"/>: Componente ejecutor del cronÃ³metro local.
    /// </summary>
    public sealed class LocalMatchTimerGameStateAdapter : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Referencia al GameStateManager de la escena.")]
        [SerializeField] private GameStateManager gameStateManager;
        [Tooltip("Referencia al ejecutor del temporizador de partido.")]
        [SerializeField] private LocalMatchTimerRunner timerRunner;

        private MatchTimerService _timer;
        private LocalPauseController _pauseController;
        private int _lastLoggedRemainingBucket = -1;

        /// <summary>
        /// Localiza los gestores en la escena, espera a que el runner inicialice el servicio del reloj,
        /// arranca el cronÃ³metro y se suscribe a los eventos de pausa, tiempo y fin de partido.
        /// </summary>
        private System.Collections.IEnumerator Start()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                Debug.Log("[LocalMatchTimerGameStateAdapter] Skip: sesión Netcode activa.", this);
                enabled = false;
                yield break;
            }

            if (timerRunner == null)
                timerRunner = FindFirstObjectByType<LocalMatchTimerRunner>();

            if (gameStateManager == null)
                gameStateManager = FindFirstObjectByType<GameStateManager>();

            if (timerRunner == null)
            {
                Debug.LogError("[LocalMatchTimerGameStateAdapter] TimerRunner missing in scene.", this);
                yield break;
            }

            if (gameStateManager == null)
            {
                Debug.LogError("[LocalMatchTimerGameStateAdapter] GameStateManager missing in scene.", this);
                yield break;
            }

            // Wait a few frames for runner to initialize
            float timeout = 1f;
            while (timerRunner.Service == null && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (timerRunner.Service == null)
            {
                Debug.LogError("[LocalMatchTimerGameStateAdapter] TimerRunner.Service still null after waiting.", this);
                yield break;
            }

            _timer = timerRunner.Service;

            // Siempre Start primero: Pause/Resume sin Start dejan el reloj muerto.
            _timer.Start();
            if (gameStateManager.IsGameplayFrozen ||
                gameStateManager.CurrentState != MatchState.Playing)
            {
                _timer.Pause();
            }

            Debug.Log(
                $"[LocalMatchTimerGameStateAdapter] Timer started. state={gameStateManager.CurrentState} " +
                $"remaining={_timer.RemainingSeconds:F0}s running={_timer.IsRunning}",
                this);

            GameStateManager.OnGameplayPauseChanged += HandleGameplayPauseChanged;
            _timer.OnMatchEnded += HandleMatchEnded;
            _timer.OnMatchTimeChanged += HandleMatchTimeChanged;

            _pauseController = LocalPauseController.Instance
                ?? FindFirstObjectByType<LocalPauseController>();
            if (_pauseController != null)
            {
                _pauseController.OnPaused += HandleSessionPause;
                _pauseController.OnResumed += HandleSessionResume;
            }

            Debug.Log("[LocalMatchTimerGameStateAdapter] Wired successfully.", this);
        }

        /// <summary>
        /// Desvincula todos los eventos del temporizador, pausa y estado de juego al destruirse.
        /// </summary>
        private void OnDestroy()
        {
            GameStateManager.OnGameplayPauseChanged -= HandleGameplayPauseChanged;

            if (_timer != null)
            {
                _timer.OnMatchEnded -= HandleMatchEnded;
                _timer.OnMatchTimeChanged -= HandleMatchTimeChanged;
            }

            if (_pauseController != null)
            {
                _pauseController.OnPaused -= HandleSessionPause;
                _pauseController.OnResumed -= HandleSessionResume;
            }
        }

        /// <summary>
        /// Pausa el reloj de partido cuando se abre el menÃº de pausa de sesiÃ³n.
        /// </summary>
        private void HandleSessionPause()
        {
            if (_timer != null)
                _timer.Pause();
        }

        /// <summary>
        /// Reanuda el reloj al cerrar el menÃº de pausa si la partida se encuentra en estado de juego activo.
        /// </summary>
        private void HandleSessionResume()
        {
            if (_timer != null && gameStateManager != null && gameStateManager.CurrentState == MatchState.Playing)
                EnsureTimerRunning();
        }

        /// <summary>
        /// Responde a la congelaciÃ³n de jugabilidad (ej. tras anotar un gol o durante secuencias intermedias).
        /// </summary>
        private void HandleGameplayPauseChanged(bool paused)
        {
            Debug.Log($"[TimerAdapter] GameplayPauseChanged -> {paused} remaining={_timer?.RemainingSeconds:F0}s");

            if (_timer == null)
                return;

            if (paused)
                _timer.Pause();
            else
                EnsureTimerRunning();
        }

        /// <summary>
        /// Garantiza que el cronÃ³metro se encuentre en ejecuciÃ³n activa.
        /// </summary>
        private void EnsureTimerRunning()
        {
            if (_timer == null)
                return;

            if (_timer.IsRunning)
            {
                _timer.Resume();
                return;
            }

            _timer.Start();
        }

        /// <summary>
        /// Registra en la consola el tiempo restante cada intervalo de 30 segundos.
        /// </summary>
        private void HandleMatchTimeChanged(float remainingSeconds)
        {
            int bucket = Mathf.CeilToInt(remainingSeconds / 30f);
            if (bucket == _lastLoggedRemainingBucket)
                return;

            _lastLoggedRemainingBucket = bucket;
            Debug.Log(
                $"[LocalMatchTimerGameStateAdapter] Match clock {remainingSeconds:F0}s remaining (running={_timer.IsRunning}).",
                this);
        }

        /// <summary>
        /// NotificaciÃ³n de tiempo agotado: ordena a <see cref="GameStateManager"/> finalizar el partido.
        /// </summary>
        private void HandleMatchEnded()
        {
            Debug.Log("[LocalMatchTimerGameStateAdapter] Match ended by timer -> PostMatch.", this);
            if (gameStateManager != null)
                gameStateManager.EndMatch();
        }
    }
}