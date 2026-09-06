using System;
using System.IO;
using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Administra la persistencia del token de autenticaciÃ³n y su fecha de expiraciÃ³n en el almacenamiento
    /// local del dispositivo (Fase 8.3.8). Guarda los datos en "Application.persistentDataPath/auth/session.json"
    /// para permitir la reconexiÃ³n transparente del jugador sin solicitar credenciales en cada inicio.
    ///
    /// CONSIDERACIONES DE SEGURIDAD (TFG):
    /// No es un almacÃ©n criptogrÃ¡fico seguro de nivel empresarial, sino una persistencia local orientada al
    /// prototipo y desarrollo del TFG. Solo persiste el token de sesiÃ³n opaco generado por el backend, nunca
    /// contraseÃ±as en texto plano ni hashes. La validez del token se verifica contra el servidor mediante GET /me.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase de utilidades estÃ¡tica en C# puro (no MonoBehaviour). Invocada directamente por AuthSession
    /// al registrar logins/logouts y por LoginMenuPresenter al arrancar la aplicaciÃ³n.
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
            /// <summary>Token opaco de sesiÃ³n emitido por el backend.</summary>
            public string token;

            /// <summary>Marca de tiempo ISO-8601 que indica cuÃ¡ndo caduca el token.</summary>
            public string expiresAt;
        }

        /// <summary>Ruta al directorio de autenticaciÃ³n en los datos persistentes del juego.</summary>
        private static string DirPath => Path.Combine(Application.persistentDataPath, "auth");

        /// <summary>Ruta completa al archivo JSON de sesiÃ³n en disco.</summary>
        private static string FilePath => Path.Combine(DirPath, "session.json");

        /// <summary>
        /// Escribe el token y su caducidad en el archivo session.json de disco.
        /// Si el token proporcionado estÃ¡ vacÃ­o o es nulo, elimina el archivo invocando Clear().
        /// </summary>
        /// <param name="token">Token opaco de sesiÃ³n a guardar.</param>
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
        /// Intenta cargar y deserializar la sesiÃ³n previamente guardada en disco.
        /// </summary>
        /// <param name="stored">Estructura recuperada si el archivo existe y contiene un token no vacÃ­o; null en caso contrario.</param>
        /// <returns>True si se leyÃ³ un token vÃ¡lido de disco; False si el archivo no existe o estÃ¡ corrupto.</returns>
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

                AuthTrace.Info($"Token leÃ­do de disco expiresAt={stored.expiresAt} token={AuthTrace.MaskToken(stored.token)}");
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
        /// Elimina el archivo session.json del disco al cerrar sesiÃ³n o al invalidarse el token.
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