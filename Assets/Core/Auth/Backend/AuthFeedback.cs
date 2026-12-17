using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Almacén estático temporal en memoria para transmitir mensajes de realimentación (feedback)
    /// o advertencias hacia la pantalla de autenticación (Scene_Login) al producirse un cierre forzado de sesión.
    /// Se emplea típicamente cuando la sesión es sustituida desde otro dispositivo (session_replaced),
    /// cuando el token expira durante el juego, o cuando el usuario solicita salir de la partida.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase estática C# pura (no MonoBehaviour).
    /// - Se escribe mediante AuthFeedback.Set("...") desde controladores de red o el cliente WebSocket.
    /// - Se lee y consume mediante AuthFeedback.Consume() desde LoginMenuPresenter al inicializar la escena de Login.
    /// =================================================================================================
    /// </summary>
    public static class AuthFeedback
    {
        /// <summary>
        /// Mensaje de texto actualmente almacenado a la espera de ser mostrado en la interfaz.
        /// </summary>
        public static string Pending { get; private set; }

        /// <summary>
        /// Indica si existe algún mensaje pendiente de consumir en el buffer.
        /// </summary>
        public static bool HasPending => !string.IsNullOrWhiteSpace(Pending);

        /// <summary>
        /// Registra un nuevo mensaje en el buffer para ser presentado al volver a Scene_Login.
        /// </summary>
        /// <param name="message">Texto explicativo de la razón de desconexión o logout.</param>
        public static void Set(string message)
        {
            Pending = message;
            AuthTrace.Info("AuthFeedback: " + message);
        }

        /// <summary>
        /// Recupera el mensaje pendiente y lo remueve del buffer para evitar que se muestre en futuras cargas.
        /// </summary>
        /// <returns>El mensaje pendiente, o null si no había ninguno registrado.</returns>
        public static string Consume()
        {
            string msg = Pending;
            Pending = null;
            return msg;
        }
    }
}