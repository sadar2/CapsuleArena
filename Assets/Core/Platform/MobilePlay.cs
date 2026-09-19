using UnityEngine;

namespace CapsuleArena.Core.Platform
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Clase utilitaria centralizada para la detecciÃ³n de entorno mÃ³vil/tÃ¡ctil (Android, iOS o Device Simulator en Unity Editor)
    /// y la configuraciÃ³n del hardware del dispositivo:
    /// - Previene que la pantalla del mÃ³vil se apague o entre en reposo por inactividad (<see cref="Screen.sleepTimeout"/> = NeverSleep).
    /// - Bloquea la orientaciÃ³n de pantalla exclusivamente en horizontal apaisada (<see cref="ApplyLandscapeLock"/>).
    /// - Modula la visibilidad y el bloqueo del cursor del ratÃ³n:
    ///   en dispositivos mÃ³viles el cursor siempre se mantiene libre y visible; en plataformas PC se bloquea
    ///   durante el gameplay y se libera en menÃºs.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase estÃ¡tica utilitaria. Su mÃ©todo <see cref="InitMobileEnvironment"/> se autoejecuta
    /// antes de la carga de cualquier escena (<see cref="RuntimeInitializeOnLoadMethodAttribute"/>).
    /// </summary>
    public static class MobilePlay
    {
        /// <summary>
        /// Determina si la ejecuciÃ³n se encuentra en un entorno tÃ¡ctil mÃ³vil (dispositivo real Android/iOS o Device Simulator en Unity Editor).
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
        /// InicializaciÃ³n automÃ¡tica previa a la carga de escenas: desactiva el timeout de apagado de pantalla.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitMobileEnvironment()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        /// <summary>
        /// Fuerza la orientaciÃ³n apaisada horizontal e impide la rotaciÃ³n a vertical.
        /// Se aplica exclusivamente en entornos tÃ¡ctiles mÃ³viles.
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
        /// Bloquea y oculta el cursor en PC; lo mantiene libre en pantallas tÃ¡ctiles mÃ³viles.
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
        /// Libera y muestra el cursor para interactuar con paneles y menÃºs de la interfaz.
        /// </summary>
        public static void ApplyCursorForMenus()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}