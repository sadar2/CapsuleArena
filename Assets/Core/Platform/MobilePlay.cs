using UnityEngine;

namespace CapsuleArena.Core.Platform
{
    /// <summary>
    /// Detección de partida táctil (Android / iOS / Device Simulator).
    /// </summary>
    public static class MobilePlay
    {
        public static bool IsTouchPlay =>
            Application.isMobilePlatform
            || UnityEngine.Device.Application.isMobilePlatform;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void InitMobileEnvironment()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        public static void ApplyLandscapeLock()
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
        }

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

        public static void ApplyCursorForMenus()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
