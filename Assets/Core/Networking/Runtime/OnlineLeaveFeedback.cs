using System;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// PROPÓSITO:
    /// Búfer estático para almacenar y transferir mensajes informativos o de error
    /// tras la desconexión, expulsión o abandono de una sesión de red online.
    /// Permite que un mensaje generado durante la descarga de la escena de juego
    /// (e.g. "El anfitrión ha cerrado la sala" o "Conexión perdida") se preserve
    /// y sea consumido y renderizado en un modal al regresar a la escena del menú principal (<c>Scene_MainMenu</c>).
    ///
    /// DÓNDE SE COLOCA:
    /// Clase estática utilitaria. Utilizada por <see cref="OnlineLobbyService2"/>,
    /// controladores de abandono y la UI del menú principal.
    /// </summary>
    public static class OnlineLeaveFeedback
    {
        /// <summary>Mensaje textual pendiente de ser mostrado al usuario en la interfaz del menú.</summary>
        public static string PendingMessage { get; private set; }

        /// <summary>
        /// Establece un nuevo mensaje de retroalimentación pendiente.
        /// </summary>
        /// <param name="message">Texto explicativo de la causa de desconexión o abandono.</param>
        public static void Set(string message)
        {
            PendingMessage = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        }

        /// <summary>
        /// Recupera el mensaje pendiente y lo limpia de memoria (patrón consumo de un solo uso).
        /// </summary>
        /// <returns>El mensaje pendiente o null si no había ninguno registrado.</returns>
        public static string Consume()
        {
            string msg = PendingMessage;
            PendingMessage = null;
            return msg;
        }

        /// <summary>Indica si existe actualmente un mensaje pendiente de lectura.</summary>
        public static bool HasPending => !string.IsNullOrWhiteSpace(PendingMessage);
    }
}