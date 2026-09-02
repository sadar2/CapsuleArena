using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CapsuleArena.Core.Audio
{
    /// <summary>
    /// Música global (DontDestroyOnLoad). Vive en SoundController (Scene_Login)
    /// o se crea solo si hace falta.
    /// </summary>
    public sealed class MusicService : MonoBehaviour
    {
        public static MusicService Instance { get; private set; }

        private const string PrefsEnabledKey = "ca_music_enabled";
        private const float NormalPitch = 1f;
        private const float ClimaxPitch = 1.3f;
        private const float ClimaxSeconds = 30f;
        private const float PitchRampSeconds = 3f;

        [Header("Optional override (si vacío usa Resources/MusicCatalog)")]
        [SerializeField] private MusicCatalog catalog;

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

        public bool IsMusicEnabled => _musicEnabled;
        public MusicTheme CurrentTheme => _currentTheme;
        public event Action<bool> OnMusicEnabledChanged;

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

        private void OnDestroy()
        {
            UnhookSceneLoaded();
            AudioSettingsStore.Changed -= HandleVolumeChanged;
            if (Instance == this)
                Instance = null;
        }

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

        public int MatchClipIndex => catalog != null ? catalog.LockedMatchIndex : -1;

        public void PlayMenus() => PlayTheme(MusicTheme.Menus);
        public void PlayMatch()
        {
            if (_currentTheme != MusicTheme.Match && catalog != null)
                catalog.UnlockMatchClip();
            PlayTheme(MusicTheme.Match, forceRestart: _currentTheme != MusicTheme.Match);
        }

        public void PlayMatchTrack(int index)
        {
            if (catalog == null)
                catalog = MusicCatalog.Load();
            catalog?.LockMatchClip(index);
            PlayTheme(MusicTheme.Match, forceRestart: true);
        }

        public void PlayEndMatch() => PlayTheme(MusicTheme.EndMatch);
        public void PlayRankings() => PlayTheme(MusicTheme.Rankings);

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

        public void PausePlayback()
        {
            if (musicSource != null && musicSource.isPlaying)
                musicSource.Pause();
        }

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

        public void ToggleMusicEnabled()
        {
            SetMusicEnabled(!_musicEnabled);
        }

        /// <summary>
        /// Host/local: sincroniza el pitch con el reloj real de partida.
        /// </summary>
        public void NotifyMatchRemainingSeconds(float remainingSeconds)
        {
            if (_currentTheme != MusicTheme.Match)
                return;

            _matchRemainingSeconds = remainingSeconds;
            _matchElapsedUnscaled = _matchDurationSeconds - remainingSeconds;
            ApplyMuteAndPitch();
        }

        private void BeginMatchClockTracking()
        {
            _trackingMatchClock = true;
            _matchElapsedUnscaled = 0f;
            _matchDurationSeconds = ResolveMatchDurationSeconds();
            _matchRemainingSeconds = _matchDurationSeconds;
            _loggedPitchRampStart = false;
            _loggedPitchRampEnd = false;
        }

        private void StopMatchClockTracking()
        {
            _trackingMatchClock = false;
            _loggedPitchRampStart = false;
            _loggedPitchRampEnd = false;
            if (musicSource != null)
                musicSource.pitch = NormalPitch;
        }

        private static float ResolveMatchDurationSeconds()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return Mathf.Clamp(MatchConfigStore.Current.matchDurationMinutes, 2, 15) * 60f;

            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                return Mathf.Clamp(MatchConfigReceiver.Instance.Config.matchDurationMinutes, 2, 15) * 60f;

            return 2f * 60f;
        }

        public void ApplyOutputVolume()
        {
            ApplyMuteAndPitch();
        }

        private void HandleVolumeChanged()
        {
            ApplyMuteAndPitch();
        }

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
        /// Últimos 30 s: rampa 1.0 → 1.3 en 3 s (ease-in, se acelera hasta el tope).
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
                Debug.Log("[MusicService] Últimos 30s → rampa de pitch 1.0 a 1.3 en 3s");
            }

            if (!_loggedPitchRampEnd && t >= 1f)
            {
                _loggedPitchRampEnd = true;
                Debug.Log("[MusicService] Pitch de climax x1.3 alcanzado");
            }

            return pitch;
        }

        private void ConfigureSourceDefaults()
        {
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;
            musicSource.pitch = NormalPitch;
        }

        private void LoadEnabledPreference()
        {
            _musicEnabled = PlayerPrefs.GetInt(PrefsEnabledKey, 1) == 1;
        }

        private void HookSceneLoaded()
        {
            if (_sceneHooked)
                return;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            _sceneHooked = true;
        }

        private void UnhookSceneLoaded()
        {
            if (!_sceneHooked)
                return;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            _sceneHooked = false;
        }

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
