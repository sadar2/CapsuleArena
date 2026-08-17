using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;
using CapsuleArena.Core.Auth;

namespace CapsuleArena.Core.Auth.Editor
{
    /// <summary>
    /// Inspector de BackendConfig: URLs resultantes y ping de /health.
    /// </summary>
    [CustomEditor(typeof(BackendConfig))]
    public sealed class BackendConfigEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var config = (BackendConfig)target;

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("URLs resultantes (solo lectura)", EditorStyles.boldLabel);

            EditorGUI.BeginDisabledGroup(true);
            EditorGUILayout.TextField("HTTP", config.HttpBaseUrl);
            EditorGUILayout.TextField("WebSocket", config.WebSocketUrl);
            EditorGUILayout.TextField("Health", config.HealthUrl);
            EditorGUI.EndDisabledGroup();

            EditorGUILayout.Space(6);
            if (GUILayout.Button("Probar GET /health"))
                PingHealth(config);

            EditorGUILayout.HelpBox(
                "Cambia Host, Port o Timeout arriba. HTTP y WebSocket se recalculan solos.\n" +
                "Marca Use Custom Urls solo si necesitas direcciones distintas a Host:Port.",
                MessageType.Info);
        }

        [MenuItem("CapsuleArena/Auth/Ping Backend Health")]
        private static void PingFromMenu()
        {
            var config = BackendConfig.LoadDefault();
            if (config == null)
            {
                EditorUtility.DisplayDialog("BackendConfig", "No se encontró Resources/BackendConfig.asset", "OK");
                return;
            }

            PingHealth(config);
        }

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
                    Debug.Log($"[BackendConfig] GET {url} → {req.responseCode} {req.downloadHandler.text}");
                    EditorUtility.DisplayDialog("Backend health", $"OK ({req.responseCode})\n{req.downloadHandler.text}", "OK");
                }
                else
                {
                    Debug.LogWarning($"[BackendConfig] GET {url} → {req.result} {req.error}");
                    EditorUtility.DisplayDialog("Backend health", $"Fallo: {req.error}\nURL: {url}", "OK");
                }
            }
        }
    }
}
