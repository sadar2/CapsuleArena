using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using CapsuleArena.Core.Auth;

namespace CapsuleArena.Core.Auth.Editor
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Inspector personalizado para el ScriptableObject BackendConfig (Assets/Resources/BackendConfig.asset).
    /// Presenta en tiempo de diseÃ±o las URLs resultantes (REST activo, WebSocket activo y Health URL),
    /// resume los puertos y directivas TLS activas, y ofrece un botÃ³n interactivo para probar la conexiÃ³n
    /// fÃ­sica con el backend ejecutando un ping sincrÃ³nico al endpoint GET /health.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase de editor ubicada en "Assets/Core/Auth/Backend/Editor/".
    /// Se activa automÃ¡ticamente al seleccionar el asset BackendConfig en la ventana Project.
    /// Incorpora tambiÃ©n el acceso de menÃº: "CapsuleArena/Auth/Ping Backend Health".
    /// =================================================================================================
    /// </summary>
    [CustomEditor(typeof(BackendConfig))]
    public sealed class BackendConfigEditor : UnityEditor.Editor
    {
        /// <summary>
        /// Dibuja el inspector personalizado agregando paneles informativos y botÃ³n de prueba de conectividad.
        /// </summary>
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var config = (BackendConfig)target;

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("URLs resultantes (solo lectura)", EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.TextField("REST (activo)", config.HttpBaseUrl);
            EditorGUILayout.TextField("WebSocket (activo)", config.WebSocketUrl);
            EditorGUILayout.TextField("Health", config.HealthUrl);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Puertos configurados", EditorStyles.miniLabel);
            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.IntField("HTTP Port", config.HttpPort);
            EditorGUILayout.IntField("HTTPS Port", config.HttpsPort);
            EditorGUILayout.Toggle("Use TLS (HTTPS/WSS)", config.UseTls);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(6);
            if (GUILayout.Button("Probar GET /health"))
                PingHealth(config);

            EditorGUILayout.HelpBox(
                "HTTP Port â†’ http/ws (Editor / dev). HTTPS Port â†’ https/wss (Nginx TLS).\n" +
                "Marca Use TLS para usar HTTPS Port. Ajusta puertos si el servidor Linux usa otros.\n" +
                "Use Custom Urls solo si necesitas URLs distintas a Host + puertos.",
                MessageType.Info);
        }

        /// <summary>
        /// Permite ejecutar la prueba de salud del backend directamente desde la barra superior de menÃºs de Unity.
        /// </summary>
        [MenuItem("CapsuleArena/Auth/Ping Backend Health")]
        private static void PingFromMenu()
        {
            var config = BackendConfig.LoadDefault();
            if (config == null)
            {
                EditorUtility.DisplayDialog("BackendConfig", "No se encontrÃ³ Resources/BackendConfig.asset", "OK");
                return;
            }

            PingHealth(config);
        }

        /// <summary>
        /// EnvÃ­a una peticiÃ³n sincrÃ³nica GET /health al servidor y despliega un cuadro de diÃ¡logo con el resultado.
        /// </summary>
        /// <param name="config">Instancia de BackendConfig evaluada.</param>
        private static void PingHealth(BackendConfig config)
        {
            string url = config.HealthUrl;
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Min(config.HttpTimeoutSeconds, 8);
                var op = req.SendWebRequest();
                while (!op.isDone)
                { }

                if (req.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log($"[BackendConfig] GET {url} â†’ {req.responseCode} {req.downloadHandler.text}");
                    EditorUtility.DisplayDialog("Backend health", $"OK ({req.responseCode})\n{req.downloadHandler.text}", "OK");
                }
                else
                {
                    Debug.LogWarning($"[BackendConfig] GET {url} â†’ {req.result} {req.error}");
                    EditorUtility.DisplayDialog("Backend health", $"Fallo: {req.error}\nURL: {url}", "OK");
                }
            }
        }
    }
}