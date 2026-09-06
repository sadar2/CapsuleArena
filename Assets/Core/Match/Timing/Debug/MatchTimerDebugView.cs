using UnityEngine;

namespace CapsuleArena.Core.Match.Timing.Debugging
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Vista de depuraciÃ³n exclusiva para el Inspector de Unity.
    /// Lee en tiempo de ejecuciÃ³n los valores internos de <see cref="LocalMatchTimerRunner.Service"/>
    /// y expone en campos legibles el estado del temporizador (reloj activo, en pausa, segundos restantes
    /// y formato amigable "MM:SS").
    /// No contiene lÃ³gica de jugabilidad ni es requerida por la interfaz de usuario final.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" junto al componente <see cref="LocalMatchTimerRunner"/>.
    /// </summary>
    public sealed class MatchTimerDebugView : MonoBehaviour
    {
        [Header("Source")]
        [Tooltip("Referencia al runner del temporizador que aloja el servicio.")]
        [SerializeField] private CapsuleArena.Core.Match.Timing.LocalMatchTimerRunner timerRunner;

        [Header("Runtime (Read Only)")]
        [SerializeField] private bool serviceReady;
        [SerializeField] private bool clockRunning;
        [SerializeField] private bool clockPaused;
        [SerializeField] private float remainingSeconds;
        [SerializeField] private int remainingWholeSeconds;

        /// <summary>Indica si el reloj estÃ¡ corriendo.</summary>
        public bool ClockRunning => clockRunning;
        /// <summary>Indica si el reloj estÃ¡ en pausa.</summary>
        public bool ClockPaused => clockPaused;

        [Header("Formatting")]
        [Tooltip("Tiempo restante formateado en minutos y segundos (MM:SS).")]
        [SerializeField] private string remainingMMSS;

        /// <summary>
        /// Auto-enlaza el componente LocalMatchTimerRunner al aÃ±adirlo en el Editor.
        /// </summary>
        private void Reset()
        {
            // auto-wire if dropped on MatchSystems
            if (timerRunner == null)
                timerRunner = GetComponent<CapsuleArena.Core.Match.Timing.LocalMatchTimerRunner>();
        }

        /// <summary>
        /// Actualiza los valores de depuraciÃ³n en cada fotograma.
        /// </summary>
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