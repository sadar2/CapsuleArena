using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.Core.Match.Timing;
using Gameplay.Match;
using UnityEngine;

namespace CapsuleArena.Core.GameLoop.Adapters
{
    public sealed class LocalMatchTimerGameStateAdapter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameStateManager gameStateManager;
        [SerializeField] private LocalMatchTimerRunner timerRunner;

        private MatchTimerService _timer;
        private LocalPauseController _pauseController;
        private int _lastLoggedRemainingBucket = -1;

        private System.Collections.IEnumerator Start()
        {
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

        private void HandleSessionPause()
        {
            if (_timer != null)
                _timer.Pause();
        }

        private void HandleSessionResume()
        {
            if (_timer != null && gameStateManager != null && gameStateManager.CurrentState == MatchState.Playing)
                EnsureTimerRunning();
        }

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

        private void HandleMatchEnded()
        {
            Debug.Log("[LocalMatchTimerGameStateAdapter] Match ended by timer -> PostMatch.", this);
            if (gameStateManager != null)
                gameStateManager.EndMatch();
        }
    }
}
