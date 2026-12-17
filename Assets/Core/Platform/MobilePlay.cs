using UnityEngine;

namespace CapsuleArena.Core.Platform
{
    /// <summary>
    /// PROPÓSITO:
    /// Clase utilitaria centralizada para la detección de entorno móvil/táctil (Android, iOS o Device Simulator en Unity Editor)
    /// y la configuración del hardware del dispositivo:
    /// - Previene que la pantalla del móvil se apague o entre en reposo por inactividad (<see cref="Screen.sleepTimeout"/> = NeverSleep).
    /// - Bloquea la orientación de pantalla exclusivamente en horizontal apaisada (<see cref="ApplyLandscapeLock"/>).
    /// - Modula la visibilidad y el bloqueo del cursor del ratón:
    ///   en dispositivos móviles el cursor siempre se mantiene libre y visible; en plataformas PC se bloquea
    ///   durante el gameplay y se libera en menús.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase estática utilitaria. Su método <see cref="InitMobileEnvironment"/> se autoejecuta
    /// antes de la carga de cualquier escena (<see cref="RuntimeInitializeOnLoadMethodAttribute"/>).
    /// </summary>
    public static class MobilePlay
    {
        /// <summary>
        /// Determina si la ejecución se encuentra en un entorno táctil móvil (dispositivo real Android/iOS o Device Simulator en Unity Editor).
        /// En plataformas de escritorio (Windows, Mac, Linux), SIEMPRE es false.
        /// </summary>
        public static bool IsTouchPlay
        {
            get
            {
#if UNITY_EDITOR
                return UnityEngine.Device.SystemInfo.deviceType != DeviceType.Desktop
                    || UnityEngine.Device.Application.isMobilePlatform
                    || UnityEngine.InputSystem.Touchscreen.current != null;
#elif UNITY_ANDROID || UNITY_IOS
                return true;
#elif UNITY_STANDALONE || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX
                return false;
#else
                return Application.isMobilePlatform;
#endif
            }
        }

        /// <summary>
        /// Inicialización automática previa a la carga de escenas: desactiva el timeout de apagado de pantalla.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitMobileEnvironment()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        /// <summary>
        /// Fuerza la orientación apaisada horizontal e impide la rotación a vertical.
        /// Se aplica exclusivamente en entornos táctiles móviles.
        /// </summary>
        public static void ApplyLandscapeLock()
        {
            if (!IsTouchPlay)
                return;

            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
        }

        /// <summary>
        /// Ajusta el cursor para la fase de jugabilidad:
        /// Bloquea y oculta el cursor en PC; lo mantiene libre en pantallas táctiles móviles.
        /// </summary>
        public static void ApplyCursorForGameplay()
        {
            if (IsTouchPlay)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>
        /// Libera y muestra el cursor para interactuar con paneles y menús de la interfaz.
        /// </summary>
        public static void ApplyCursorForMenus()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}