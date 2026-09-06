using UnityEngine;

namespace CapsuleArena.Core.Audio
{
    /// <summary>
    /// CategorÃ­as temÃ¡ticas de la banda sonora del juego segÃºn el contexto o pantalla activa.
    /// </summary>
    public enum MusicTheme
    {
        /// <summary>Pistas para pantallas de menÃº, login, armario y salas de espera.</summary>
        Menus,

        /// <summary>Banda sonora activa durante el gameplay del partido.</summary>
        Match,

        /// <summary>Tema triunfal o de balance reproducido en el panel de fin de partida.</summary>
        EndMatch,

        /// <summary>MÃºsica Ã©pica para la consulta de clasificaciones y marcadores.</summary>
        Rankings
    }

    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// CatÃ¡logo de recursos de audio (ScriptableObject) que clasifica y provee las pistas musicales del juego.
    /// Permite seleccionar clips en base al tema activo (MusicTheme), seleccionar pistas aleatorias sin
    /// repeticiÃ³n inmediata para los partidos, y ofrece un mecanismo de bloqueo de pista ("locked match clip")
    /// para asegurar que la misma canciÃ³n se mantenga sonando a lo largo de todo el encuentro sin reinicios.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Es un asset ubicado exactamente en "Assets/Resources/MusicCatalog.asset".
    /// Se carga en memoria automÃ¡ticamente mediante MusicCatalog.Load() a travÃ©s de Resources.Load.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - menusClips: Arreglo de clips para pantallas y menÃºs (ej. Neon Arena Rush).
    /// - matchClips: Arreglo de temas de alta intensidad para partidos (Hard Training, MortalKombat, Vine a Ganar, etc.).
    /// - endMatchClips: Temas para la pantalla de reporte final.
    /// - rankingsClips: Pistas para el panel de ranking.
    /// - Consumido por MusicService para alimentar el AudioSource global.
    /// =================================================================================================
    /// </summary>
    [CreateAssetMenu(
        fileName = "MusicCatalog",
        menuName = "CapsuleArena/Audio/Music Catalog")]
    public sealed class MusicCatalog : ScriptableObject
    {
        [Header("Paneles / menÃºs (Neon Arena Rush, â€¦)")]
        [Tooltip("Pistas musicales asignadas a las pantallas de menÃº principal, login y configuraciÃ³n.")]
        public AudioClip[] menusClips;

        [Header("Partida (Hard Training, MortalKombat, Vine a Ganar, â€¦)")]
        [Tooltip("Pistas de combate e intensidad competitiva para las arenas de juego.")]
        public AudioClip[] matchClips;

        [Header("Fin de partida (EndMatchResult, â€¦)")]
        [Tooltip("Clips de cierre o balance tras culminar el tiempo de juego.")]
        public AudioClip[] endMatchClips;

        [Header("Rankings (VictoryMonument, â€¦)")]
        [Tooltip("MÃºsica de ambientaciÃ³n para la pantalla de podio y lÃ­deres.")]
        public AudioClip[] rankingsClips;

        private AudioClip _lockedMatchClip;
        private int _lockedMatchIndex = -1;
        private int _lastMatchIndex = -1;

        /// <summary>Ãndice de la pista de partida bloqueada actualmente en el arreglo matchClips (-1 si no hay bloqueo).</summary>
        public int LockedMatchIndex => _lockedMatchIndex;

        /// <summary>
        /// Carga el asset MusicCatalog desde la carpeta Resources del proyecto.
        /// </summary>
        /// <returns>La instancia del catÃ¡logo, o null si el archivo no existe.</returns>
        public static MusicCatalog Load()
        {
            return Resources.Load<MusicCatalog>("MusicCatalog");
        }

        /// <summary>
        /// Libera el bloqueo de la pista de partido, permitiendo elegir una nueva canciÃ³n en el prÃ³ximo encuentro.
        /// </summary>
        public void UnlockMatchClip()
        {
            _lockedMatchClip = null;
            _lockedMatchIndex = -1;
        }

        /// <summary>
        /// Fija una pista especÃ­fica del catÃ¡logo de partido mediante su Ã­ndice y la bloquea.
        /// </summary>
        /// <param name="index">PosiciÃ³n de la pista en el arreglo matchClips.</param>
        /// <returns>El clip de audio bloqueado.</returns>
        public AudioClip LockMatchClip(int index)
        {
            _lockedMatchClip = ClipAt(matchClips, index);
            _lockedMatchIndex = IndexOf(matchClips, _lockedMatchClip);
            if (_lockedMatchIndex >= 0)
                _lastMatchIndex = _lockedMatchIndex;
            return _lockedMatchClip;
        }

        /// <summary>
        /// Selecciona un clip adecuado para el tema musical solicitado.
        /// Para partidos, devuelve la pista bloqueada o elige una aleatoria no repetida.
        /// </summary>
        /// <param name="theme">CategorÃ­a temÃ¡tica requerida.</param>
        /// <returns>El AudioClip correspondiente, o null si la categorÃ­a estÃ¡ vacÃ­a.</returns>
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

        /// <summary>
        /// Selecciona y bloquea una pista aleatoria para el partido, evitando repetir la Ãºltima pista escuchada si hay mÃ¡s de una.
        /// </summary>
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

        /// <summary>Retorna el primer clip no nulo presente en un arreglo.</summary>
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

        /// <summary>Obtiene el clip en el Ã­ndice solicitado, o el primer elemento no nulo en caso de Ã­ndice invÃ¡lido.</summary>
        private static AudioClip ClipAt(AudioClip[] pool, int index)
        {
            if (pool == null || index < 0 || index >= pool.Length)
                return FirstNonNull(pool);
            return pool[index] != null ? pool[index] : FirstNonNull(pool);
        }

        /// <summary>Cuenta la cantidad de clips no nulos en un arreglo.</summary>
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

        /// <summary>Retorna el n-Ã©simo clip no nulo dentro de un arreglo.</summary>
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

        /// <summary>Determina el Ã­ndice real dentro del arreglo para el n-Ã©simo elemento no nulo.</summary>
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

        /// <summary>Busca el Ã­ndice de un clip especÃ­fico en el arreglo.</summary>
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