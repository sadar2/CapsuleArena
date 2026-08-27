using System;
using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// Estado actual de las 3 pistas. Lo escribe el director (host) y lo leen motor, pelota y UI.
    /// </summary>
    public static class ArenaHazardRuntime
    {
        public static UniqueScenarioHazard Unique { get; private set; }
        public static bool UniqueWarning { get; private set; }
        public static ActivatableHazard Activatable { get; private set; }
        public static ActivatableHazard ActivatableWarning { get; private set; }
        public static BallHazard Ball { get; private set; }
        public static bool BallWarning { get; private set; }
        public static float WindSign { get; private set; } = 1f;

        public static event Action OnChanged;

        public static bool Has(ActivatableHazard flag) => (Activatable & flag) != 0;

        public static bool ApplySnapshot(
            UniqueScenarioHazard unique,
            bool uniqueWarning,
            ActivatableHazard activatable,
            ActivatableHazard activatableWarning,
            BallHazard ball,
            bool ballWarning,
            float windSign)
        {
            bool changed =
                Unique != unique ||
                UniqueWarning != uniqueWarning ||
                Activatable != activatable ||
                ActivatableWarning != activatableWarning ||
                Ball != ball ||
                BallWarning != ballWarning ||
                !Mathf.Approximately(WindSign, windSign);

            Unique = unique;
            UniqueWarning = uniqueWarning;
            Activatable = activatable;
            ActivatableWarning = activatableWarning;
            Ball = ball;
            BallWarning = ballWarning;
            WindSign = windSign == 0f ? 1f : Mathf.Sign(windSign);

            if (changed)
                OnChanged?.Invoke();

            return changed;
        }

        public static void Clear()
        {
            ApplySnapshot(
                UniqueScenarioHazard.None, false,
                ActivatableHazard.None, ActivatableHazard.None,
                BallHazard.None, false, 1f);
        }
    }
}
