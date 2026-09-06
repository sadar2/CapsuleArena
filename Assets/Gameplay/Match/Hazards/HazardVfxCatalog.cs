using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÃ“SITO:
    /// ScriptableObject catÃ¡logo centralizado de efectos visuales (partÃ­culas, overlays, materiales y texturas)
    /// y clips de audio asociados a los peligros ambientales y modificadores de pelota del juego.
    /// Contiene los prefabs de humo y polvo de impacto, materiales para la pelota (estÃ¡ndar, metÃ¡lica, bomba, fuego),
    /// efectos de viento, shaders y cÃ¡maras de agua para la inundaciÃ³n, y partÃ­culas y sonido de detonaciÃ³n de bomba.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Como asset en `Assets/Resources/HazardVfxCatalog.asset`.
    /// Se crea o edita desde el menÃº contextual `CapsuleArena/Hazards/VFX Catalog`.
    ///
    /// DEPENDENCIAS:
    /// - Consumido sÃ­ncronamente por <see cref="ArenaHazardBallDriver"/> y <see cref="ArenaHazardPresentation"/>
    ///   mediante el mÃ©todo estÃ¡tico <see cref="Load"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "HazardVfxCatalog", menuName = "CapsuleArena/Hazards/VFX Catalog")]
    public sealed class HazardVfxCatalog : ScriptableObject
    {
        [Tooltip("Prefab Assets/VFX/Smoke (partÃ­culas de fuego alrededor de la pelota).")]
        public GameObject fireSmokePrefab;

        [Tooltip("Prefab Assets/VFX/Dust (puff al golpear suelo o pared).")]
        public GameObject impactDustPrefab;

        [Header("Materiales de pelota")]
        [Tooltip("Material predeterminado de la pelota de fÃºtbol.")]
        public Material standardBallMaterial;
        [Tooltip("Material de textura metÃ¡lica cromada para la pelota de hierro.")]
        public Material metallicBallMaterial;
        [Tooltip("Material oscuro con textura de bomba para la pelota explosiva.")]
        public Material bombBallMaterial;
        [Tooltip("Material aditivo/emulsivo de fuego superpuesto.")]
        public Material fireOverlayMaterial;

        [Header("Audio")]
        [Tooltip("Audio/SFX/Fire â€” loop continuo mientras la pelota de fuego estÃ¡ activa.")]
        public AudioClip fireLoopClip;

        [Header("Viento")]
        [Tooltip("Prefabs Vefects Wind VFX (flujos de lÃ­neas de aire + polvo en suspensiÃ³n).")]
        public GameObject[] windVfxPrefabs;
        [Tooltip("Audio/SFX/WindSound â€” loop continuo mientras el viento lateral estÃ¡ activo.")]
        public AudioClip windLoopClip;

        [Header("InundaciÃ³n (Ruis)")]
        [Tooltip("Resources/Water/Simple Water Shader/Prefabs/WaterBlock_50m")]
        public GameObject floodWaterPrefab;
        [Tooltip("CÃ¡mara de reflexiÃ³n auxiliar del paquete Simple Water Shader.")]
        public GameObject floodReflectionCameraPrefab;

        [Header("ExplosiÃ³n de pelota")]
        [Tooltip("Prefabs HQ Explosions (Resources/Explosions). Se elige uno al azar para variar la detonaciÃ³n.")]
        public GameObject[] explosionVfxPrefabs;
        [Tooltip("Escala mundial para normalizar la explosiÃ³n. Los prefabs de la asset store vienen a escala 10.")]
        public float explosionVfxScale = 1.5f;
        [Tooltip("Audio/SFX/LoudExploxion â€” one-shot reproducido al detonar la pelota explosiva.")]
        public AudioClip explosionClip;

        [Header("HUD")]
        [Tooltip("Images/Crosshair_06 â€” textura para el punto de mira.")]
        public Texture2D crosshair;

        /// <summary>
        /// Carga sÃ­ncronamente la instancia del catÃ¡logo desde la carpeta Resources.
        /// </summary>
        /// <returns>Instancia de <see cref="HazardVfxCatalog"/> o null si no existe.</returns>
        public static HazardVfxCatalog Load()
        {
            return Resources.Load<HazardVfxCatalog>("HazardVfxCatalog");
        }
    }
}