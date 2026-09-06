using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Subsistema centralizado de diagnÃ³stico y trazado de logs para los subsistemas de autenticaciÃ³n,
    /// llamadas REST API y mensajerÃ­a WebSocket (Canal 1). Aplica reglas estrictas de sanitizaciÃ³n y
    /// privacidad para evitar que contraseÃ±as en texto plano o tokens opacos completos queden expuestos
    /// en la consola de Unity o en archivos de registro generados por los clientes.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase estÃ¡tica C# de utilidades (no MonoBehaviour). Es invocada por todos los componentes del
    /// namespace CapsuleArena.Core.Auth para registrar eventos informativos, advertencias y errores.
    /// =================================================================================================
    /// </summary>
    public static class AuthTrace
    {
        /// <summary>Prefijo identificador aplicado a todas las lÃ­neas de consola de este mÃ³dulo.</summary>
        public const string Prefix = "[CA-Auth]";

        /// <summary>
        /// Imprime un mensaje informativo estÃ¡ndar en la consola de Unity con el prefijo [CA-Auth].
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
        /// Enmascara un token de autenticaciÃ³n para su visualizaciÃ³n segura en logs, mostrando Ãºnicamente
        /// los primeros 6 caracteres, puntos suspensivos y los Ãºltimos 4 caracteres.
        /// </summary>
        /// <param name="token">Token opaco original.</param>
        /// <returns>VersiÃ³n anonimizada del token apta para depuraciÃ³n.</returns>
        public static string MaskToken(string token)
        {
            if (string.IsNullOrEmpty(token))
                return "(vacÃ­o)";
            if (token.Length <= 8)
                return $"{token.Length} chars";
            return $"{token.Substring(0, 6)}â€¦{token.Substring(token.Length - 4)} ({token.Length} chars)";
        }

        /// <summary>
        /// Sanitiza un payload JSON eliminando el contenido real de los campos "password" y "token"
        /// antes de volcarlo a la consola de depuraciÃ³n.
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
        /// Reemplaza el valor de una clave especÃ­fica en una cadena JSON por "***".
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