using System;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// Mensaje pendiente tras abandonar / perder host (se muestra al volver al menú).
    /// </summary>
    public static class OnlineLeaveFeedback
    {
        public static string PendingMessage { get; private set; }

        public static void Set(string message)
        {
            PendingMessage = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        }

        public static string Consume()
        {
            string msg = PendingMessage;
            PendingMessage = null;
            return msg;
        }

        public static bool HasPending => !string.IsNullOrWhiteSpace(PendingMessage);
    }
}
