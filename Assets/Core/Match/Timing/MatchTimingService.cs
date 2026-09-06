using System;
using UnityEngine;

namespace CapsuleArena.Core.Match.Timing
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Servicio de reglas de dominio de partido: transforma un reloj crudo (<see cref="IMatchClock"/>)
    /// en tiempo reglamentario de partido y emite el evento de alto nivel <see cref="OnMatchEnded"/>
    /// cuando el tiempo expira.
    /// Los controladores de interfaz (HUD) y la mÃ¡quina de estados (<c>GameStateManager</c>) deben suscribirse
    /// a este servicio, en lugar de interactuar directamente con los relojes de bajo nivel.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase C# de servicio pura. Alojada por <see cref="LocalMatchTimerRunner"/> en partidas locales
    /// o por bootstraps online en partidas de red.
    /// </summary>
    public sealed class MatchTimerService
    {
        /// <summary>Indica si el servicio ha sido inicializado con un reloj vÃ¡lido.</summary>
        public bool IsInitialized { get; private set; }
        /// <summary>Indica si el reloj estÃ¡ avanzando activamente sin pausas.</summary>
        public bool IsRunning => _clock != null && _clock.IsRunning && !_clock.IsPaused;

        /// <summary>Segundos restantes en el partido.</summary>
        public float RemainingSeconds => _clock?.RemainingSeconds ?? 0f;
        /// <summary>DuraciÃ³n total del partido en segundos.</summary>
        public float DurationSeconds { get; private set; }

        /// <summary>Evento emitido al producirse una variaciÃ³n en el tiempo restante.</summary>
        public event Action<float> OnMatchTimeChanged;
        /// <summary>Evento emitido al agotarse por completo el tiempo reglamentario.</summary>
        public event Action OnMatchEnded;

        private IMatchClock _clock;
        private bool _endedFired;

        /// <summary>
        /// Vincula el reloj fÃ­sico al servicio, establece la duraciÃ³n y suscribe eventos.
        /// </summary>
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

        /// <summary>Inicia la cuenta atrÃ¡s del reloj.</summary>
        public void Start()
        {
            if (!IsInitialized) throw new InvalidOperationException("MatchTimerService not initialized.");
            if (_endedFired) return;

            _clock.StartClock();
        }

        /// <summary>Pausa el avance del tiempo.</summary>
        public void Pause()
        {
            if (!IsInitialized || _endedFired) return;
            _clock.PauseClock();
        }

        /// <summary>Reanuda el avance del tiempo.</summary>
        public void Resume()
        {
            if (!IsInitialized || _endedFired) return;
            _clock.ResumeClock();
        }

        /// <summary>Detiene el reloj.</summary>
        public void Stop()
        {
            if (!IsInitialized) return;
            _clock.StopClock();
        }

        /// <summary>
        /// Desvincula los eventos y libera las referencias del reloj.
        /// </summary>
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