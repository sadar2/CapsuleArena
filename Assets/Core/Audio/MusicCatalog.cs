using UnityEngine;

namespace CapsuleArena.Core.Audio
{
    public enum MusicTheme
    {
        Menus,
        Match,
        EndMatch,
        Rankings
    }

    /// <summary>
    /// Catálogo de música (Resources/MusicCatalog).
    /// Más adelante: varias pistas por categoría y selección aleatoria.
    /// </summary>
    [CreateAssetMenu(
        fileName = "MusicCatalog",
        menuName = "CapsuleArena/Audio/Music Catalog")]
    public sealed class MusicCatalog : ScriptableObject
    {
        [Header("Paneles / menús (Neon Arena Rush, …)")]
        public AudioClip[] menusClips;

        [Header("Partida (Hard Training, …)")]
        public AudioClip[] matchClips;

        [Header("Fin de partida (EndMatchResult, …)")]
        public AudioClip[] endMatchClips;

        [Header("Rankings (VictoryMonument, …)")]
        public AudioClip[] rankingsClips;

        public static MusicCatalog Load()
        {
            return Resources.Load<MusicCatalog>("MusicCatalog");
        }

        public AudioClip Pick(MusicTheme theme)
        {
            AudioClip[] pool = theme switch
            {
                MusicTheme.Menus => menusClips,
                MusicTheme.Match => matchClips,
                MusicTheme.EndMatch => endMatchClips,
                MusicTheme.Rankings => rankingsClips,
                _ => menusClips
            };

            if (pool == null || pool.Length == 0)
                return null;

            // Hoy: primera pista. Mañana: Random.Range(0, pool.Length).
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null)
                    return pool[i];
            }

            return null;
        }
    }
}
