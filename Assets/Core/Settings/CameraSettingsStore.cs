using System;
using UnityEngine;

namespace CapsuleArena.Core.Settings
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Almacén estático de configuración y persistencia para la velocidad / sensibilidad de rotación de
    /// la cámara (tanto para ratón como para controles táctiles) en CapsuleArena.
    /// Almacena el valor en un rango entero de 1 a 100 (con valor predeterminado del 50%) en las
    /// preferencias locales del jugador (PlayerPrefs) bajo la clave "ca_camera_speed".
    /// Proporciona un factor multiplicador de sensibilidad (SensitivityMultiplier) para modular
    /// CameraController.mouseSensitivity en tiempo real, y emite el evento Changed ante cualquier cambio.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase de utilidades estática en C# puro (no MonoBehaviour). Es consumida por:
    /// - ConfigurationPanelController: Para inicializar y reflejar cambios desde CameraSpeedSlider en el menú de opciones.
    /// - CameraController: Para escalar la velocidad de giro orbital (yaw/pitch) en tiempo real durante el gameplay.
    /// =================================================================================================
    /// </summary>
    public static class CameraSettingsStore
    {
        /// <summary>Porcentaje / valor por defecto (50).</summary>
        public const int DefaultPercent = 50;

        /// <summary>Límite porcentual inferior (1) para garantizar que nunca se congele el giro de cámara.</summary>
        public const int MinPercent = 1;

        /// <summary>Límite porcentual superior (100) para permitir giros rápidos de 180° y 360°.</summary>
        public const int MaxPercent = 100;

        /// <summary>Multiplicador mínimo de sensibilidad en el extremo inferior (1%).</summary>
        public const float MinMultiplier = 0.25f;

        /// <summary>Multiplicador máximo de sensibilidad en el extremo superior (100%).</summary>
        public const float MaxMultiplier = 3.50f;

        private const string CameraSpeedKey = "ca_camera_speed";

        private static bool _loaded;
        private static int _cameraSpeedPercent = DefaultPercent;

        /// <summary>
        /// Evento disparado cada vez que la velocidad de cámara cambia o se persiste.
        /// </summary>
        public static event Action Changed;

        /// <summary>
        /// Valor entero de velocidad de cámara actual (1 a 100).
        /// </summary>
        public static int CameraSpeedPercent
        {
            get
            {
                EnsureLoaded();
                return _cameraSpeedPercent;
            }
        }

        /// <summary>
        /// Multiplicador de sensibilidad de cámara aplicado sobre CameraController.mouseSensitivity.
        /// Varía linealmente entre 0.25f (al 1%) y 3.50f (al 100%), dando ~1.75f al 50% por defecto.
        /// </summary>
        public static float SensitivityMultiplier
        {
            get
            {
                EnsureLoaded();
                float t = (_cameraSpeedPercent - (float)MinPercent) / (MaxPercent - MinPercent);
                return Mathf.Lerp(MinMultiplier, MaxMultiplier, t);
            }
        }

        /// <summary>
        /// Carga el valor almacenado en PlayerPrefs si aún no ha sido leído en esta sesión.
        /// </summary>
        public static void EnsureLoaded()
        {
            if (_loaded)
                return;
            _loaded = true;
            _cameraSpeedPercent = Clamp(PlayerPrefs.GetInt(CameraSpeedKey, DefaultPercent));
        }

        /// <summary>
        /// Asigna el nuevo valor de velocidad de cámara (1 a 100).
        /// </summary>
        /// <param name="percent">Valor entre 1 y 100.</param>
        /// <param name="persist">Si es true, guarda el valor permanentemente en PlayerPrefs.</param>
        public static void SetCameraSpeedPercent(int percent, bool persist)
        {
            EnsureLoaded();
            int clamped = Clamp(percent);
            bool changed = clamped != _cameraSpeedPercent;
            _cameraSpeedPercent = clamped;
            if (persist)
            {
                PlayerPrefs.SetInt(CameraSpeedKey, _cameraSpeedPercent);
                PlayerPrefs.Save();
            }

            if (changed || persist)
                Changed?.Invoke();
        }

        /// <summary>
        /// Asegura que el valor se mantenga dentro del intervalo admisible [1, 100].
        /// </summary>
        /// <param name="percent">Valor entero a restringir.</param>
        /// <returns>Valor limitado entre MinPercent y MaxPercent.</returns>
        public static int Clamp(int percent)
        {
            return Mathf.Clamp(percent, MinPercent, MaxPercent);
        }
    }
}
