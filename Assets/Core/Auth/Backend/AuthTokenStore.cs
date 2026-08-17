using System;
using System.IO;
using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// Persistencia local del token (Fase 8.3.8).
    ///
    /// Archivo: persistentDataPath/auth/session.json
    /// No es un almacén criptográfico (TFG / desarrollo). Solo el token opaco,
    /// no la contraseña. GET /me valida al arrancar.
    /// </summary>
    public static class AuthTokenStore
    {
        [Serializable]
        public sealed class StoredSession
        {
            public string token;
            public string expiresAt;
        }

        private static string DirPath => Path.Combine(Application.persistentDataPath, "auth");
        private static string FilePath => Path.Combine(DirPath, "session.json");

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
