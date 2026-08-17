using UnityEngine;

namespace CapsuleArena.Core.Match.Timing.Debugging
{
    /// <summary>
    /// Inspector-only debug view. Reads timer service and exposes values for runtime verification.
    /// Not used by gameplay/UI logic.
    /// </summary>
    public sealed class MatchTimerDebugView : MonoBehaviour
    {
        [Header("Source")]
        [SerializeField] private CapsuleArena.Core.Match.Timing.LocalMatchTimerRunner timerRunner;

        [Header("Runtime (Read Only)")]
        [SerializeField] private bool serviceReady;
        [SerializeField] private bool clockRunning;
        [SerializeField] private bool clockPaused;
        [SerializeField] private float remainingSeconds;
        [SerializeField] private int remainingWholeSeconds;

        public bool ClockRunning => clockRunning;
        public bool ClockPaused => clockPaused;

        [Header("Formatting")]
        [SerializeField] private string remainingMMSS;

        private void Reset()
        {
            // auto-wire if dropped on MatchSystems
            if (timerRunner == null)
                timerRunner = GetComponent<CapsuleArena.Core.Match.Timing.LocalMatchTimerRunner>();
        }

        private void Update()
        {
            serviceReady = timerRunner != null && timerRunner.Service != null;
            if (!serviceReady)
            {
                clockRunning = false;
                clockPaused = false;
                remainingSeconds = 0f;
                remainingWholeSeconds = 0;
                remainingMMSS = "--:--";
                return;
            }

            var service = timerRunner.Service;
            remainingSeconds = service.RemainingSeconds;
            remainingWholeSeconds = Mathf.CeilToInt(remainingSeconds);

            // Note: these are derived best-effort; service doesn't expose full flags (by design).
            // We'll show running state based on "remaining decreasing" in future if needed.
            // For now: you can still observe remaining decreasing live.
            clockRunning = true;
            clockPaused = false;

            int mm = remainingWholeSeconds / 60;
            int ss = remainingWholeSeconds % 60;
            remainingMMSS = $"{mm:00}:{ss:00}";
        }
    }
}

