using UnityEngine;
using CapsuleArena.Core.Match.Timing;
using Gameplay.Match;
using System.Collections;

namespace CapsuleArena.Core.GameLoop.Adapters
{
    public sealed class LocalMatchTimerGameStateAdapter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private GameStateManager gameStateManager;
        [SerializeField] private LocalMatchTimerRunner timerRunner;

        private MatchTimerService _timer;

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

            if (gameStateManager.CurrentState == MatchState.Playing)
                _timer.Start();
            else
                _timer.Pause();
            Debug.Log("[Adapter] Subscribing to OnGameplayPauseChanged");

            GameStateManager.OnGameplayPauseChanged += HandleGameplayPauseChanged;
            _timer.OnMatchEnded += HandleMatchEnded;

            Debug.Log("[LocalMatchTimerGameStateAdapter] Wired successfully.", this);
        }

        private void OnDestroy()
        {
            GameStateManager.OnGameplayPauseChanged -= HandleGameplayPauseChanged;

            if (_timer != null)
                _timer.OnMatchEnded -= HandleMatchEnded;
        }

        private void HandleGameplayPauseChanged(bool paused)
        {
            Debug.Log($"[TimerAdapter] GameplayPauseChanged -> {paused}");

            if (paused) _timer.Pause();
            else _timer.Resume();
        }

        private void HandleMatchEnded()
        {
            gameStateManager.EndMatch();
        }
    }
}
