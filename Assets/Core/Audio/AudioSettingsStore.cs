using System;
using UnityEngine;

namespace CapsuleArena.Core.Audio
{
    /// <summary>
    /// Volúmenes 0–100 persistidos en PlayerPrefs. Por defecto 80.
    /// </summary>
    public static class AudioSettingsStore
    {
        public const int DefaultPercent = 80;
        public const int MinPercent = 0;
        public const int MaxPercent = 100;

        private const string MusicKey = "ca_music_volume";
        private const string SfxKey = "ca_sfx_volume";

        private static bool _loaded;
        private static int _musicPercent = DefaultPercent;
        private static int _sfxPercent = DefaultPercent;

        public static event Action Changed;

        public static int MusicPercent
        {
            get
            {
                EnsureLoaded();
                return _musicPercent;
            }
        }

        public static int SfxPercent
        {
            get
            {
                EnsureLoaded();
                return _sfxPercent;
            }
        }

        public static float MusicLinear => MusicPercent / 100f;
        public static float SfxLinear => SfxPercent / 100f;

        public static void EnsureLoaded()
        {
            if (_loaded)
                return;
            _loaded = true;
            _musicPercent = Clamp(PlayerPrefs.GetInt(MusicKey, DefaultPercent));
            _sfxPercent = Clamp(PlayerPrefs.GetInt(SfxKey, DefaultPercent));
        }

        public static void SetMusicPercent(int percent, bool persist)
        {
            EnsureLoaded();
            int clamped = Clamp(percent);
            bool changed = clamped != _musicPercent;
            _musicPercent = clamped;
            if (persist)
            {
                PlayerPrefs.SetInt(MusicKey, _musicPercent);
                PlayerPrefs.Save();
            }

            if (changed || persist)
                Changed?.Invoke();
        }

        public static void SetSfxPercent(int percent, bool persist)
        {
            EnsureLoaded();
            int clamped = Clamp(percent);
            bool changed = clamped != _sfxPercent;
            _sfxPercent = clamped;
            if (persist)
            {
                PlayerPrefs.SetInt(SfxKey, _sfxPercent);
                PlayerPrefs.Save();
            }

            if (changed || persist)
                Changed?.Invoke();
        }

        public static int Clamp(int percent)
        {
            return Mathf.Clamp(percent, MinPercent, MaxPercent);
        }
    }
}
