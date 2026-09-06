using System;
using UnityEngine;

namespace CapsuleArena.Core.Match.Timing
{
    /// <summary>
    /// PROPÃ“SITO:
    /// ImplementaciÃ³n MonoBehaviour de <see cref="IMatchClock"/> para el cronometraje de partidas locales.
    /// Acumula el tiempo transcurrido en <see cref="Update"/> empleando opcionalmente tiempo no escalado
    /// (<see cref="Time.unscaledDeltaTime"/>) para ser insensible a la pausa del motor de fÃ­sicas (<see cref="Time.timeScale"/> = 0),
    /// emite eventos periÃ³dicos de tick (<see cref="tickIntervalSeconds"/>) y dispara <see cref="OnExpired"/>
    /// de forma estricta una Ãºnica vez al alcanzar el tiempo cero.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Adjunto al GameObject "MatchSystems" en la escena de partido local.
    /// </summary>
    public sealed class LocalMatchClock : MonoBehaviour, IMatchClock
    {
        [Header("Settings")]
        [Tooltip("Si es true, calcula el tiempo con Time.unscaledDeltaTime (no se congela al pausar el juego).")]
        [SerializeField] private bool useUnscaledTime = true;
        [Tooltip("Intervalo en segundos entre cada emisiÃ³n del evento OnTick.")]
        [SerializeField] private float tickIntervalSeconds = 0.1f;

        public bool IsRunning { get; private set; }
        public bool IsPaused { get; private set; }

        public float RemainingSeconds { get; private set; }
        public float ElapsedSeconds { get; private set; }

        public event Action<float> OnTick;
        public event Action OnStarted;
        public event Action OnPaused;
        public event Action OnResumed;
        public event Action OnExpired;

        private float _durationSeconds;
        private float _tickAccumulator;
        private bool _expiredFired;

        /// <summary>Permite activar o desactivar el uso de tiempo no escalado.</summary>
        public bool UseUnscaledTime
        {
            get => useUnscaledTime;
            set => useUnscaledTime = value;
        }

        /// <summary>
        /// Inicializa los acumuladores de tiempo con la duraciÃ³n en segundos especificada.
        /// </summary>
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

        /// <summary>
        /// Arranca el reloj y emite las seÃ±ales iniciales de inicio y primer tick.
        /// </summary>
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

        /// <summary>Pausa el avance del cronÃ³metro.</summary>
        public void PauseClock()
        {
            if (!IsRunning || IsPaused) return;
            IsPaused = true;
            OnPaused?.Invoke();
        }

        /// <summary>Reanuda el avance del cronÃ³metro.</summary>
        public void ResumeClock()
        {
            if (!IsRunning || !IsPaused) return;
            IsPaused = false;
            OnResumed?.Invoke();
        }

        /// <summary>Detiene el reloj.</summary>
        public void StopClock()
        {
            IsRunning = false;
            IsPaused = false;
        }

        /// <summary>
        /// Avanza el contador de tiempo en cada fotograma y comprueba si ha expirado.
        /// </summary>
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

        /// <summary>
        /// Emite el evento <see cref="OnExpired"/> garantizando que solo ocurra una vez.
        /// </summary>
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