using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// Logs de trazas de autenticación para seguir HTTP/WebSocket en consola.
    /// No escribe contraseñas ni el token completo.
    /// </summary>
    public static class AuthTrace
    {
        public const string Prefix = "[CA-Auth]";

        public static void Info(string message)
        {
            Debug.Log($"{Prefix} {message}");
        }

        public static void Warn(string message)
        {
            Debug.LogWarning($"{Prefix} {message}");
        }

        public static void Error(string message)
        {
            Debug.LogError($"{Prefix} {message}");
        }

        public static string MaskToken(string token)
        {
            if (string.IsNullOrEmpty(token))
                return "(vacío)";
            if (token.Length <= 8)
                return $"{token.Length} chars";
            return $"{token.Substring(0, 6)}…{token.Substring(token.Length - 4)} ({token.Length} chars)";
        }

        /// <summary>Quita password y token de un JSON para poder loguearlo.</summary>
        public static string RedactJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                return "(sin body)";

            return RedactField(RedactField(json, "password"), "token");
        }

        private static string RedactField(string json, string field)
        {
            string key = $"\"{field}\":\"";
            int start = json.IndexOf(key, System.StringComparison.OrdinalIgnoreCase);
            if (start < 0)
                return json;

            int valueStart = start + key.Length;
            int valueEnd = json.IndexOf('"', valueStart);
            if (valueEnd < 0)
                return json;

            return json.Substring(0, valueStart) + "***" + json.Substring(valueEnd);
        }
    }
}
