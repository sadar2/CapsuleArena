using System;

namespace CapsuleArena.Core.Match.Timing
{
    /// <summary>
    /// PROPÓSITO:
    /// Interfaz de abstracción para el reloj de partido.
    /// Define el contrato que deben cumplir tanto los relojes locales como los relojes sincronizados por red.
    /// Diseñada deliberadamente para ser agnóstica de la interfaz de usuario (UI) y de la máquina de estados (<c>GameStateManager</c>).
    /// </summary>
    public interface IMatchClock
    {
        /// <summary>Indica si el reloj se encuentra en marcha activa.</summary>
        bool IsRunning { get; }

        /// <summary>Indica si el reloj está temporalmente pausado.</summary>
        bool IsPaused { get; }

        /// <summary>Tiempo restante en segundos.</summary>
        float RemainingSeconds { get; }

        /// <summary>Tiempo transcurrido en segundos desde que arrancó el reloj.</summary>
        float ElapsedSeconds { get; }

        /// <summary>Inicializa el reloj con una duración total fija en segundos.</summary>
        void Initialize(float durationSeconds);

        /// <summary>Pone en marcha el reloj desde su duración configurada.</summary>
        void StartClock();
        /// <summary>Pausa el avance del tiempo.</summary>
        void PauseClock();
        /// <summary>Reanuda el avance del tiempo.</summary>
        void ResumeClock();
        /// <summary>Detiene el reloj por completo.</summary>
        void StopClock();

        /// <summary>Evento emitido periódicamente con el tiempo restante actualizado.</summary>
        event Action<float> OnTick;

        /// <summary>Evento emitido al arrancar el reloj.</summary>
        event Action OnStarted;
        /// <summary>Evento emitido al pausar el reloj.</summary>
        event Action OnPaused;
        /// <summary>Evento emitido al reanudar el reloj.</summary>
        event Action OnResumed;

        /// <summary>Evento emitido exactamente una vez cuando el tiempo restante alcanza o cruza el cero.</summary>
        event Action OnExpired;
    }
}