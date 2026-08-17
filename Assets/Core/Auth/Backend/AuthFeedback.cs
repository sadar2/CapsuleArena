using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// Mensaje pendiente al volver a Scene_Login (sesión sustituida, logout, etc.).
    /// </summary>
    public static class AuthFeedback
    {
        public static string Pending { get; private set; }

        public static bool HasPending => !string.IsNullOrWhiteSpace(Pending);

        public static void Set(string message)
        {
            Pending = message;
            AuthTrace.Info("AuthFeedback: " + message);
        }

        public static string Consume()
        {
            string msg = Pending;
            Pending = null;
            return msg;
        }
    }
}
