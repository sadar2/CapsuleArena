using UnityEngine;

namespace Gameplay.Match
{
    [CreateAssetMenu(fileName = "MatchAtmosphereCatalog", menuName = "CapsuleArena/Match/Atmosphere Catalog")]
    public sealed class MatchAtmosphereCatalog : ScriptableObject
    {
        [Tooltip("Images/Skybox/SkyboxDay — primera mitad.")]
        public Material skyboxDay;

        [Tooltip("Images/Skybox/SkyboxSunset (SkyboxSun) — segunda mitad.")]
        public Material skyboxSun;

        public static MatchAtmosphereCatalog Load()
        {
            return Resources.Load<MatchAtmosphereCatalog>("MatchAtmosphereCatalog");
        }
    }
}
