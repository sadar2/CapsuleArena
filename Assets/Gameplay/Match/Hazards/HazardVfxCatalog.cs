using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÓSITO:
    /// ScriptableObject catálogo centralizado de efectos visuales (partículas, overlays, materiales y texturas)
    /// y clips de audio asociados a los peligros ambientales y modificadores de pelota del juego.
    /// Contiene los prefabs de humo y polvo de impacto, materiales para la pelota (estándar, metálica, bomba, fuego),
    /// efectos de viento, shaders y cámaras de agua para la inundación, y partículas y sonido de detonación de bomba.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Como asset en `Assets/Resources/HazardVfxCatalog.asset`.
    /// Se crea o edita desde el menú contextual `CapsuleArena/Hazards/VFX Catalog`.
    ///
    /// DEPENDENCIAS:
    /// - Consumido síncronamente por <see cref="ArenaHazardBallDriver"/> y <see cref="ArenaHazardPresentation"/>
    ///   mediante el método estático <see cref="Load"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "HazardVfxCatalog", menuName = "CapsuleArena/Hazards/VFX Catalog")]
    public sealed class HazardVfxCatalog : ScriptableObject
    {
        [Tooltip("Prefab Assets/VFX/Smoke (partículas de fuego alrededor de la pelota).")]
        public GameObject fireSmokePrefab;

        [Tooltip("Prefab Assets/VFX/Dust (puff al golpear suelo o pared).")]
        public GameObject impactDustPrefab;

        [Header("Materiales de pelota")]
        [Tooltip("Material predeterminado de la pelota de fútbol.")]
        public Material standardBallMaterial;
        [Tooltip("Material de textura metálica cromada para la pelota de hierro.")]
        public Material metallicBallMaterial;
        [Tooltip("Material oscuro con textura de bomba para la pelota explosiva.")]
        public Material bombBallMaterial;
        [Tooltip("Material aditivo/emulsivo de fuego superpuesto.")]
        public Material fireOverlayMaterial;

        [Header("Audio")]
        [Tooltip("Audio/SFX/Fire — loop continuo mientras la pelota de fuego está activa.")]
        public AudioClip fireLoopClip;
        [Tooltip("Clip 2D reproducido una única vez al activarse el terremoto (Chinese Castle).")]
        public AudioClip earthquakeClip;
        [Range(0f, 1f)]
        [Tooltip("Volumen relativo del sonido de activación del terremoto.")]
        public float earthquakeVolume = 1f;
        [Tooltip("Clip 2D reproducido una única vez al activarse la pista de hielo (Japanese Town).")]
        public AudioClip iceGroundClip;
        [Range(0f, 1f)]
        [Tooltip("Volumen relativo del sonido de activación de la pista de hielo.")]
        public float iceGroundVolume = 1f;
        [Tooltip("Clip 2D reproducido una única vez al activarse la inundación (Old Ruins).")]
        public AudioClip waterFloodClip;
        [Range(0f, 1f)]
        [Tooltip("Volumen relativo del sonido de activación de la inundación.")]
        public float waterFloodVolume = 1f;

        [Header("Viento")]
        [Tooltip("Prefabs Vefects Wind VFX (flujos de líneas de aire + polvo en suspensión).")]
        public GameObject[] windVfxPrefabs;
        [Tooltip("Audio/SFX/WindSound — loop continuo mientras el viento lateral está activo.")]
        public AudioClip windLoopClip;

        [Header("Inundación (Ruins)")]
        [Tooltip("Prefab de superficie visual de agua para la inundación (Assets/Prefabs/VFX/WaterFloodVFX).")]
        public GameObject floodWaterPrefab;
        [Tooltip("Campo heredado de cámara de reflexión auxiliar (no utilizado en runtime).")]
        public GameObject floodReflectionCameraPrefab;

        [Header("Hielo (Japanese Town)")]
        [Tooltip("Prefab de la capa visual de hielo (Assets/Prefabs/VFX/IceGroundVFX).")]
        public GameObject iceGroundPrefab;
        [Tooltip("Prefab de partículas de nieve descendente (Assets/Prefabs/VFX/IceSnowVFX).")]
        public GameObject iceSnowVfxPrefab;

        [Header("Terremoto (Castillo Chino)")]
        [Tooltip("Prefab opcional de nubes de polvo marrón/beige emitidas desde el suelo durante el terremoto. Si es null, reutiliza impactDustPrefab tintado.")]
        public GameObject earthquakeDustPrefab;

        [Header("Explosión de pelota")]
        [Tooltip("Prefabs HQ Explosions (Resources/Explosions). Se elige uno al azar para variar la detonación.")]
        public GameObject[] explosionVfxPrefabs;
        [Tooltip("Escala mundial para normalizar la explosión. Los prefabs de la asset store vienen a escala 10.")]
        public float explosionVfxScale = 1.5f;
        [Tooltip("Audio/SFX/LoudExploxion — one-shot reproducido al detonar la pelota explosiva.")]
        public AudioClip explosionClip;

        [Header("HUD")]
        [Tooltip("Images/Crosshair_06 — textura para el punto de mira.")]
        public Texture2D crosshair;

        /// <summary>
        /// Carga síncronamente la instancia del catálogo desde la carpeta Resources.
        /// </summary>
        /// <returns>Instancia de <see cref="HazardVfxCatalog"/> o null si no existe.</returns>
        public static HazardVfxCatalog Load()
        {
            return Resources.Load<HazardVfxCatalog>("HazardVfxCatalog");
        }
    }
}