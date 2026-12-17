using System;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Define el contrato de datos JSON para la comunicación bidireccional sobre WebSocket en la ruta
    /// /ws del backend (Fase 8.2). Implementa el protocolo de sesión única concurrente (Single Active Session),
    /// permitiendo enviar y recibir notificaciones de autenticación, desafíos de sustitución de sesión
    /// (session_challenge) y órdenes de desconexión forzada (session_replaced).
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Clase de contratos y constantes en C# puro (no MonoBehaviour). Es utilizada exclusivamente por
    /// AccountSessionWebSocketClient para serializar y deserializar tramas de texto WebSocket.
    /// =================================================================================================
    /// </summary>
    [Serializable]
    public sealed class AccountWsMessage
    {
        /// <summary>Tipo de mensaje WebSocket según las constantes definidas en AccountWsTypes.</summary>
        public string type;

        /// <summary>Mensaje o código de error en caso de fallo de autenticación de socket.</summary>
        public string error;

        /// <summary>Token opaco de sesión enviado en la trama de autenticación inicial.</summary>
        public string token;

        /// <summary>Identificador del desafío generado cuando otro dispositivo solicita acceso con la misma cuenta.</summary>
        public string challengeId;

        /// <summary>Fecha y hora en que se solicitó el desafío de reemplazo.</summary>
        public string requestedAt;

        /// <summary>Fecha y hora en que caduca la ventana de decisión del desafío.</summary>
        public string expiresAt;

        /// <summary>Decisión tomada por el usuario respecto al desafío ("accept" o "reject").</summary>
        public string decision;
    }

    /// <summary>
    /// Identificadores constantes de tipos de mensaje WebSocket reconocidos por el protocolo de sesión única.
    /// </summary>
    public static class AccountWsTypes
    {
        /// <summary>Notificación emitida por el servidor al aceptar la conexión de socket inicial.</summary>
        public const string Connected = "connected";

        /// <summary>Trama enviada por el cliente con su token para autenticar la conexión de socket.</summary>
        public const string Auth = "auth";

        /// <summary>Confirmación del servidor de que el socket quedó asociado exitosamente a la sesión del usuario.</summary>
        public const string AuthOk = "auth_ok";

        /// <summary>Notificación de error si el token de autenticación del socket fue rechazado.</summary>
        public const string AuthError = "auth_error";

        /// <summary>Desafío enviado al cliente activo advirtiéndole que otro cliente intenta iniciar sesión.</summary>
        public const string SessionChallenge = "session_challenge";

        /// <summary>Respuesta enviada por el cliente activo aceptando o denegando la sustitución de sesión.</summary>
        public const string SessionChallengeResponse = "session_challenge_response";

        /// <summary>Orden del servidor indicando que la sesión ha sido transferida a otro dispositivo y este cliente debe desconectarse.</summary>
        public const string SessionReplaced = "session_replaced";
    }
}