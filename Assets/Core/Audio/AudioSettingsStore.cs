using System;
using UnityEngine;

namespace CapsuleArena.Core.Audio
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// AlmacÃ©n estÃ¡tico de configuraciÃ³n y persistencia de niveles de volumen para la mÃºsica y los efectos
    /// de sonido (SFX) en CapsuleArena.
    /// Almacena los valores porcentuales (rango entero de 0 a 100, con valor predeterminado del 80%) en
    /// las preferencias locales del jugador (PlayerPrefs) bajo las claves "ca_music_volume" y "ca_sfx_volume".
    /// Proporciona factores de conversiÃ³n de escala lineal normalizada (0.0f a 1.0f) para aplicar
    /// directamente sobre la propiedad volume de los componentes AudioSource, y emite el evento Changed
    /// ante cualquier modificaciÃ³n para actualizar los servicios de audio en tiempo real.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase de utilidades estÃ¡tica en C# puro (no MonoBehaviour). Es consumida por:
    /// - MusicService: Para modular el volumen de la banda sonora.
    /// - SfxService: Para escalar el volumen de todos los efectos OneShot.
    /// - ConfigurationPanelController: Para inicializar y reflejar cambios desde los sliders del menÃº de opciones.
    /// =================================================================================================
    /// </summary>
    public static class AudioSettingsStore
    {
        /// <summary>Porcentaje de volumen por defecto (80%).</summary>
        public const int DefaultPercent = 80;

        /// <summary>LÃ­mite porcentual inferior (0%).</summary>
        public const int MinPercent = 0;

        /// <summary>LÃ­mite porcentual superior (100%).</summary>
        public const int MaxPercent = 100;

        private const string MusicKey = "ca_music_volume";
        private const string SfxKey = "ca_sfx_volume";

        private static bool _loaded;
        private static int _musicPercent = DefaultPercent;
        private static int _sfxPercent = DefaultPercent;

        /// <summary>
        /// Evento disparado cada vez que el volumen de mÃºsica o SFX cambia o se persiste.
        /// </summary>
        public static event Action Changed;

        /// <summary>
        /// Porcentaje de volumen de mÃºsica actual (0 a 100).
        /// </summary>
        public static int MusicPercent
        {
            get
            {
                EnsureLoaded();
                return _musicPercent;
            }
        }

        /// <summary>
        /// Porcentaje de volumen de efectos de sonido actual (0 a 100).
        /// </summary>
        public static int SfxPercent
        {
            get
            {
                EnsureLoaded();
                return _sfxPercent;
            }
        }

        /// <summary>Factor de volumen lineal de la mÃºsica (0.0f a 1.0f) para AudioSource.volume.</summary>
        public static float MusicLinear => MusicPercent / 100f;

        /// <summary>Factor de volumen lineal de los efectos (0.0f a 1.0f) para AudioSource.volume.</summary>
        public static float SfxLinear => SfxPercent / 100f;

        /// <summary>
        /// Carga los valores almacenados en PlayerPrefs si aÃºn no han sido leÃ­dos en esta sesiÃ³n.
        /// </summary>
        public static void EnsureLoaded()
        {
            if (_loaded)
                return;
            _loaded = true;
            _musicPercent = Clamp(PlayerPrefs.GetInt(MusicKey, DefaultPercent));
            _sfxPercent = Clamp(PlayerPrefs.GetInt(SfxKey, DefaultPercent));
        }

        /// <summary>
        /// Asigna el nuevo porcentaje de volumen para la mÃºsica.
        /// </summary>
        /// <param name="percent">Valor entre 0 y 100.</param>
        /// <param name="persist">Si es true, guarda el valor permanentemente en PlayerPrefs.</param>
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

        /// <summary>
        /// Asigna el nuevo porcentaje de volumen para los efectos de sonido (SFX).
        /// </summary>
        /// <param name="percent">Valor entre 0 y 100.</param>
        /// <param name="persist">Si es true, guarda el valor permanentemente en PlayerPrefs.</param>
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

        /// <summary>
        /// Asegura que el valor porcentual se mantenga dentro del intervalo admisible [0, 100].
        /// </summary>
        /// <param name="percent">Valor entero a restringir.</param>
        /// <returns>Valor limitado entre MinPercent y MaxPercent.</returns>
        public static int Clamp(int percent)
        {
            return Mathf.Clamp(percent, MinPercent, MaxPercent);
        }
    }
}