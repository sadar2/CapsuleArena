using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Subsistema centralizado de diagnóstico y trazado de logs para los subsistemas de autenticación,
    /// llamadas REST API y mensajería WebSocket (Canal 1). Aplica reglas estrictas de sanitización y
    /// privacidad para evitar que contraseñas en texto plano o tokens opacos completos queden expuestos
    /// en la consola de Unity o en archivos de registro generados por los clientes.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase estática C# de utilidades (no MonoBehaviour). Es invocada por todos los componentes del
    /// namespace CapsuleArena.Core.Auth para registrar eventos informativos, advertencias y errores.
    /// =================================================================================================
    /// </summary>
    public static class AuthTrace
    {
        /// <summary>Prefijo identificador aplicado a todas las líneas de consola de este módulo.</summary>
        public const string Prefix = "[CA-Auth]";

        /// <summary>
        /// Imprime un mensaje informativo estándar en la consola de Unity con el prefijo [CA-Auth].
        /// </summary>
        /// <param name="message">Texto informativo del evento.</param>
        public static void Info(string message)
        {
            Debug.Log($"{Prefix} {message}");
        }

        /// <summary>
        /// Imprime un mensaje de advertencia en la consola de Unity con el prefijo [CA-Auth].
        /// </summary>
        /// <param name="message">Texto de la advertencia.</param>
        public static void Warn(string message)
        {
            Debug.LogWarning($"{Prefix} {message}");
        }

        /// <summary>
        /// Imprime un mensaje de error en la consola de Unity con el prefijo [CA-Auth].
        /// </summary>
        /// <param name="message">Texto explicativo del error.</param>
        public static void Error(string message)
        {
            Debug.LogError($"{Prefix} {message}");
        }

        /// <summary>
        /// Enmascara un token de autenticación para su visualización segura en logs, mostrando únicamente
        /// los primeros 6 caracteres, puntos suspensivos y los últimos 4 caracteres.
        /// </summary>
        /// <param name="token">Token opaco original.</param>
        /// <returns>Versión anonimizada del token apta para depuración.</returns>
        public static string MaskToken(string token)
        {
            if (string.IsNullOrEmpty(token))
                return "(vacío)";
            if (token.Length <= 8)
                return $"{token.Length} chars";
            return $"{token.Substring(0, 6)}…{token.Substring(token.Length - 4)} ({token.Length} chars)";
        }

        /// <summary>
        /// Sanitiza un payload JSON eliminando el contenido real de los campos "password" y "token"
        /// antes de volcarlo a la consola de depuración.
        /// </summary>
        /// <param name="json">Cadena JSON original.</param>
        /// <returns>Cadena JSON con los valores confidenciales sustituidos por asteriscos.</returns>
        public static string RedactJson(string json)
        {
            if (string.IsNullOrEmpty(json))
                return "(sin body)";

            return RedactField(RedactField(json, "password"), "token");
        }

        /// <summary>
        /// Reemplaza el valor de una clave específica en una cadena JSON por "***".
        /// </summary>
        /// <param name="json">Texto JSON a procesar.</param>
        /// <param name="field">Nombre de la propiedad cuyo valor se desea ofuscar.</param>
        /// <returns>Texto resultante con el campo sanitizado.</returns>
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