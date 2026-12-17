using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CapsuleArena.Core.Audio
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Administrador centralizado de la música del juego (Singleton persistente con DontDestroyOnLoad).
    /// Coordina la reproducción de la banda sonora en bucle según la escena y contexto:
    /// - Detecta transiciones de escena y cambia fluidamente entre temas de Menú y temas de Partida.
    /// - Integra la mecánica de "Clímax de Partida": durante los últimos 30 segundos del tiempo reglamentario,
    ///   incrementa gradualmente el pitch de la canción (de 1.0 a 1.3 mediante una curva de aceleración ease-in de 3s)
    ///   para transmitir tensión y urgencia competitiva a los jugadores.
    /// - Respeta el volumen maestro fijado en AudioSettingsStore y la preferencia de silencio en PlayerPrefs.
    /// - Instancia o inicializa concurrentemente el subsistema de efectos sonoros SfxService.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject global "SoundController" en la escena de inicio (Scene_Login).
    /// Si no existe, se crea dinámicamente mediante MusicService.EnsureInstance(). Permanece activo
    /// a lo largo de toda la sesión de juego gracias a DontDestroyOnLoad.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - MusicCatalog: Catálogo de pistas de música (Resources/MusicCatalog).
    /// - AudioSource: Componente que emite la música 2D no espacial.
    /// - AudioSettingsStore: Fuente de verdad del volumen maestro de música.
    /// =================================================================================================
    /// </summary>
    public sealed class MusicService : MonoBehaviour
    {
        /// <summary>Instancia singleton accesible globalmente.</summary>
        public static MusicService Instance { get; private set; }

        private const string PrefsEnabledKey = "ca_music_enabled";
        private const float NormalPitch = 1f;
        private const float ClimaxPitch = 1.3f;
        private const float ClimaxSeconds = 30f;
        private const float PitchRampSeconds = 3f;

        [Header("Optional override (si vacío usa Resources/MusicCatalog)")]
        [Tooltip("Referencia opcional a un catálogo de música. Si se omite, se carga desde Resources/MusicCatalog.")]
        [SerializeField] private MusicCatalog catalog;

        [Tooltip("AudioSource utilizado para emitir la pista de música.")]
        [SerializeField] private AudioSource musicSource;

        private MusicTheme _currentTheme = MusicTheme.Menus;
        private AudioClip _currentClip;
        private bool _musicEnabled = true;
        private bool _trackingMatchClock;
        private float _matchDurationSeconds;
        private float _matchElapsedUnscaled;
        private float _matchRemainingSeconds;
        private bool _loggedPitchRampStart;
        private bool _loggedPitchRampEnd;
        private bool _sceneHooked;

        /// <summary>Indica si la música está habilitada por el usuario.</summary>
        public bool IsMusicEnabled => _musicEnabled;

        /// <summary>Tema temático actualmente en reproducción.</summary>
        public MusicTheme CurrentTheme => _currentTheme;

        /// <summary>Evento disparado cuando el jugador activa o silencia la música.</summary>
        public event Action<bool> OnMusicEnabledChanged;

        /// <summary>
        /// Garantiza la existencia del singleton en la escena. Si no existe, crea un GameObject SoundController
        /// con AudioSource y MusicService persistentes.
        /// </summary>
        public static MusicService EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var existing = FindFirstObjectByType<MusicService>();
            if (existing != null)
                return existing;

            var go = new GameObject("SoundController");
            go.AddComponent<AudioSource>();
            return go.AddComponent<MusicService>();
        }

        /// <summary>
        /// Inicializa el singleton, configura el AudioSource, carga preferencias y arranca la música de menús.
        /// </summary>
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (musicSource == null)
                musicSource = GetComponent<AudioSource>();
            if (musicSource == null)
                musicSource = gameObject.AddComponent<AudioSource>();

            ConfigureSourceDefaults();
            AudioSettingsStore.EnsureLoaded();
            AudioSettingsStore.Changed += HandleVolumeChanged;
            LoadEnabledPreference();

            if (catalog == null)
                catalog = MusicCatalog.Load();

            SfxService.EnsureOn(gameObject);

            HookSceneLoaded();

            // Login: Neon Arena Rush en loop
            PlayTheme(MusicTheme.Menus, forceRestart: true);
        }

        /// <summary>
        /// Desvincula eventos de escena y configuración al destruirse el objeto.
        /// </summary>
        private void OnDestroy()
        {
            UnhookSceneLoaded();
            AudioSettingsStore.Changed -= HandleVolumeChanged;
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Actualiza el reloj de partido y recalcula el pitch durante los últimos 30 segundos.
        /// </summary>
        private void Update()
        {
            if (!_trackingMatchClock || _currentTheme != MusicTheme.Match)
                return;

            if (!_musicEnabled)
                return;

            _matchElapsedUnscaled += Time.unscaledDeltaTime;
            _matchRemainingSeconds = _matchDurationSeconds - _matchElapsedUnscaled;
            ApplyMuteAndPitch();
        }

        /// <summary>Índice del clip de partido actualmente bloqueado en el catálogo.</summary>
        public int MatchClipIndex => catalog != null ? catalog.LockedMatchIndex : -1;

        /// <summary>Inicia la reproducción de la pista asignada a pantallas de menú.</summary>
        public void PlayMenus() => PlayTheme(MusicTheme.Menus);

        /// <summary>Inicia la música de partido desbloqueando pistas previas si procedía de otro tema.</summary>
        public void PlayMatch()
        {
            if (_currentTheme != MusicTheme.Match && catalog != null)
                catalog.UnlockMatchClip();
            PlayTheme(MusicTheme.Match, forceRestart: _currentTheme != MusicTheme.Match);
        }

        /// <summary>
        /// Fuerza la reproducción de una pista de partido específica identificada por su índice.
        /// </summary>
        /// <param name="index">Índice de la canción en el catálogo de partido.</param>
        public void PlayMatchTrack(int index)
        {
            if (catalog == null)
                catalog = MusicCatalog.Load();
            catalog?.LockMatchClip(index);
            PlayTheme(MusicTheme.Match, forceRestart: true);
        }

        /// <summary>Inicia el tema musical correspondiente al fin de partido.</summary>
        public void PlayEndMatch() => PlayTheme(MusicTheme.EndMatch);

        /// <summary>Inicia el tema musical asignado a la pantalla de clasificaciones.</summary>
        public void PlayRankings() => PlayTheme(MusicTheme.Rankings);

        /// <summary>
        /// Reproduce el tema correspondiente a la categoría temática indicada.
        /// </summary>
        /// <param name="theme">Categoría temática (Menus, Match, EndMatch, Rankings).</param>
        /// <param name="forceRestart">Si es true, reinicia la reproducción de la pista desde el inicio.</param>
        public void PlayTheme(MusicTheme theme, bool forceRestart = false)
        {
            if (catalog == null)
                catalog = MusicCatalog.Load();

            AudioClip clip = catalog != null ? catalog.Pick(theme) : null;
            if (clip == null)
            {
                Debug.LogWarning($"[MusicService] No hay clip para theme={theme}.");
                return;
            }

            bool themeChanged = theme != _currentTheme || clip != _currentClip || forceRestart;
            _currentTheme = theme;
            _currentClip = clip;

            if (theme == MusicTheme.Match)
                BeginMatchClockTracking();
            else
                StopMatchClockTracking();

            if (!themeChanged && musicSource.isPlaying)
            {
                ApplyMuteAndPitch();
                return;
            }

            musicSource.clip = clip;
            musicSource.loop = true;
            ApplyMuteAndPitch();

            if (_musicEnabled && !musicSource.isPlaying)
                musicSource.Play();
            else if (_musicEnabled)
                musicSource.Play();

            Debug.Log($"[MusicService] Play theme={theme} clip={clip.name} enabled={_musicEnabled}");
        }

        /// <summary>Pausa temporalmente la música activa.</summary>
        public void PausePlayback()
        {
            if (musicSource != null && musicSource.isPlaying)
                musicSource.Pause();
        }

        /// <summary>
        /// Detiene por completo la reproducción de la canción activa (no pausa, para definitivamente).
        /// Llamar a PlayTheme posterior reanuda desde el principio.
        /// Pensado para el momento del Game Over, donde la canción de partida debe cesar de inmediato
        /// antes de que el SfxService reproduzca el jingle de fin de partida.
        /// </summary>
        public void StopPlayback()
        {
            if (musicSource != null)
            {
                musicSource.Stop();
                musicSource.clip = null;
            }
            StopMatchClockTracking();
        }

        /// <summary>
        /// Habilita o silencia la música, guardando la preferencia del usuario en PlayerPrefs.
        /// </summary>
        /// <param name="enabled">True para escuchar música; False para silenciarla.</param>
        public void SetMusicEnabled(bool enabled)
        {
            if (_musicEnabled == enabled)
            {
                ApplyMuteAndPitch();
                return;
            }

            _musicEnabled = enabled;
            PlayerPrefs.SetInt(PrefsEnabledKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMuteAndPitch();
            OnMusicEnabledChanged?.Invoke(_musicEnabled);
            Debug.Log($"[MusicService] Music enabled={_musicEnabled}");
        }

        /// <summary>Alterna el estado actual de la música entre activado y silenciado.</summary>
        public void ToggleMusicEnabled()
        {
            SetMusicEnabled(!_musicEnabled);
        }

        /// <summary>
        /// Sincroniza el tiempo restante con el reloj oficial del partido emitido por el Host/LocalMatchClock.
        /// </summary>
        /// <param name="remainingSeconds">Segundos restantes antes de que concluya el encuentro.</param>
        public void NotifyMatchRemainingSeconds(float remainingSeconds)
        {
            if (_currentTheme != MusicTheme.Match)
                return;

            _matchRemainingSeconds = remainingSeconds;
            _matchElapsedUnscaled = _matchDurationSeconds - remainingSeconds;
            ApplyMuteAndPitch();
        }

        /// <summary>Inicia el seguimiento temporal para calcular el pitch de clímax durante la partida.</summary>
        private void BeginMatchClockTracking()
        {
            _trackingMatchClock = true;
            _matchElapsedUnscaled = 0f;
            _matchDurationSeconds = ResolveMatchDurationSeconds();
            _matchRemainingSeconds = _matchDurationSeconds;
            _loggedPitchRampStart = false;
            _loggedPitchRampEnd = false;
        }

        /// <summary>Detiene el seguimiento del temporizador de partida y restablece el pitch a 1.0.</summary>
        private void StopMatchClockTracking()
        {
            _trackingMatchClock = false;
            _loggedPitchRampStart = false;
            _loggedPitchRampEnd = false;
            if (musicSource != null)
                musicSource.pitch = NormalPitch;
        }

        /// <summary>Obtiene la duración oficial configurada para el partido desde MatchConfigStore o MatchConfigReceiver.</summary>
        private static float ResolveMatchDurationSeconds()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return Mathf.Clamp(MatchConfigStore.Current.matchDurationMinutes, 2, 15) * 60f;

            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                return Mathf.Clamp(MatchConfigReceiver.Instance.Config.matchDurationMinutes, 2, 15) * 60f;

            return 2f * 60f;
        }

        /// <summary>Aplica el volumen de salida actual.</summary>
        public void ApplyOutputVolume()
        {
            ApplyMuteAndPitch();
        }

        /// <summary>Manejador disparado cuando el volumen en AudioSettingsStore es alterado.</summary>
        private void HandleVolumeChanged()
        {
            ApplyMuteAndPitch();
        }

        /// <summary>
        /// Sincroniza el mute, volumen y pitch sobre el AudioSource.
        /// </summary>
        private void ApplyMuteAndPitch()
        {
            if (musicSource == null)
                return;

            musicSource.mute = !_musicEnabled;
            musicSource.volume = AudioSettingsStore.MusicLinear;
            musicSource.pitch = ComputeMatchPitch();

            if (_musicEnabled)
            {
                if (musicSource.clip != null && !musicSource.isPlaying)
                    musicSource.Play();
            }
            else
            {
                // Mute mantiene la posición; no hace falta Pause.
            }
        }

        /// <summary>
        /// Calcula el tono (pitch) de la música en partida:
        /// Durante los últimos 30 segundos realiza una rampa cuadrática de aceleración de 1.0 a 1.3 en 3 segundos.
        /// </summary>
        private float ComputeMatchPitch()
        {
            if (_currentTheme != MusicTheme.Match)
                return NormalPitch;

            float intoClimax = ClimaxSeconds - _matchRemainingSeconds;
            if (intoClimax <= 0f)
                return NormalPitch;

            float t = Mathf.Clamp01(intoClimax / PitchRampSeconds);
            t *= t;
            float pitch = Mathf.Lerp(NormalPitch, ClimaxPitch, t);

            if (!_loggedPitchRampStart)
            {
                _loggedPitchRampStart = true;
                Debug.Log("[MusicService] Últimos 30s â†’ rampa de pitch 1.0 a 1.3 en 3s");
            }

            if (!_loggedPitchRampEnd && t >= 1f)
            {
                _loggedPitchRampEnd = true;
                Debug.Log("[MusicService] Pitch de climax x1.3 alcanzado");
            }

            return pitch;
        }

        /// <summary>Aplica configuraciones iniciales al AudioSource (no 3D, loop, sin playOnAwake).</summary>
        private void ConfigureSourceDefaults()
        {
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.pitch = NormalPitch;
        }

        /// <summary>Carga de PlayerPrefs si la música estaba habilitada previamente.</summary>
        private void LoadEnabledPreference()
        {
            _musicEnabled = PlayerPrefs.GetInt(PrefsEnabledKey, 1) == 1;
        }

        /// <summary>Se suscribe al evento sceneLoaded de SceneManager.</summary>
        private void HookSceneLoaded()
        {
            if (_sceneHooked)
                return;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            _sceneHooked = true;
        }

        /// <summary>Cancela la suscripción al evento sceneLoaded.</summary>
        private void UnhookSceneLoaded()
        {
            if (!_sceneHooked)
                return;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            _sceneHooked = false;
        }

        /// <summary>Determina automáticamente si la escena cargada es de partido o de menú.</summary>
        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string name = scene.name ?? "";

            if (IsMatchScene(name))
            {
                PlayMatch();
                return;
            }

            // Login / MainMenu / etc. Rankings y EndMatch se activan desde sus paneles.
            PlayMenus();
        }

        /// <summary>Verifica si el nombre de la escena corresponde a una arena o partido de juego.</summary>
        private static bool IsMatchScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return false;

            return sceneName.IndexOf("OnlineMatch", StringComparison.OrdinalIgnoreCase) >= 0
                   || sceneName.IndexOf("Training2players", StringComparison.OrdinalIgnoreCase) >= 0
                   || sceneName.IndexOf("Training2Players", StringComparison.OrdinalIgnoreCase) >= 0
                   || sceneName.IndexOf("LocalMatch", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}