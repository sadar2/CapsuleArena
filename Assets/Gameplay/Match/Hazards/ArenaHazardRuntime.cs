using System;
using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÓSITO:
    /// Almacén estático de estado y bus de eventos para las tres pistas independientes de peligros
    /// de la arena (Peligro Único de Escenario, Modificadores Activables y Modificador de Pelota).
    /// Mantiene tanto el estado activo como el estado de advertencia previa (Warning).
    /// Es actualizado exclusivamente por la autoridad de la partida (<see cref="ArenaHazardDirector"/>
    /// en el Servidor/Host o la sincronización en red de <see cref="CapsuleArena.Core.Networking.Runtime.NetworkMatchBootstrapOnline"/>)
    /// y leído por los controladores de físicas, la pelota y la interfaz HUD (<see cref="CapsuleArena.UI.HUD.MatchHudController"/>).
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase puramente estática. No se adjunta como componente MonoBehaviour a GameObjects.
    /// </summary>
    public static class ArenaHazardRuntime
    {
        /// <summary>Peligro único de escenario actualmente activo o en fase de advertencia.</summary>
        public static UniqueScenarioHazard Unique { get; private set; }

        /// <summary>Indica si el peligro único se encuentra en su fase preliminar de aviso (pre-terremoto, etc.).</summary>
        public static bool UniqueWarning { get; private set; }

        /// <summary>Peligros activables acumulables actualmente activos.</summary>
        public static ActivatableHazard Activatable { get; private set; }

        /// <summary>Peligros activables en fase de advertencia inminente.</summary>
        public static ActivatableHazard ActivatableWarning { get; private set; }

        /// <summary>Modificador de pelota actualmente activo o en advertencia.</summary>
        public static BallHazard Ball { get; private set; }

        /// <summary>Indica si el modificador de la pelota está en periodo preliminar de advertencia.</summary>
        public static bool BallWarning { get; private set; }

        /// <summary>Índice cardinal del viento (0=Norte/+Z, 1=Sur/-Z, 2=Este/+X, 3=Oeste/-X).</summary>
        public static float WindSign { get; private set; } = 0f;

        /// <summary>Indica si actualmente la ráfaga/oleada de viento está activa o en pausa de calma.</summary>
        public static bool IsWindGustActive { get; private set; } = false;

        /// <summary>Evento disparado siempre que cualquier estado o aviso de peligro sufre una alteración.</summary>
        public static event Action OnChanged;

        /// <summary>
        /// Normaliza el código cardinal del viento (0=Norte/+Z, 1=Sur/-Z, 2=Este/+X, 3=Oeste/-X),
        /// manteniendo compatibilidad segura con valores legados (-1 = Oeste).
        /// </summary>
        public static int NormalizeWindDirectionIndex(float windCode)
        {
            if (Mathf.Approximately(windCode, -1f))
                return 3;
            int idx = Mathf.RoundToInt(windCode);
            if (idx >= 0 && idx <= 3)
                return idx;
            return 2;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Unique = UniqueScenarioHazard.None;
            UniqueWarning = false;
            Activatable = ActivatableHazard.None;
            ActivatableWarning = ActivatableHazard.None;
            Ball = BallHazard.None;
            BallWarning = false;
            WindSign = 0f;
            IsWindGustActive = false;
            OnChanged = null;
            ArenaHazardGameplay.ClearCaches();
        }

        /// <summary>
        /// Comprueba si un flag específico de peligro activable está encendido en el estado actual.
        /// </summary>
        public static bool Has(ActivatableHazard flag) => (Activatable & flag) != 0;

        /// <summary>
        /// Aplica una instantánea completa (snapshot) de los estados de peligro.
        /// Si detecta cambios respecto al estado previo, invoca el evento <see cref="OnChanged"/>.
        /// </summary>
        /// <param name="unique">Peligro único de escenario a mostrar.</param>
        /// <param name="uniqueWarning">True si el peligro único está en fase de advertencia.</param>
        /// <param name="activatable">Máscara de peligros activables en vigor.</param>
        /// <param name="activatableWarning">Máscara de peligros activables en advertencia.</param>
        /// <param name="ball">Modificador de pelota a mostrar.</param>
        /// <param name="ballWarning">True si el modificador de pelota está en advertencia.</param>
        /// <param name="windSign">Dirección del viento.</param>
        /// <param name="isWindGustActive">True si la oleada de viento sopla activamente; False si está en pausa.</param>
        /// <returns>True si hubo algún cambio de estado respecto a la instantánea anterior; False si eran idénticos.</returns>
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
            float normalizedWind = NormalizeWindDirectionIndex(windSign);
            bool changed =
                Unique != unique ||
                UniqueWarning != uniqueWarning ||
                Activatable != activatable ||
                ActivatableWarning != activatableWarning ||
                Ball != ball ||
                BallWarning != ballWarning ||
                !Mathf.Approximately(WindSign, normalizedWind) ||
                IsWindGustActive != isWindGustActive;

            Unique = unique;
            UniqueWarning = uniqueWarning;
            Activatable = activatable;
            ActivatableWarning = activatableWarning;
            Ball = ball;
            BallWarning = ballWarning;
            WindSign = normalizedWind;
            IsWindGustActive = isWindGustActive;

            if (changed)
                OnChanged?.Invoke();

            return changed;
        }

        /// <summary>
        /// Reinicia todos los peligros y advertencias a su estado neutral (<see cref="UniqueScenarioHazard.None"/>, etc.)
        /// y limpia los cachés de escena asociados. Invocado al finalizar la partida o descargar la escena.
        /// </summary>
        public static void Clear()
        {
            ApplySnapshot(
                UniqueScenarioHazard.None, false,
                ActivatableHazard.None, ActivatableHazard.None,
                BallHazard.None, false,
                1f, false);
            ArenaHazardGameplay.ClearCaches();
        }
    }
}