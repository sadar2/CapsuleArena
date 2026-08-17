using UnityEditor;
using UnityEngine;

namespace CapsuleArena.Core.Auth.Editor
{
    /// <summary>
    /// Unity 6 bloquea HTTP si "Allow downloads over HTTP" no está en Always allowed.
    /// Development Only NO basta en Play Mode del Editor (no cuenta como development build).
    ///
    /// Fase 8 usa http:// en la VM. HTTPS se dejará para después de cerrar la Fase 8.
    /// </summary>
    [InitializeOnLoad]
    public static class AllowHttpForBackendDev
    {
        static AllowHttpForBackendDev()
        {
            if (PlayerSettings.insecureHttpOption != InsecureHttpOption.AlwaysAllowed)
            {
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                Debug.Log("[Backend] HTTP permitido en Player Settings (Always allowed). Cambiar a HTTPS tras la Fase 8.");
            }
        }

        [MenuItem("CapsuleArena/Auth/Allow HTTP (dev)")]
        private static void ForceAllowHttp()
        {
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            Debug.Log("[Backend] PlayerSettings.insecureHttpOption = AlwaysAllowed");
            EditorUtility.DisplayDialog(
                "HTTP (desarrollo)",
                "Unity ya permite http:// hacia la API de la VM.\nTras la Fase 8 se podrá pasar a HTTPS.",
                "OK");
        }
    }
}
