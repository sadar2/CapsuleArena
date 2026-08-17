using System;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// Mensajes JSON de /ws (Fase 8.2). Un DTO sirve para leer todos los tipos:
    /// JsonUtility ignora campos que no vengan en el JSON.
    /// </summary>
    [Serializable]
    public sealed class AccountWsMessage
    {
        public string type;
        public string error;
        public string token;
        public string challengeId;
        public string requestedAt;
        public string expiresAt;
        public string decision;
    }

    public static class AccountWsTypes
    {
        public const string Connected = "connected";
        public const string Auth = "auth";
        public const string AuthOk = "auth_ok";
        public const string AuthError = "auth_error";
        public const string SessionChallenge = "session_challenge";
        public const string SessionChallengeResponse = "session_challenge_response";
        public const string SessionReplaced = "session_replaced";
    }
}
