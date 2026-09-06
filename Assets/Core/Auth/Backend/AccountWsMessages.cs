using System;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Define el contrato de datos JSON para la comunicaciÃ³n bidireccional sobre WebSocket en la ruta
    /// /ws del backend (Fase 8.2). Implementa el protocolo de sesiÃ³n Ãºnica concurrente (Single Active Session),
    /// permitiendo enviar y recibir notificaciones de autenticaciÃ³n, desafÃ­os de sustituciÃ³n de sesiÃ³n
    /// (session_challenge) y Ã³rdenes de desconexiÃ³n forzada (session_replaced).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase de contratos y constantes en C# puro (no MonoBehaviour). Es utilizada exclusivamente por
    /// AccountSessionWebSocketClient para serializar y deserializar tramas de texto WebSocket.
    /// =================================================================================================
    /// </summary>
    [Serializable]
    public sealed class AccountWsMessage
    {
        /// <summary>Tipo de mensaje WebSocket segÃºn las constantes definidas en AccountWsTypes.</summary>
        public string type;

        /// <summary>Mensaje o cÃ³digo de error en caso de fallo de autenticaciÃ³n de socket.</summary>
        public string error;

        /// <summary>Token opaco de sesiÃ³n enviado en la trama de autenticaciÃ³n inicial.</summary>
        public string token;

        /// <summary>Identificador del desafÃ­o generado cuando otro dispositivo solicita acceso con la misma cuenta.</summary>
        public string challengeId;

        /// <summary>Fecha y hora en que se solicitÃ³ el desafÃ­o de reemplazo.</summary>
        public string requestedAt;

        /// <summary>Fecha y hora en que caduca la ventana de decisiÃ³n del desafÃ­o.</summary>
        public string expiresAt;

        /// <summary>DecisiÃ³n tomada por el usuario respecto al desafÃ­o ("accept" o "reject").</summary>
        public string decision;
    }

    /// <summary>
    /// Identificadores constantes de tipos de mensaje WebSocket reconocidos por el protocolo de sesiÃ³n Ãºnica.
    /// </summary>
    public static class AccountWsTypes
    {
        /// <summary>NotificaciÃ³n emitida por el servidor al aceptar la conexiÃ³n de socket inicial.</summary>
        public const string Connected = "connected";

        /// <summary>Trama enviada por el cliente con su token para autenticar la conexiÃ³n de socket.</summary>
        public const string Auth = "auth";

        /// <summary>ConfirmaciÃ³n del servidor de que el socket quedÃ³ asociado exitosamente a la sesiÃ³n del usuario.</summary>
        public const string AuthOk = "auth_ok";

        /// <summary>NotificaciÃ³n de error si el token de autenticaciÃ³n del socket fue rechazado.</summary>
        public const string AuthError = "auth_error";

        /// <summary>DesafÃ­o enviado al cliente activo advirtiÃ©ndole que otro cliente intenta iniciar sesiÃ³n.</summary>
        public const string SessionChallenge = "session_challenge";

        /// <summary>Respuesta enviada por el cliente activo aceptando o denegando la sustituciÃ³n de sesiÃ³n.</summary>
        public const string SessionChallengeResponse = "session_challenge_response";

        /// <summary>Orden del servidor indicando que la sesiÃ³n ha sido transferida a otro dispositivo y este cliente debe desconectarse.</summary>
        public const string SessionReplaced = "session_replaced";
    }
}