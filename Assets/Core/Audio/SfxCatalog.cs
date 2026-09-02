using UnityEngine;

namespace CapsuleArena.Core.Audio
{
    /// <summary>
    /// Clips de SFX (Resources/SfxCatalog).
    /// </summary>
    [CreateAssetMenu(fileName = "SfxCatalog", menuName = "CapsuleArena/Audio/SFX Catalog")]
    public sealed class SfxCatalog : ScriptableObject
    {
        [Tooltip("Audio/SFX/QuickHit — golpe flojo (clic izquierdo).")]
        public AudioClip quickHit;

        [Tooltip("Audio/SFX/StrongHit — golpe fuerte.")]
        public AudioClip strongHit;

        [Tooltip("Audio/SFX/Snap — clic de botón de UI.")]
        public AudioClip snap;

        [Tooltip("Audio/SFX/EndGame — sting de GAME OVER (5s) antes del reporte.")]
        public AudioClip endGame;

        [Tooltip("Audio/SFX/fall — cae al suelo (grietas del castillo).")]
        public AudioClip fall;

        [Tooltip("Audio/SFX/dash — dash lateral (se corta a 1s).")]
        public AudioClip dash;

        [Tooltip("Audio/SFX/Jump — cada salto.")]
        public AudioClip jump;

        [Tooltip("Audio/SFX/run — loop mientras sprinta.")]
        public AudioClip run;

        [Tooltip("Audio/SFX/walk — loop mientras camina.")]
        public AudioClip walk;

        [Tooltip("Audio/SFX/ManOugh + manOugh2 — pelota golpea cápsula roja o amarilla.")]
        public AudioClip[] manHit;

        [Tooltip("Audio/SFX/WomanOugh + WomanOugh2 — pelota golpea cápsula azul o verde.")]
        public AudioClip[] womanHit;

        public static SfxCatalog Load()
        {
            return Resources.Load<SfxCatalog>("SfxCatalog");
        }
    }
}
