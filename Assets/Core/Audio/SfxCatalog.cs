using UnityEngine;

namespace CapsuleArena.Core.Audio
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// CatÃ¡logo de recursos de efectos de sonido (ScriptableObject) que centraliza todos los clips de audio
    /// de acciones fÃ­sicas, combate y eventos de interfaz del juego CapsuleArena.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se almacena como un asset en "Assets/Resources/SfxCatalog.asset".
    /// Se carga en runtime mediante SfxCatalog.Load() usando Resources.Load.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - quickHit: Golpe flojo (clic izquierdo).
    /// - strongHit: Golpe cargado fuerte.
    /// - snap: Clic de interacciÃ³n sobre botones de interfaz.
    /// - endGame: Sting triunfal de Game Over (5s) antes del reporte de fin de partido.
    /// - fall: CaÃ­da del jugador ante grietas y terremotos en el castillo chino.
    /// - dash: Desplazamiento rÃ¡pido lateral.
    /// - jump: Salto del jugador.
    /// - run / walk: Sonidos de pasos.
    /// - manHit / womanHit: Arreglos de voces de impacto diferenciadas segÃºn el color de cÃ¡psula (rojo/amarillo vs azul/verde).
    /// =================================================================================================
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

        [Tooltip("Audio/SFX/Goal — celebración de gol.")]
        public AudioClip goal;

        [Tooltip("Audio/SFX/Morphing — cambio de estado de pelota y respawn.")]
        public AudioClip morphing;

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

        /// <summary>
        /// Carga el asset SfxCatalog desde la carpeta Resources.
        /// </summary>
        /// <returns>La instancia del catÃ¡logo cargado, o null si no se encuentra.</returns>
        public static SfxCatalog Load()
        {
            return Resources.Load<SfxCatalog>("SfxCatalog");
        }
    }
}