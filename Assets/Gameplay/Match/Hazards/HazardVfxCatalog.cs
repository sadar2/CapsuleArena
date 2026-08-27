using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// VFX de hazards (Resources/HazardVfxCatalog).
    /// </summary>
    [CreateAssetMenu(fileName = "HazardVfxCatalog", menuName = "CapsuleArena/Hazards/VFX Catalog")]
    public sealed class HazardVfxCatalog : ScriptableObject
    {
        [Tooltip("Prefab Assets/VFX/Smoke (partículas de fuego alrededor de la pelota).")]
        public GameObject fireSmokePrefab;

        [Tooltip("Prefab Assets/VFX/Dust (puff al golpear suelo o pared).")]
        public GameObject impactDustPrefab;

        [Header("Materiales de pelota")]
        public Material standardBallMaterial;
        public Material metallicBallMaterial;
        public Material bombBallMaterial;
        public Material fireOverlayMaterial;

        [Header("Audio")]
        [Tooltip("Audio/SFX/Fire — loop mientras la pelota de fuego está activa.")]
        public AudioClip fireLoopClip;

        [Header("Viento")]
        [Tooltip("Prefabs Vefects Wind VFX (flujos + polvo).")]
        public GameObject[] windVfxPrefabs;
        [Tooltip("Audio/SFX/WindSound — loop mientras el viento está activo.")]
        public AudioClip windLoopClip;

        [Header("Inundación (Ruis)")]
        [Tooltip("Prefabs/ExternalResources/Water/Simple Water Shader/Prefabs/WaterBlock_50m")]
        public GameObject floodWaterPrefab;
        [Tooltip("Cámara de reflexión del pack Simple Water Shader.")]
        public GameObject floodReflectionCameraPrefab;

        [Header("Explosión de pelota")]
        [Tooltip("Prefabs HQ Explosions (ExternalResources/Explosions). Se elige uno al azar.")]
        public GameObject[] explosionVfxPrefabs;
        [Tooltip("Escala mundial. Los prefabs vienen a escala 10 (demo enorme).")]
        public float explosionVfxScale = 1.5f;
        [Tooltip("Audio/SFX/LoudExploxion — one-shot al detonar.")]
        public AudioClip explosionClip;

        [Header("HUD")]
        [Tooltip("Images/Crosshair_06 — punto de mira.")]
        public Texture2D crosshair;

        public static HazardVfxCatalog Load()
        {
            return Resources.Load<HazardVfxCatalog>("HazardVfxCatalog");
        }
    }
}
