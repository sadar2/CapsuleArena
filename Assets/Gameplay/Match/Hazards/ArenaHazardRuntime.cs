using System;
using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÃ“SITO:
    /// AlmacÃ©n estÃ¡tico de estado y bus de eventos para las tres pistas independientes de peligros
    /// de la arena (Peligro Ãšnico de Escenario, Modificadores Activables y Modificador de Pelota).
    /// Mantiene tanto el estado activo como el estado de advertencia previa (Warning).
    /// Es actualizado exclusivamente por la autoridad de la partida (<see cref="ArenaHazardDirector"/>
    /// en el Servidor/Host o la sincronizaciÃ³n en red de <see cref="CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline"/>)
    /// y leÃ­do por los controladores de fÃ­sicas, la pelota y la interfaz HUD (<see cref="CapsuleArena.UI.HUD.MatchHudController"/>).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase puramente estÃ¡tica. No se adjunta como componente MonoBehaviour a GameObjects.
    /// </summary>
    public static class ArenaHazardRuntime
    {
        /// <summary>Peligro Ãºnico de escenario actualmente activo o en fase de advertencia.</summary>
        public static UniqueScenarioHazard Unique { get; private set; }

        /// <summary>Indica si el peligro Ãºnico se encuentra en su fase preliminar de aviso (pre-terremoto, etc.).</summary>
        public static bool UniqueWarning { get; private set; }

        /// <summary>Peligros activables acumulables actualmente activos.</summary>
        public static ActivatableHazard Activatable { get; private set; }

        /// <summary>Peligros activables en fase de advertencia inminente.</summary>
        public static ActivatableHazard ActivatableWarning { get; private set; }

        /// <summary>Modificador de pelota actualmente activo o en advertencia.</summary>
        public static BallHazard Ball { get; private set; }

        /// <summary>Indica si el modificador de la pelota estÃ¡ en periodo preliminar de advertencia.</summary>
        public static bool BallWarning { get; private set; }

        /// <summary>Signo de direcciÃ³n del viento (+1 o -1 a lo largo del eje lateral del estadio).</summary>
        public static float WindSign { get; private set; } = 1f;

        /// <summary>Indica si actualmente la ráfaga/oleada de viento está activa o en pausa de calma.</summary>
        public static bool IsWindGustActive { get; private set; } = true;

        /// <summary>Evento disparado siempre que cualquier estado o aviso de peligro sufre una alteraciÃ³n.</summary>
        public static event Action OnChanged;

        /// <summary>
        /// Comprueba si un flag especÃ­fico de peligro activable estÃ¡ encendido en el estado actual.
        /// </summary>
        public static bool Has(ActivatableHazard flag) => (Activatable & flag) != 0;

        /// <summary>
        /// Aplica una instantÃ¡nea completa (snapshot) de los estados de peligro.
        /// Si detecta cambios respecto al estado previo, invoca el evento <see cref="OnChanged"/>.
        /// </summary>
        /// <param name="unique">Peligro Ãºnico de escenario a mostrar.</param>
        /// <param name="uniqueWarning">True si el peligro Ãºnico estÃ¡ en fase de advertencia.</param>
        /// <param name="activatable">MÃ¡scara de peligros activables en vigor.</param>
        /// <param name="activatableWarning">MÃ¡scara de peligros activables en advertencia.</param>
        /// <param name="ball">Modificador de pelota a mostrar.</param>
        /// <param name="ballWarning">True si el modificador de pelota estÃ¡ en advertencia.</param>
        /// <param name="windSign">DirecciÃ³n del viento.</param>
        /// <param name="isWindGustActive">True si la oleada de viento sopla activamente; False si está en pausa.</param>
        /// <returns>True si hubo algÃºn cambio de estado respecto a la instantÃ¡nea anterior; False si eran idÃ©nticos.</returns>
        public static bool ApplySnapshot(
            UniqueScenarioHazard unique,
            bool uniqueWarning,
            ActivatableHazard activatable,
            ActivatableHazard activatableWarning,
            BallHazard ball,
            bool ballWarning,
            float windSign,
            bool isWindGustActive = true)
        {
            bool changed =
                Unique != unique ||
                UniqueWarning != uniqueWarning ||
                Activatable != activatable ||
                ActivatableWarning != activatableWarning ||
                Ball != ball ||
                BallWarning != ballWarning ||
                !Mathf.Approximately(WindSign, windSign) ||
                IsWindGustActive != isWindGustActive;

            Unique = unique;
            UniqueWarning = uniqueWarning;
            Activatable = activatable;
            ActivatableWarning = activatableWarning;
            Ball = ball;
            BallWarning = ballWarning;
            WindSign = windSign == 0f ? 1f : Mathf.Sign(windSign);
            IsWindGustActive = isWindGustActive;

            if (changed)
                OnChanged?.Invoke();

            return changed;
        }

        /// <summary>
        /// Reinicia todos los peligros y advertencias a su estado neutral (<see cref="UniqueScenarioHazard.None"/>, etc.).
        /// Invocado al finalizar la partida o descargar la escena.
        /// </summary>
        public static void Clear()
        {
            ApplySnapshot(
                UniqueScenarioHazard.None, false,
                ActivatableHazard.None, ActivatableHazard.None,
                BallHazard.None, false,
                1f, false);
        }
    }
}