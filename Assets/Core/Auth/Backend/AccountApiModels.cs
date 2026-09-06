using System;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Define los contratos de datos (Data Transfer Objects - DTOs) en formato JSON para la comunicaciÃ³n
    /// con el backend Node.js / Express de CapsuleArena (Canal 1: REST API).
    /// 
    /// REGLAS DE SERIALIZACIÃ“N (UNITY JSONUTILITY):
    /// - Solo serializa campos pÃºblicos de tipo primitivo o clases con atributo [Serializable].
    /// - No soporta propiedades con getters/setters automÃ¡ticos.
    /// - Los identificadores de los campos coinciden exactamente con la convenciÃ³n camelCase del backend.
    /// 
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Archivo de contratos C# puro (no MonoBehaviour). Es consumido transversalmente por AccountApiClient,
    /// OnlineLobbyService2, OnlineMatchReportBridge, UserDataManager y los presentadores de UI.
    /// =================================================================================================
    /// </summary>

    /// <summary>
    /// Representa la identidad pÃºblica de un usuario registrado devuelta por el backend.
    /// </summary>
    [Serializable]
    public sealed class AuthUserDto
    {
        /// <summary>Identificador Ãºnico universal (UUID) del usuario en la base de datos PostgreSQL.</summary>
        public string id;

        /// <summary>DirecciÃ³n de correo electrÃ³nico asociada a la cuenta.</summary>
        public string email;

        /// <summary>Nombre de usuario pÃºblico mostrado en partidas y tablas de clasificaciÃ³n.</summary>
        public string displayName;

        /// <summary>Fecha y hora de creaciÃ³n de la cuenta en formato ISO-8601.</summary>
        public string createdAt;
    }

    /// <summary>
    /// AsociaciÃ³n entre una ranura de personalizaciÃ³n del armario y el identificador del modelo 3D de cÃ¡psula.
    /// </summary>
    [Serializable]
    public sealed class CapsuleSlotDto
    {
        /// <summary>Ãndice del slot en el armario (0 a 3).</summary>
        public int slotIndex;

        /// <summary>Identificador del modelo 3D (por ejemplo: "capsule_red", "capsule_cyber").</summary>
        public string modelId;
    }

    /// <summary>
    /// ColecciÃ³n de slots de cÃ¡psulas configurados y el slot actualmente seleccionado por el usuario.
    /// </summary>
    [Serializable]
    public sealed class CapsulesDto
    {
        /// <summary>Ãndice del slot activo que se usarÃ¡ al entrar a una partida.</summary>
        public int activeSlotIndex;

        /// <summary>Lista de configuraciones por slot.</summary>
        public CapsuleSlotDto[] slots;
    }

    /// <summary>
    /// Datos requeridos para el registro de una nueva cuenta de jugador (Fase 13.1 con perfil ampliado).
    /// </summary>
    [Serializable]
    public sealed class RegisterRequestDto
    {
        /// <summary>Correo electrÃ³nico del nuevo usuario.</summary>
        public string email;

        /// <summary>ContraseÃ±a en texto plano (transmitida cifrada sobre TLS / HTTPS).</summary>
        public string password;

        /// <summary>Nombre de usuario pÃºblico deseado.</summary>
        public string displayName;

        /// <summary>TelÃ©fono de contacto opcional.</summary>
        public string phone;

        /// <summary>Fecha de nacimiento en formato YYYY-MM-DD.</summary>
        public string birthDate;

        /// <summary>CÃ³digo ISO de paÃ­s (por ejemplo "ES", "US").</summary>
        public string countryCode;

        /// <summary>Continente de procedencia para segmentaciÃ³n de rankings ("Europe", "America", etc.).</summary>
        public string continent;
    }

    /// <summary>
    /// Credenciales requeridas para autenticar a un usuario mediante POST /auth/login.
    /// </summary>
    [Serializable]
    public sealed class LoginRequestDto
    {
        /// <summary>Correo electrÃ³nico de la cuenta.</summary>
        public string email;

        /// <summary>ContraseÃ±a asociada a la cuenta.</summary>
        public string password;
    }

    /// <summary>
    /// Solicitud de cÃ³digo de restablecimiento de contraseÃ±a para cuentas olvidadas (POST /auth/forgot-password).
    /// </summary>
    [Serializable]
    public sealed class ForgotPasswordRequestDto
    {
        /// <summary>Correo electrÃ³nico de la cuenta a recuperar.</summary>
        public string email;
    }

    /// <summary>
    /// Datos para aplicar el cambio de contraseÃ±a usando el cÃ³digo recibido (POST /auth/reset-password).
    /// </summary>
    [Serializable]
    public sealed class ResetPasswordRequestDto
    {
        /// <summary>Correo electrÃ³nico de la cuenta.</summary>
        public string email;

        /// <summary>CÃ³digo numÃ©rico o alfanumÃ©rico enviado por el servidor.</summary>
        public string code;

        /// <summary>Nueva contraseÃ±a que reemplazarÃ¡ a la anterior.</summary>
        public string newPassword;
    }

    /// <summary>
    /// Respuesta exitosa devuelta tras registrar un usuario.
    /// </summary>
    [Serializable]
    public sealed class RegisterResponseDto
    {
        /// <summary>Datos del usuario reciÃ©n creado.</summary>
        public AuthUserDto user;
    }

    /// <summary>
    /// Respuesta exitosa devuelta tras autenticar credenciales en POST /auth/login.
    /// </summary>
    [Serializable]
    public sealed class LoginResponseDto
    {
        /// <summary>Datos de identidad del usuario.</summary>
        public AuthUserDto user;

        /// <summary>Token de sesiÃ³n opaco generado por el backend.</summary>
        public string token;

        /// <summary>Fecha de expiraciÃ³n del token en formato ISO-8601.</summary>
        public string expiresAt;

        /// <summary>CÃ¡psulas y cosmÃ©ticos asociados al perfil del usuario.</summary>
        public CapsulesDto capsules;
    }

    /// <summary>
    /// Respuesta del endpoint de validaciÃ³n y sincronizaciÃ³n de perfil GET /me.
    /// </summary>
    [Serializable]
    public sealed class MeResponseDto
    {
        /// <summary>Datos de identidad del usuario.</summary>
        public AuthUserDto user;

        /// <summary>ConfiguraciÃ³n de cÃ¡psulas del usuario.</summary>
        public CapsulesDto capsules;

        /// <summary>EstadÃ­sticas acumuladas de juego y ranking.</summary>
        public UserStatsDto stats;
    }

    /// <summary>
    /// Registro estadÃ­stico y mÃ©tricas competitivas de un jugador en el backend.
    /// </summary>
    [Serializable]
    public sealed class UserStatsDto
    {
        /// <summary>Total de partidos jugados.</summary>
        public int matchesPlayed;

        /// <summary>Total de victorias acumuladas.</summary>
        public int wins;

        /// <summary>Total de empates registrados.</summary>
        public int draws;

        /// <summary>Total de derrotas sufridas.</summary>
        public int losses;

        /// <summary>Total de desconexiones o abandonos prematuros.</summary>
        public int disconnects;

        /// <summary>Puntos competitivos de clasificaciÃ³n acumulados (ELO/MMR).</summary>
        public int points;

        /// <summary>Continente asignado al jugador para las tablas de clasificaciÃ³n.</summary>
        public string continent;
    }

    /// <summary>
    /// PeticiÃ³n enviada al finalizar un partido para reportar el resultado al backend (POST /matches/report).
    /// </summary>
    [Serializable]
    public sealed class ReportMatchRequestDto
    {
        /// <summary>Identificador Ãºnico generado en el cliente o por el host para evitar duplicados.</summary>
        public string clientMatchId;

        /// <summary>Causa de terminaciÃ³n del partido ("TIME_EXPIRED", "TARGET_GOALS_REACHED", "PLAYER_SURRENDER").</summary>
        public string endReason;

        /// <summary>Indica si el partido es clasificatorio y debe alterar los puntos del jugador.</summary>
        public bool isRanked;

        /// <summary>Resultado obtenido por el usuario emisor ("WIN", "DRAW", "LOSS").</summary>
        public string result;

        /// <summary>Goles o puntos anotados por el Equipo A.</summary>
        public int teamAScore;

        /// <summary>Goles o puntos anotados por el Equipo B.</summary>
        public int teamBScore;

        /// <summary>Modo de juego del encuentro ("1v1", "2v2", etc.).</summary>
        public string mode;
    }

    /// <summary>
    /// Respuesta del backend confirmando el procesamiento del informe de partido.
    /// </summary>
    [Serializable]
    public sealed class ReportMatchResponseDto
    {
        /// <summary>Estado del reporte (por ejemplo "OK" o "DUPLICATE").</summary>
        public string status;

        /// <summary>EstadÃ­sticas actualizadas del jugador tras procesar el encuentro.</summary>
        public UserStatsDto stats;
    }

    /// <summary>
    /// Fila individual en una tabla de clasificaciÃ³n o leaderboard.
    /// </summary>
    [Serializable]
    public sealed class RankingEntryDto
    {
        /// <summary>PosiciÃ³n ordinal del jugador en el ranking (1 = primer puesto).</summary>
        public int rank;

        /// <summary>Identificador UUID del usuario.</summary>
        public string userId;

        /// <summary>Nombre de usuario pÃºblico mostrado en la tabla.</summary>
        public string displayName;

        /// <summary>Continente del jugador.</summary>
        public string continent;

        /// <summary>Puntos totales en la clasificaciÃ³n.</summary>
        public int points;

        /// <summary>Partidos ganados.</summary>
        public int wins;

        /// <summary>Partidos empatados.</summary>
        public int draws;

        /// <summary>Partidos perdidos.</summary>
        public int losses;

        /// <summary>Total de partidos disputados.</summary>
        public int matchesPlayed;
    }

    /// <summary>
    /// Respuesta que contiene la lista de clasificaciÃ³n global o regional (GET /rankings/*).
    /// </summary>
    [Serializable]
    public sealed class RankingResponseDto
    {
        /// <summary>Ãmbito del ranking ("international" o "regional").</summary>
        public string scope;

        /// <summary>Continente filtrado en caso de ranking regional.</summary>
        public string continent;

        /// <summary>Lista de mejores jugadores ordenados por puntuaciÃ³n.</summary>
        public RankingEntryDto[] entries;
    }

    /// <summary>
    /// PeticiÃ³n para actualizar datos del perfil del usuario (PUT /me/profile).
    /// </summary>
    [Serializable]
    public sealed class UpdateProfileRequestDto
    {
        /// <summary>Nuevo nombre de usuario deseado.</summary>
        public string displayName;

        /// <summary>Nueva configuraciÃ³n de cÃ¡psulas y cosmÃ©ticos.</summary>
        public CapsulesDto capsules;
    }

    /// <summary>
    /// Respuesta del servidor confirmando la actualizaciÃ³n del perfil.
    /// </summary>
    [Serializable]
    public sealed class UpdateProfileResponseDto
    {
        /// <summary>Datos del usuario con los cambios aplicados.</summary>
        public AuthUserDto user;

        /// <summary>ConfiguraciÃ³n de cÃ¡psulas guardada en el backend.</summary>
        public CapsulesDto capsules;
    }

    /// <summary>
    /// Representa los metadatos de una sala multijugador listada en el backend.
    /// </summary>
    [Serializable]
    public sealed class RoomDto
    {
        /// <summary>Identificador Ãºnico de la sala en la base de datos.</summary>
        public string id;

        /// <summary>Nombre asignado a la sala por el anfitriÃ³n.</summary>
        public string name;

        /// <summary>Capacidad mÃ¡xima permitida de jugadores.</summary>
        public int maxPlayers;

        /// <summary>Cantidad de jugadores actualmente conectados en la sala.</summary>
        public int currentPlayers;

        /// <summary>Indica si se requiere una contraseÃ±a de acceso para unirse.</summary>
        public bool requiresPassword;

        /// <summary>Indica si el partido ya estÃ¡ en curso (bloqueando nuevas uniones).</summary>
        public bool inProgress;

        /// <summary>DirecciÃ³n IP o cÃ³digo Unity Relay del host ("relay:JOIN_CODE").</summary>
        public string address;

        /// <summary>Puerto de red en el que escucha el host (7777 por defecto).</summary>
        public int port;

        /// <summary>Estado operativo de la sala ("OPEN", "PLAYING", "CLOSED").</summary>
        public string status;
    }

    /// <summary>
    /// Respuesta a la consulta de salas pÃºblicas activas (GET /rooms).
    /// </summary>
    [Serializable]
    public sealed class RoomListResponseDto
    {
        /// <summary>Arreglo de salas disponibles.</summary>
        public RoomDto[] rooms;
    }

    /// <summary>
    /// Respuesta al consultar o crear una sala individual (POST /rooms, GET /rooms/{id}).
    /// </summary>
    [Serializable]
    public sealed class RoomResponseDto
    {
        /// <summary>Detalles de la sala consultada o creada.</summary>
        public RoomDto room;
    }

    /// <summary>
    /// PeticiÃ³n para crear y registrar una nueva sala de juego en el backend (POST /rooms).
    /// </summary>
    [Serializable]
    public sealed class CreateRoomRequestDto
    {
        /// <summary>Nombre descriptivo para la sala.</summary>
        public string name;

        /// <summary>Cantidad mÃ¡xima de participantes admitidos.</summary>
        public int maxPlayers;

        /// <summary>ContraseÃ±a opcional de acceso privado.</summary>
        public string password;

        /// <summary>DirecciÃ³n de conexiÃ³n del Host (IP local o cÃ³digo Relay "relay:XXXX").</summary>
        public string address;

        /// <summary>Puerto de escucha del Host.</summary>
        public int port;
    }

    /// <summary>
    /// PeticiÃ³n para solicitar acceso a una sala protegida (POST /rooms/{id}/join).
    /// </summary>
    [Serializable]
    public sealed class JoinRoomRequestDto
    {
        /// <summary>ContraseÃ±a de acceso a la sala.</summary>
        public string password;
    }

    /// <summary>
    /// Respuesta confirmando el cierre de sesiÃ³n en el backend (POST /auth/logout).
    /// </summary>
    [Serializable]
    public sealed class LogoutResponseDto
    {
        /// <summary>Estado de la operaciÃ³n ("OK").</summary>
        public string status;
    }

    /// <summary>
    /// Estructura estÃ¡ndar devuelta por el backend cuando ocurre un error en la llamada HTTP.
    /// </summary>
    [Serializable]
    public sealed class ApiErrorDto
    {
        /// <summary>CÃ³digo de error en formato UPPER_SNAKE_CASE (ej: "INVALID_CREDENTIALS").</summary>
        public string error;
    }

    /// <summary>
    /// Respuesta al endpoint de comprobaciÃ³n de salud del servidor (GET /health).
    /// </summary>
    [Serializable]
    public sealed class HealthResponseDto
    {
        /// <summary>Indica si el servicio backend estÃ¡ operativo y saludable.</summary>
        public bool ok;

        /// <summary>Nombre o versiÃ³n del microservicio backend.</summary>
        public string service;
    }

    /// <summary>
    /// Envoltorio genÃ©rico que homogeneiza el resultado de cualquier llamada HTTP hacia la API REST.
    /// Contiene tanto el estado HTTP, datos deserializados y cÃ³digos internos de error,
    /// como mensajes de texto amigables aptos para ser presentados directamente en la interfaz.
    /// </summary>
    /// <typeparam name="T">Tipo del DTO esperado en caso de respuesta exitosa.</typeparam>
    public sealed class AccountApiResult<T>
    {
        /// <summary>Indica si la solicitud HTTP devolviÃ³ un cÃ³digo de Ã©xito (2xx) y se deserializÃ³ el JSON esperado.</summary>
        public bool ok;

        /// <summary>CÃ³digo de estado HTTP devuelto por el servidor (200, 400, 401, 500, etc.).</summary>
        public int httpStatus;

        /// <summary>CÃ³digo de error interno del backend o error de capa de red/transporte.</summary>
        public string errorCode;

        /// <summary>Mensaje legible traducido al espaÃ±ol para presentar al usuario en la interfaz grÃ¡fica.</summary>
        public string userMessage;

        /// <summary>Datos tipados resultantes de la operaciÃ³n en caso de Ã©xito.</summary>
        public T data;

        /// <summary>
        /// Construye un resultado exitoso con el cÃ³digo HTTP y los datos recibidos.
        /// </summary>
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

        /// <summary>
        /// Construye un resultado fallido asociando el cÃ³digo de estado, cÃ³digo de error y mensaje amigable.
        /// </summary>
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
    /// CatÃ¡logo central de traducciÃ³n que convierte cÃ³digos de error crudos emitidos por el backend
    /// o excepciones de red locales en mensajes claros en espaÃ±ol para presentar al jugador.
    /// </summary>
    public static class AccountApiErrorMessages
    {
        public const string Network = "NETWORK";
        public const string Timeout = "TIMEOUT";
        public const string Parse = "PARSE";
        public const string Config = "CONFIG";

        /// <summary>
        /// Traduce un cÃ³digo de error especÃ­fico a su correspondiente mensaje explicativo en espaÃ±ol.
        /// </summary>
        /// <param name="errorCode">CÃ³digo de error emitido por el backend o constante local.</param>
        /// <returns>Cadena de texto descriptiva lista para mostrar en el panel de diÃ¡logo o HUD.</returns>
        public static string ForCode(string errorCode)
        {
            switch (errorCode)
            {
                case "VALIDATION_ERROR":
                    return "Los datos no son vÃ¡lidos. Revisa el formulario (nombre de sala, contraseÃ±a, etc.).";
                case "EMAIL_ALREADY_EXISTS":
                    return "Ese correo ya estÃ¡ registrado.";
                case "DISPLAY_NAME_ALREADY_EXISTS":
                    return "try another Public Name";
                case "INVALID_CREDENTIALS":
                    return "Email o contraseÃ±a incorrectos.";
                case "INVALID_RESET_CODE":
                    return "CÃ³digo o email incorrectos.";
                case "UNAUTHORIZED":
                    return "La sesiÃ³n no es vÃ¡lida o ha caducado.";
                case "SESSION_CONNECTING":
                    return "Esta cuenta se estÃ¡ conectando. Espera unos segundos e intÃ©ntalo de nuevo.";
                case "SESSION_REPLACEMENT_DENIED":
                    return "El otro dispositivo rechazÃ³ el acceso.";
                case "SESSION_REPLACEMENT_TIMEOUT":
                    return "El otro dispositivo no respondiÃ³ a tiempo.";
                case "SESSION_REPLACEMENT_IN_PROGRESS":
                    return "Ya hay otra solicitud de acceso en curso.";
                case "ROOM_NOT_FOUND":
                    return "Esa sala ya no existe.";
                case "ROOM_FULL":
                    return "La sala estÃ¡ llena.";
                case "ROOM_CLOSED":
                    return "La sala ya no admite jugadores.";
                case "ROOM_PASSWORD_REQUIRED":
                    return "Esta sala requiere contraseÃ±a.";
                case "ROOM_PASSWORD_INVALID":
                    return "ContraseÃ±a de sala incorrecta.";
                case "ROOM_FORBIDDEN":
                    return "No puedes modificar esta sala.";
                case "MATCH_ALREADY_REPORTED":
                    return "Este resultado ya estaba registrado.";
                case Network:
                    return "No se pudo conectar con el servidor. Comprueba Docker en la VM y que Unity permite HTTP (Player Settings).";
                case Timeout:
                    return "El servidor tardÃ³ demasiado en responder.";
                case Parse:
                    return "La respuesta del servidor no se pudo leer.";
                case Config:
                    return "Falta la configuraciÃ³n del backend (BackendConfig).";
                default:
                    return "No se pudo completar la operaciÃ³n.";
            }
        }
    }
}