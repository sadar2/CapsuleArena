using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// ScriptableObject catÃ¡logo que contiene las referencias a los materiales de Skybox
    /// utilizados durante las diferentes fases temporales del partido (cielo diurno y cielo de puesta de sol).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Como asset de proyecto en la ruta `Assets/Resources/MatchAtmosphereCatalog.asset`.
    /// Se crea o edita desde el menÃº contextual `CapsuleArena/Match/Atmosphere Catalog`.
    ///
    /// DEPENDENCIAS:
    /// - Consumido sÃ­ncronamente por <see cref="MatchAtmosphere"/> mediante su mÃ©todo <see cref="Load"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "MatchAtmosphereCatalog", menuName = "CapsuleArena/Match/Atmosphere Catalog")]
    public sealed class MatchAtmosphereCatalog : ScriptableObject
    {
        [Tooltip("Material de Skybox para la primera mitad del encuentro (Images/Skybox/SkyboxDay).")]
        public Material skyboxDay;

        [Tooltip("Material de Skybox para la segunda mitad del encuentro (Images/Skybox/SkyboxSunset).")]
        public Material skyboxSun;

        [Tooltip("Material de Skybox para el tramo final / clímax nocturno (Images/Skybox/SkyboxNight).")]
        public Material skyboxNight;

        /// <summary>
        /// Carga sÃ­ncronamente el asset de catÃ¡logo desde la carpeta Resources.
        /// </summary>
        /// <returns>Instancia de <see cref="MatchAtmosphereCatalog"/> o null si no se encuentra.</returns>
        public static MatchAtmosphereCatalog Load()
        {
            return Resources.Load<MatchAtmosphereCatalog>("MatchAtmosphereCatalog");
        }
    }
}