using System;
using System.IO;
using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Administra la persistencia del token de autenticación y su fecha de expiración en el almacenamiento
    /// local del dispositivo (Fase 8.3.8). Guarda los datos en "Application.persistentDataPath/auth/session.json"
    /// para permitir la reconexión transparente del jugador sin solicitar credenciales en cada inicio.
    ///
    /// CONSIDERACIONES DE SEGURIDAD (TFG):
    /// No es un almacén criptográfico seguro de nivel empresarial, sino una persistencia local orientada al
    /// prototipo y desarrollo del TFG. Solo persiste el token de sesión opaco generado por el backend, nunca
    /// contraseñas en texto plano ni hashes. La validez del token se verifica contra el servidor mediante GET /me.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase de utilidades estática en C# puro (no MonoBehaviour). Invocada directamente por AuthSession
    /// al registrar logins/logouts y por LoginMenuPresenter al arrancar la aplicación.
    /// =================================================================================================
    /// </summary>
    public static class AuthTokenStore
    {
        /// <summary>
        /// Estructura de datos serializada en el archivo JSON local.
        /// </summary>
        [Serializable]
        public sealed class StoredSession
        {
            /// <summary>Token opaco de sesión emitido por el backend.</summary>
            public string token;

            /// <summary>Marca de tiempo ISO-8601 que indica cuándo caduca el token.</summary>
            public string expiresAt;
        }

        /// <summary>Ruta al directorio de autenticación en los datos persistentes del juego.</summary>
        private static string DirPath => Path.Combine(Application.persistentDataPath, "auth");

        /// <summary>Ruta completa al archivo JSON de sesión en disco.</summary>
        private static string FilePath => Path.Combine(DirPath, "session.json");

        /// <summary>
        /// Escribe el token y su caducidad en el archivo session.json de disco.
        /// Si el token proporcionado está vacío o es nulo, elimina el archivo invocando Clear().
        /// </summary>
        /// <param name="token">Token opaco de sesión a guardar.</param>
        /// <param name="expiresAt">Fecha y hora ISO-8601 de caducidad.</param>
        public static void Save(string token, string expiresAt)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                Clear();
                return;
            }

            try
            {
                if (!Directory.Exists(DirPath))
                    Directory.CreateDirectory(DirPath);

                var data = new StoredSession
                {
                    token = token.Trim(),
                    expiresAt = expiresAt ?? ""
                };
                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
                AuthTrace.Info($"Token guardado en disco expiresAt={expiresAt} token={AuthTrace.MaskToken(data.token)}");
            }
            catch (Exception ex)
            {
                AuthTrace.Warn("No se pudo guardar el token: " + ex.Message);
            }
        }

        /// <summary>
        /// Intenta cargar y deserializar la sesión previamente guardada en disco.
        /// </summary>
        /// <param name="stored">Estructura recuperada si el archivo existe y contiene un token no vacío; null en caso contrario.</param>
        /// <returns>True si se leyó un token válido de disco; False si el archivo no existe o está corrupto.</returns>
        public static bool TryLoad(out StoredSession stored)
        {
            stored = null;
            if (!File.Exists(FilePath))
                return false;

            try
            {
                string json = File.ReadAllText(FilePath);
                stored = JsonUtility.FromJson<StoredSession>(json);
                if (stored == null || string.IsNullOrWhiteSpace(stored.token))
                {
                    stored = null;
                    return false;
                }

                AuthTrace.Info($"Token leído de disco expiresAt={stored.expiresAt} token={AuthTrace.MaskToken(stored.token)}");
                return true;
            }
            catch (Exception ex)
            {
                AuthTrace.Warn("No se pudo leer el token: " + ex.Message);
                stored = null;
                return false;
            }
        }

        /// <summary>
        /// Elimina el archivo session.json del disco al cerrar sesión o al invalidarse el token.
        /// </summary>
        public static void Clear()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                    AuthTrace.Info("Token local eliminado.");
                }
            }
            catch (Exception ex)
            {
                AuthTrace.Warn("No se pudo borrar el token: " + ex.Message);
            }
        }
    }
}