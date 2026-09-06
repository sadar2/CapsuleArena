using System;

namespace CapsuleArena.Core.Networking.Runtime
{
    /// <summary>
    /// PROPÃ“SITO:
    /// BÃºfer estÃ¡tico para almacenar y transferir mensajes informativos o de error
    /// tras la desconexiÃ³n, expulsiÃ³n o abandono de una sesiÃ³n de red online.
    /// Permite que un mensaje generado durante la descarga de la escena de juego
    /// (e.g. "El anfitriÃ³n ha cerrado la sala" o "ConexiÃ³n perdida") se preserve
    /// y sea consumido y renderizado en un modal al regresar a la escena del menÃº principal (<c>Scene_MainMenu</c>).
    ///
    /// DÃ“NDE SE COLOCA:
    /// Clase estÃ¡tica utilitaria. Utilizada por <see cref="OnlineLobbyService2"/>,
    /// controladores de abandono y la UI del menÃº principal.
    /// </summary>
    public static class OnlineLeaveFeedback
    {
        /// <summary>Mensaje textual pendiente de ser mostrado al usuario en la interfaz del menÃº.</summary>
        public static string PendingMessage { get; private set; }

        /// <summary>
        /// Establece un nuevo mensaje de retroalimentaciÃ³n pendiente.
        /// </summary>
        /// <param name="message">Texto explicativo de la causa de desconexiÃ³n o abandono.</param>
        public static void Set(string message)
        {
            PendingMessage = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        }

        /// <summary>
        /// Recupera el mensaje pendiente y lo limpia de memoria (patrÃ³n consumo de un solo uso).
        /// </summary>
        /// <returns>El mensaje pendiente o null si no habÃ­a ninguno registrado.</returns>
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