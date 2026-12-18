using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÓSITO:
    /// Catálogo centralizado en <c>Resources</c> con toda la configuración de tiempos, probabilidades,
    /// activación individual y parámetros físicos de los peligros de la arena (<see cref="ArenaHazardDirector.Tuning"/>).
    /// Permite que Local, Host y Guest consulten exactamente los mismos parámetros sin depender de que
    /// <see cref="ArenaHazardDirector"/> esté instanciado en el cliente remoto.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Como asset en <c>Assets/Resources/HazardSettings.asset</c> (menú <c>CapsuleArena/Hazards/Settings</c>).
    /// Si el asset no existe en disco, se crea una instancia de respaldo en memoria con los valores predeterminados.
    /// </summary>
    [CreateAssetMenu(fileName = "HazardSettings", menuName = "CapsuleArena/Hazards/Settings")]
    public sealed class HazardSettings : ScriptableObject
    {
        private const string ResourcePath = "HazardSettings";

        [SerializeField] private ArenaHazardDirector.Tuning tuning = new ArenaHazardDirector.Tuning();

        /// <summary>Bloque completo de configuración de peligros de la arena.</summary>
        public ArenaHazardDirector.Tuning Tuning => tuning ??= new ArenaHazardDirector.Tuning();

        private static HazardSettings _cached;
        private static bool _loggedMissingAsset;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _cached = null;
            _loggedMissingAsset = false;
        }

        /// <summary>
        /// Carga y cachea una única vez el asset <c>Resources/HazardSettings</c>.
        /// Si no existe, genera un respaldo seguro en memoria conservando los valores por defecto.
        /// </summary>
        public static HazardSettings Load()
        {
            if (_cached != null)
                return _cached;

            var loaded = Resources.Load<HazardSettings>(ResourcePath);
            if (loaded != null)
            {
                _cached = loaded;
                return _cached;
            }

            if (!_loggedMissingAsset)
            {
                _loggedMissingAsset = true;
                Debug.LogWarning(
                    "[HazardSettings] No se encontró 'Assets/Resources/HazardSettings.asset'. " +
                    "Se utilizará la configuración predeterminada en memoria.");
            }

            var fallback = CreateInstance<HazardSettings>();
            fallback.hideFlags = HideFlags.HideAndDontSave;
            _cached = fallback;
            return _cached;
        }

        /// <summary>
        /// Devuelve la configuración activa para Local, Host y Guest sin requerir instancia local de <see cref="ArenaHazardDirector"/>.
        /// </summary>
        public static ArenaHazardDirector.Tuning ResolveTuning()
        {
            var director = ArenaHazardDirector.Instance;
            if (director != null)
                return director.Settings;

            return Load().Tuning;
        }
    }
}
