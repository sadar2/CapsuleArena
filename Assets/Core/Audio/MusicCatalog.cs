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
    /// En partida elige una pista al azar y la mantiene hasta el final del partido.
    /// </summary>
    [CreateAssetMenu(
        fileName = "MusicCatalog",
        menuName = "CapsuleArena/Audio/Music Catalog")]
    public sealed class MusicCatalog : ScriptableObject
    {
        [Header("Paneles / menús (Neon Arena Rush, …)")]
        public AudioClip[] menusClips;

        [Header("Partida (Hard Training, MortalKombat, Vine a Ganar, …)")]
        public AudioClip[] matchClips;

        [Header("Fin de partida (EndMatchResult, …)")]
        public AudioClip[] endMatchClips;

        [Header("Rankings (VictoryMonument, …)")]
        public AudioClip[] rankingsClips;

        private AudioClip _lockedMatchClip;
        private int _lockedMatchIndex = -1;
        private int _lastMatchIndex = -1;

        public int LockedMatchIndex => _lockedMatchIndex;

        public static MusicCatalog Load()
        {
            return Resources.Load<MusicCatalog>("MusicCatalog");
        }

        public void UnlockMatchClip()
        {
            _lockedMatchClip = null;
            _lockedMatchIndex = -1;
        }

        public AudioClip LockMatchClip(int index)
        {
            _lockedMatchClip = ClipAt(matchClips, index);
            _lockedMatchIndex = IndexOf(matchClips, _lockedMatchClip);
            if (_lockedMatchIndex >= 0)
                _lastMatchIndex = _lockedMatchIndex;
            return _lockedMatchClip;
        }

        public AudioClip Pick(MusicTheme theme)
        {
            if (theme == MusicTheme.Match)
                return PickLockedMatch();

            AudioClip[] pool = theme switch
            {
                MusicTheme.Menus => menusClips,
                MusicTheme.EndMatch => endMatchClips,
                MusicTheme.Rankings => rankingsClips,
                _ => menusClips
            };

            return FirstNonNull(pool);
        }

        private AudioClip PickLockedMatch()
        {
            if (_lockedMatchClip != null)
                return _lockedMatchClip;

            int count = CountNonNull(matchClips);
            if (count <= 0)
                return null;

            int pick = Random.Range(0, count);
            if (count > 1)
            {
                int guard = 0;
                while (IndexOfNonNull(matchClips, pick) == _lastMatchIndex && guard++ < 8)
                    pick = Random.Range(0, count);
            }

            _lockedMatchClip = NthNonNull(matchClips, pick);
            _lockedMatchIndex = IndexOf(matchClips, _lockedMatchClip);
            _lastMatchIndex = _lockedMatchIndex;
            return _lockedMatchClip;
        }

        private static AudioClip FirstNonNull(AudioClip[] pool)
        {
            if (pool == null)
                return null;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null)
                    return pool[i];
            }

            return null;
        }

        private static AudioClip ClipAt(AudioClip[] pool, int index)
        {
            if (pool == null || index < 0 || index >= pool.Length)
                return FirstNonNull(pool);
            return pool[index] != null ? pool[index] : FirstNonNull(pool);
        }

        private static int CountNonNull(AudioClip[] pool)
        {
            if (pool == null)
                return 0;
            int n = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null)
                    n++;
            }

            return n;
        }

        private static AudioClip NthNonNull(AudioClip[] pool, int n)
        {
            if (pool == null)
                return null;
            int seen = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null)
                    continue;
                if (seen == n)
                    return pool[i];
                seen++;
            }

            return FirstNonNull(pool);
        }

        private static int IndexOfNonNull(AudioClip[] pool, int n)
        {
            if (pool == null)
                return -1;
            int seen = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null)
                    continue;
                if (seen == n)
                    return i;
                seen++;
            }

            return -1;
        }

        private static int IndexOf(AudioClip[] pool, AudioClip clip)
        {
            if (pool == null || clip == null)
                return -1;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == clip)
                    return i;
            }

            return -1;
        }
    }
}
