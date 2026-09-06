using UnityEditor;
using UnityEngine;

namespace CapsuleArena.Core.Auth.Editor
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Script de utilidad de Editor para Unity 6 que garantiza que la directiva "Allow downloads over HTTP"
    /// estÃ© permanentemente configurada en "Always allowed" en Player Settings.
    /// 
    /// JUSTIFICACIÃ“N TÃ‰CNICA (UNITY 6):
    /// En Unity 6, las descargas HTTP no cifradas estÃ¡n bloqueadas por defecto en el modo Play del Editor.
    /// La opciÃ³n "Development Only" no es suficiente en el Editor porque el modo Play no computa como
    /// build de desarrollo. Este script asegura que durante el desarrollo en local contra el backend
    /// en la mÃ¡quina virtual Linux Mint las peticiones HTTP no sean bloqueadas por el motor.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase de editor en C# puro ubicada en "Assets/Core/Auth/Backend/Editor/".
    /// Se autoejecuta al compilar scripts o abrir el editor gracias al atributo [InitializeOnLoad].
    /// Expone ademÃ¡s una acciÃ³n manual en el menÃº: "CapsuleArena/Auth/Allow HTTP (dev)".
    /// =================================================================================================
    /// </summary>
    [InitializeOnLoad]
    public static class AllowHttpForBackendDev
    {
        /// <summary>
        /// Constructor estÃ¡tico ejecutado al recargar los ensamblados en el Editor de Unity.
        /// Fuerza la propiedad insecureHttpOption a AlwaysAllowed si no lo estaba.
        /// </summary>
        static AllowHttpForBackendDev()
        {
            if (PlayerSettings.insecureHttpOption != InsecureHttpOption.AlwaysAllowed)
            {
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                Debug.Log("[Backend] HTTP permitido en Player Settings (Always allowed). Cambiar a HTTPS tras la Fase 8.");
            }
        }

        /// <summary>
        /// AcciÃ³n de menÃº para forzar manualmente la habilitaciÃ³n de trÃ¡fico HTTP inseguro en el proyecto.
        /// </summary>
        [MenuItem("CapsuleArena/Auth/Allow HTTP (dev)")]
        private static void ForceAllowHttp()
        {
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            Debug.Log("[Backend] PlayerSettings.insecureHttpOption = AlwaysAllowed");
            EditorUtility.DisplayDialog(
                "HTTP (desarrollo)",
                "Unity ya permite http:// hacia la API de la VM.\nTras la Fase 8 se podrÃ¡ pasar a HTTPS.",
                "OK");
        }
    }
}