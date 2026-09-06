using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// AlmacÃ©n estÃ¡tico temporal en memoria para transmitir mensajes de realimentaciÃ³n (feedback)
    /// o advertencias hacia la pantalla de autenticaciÃ³n (Scene_Login) al producirse un cierre forzado de sesiÃ³n.
    /// Se emplea tÃ­picamente cuando la sesiÃ³n es sustituida desde otro dispositivo (session_replaced),
    /// cuando el token expira durante el juego, o cuando el usuario solicita salir de la partida.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase estÃ¡tica C# pura (no MonoBehaviour).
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
        /// Indica si existe algÃºn mensaje pendiente de consumir en el buffer.
        /// </summary>
        public static bool HasPending => !string.IsNullOrWhiteSpace(Pending);

        /// <summary>
        /// Registra un nuevo mensaje en el buffer para ser presentado al volver a Scene_Login.
        /// </summary>
        /// <param name="message">Texto explicativo de la razÃ³n de desconexiÃ³n o logout.</param>
        public static void Set(string message)
        {
            Pending = message;
            AuthTrace.Info("AuthFeedback: " + message);
        }

        /// <summary>
        /// Recupera el mensaje pendiente y lo remueve del buffer para evitar que se muestre en futuras cargas.
        /// </summary>
        /// <returns>El mensaje pendiente, o null si no habÃ­a ninguno registrado.</returns>
        public static string Consume()
        {
            string msg = Pending;
            Pending = null;
            return msg;
        }
    }
}