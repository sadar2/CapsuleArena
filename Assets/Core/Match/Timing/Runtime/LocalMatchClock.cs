using System;
using UnityEngine;

namespace CapsuleArena.Core.Match.Timing
{
    /// <summary>
    /// Local (offline) match clock driven by Unity Update.
    /// Does not know about GameState, UI, or MatchConfig.
    /// </summary>
    public sealed class LocalMatchClock : MonoBehaviour, IMatchClock
    {
        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }

        public float RemainingSeconds { get; private set; }
        public float ElapsedSeconds { get; private set; }

        public event Action<float> OnTick;
        public event Action OnStarted;
        public event Action OnPaused;
        public event Action OnResumed;
        public event Action OnExpired;

        [Header("Tick Settings")]
        [Tooltip("How often OnTick is fired (seconds). UI typically needs 0.25..1.0.")]
        [SerializeField] private float tickIntervalSeconds = 0.25f;

        [Tooltip("Si true, usa Time.unscaledDeltaTime (recomendado en online).")]
        [SerializeField] private bool useUnscaledTime;

        private float _durationSeconds;
        private float _tickAccumulator;
        private bool _expiredFired;

        public bool UseUnscaledTime
        {
            get => useUnscaledTime;
            set => useUnscaledTime = value;
        }

        public void Initialize(float durationSeconds)
        {
            _durationSeconds = Mathf.Max(0f, durationSeconds);
            RemainingSeconds = _durationSeconds;
            ElapsedSeconds = 0f;
            _tickAccumulator = 0f;
            _expiredFired = false;

            IsRunning = false;
            IsPaused = false;
        }

        public void StartClock()
        {
            if (_durationSeconds <= 0f)
            {
                RemainingSeconds = 0f;
                ElapsedSeconds = 0f;
                FireExpiredOnce();
                return;
            }

            IsRunning = true;
            IsPaused = false;

            OnStarted?.Invoke();
            OnTick?.Invoke(RemainingSeconds);
        }

        public void PauseClock()
        {
            if (!IsRunning || IsPaused) return;
            IsPaused = true;
            OnPaused?.Invoke();
        }

        public void ResumeClock()
        {
            if (!IsRunning || !IsPaused) return;
            IsPaused = false;
            OnResumed?.Invoke();
        }

        public void StopClock()
        {
            IsRunning = false;
            IsPaused = false;
        }

        private void Update()
        {
            if (!IsRunning || IsPaused || _expiredFired) return;

            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            ElapsedSeconds += dt;
            RemainingSeconds = Mathf.Max(0f, _durationSeconds - ElapsedSeconds);

            _tickAccumulator += dt;
            if (_tickAccumulator >= tickIntervalSeconds)
            {
                _tickAccumulator = 0f;
                OnTick?.Invoke(RemainingSeconds);
            }

            if (RemainingSeconds <= 0f)
                FireExpiredOnce();
        }

        private void FireExpiredOnce()
        {
            if (_expiredFired) return;
            _expiredFired = true;

            RemainingSeconds = 0f;
            IsRunning = false;
            IsPaused = false;

            OnTick?.Invoke(0f);
            OnExpired?.Invoke();
        }
    }
}
