using System;
using UnityEngine;

namespace CapsuleArena.Core.Match.Timing
{
    /// <summary>
    /// Match-level rule service: turns a clock into "match time" and raises MatchEnded when time expires.
    /// GameState/UI should subscribe to this service, not the clock directly.
    /// </summary>
    public sealed class MatchTimerService
    {
        public bool IsInitialized { get; private set; }
        public bool IsRunning => _clock != null && _clock.IsRunning && !_clock.IsPaused;

        public float RemainingSeconds => _clock?.RemainingSeconds ?? 0f;
        public float DurationSeconds { get; private set; }

        public event Action<float> OnMatchTimeChanged;
        public event Action OnMatchEnded;

        private IMatchClock _clock;
        private bool _endedFired;

        public void Initialize(IMatchClock clock, float durationSeconds)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            DurationSeconds = Mathf.Max(0f, durationSeconds);
            _endedFired = false;

            _clock.OnTick += HandleTick;
            _clock.OnExpired += HandleExpired;

            _clock.Initialize(durationSeconds);

            IsInitialized = true;
        }

        public void Start()
        {
            if (!IsInitialized) throw new InvalidOperationException("MatchTimerService not initialized.");
            if (_endedFired) return;

            _clock.StartClock();
        }

        public void Pause()
        {
            if (!IsInitialized || _endedFired) return;
            _clock.PauseClock();
        }

        public void Resume()
        {
            if (!IsInitialized || _endedFired) return;
            _clock.ResumeClock();
        }

        public void Stop()
        {
            if (!IsInitialized) return;
            _clock.StopClock();
        }

        public void Dispose()
        {
            if (_clock == null) return;

            _clock.OnTick -= HandleTick;
            _clock.OnExpired -= HandleExpired;
            _clock = null;

            IsInitialized = false;
        }

        private void HandleTick(float remainingSeconds)
        {
            OnMatchTimeChanged?.Invoke(remainingSeconds);
        }

        private void HandleExpired()
        {
            if (_endedFired) return;
            _endedFired = true;

            Debug.Log("[MatchTimerService] Match time expired.");
            OnMatchEnded?.Invoke();
        }
    }
}
