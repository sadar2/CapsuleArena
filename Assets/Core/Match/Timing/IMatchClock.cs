using System;

namespace CapsuleArena.Core.Match.Timing
{
    /// <summary>
    /// Abstraction of a match clock. Local and network clocks must implement the same contract.
    /// This interface is intentionally UI-agnostic and GameState-agnostic.
    /// </summary>
    public interface IMatchClock
    {
        bool IsRunning { get; }
        bool IsPaused { get; }

        /// <summary>Remaining time in seconds (can be fractional depending on implementation).</summary>
        float RemainingSeconds { get; }

        /// <summary>Elapsed time in seconds since the clock started.</summary>
        float ElapsedSeconds { get; }

        /// <summary>Initialize with a fixed duration in seconds. Can be called once per match.</summary>
        void Initialize(float durationSeconds);

        void StartClock();   // Start from full duration (or from current remaining if you prefer; we'll define later)
        void PauseClock();
        void ResumeClock();
        void StopClock();

        /// <summary>
        /// Fired when remaining seconds changes (tick). Throttling strategy is implementation-specific.
        /// </summary>
        event Action<float> OnTick;

        event Action OnStarted;
        event Action OnPaused;
        event Action OnResumed;

        /// <summary>Fired exactly once when it reaches 0 (or below), authoritative depending on implementation.</summary>
        event Action OnExpired;
    }
}
