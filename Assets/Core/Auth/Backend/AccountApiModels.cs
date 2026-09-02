using System;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// Contratos JSON de la API 8.1 / errores 8.2.
    /// JsonUtility solo serializa campos públicos (no properties).
    /// Los nombres coinciden con el camelCase del backend.
    /// </summary>
    [Serializable]
    public sealed class AuthUserDto
    {
        public string id;
        public string email;
        public string displayName;
        public string createdAt;
    }

    [Serializable]
    public sealed class CapsuleSlotDto
    {
        public int slotIndex;
        public string modelId;
    }

    [Serializable]
    public sealed class CapsulesDto
    {
        public int activeSlotIndex;
        public CapsuleSlotDto[] slots;
    }

    [Serializable]
    public sealed class RegisterRequestDto
    {
        public string email;
        public string password;
        public string displayName;
        public string phone;
        public string birthDate;
        public string countryCode;
        public string continent;
    }

    [Serializable]
    public sealed class LoginRequestDto
    {
        public string email;
        public string password;
    }

    [Serializable]
    public sealed class ForgotPasswordRequestDto
    {
        public string email;
    }

    [Serializable]
    public sealed class ResetPasswordRequestDto
    {
        public string email;
        public string code;
        public string newPassword;
    }

    [Serializable]
    public sealed class RegisterResponseDto
    {
        public AuthUserDto user;
    }

    [Serializable]
    public sealed class LoginResponseDto
    {
        public AuthUserDto user;
        public string token;
        public string expiresAt;
        public CapsulesDto capsules;
    }

    [Serializable]
    public sealed class MeResponseDto
    {
        public AuthUserDto user;
        public CapsulesDto capsules;
        public UserStatsDto stats;
    }

    [Serializable]
    public sealed class UserStatsDto
    {
        public int matchesPlayed;
        public int wins;
        public int draws;
        public int losses;
        public int disconnects;
        public int points;
        public string continent;
    }

    [Serializable]
    public sealed class ReportMatchRequestDto
    {
        public string clientMatchId;
        public string endReason;
        public bool isRanked;
        public string result;
        public int teamAScore;
        public int teamBScore;
        public string mode;
    }

    [Serializable]
    public sealed class ReportMatchResponseDto
    {
        public string status;
        public UserStatsDto stats;
    }

    [Serializable]
    public sealed class RankingEntryDto
    {
        public int rank;
        public string userId;
        public string displayName;
        public string continent;
        public int points;
        public int wins;
        public int draws;
        public int losses;
        public int matchesPlayed;
    }

    [Serializable]
    public sealed class RankingResponseDto
    {
        public string scope;
        public string continent;
        public RankingEntryDto[] entries;
    }

    [Serializable]
    public sealed class UpdateProfileRequestDto
    {
        public string displayName;
        public CapsulesDto capsules;
    }

    [Serializable]
    public sealed class UpdateProfileResponseDto
    {
        public AuthUserDto user;
        public CapsulesDto capsules;
    }

    [Serializable]
    public sealed class RoomDto
    {
        public string id;
        public string name;
        public int maxPlayers;
        public int currentPlayers;
        public bool requiresPassword;
        public bool inProgress;
        public string address;
        public int port;
        public string status;
    }

    [Serializable]
    public sealed class RoomListResponseDto
    {
        public RoomDto[] rooms;
    }

    [Serializable]
    public sealed class RoomResponseDto
    {
        public RoomDto room;
    }

    [Serializable]
    public sealed class CreateRoomRequestDto
    {
        public string name;
        public int maxPlayers;
        public string password;
        public string address;
        public int port;
    }

    [Serializable]
    public sealed class JoinRoomRequestDto
    {
        public string password;
    }

    [Serializable]
    public sealed class LogoutResponseDto
    {
        public string status;
    }

    [Serializable]
    public sealed class ApiErrorDto
    {
        public string error;
    }

    [Serializable]
    public sealed class HealthResponseDto
    {
        public bool ok;
        public string service;
    }

    /// <summary>
    /// Resultado uniforme de una llamada HTTP.
    /// ok = éxito HTTP + JSON esperado.
    /// errorCode = código del backend (INVALID_CREDENTIALS, etc.) o NETWORK / TIMEOUT / PARSE.
    /// userMessage = texto para la UI, no el código interno.
    /// </summary>
    public sealed class AccountApiResult<T>
    {
        public bool ok;
        public int httpStatus;
        public string errorCode;
        public string userMessage;
        public T data;

        public static AccountApiResult<T> Success(int status, T data)
        {
            return new AccountApiResult<T>
            {
                ok = true,
                httpStatus = status,
                data = data,
                errorCode = null,
                userMessage = null
            };
        }

        public static AccountApiResult<T> Fail(int status, string errorCode, string userMessage)
        {
            return new AccountApiResult<T>
            {
                ok = false,
                httpStatus = status,
                errorCode = errorCode,
                userMessage = userMessage,
                data = default
            };
        }
    }

    /// <summary>
    /// Traduce códigos del backend a mensajes para el jugador.
    /// </summary>
    public static class AccountApiErrorMessages
    {
        public const string Network = "NETWORK";
        public const string Timeout = "TIMEOUT";
        public const string Parse = "PARSE";
        public const string Config = "CONFIG";

        public static string ForCode(string errorCode)
        {
            switch (errorCode)
            {
                case "VALIDATION_ERROR":
                    return "Los datos no son válidos. Revisa el formulario (nombre de sala, contraseña, etc.).";
                case "EMAIL_ALREADY_EXISTS":
                    return "Ese correo ya está registrado.";
                case "DISPLAY_NAME_ALREADY_EXISTS":
                    return "try another Public Name";
                case "INVALID_CREDENTIALS":
                    return "Email o contraseña incorrectos.";
                case "INVALID_RESET_CODE":
                    return "Código o email incorrectos.";
                case "UNAUTHORIZED":
                    return "La sesión no es válida o ha caducado.";
                case "SESSION_CONNECTING":
                    return "Esta cuenta se está conectando. Espera unos segundos e inténtalo de nuevo.";
                case "SESSION_REPLACEMENT_DENIED":
                    return "El otro dispositivo rechazó el acceso.";
                case "SESSION_REPLACEMENT_TIMEOUT":
                    return "El otro dispositivo no respondió a tiempo.";
                case "SESSION_REPLACEMENT_IN_PROGRESS":
                    return "Ya hay otra solicitud de acceso en curso.";
                case "ROOM_NOT_FOUND":
                    return "Esa sala ya no existe.";
                case "ROOM_FULL":
                    return "La sala está llena.";
                case "ROOM_CLOSED":
                    return "La sala ya no admite jugadores.";
                case "ROOM_PASSWORD_REQUIRED":
                    return "Esta sala requiere contraseña.";
                case "ROOM_PASSWORD_INVALID":
                    return "Contraseña de sala incorrecta.";
                case "ROOM_FORBIDDEN":
                    return "No puedes modificar esta sala.";
                case "MATCH_ALREADY_REPORTED":
                    return "Este resultado ya estaba registrado.";
                case Network:
                    return "No se pudo conectar con el servidor. Comprueba Docker en la VM y que Unity permite HTTP (Player Settings).";
                case Timeout:
                    return "El servidor tardó demasiado en responder.";
                case Parse:
                    return "La respuesta del servidor no se pudo leer.";
                case Config:
                    return "Falta la configuración del backend (BackendConfig).";
                default:
                    return "No se pudo completar la operación.";
            }
        }
    }
}
