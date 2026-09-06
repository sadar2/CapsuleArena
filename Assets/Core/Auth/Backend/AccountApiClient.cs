using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Cliente HTTP REST centralizado para la comunicaciÃ³n con el servidor backend CapsuleArena-Server (Canal 1).
    /// Ejecuta todas las peticiones asÃ­ncronas de la API mediante corrutinas de UnityWebRequest:
    /// - AutenticaciÃ³n y cuentas: Registro, Login, validaciÃ³n de sesiÃ³n (GET /me), Logout y recuperaciÃ³n de contraseÃ±as.
    /// - Perfiles y CosmÃ©ticos: ActualizaciÃ³n de datos de usuario y ranuras de cÃ¡psulas (PUT /me/profile).
    /// - GestiÃ³n de Salas (Lobbies): CreaciÃ³n, listado, uniÃ³n, abandono, eliminaciÃ³n y latidos de sala (heartbeat).
    /// - Partidas y Competitivo: Reporte de resultados de partido (POST /matches/report).
    /// - Tablas de ClasificaciÃ³n: Rankings globales internacionales y regionales por continente.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject global "AccountApiClient" generado automÃ¡ticamente en tiempo de ejecuciÃ³n
    /// mediante EnsureInstance() o presente en la escena de inicio (Scene_Login). Persiste a lo largo de toda
    /// la sesiÃ³n de juego gracias a DontDestroyOnLoad.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - BackendConfig: Obtiene timeouts, puertos, endpoints y esquemas HTTP/HTTPS de Resources/BackendConfig.asset.
    /// - LanSelfSignedTls: Asigna el CertificateHandler permisivo si UseTls estÃ¡ activo para desarrollo en LAN.
    /// - AuthSession: Almacena las credenciales obtenidas de los resultados de login exitosos.
    /// - Retorna resultados tipados mediante el contenedor genÃ©rico AccountApiResult<T>.
    /// =================================================================================================
    /// </summary>
    public sealed class AccountApiClient : MonoBehaviour
    {
        /// <summary>Instancia singleton accesible globalmente en el cliente.</summary>
        public static AccountApiClient Instance { get; private set; }

        /// <summary>ConfiguraciÃ³n activa de endpoints y timeouts cargada desde Resources.</summary>
        private BackendConfig _config;

        /// <summary>
        /// Garantiza la existencia del cliente HTTP en memoria. Si no existe, crea un GameObject
        /// y le asocia este componente con persistencia entre escenas.
        /// </summary>
        /// <returns>La instancia activa de AccountApiClient.</returns>
        public static AccountApiClient EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("AccountApiClient");
            return go.AddComponent<AccountApiClient>();
        }

        /// <summary>
        /// Inicializa el singleton, configura DontDestroyOnLoad y precarga la configuraciÃ³n del backend.
        /// </summary>
        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            _config = BackendConfig.LoadDefault();
            AuthTrace.Info("AccountApiClient listo (DontDestroyOnLoad).");
        }

        /// <summary>
        /// Libera la referencia estÃ¡tica al destruir el componente.
        /// </summary>
        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Sobrecarga simplificada para registrar un nuevo usuario con email, contraseÃ±a y nombre pÃºblico.
        /// </summary>
        /// <param name="email">Correo electrÃ³nico de la cuenta.</param>
        /// <param name="password">ContraseÃ±a en texto plano.</param>
        /// <param name="displayName">Nombre pÃºblico del jugador.</param>
        /// <param name="onDone">Callback con el resultado de la operaciÃ³n.</param>
        public void Register(string email, string password, string displayName, Action<AccountApiResult<RegisterResponseDto>> onDone)
        {
            Register(new RegisterRequestDto
            {
                email = email,
                password = password,
                displayName = displayName
            }, onDone);
        }

        /// <summary>
        /// EnvÃ­a una peticiÃ³n de registro con datos ampliados de usuario (Fase 13.1) hacia POST /auth/register.
        /// </summary>
        /// <param name="body">Objeto con los datos personales, paÃ­s y continente del usuario.</param>
        /// <param name="onDone">Callback ejecutado con el resultado procesado.</param>
        public void Register(RegisterRequestDto body, Action<AccountApiResult<RegisterResponseDto>> onDone)
        {
            string email = body != null ? body.email : "";
            string displayName = body != null ? body.displayName : "";
            AuthTrace.Info($"HTTP register email={email} displayName={displayName}");
            StartCoroutine(RegisterRoutine(body, onDone));
        }

        /// <summary>
        /// Autentica al usuario en el backend enviando credenciales a POST /auth/login.
        /// </summary>
        /// <param name="email">Correo electrÃ³nico registrado.</param>
        /// <param name="password">ContraseÃ±a de acceso.</param>
        /// <param name="onDone">Callback con el resultado y token de sesiÃ³n.</param>
        public void Login(string email, string password, Action<AccountApiResult<LoginResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP login email={email}");
            StartCoroutine(LoginRoutine(email, password, onDone));
        }

        /// <summary>
        /// Consulta la identidad, ranuras de cÃ¡psula y estadÃ­sticas del usuario mediante GET /me enviando el token de sesiÃ³n.
        /// </summary>
        /// <param name="token">Token opaco de sesiÃ³n (X-Session-Token).</param>
        /// <param name="onDone">Callback con los datos recuperados del perfil.</param>
        public void GetMe(string token, Action<AccountApiResult<MeResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP GET /me token={AuthTrace.MaskToken(token)}");
            StartCoroutine(GetMeRoutine(token, onDone));
        }

        /// <summary>
        /// Cierra la sesiÃ³n en el servidor invalidando el token activo mediante POST /auth/logout.
        /// </summary>
        /// <param name="token">Token de sesiÃ³n a revocar.</param>
        /// <param name="onDone">Callback que confirma el cierre en el servidor.</param>
        public void Logout(string token, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP logout token={AuthTrace.MaskToken(token)}");
            StartCoroutine(LogoutRoutine(token, onDone));
        }

        /// <summary>
        /// Solicita un cÃ³digo de recuperaciÃ³n de contraseÃ±a enviado por el servidor hacia POST /auth/forgot-password.
        /// </summary>
        /// <param name="email">Correo electrÃ³nico asociado a la cuenta a recuperar.</param>
        /// <param name="onDone">Callback con el resultado de la solicitud.</param>
        public void ForgotPassword(string email, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP POST /auth/forgot-password email={email}");
            StartCoroutine(ForgotPasswordRoutine(email, onDone));
        }

        /// <summary>
        /// Restablece la contraseÃ±a de una cuenta utilizando el cÃ³digo de verificaciÃ³n recibido (POST /auth/reset-password).
        /// </summary>
        /// <param name="email">Correo electrÃ³nico de la cuenta.</param>
        /// <param name="code">CÃ³digo de verificaciÃ³n alfanumÃ©rico.</param>
        /// <param name="newPassword">Nueva contraseÃ±a a establecer.</param>
        /// <param name="onDone">Callback con el resultado de la operaciÃ³n.</param>
        public void ResetPassword(string email, string code, string newPassword, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP POST /auth/reset-password email={email}");
            StartCoroutine(ResetPasswordRoutine(email, code, newPassword, onDone));
        }

        /// <summary>
        /// Actualiza los datos de personalizaciÃ³n (nombre pÃºblico y ranuras de cÃ¡psulas) mediante PUT /me/profile.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del usuario.</param>
        /// <param name="body">Nuevos valores de perfil y cÃ¡psulas.</param>
        /// <param name="onDone">Callback con la confirmaciÃ³n de cambios guardados.</param>
        public void UpdateProfile(
            string token,
            UpdateProfileRequestDto body,
            Action<AccountApiResult<UpdateProfileResponseDto>> onDone)
        {
            AuthTrace.Info(
                $"HTTP PUT /me/profile token={AuthTrace.MaskToken(token)} " +
                $"displayName='{(body != null ? body.displayName : "")}'");
            StartCoroutine(UpdateProfileRoutine(token, body, onDone));
        }

        /// <summary>
        /// Recupera el listado de salas multijugador pÃºblicas y disponibles mediante GET /rooms.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del jugador.</param>
        /// <param name="onDone">Callback con el arreglo de salas encontradas.</param>
        public void ListRooms(string token, Action<AccountApiResult<RoomListResponseDto>> onDone)
        {
            AuthTrace.Info("HTTP GET /rooms");
            StartCoroutine(ListRoomsRoutine(token, onDone));
        }

        /// <summary>
        /// Registra una nueva sala en el servidor backend mediante POST /rooms.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del creador/anfitriÃ³n.</param>
        /// <param name="body">ConfiguraciÃ³n de la sala (nombre, maxPlayers, contraseÃ±a opcional, direcciÃ³n/Relay y puerto).</param>
        /// <param name="onDone">Callback con los datos de la sala generada.</param>
        public void CreateRoom(string token, CreateRoomRequestDto body, Action<AccountApiResult<RoomResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP POST /rooms name='{(body != null ? body.name : "")}' port={(body != null ? body.port : 0)}");
            StartCoroutine(CreateRoomRoutine(token, body, onDone));
        }

        /// <summary>
        /// Solicita unirse a una sala especÃ­fica mediante POST /rooms/{roomId}/join.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del jugador que entra.</param>
        /// <param name="roomId">Identificador UUID de la sala de destino.</param>
        /// <param name="password">ContraseÃ±a de acceso si la sala es privada.</param>
        /// <param name="onDone">Callback con los detalles de conexiÃ³n de la sala.</param>
        public void JoinRoom(string token, string roomId, string password, Action<AccountApiResult<RoomResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP POST /rooms/{roomId}/join");
            StartCoroutine(JoinRoomRoutine(token, roomId, password, onDone));
        }

        /// <summary>
        /// Notifica al backend que el jugador abandona una sala mediante POST /rooms/{roomId}/leave.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del jugador.</param>
        /// <param name="roomId">Identificador de la sala a abandonar.</param>
        /// <param name="onDone">Callback con la confirmaciÃ³n de salida.</param>
        public void LeaveRoom(string token, string roomId, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP POST /rooms/{roomId}/leave");
            StartCoroutine(LeaveRoomRoutine(token, roomId, onDone));
        }

        /// <summary>
        /// Elimina permanentemente una sala creada en el backend mediante DELETE /rooms/{roomId}.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del anfitriÃ³n propietario de la sala.</param>
        /// <param name="roomId">Identificador de la sala a eliminar.</param>
        /// <param name="onDone">Callback confirmando la eliminaciÃ³n.</param>
        public void DeleteRoom(string token, string roomId, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            AuthTrace.Info($"HTTP DELETE /rooms/{roomId}");
            StartCoroutine(DeleteRoomRoutine(token, roomId, onDone));
        }

        /// <summary>
        /// EnvÃ­a una seÃ±al de latido para mantener viva la sala y evitar que el backend la elimine por inactividad.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del anfitriÃ³n.</param>
        /// <param name="roomId">Identificador de la sala activa.</param>
        /// <param name="onDone">Callback confirmando el latido.</param>
        public void HeartbeatRoom(string token, string roomId, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            StartCoroutine(HeartbeatRoomRoutine(token, roomId, onDone));
        }

        /// <summary>
        /// EnvÃ­a el resultado final de una partida al backend mediante POST /matches/report para actualizar estadÃ­sticas y ELO.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del jugador.</param>
        /// <param name="body">Detalles del resultado (goles, modo, razÃ³n de fin, ranking).</param>
        /// <param name="onDone">Callback con las estadÃ­sticas actualizadas del usuario.</param>
        public void ReportMatch(string token, ReportMatchRequestDto body, Action<AccountApiResult<ReportMatchResponseDto>> onDone)
        {
            AuthTrace.Info(
                $"HTTP POST /matches/report result={(body != null ? body.result : "")} " +
                $"ranked={(body != null && body.isRanked)} id={(body != null ? body.clientMatchId : "")}");
            StartCoroutine(ReportMatchRoutine(token, body, onDone));
        }

        /// <summary>
        /// Consulta la tabla de clasificaciÃ³n mundial general mediante GET /rankings/international.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del jugador.</param>
        /// <param name="limit">Cantidad mÃ¡xima de jugadores a recuperar en el ranking.</param>
        /// <param name="onDone">Callback con las entradas del ranking internacional.</param>
        public void GetInternationalRanking(string token, int limit, Action<AccountApiResult<RankingResponseDto>> onDone)
        {
            if (!TryGetConfig(out _))
            {
                onDone?.Invoke(AccountApiResult<RankingResponseDto>.Fail(
                    0, AccountApiErrorMessages.Config, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Config)));
                return;
            }

            AuthTrace.Info($"HTTP GET /rankings/international limit={limit}");
            StartCoroutine(GetRankingRoutine(token, _config.RankingsInternationalUrl + "?limit=" + limit, onDone));
        }

        /// <summary>
        /// Consulta la tabla de clasificaciÃ³n filtrada por continente mediante GET /rankings/regional.
        /// </summary>
        /// <param name="token">Token de autenticaciÃ³n del jugador.</param>
        /// <param name="continent">Nombre del continente ("Europe", "America", etc.).</param>
        /// <param name="limit">Cantidad mÃ¡xima de jugadores a retornar.</param>
        /// <param name="onDone">Callback con las entradas del ranking regional.</param>
        public void GetRegionalRanking(string token, string continent, int limit, Action<AccountApiResult<RankingResponseDto>> onDone)
        {
            if (!TryGetConfig(out _))
            {
                onDone?.Invoke(AccountApiResult<RankingResponseDto>.Fail(
                    0, AccountApiErrorMessages.Config, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Config)));
                return;
            }

            string q = "?limit=" + limit;
            if (!string.IsNullOrWhiteSpace(continent))
                q += "&continent=" + UnityWebRequest.EscapeURL(continent.Trim().ToLowerInvariant());

            AuthTrace.Info($"HTTP GET /rankings/regional{q}");
            StartCoroutine(GetRankingRoutine(token, _config.RankingsRegionalUrl + q, onDone));
        }

        /// <summary>
        /// Realiza una comprobaciÃ³n bÃ¡sica de salud y operatividad del backend mediante GET /health.
        /// </summary>
        /// <param name="onDone">Callback con el estado de salud del servidor.</param>
        public void GetHealth(Action<AccountApiResult<HealthResponseDto>> onDone)
        {
            StartCoroutine(GetHealthRoutine(onDone));
        }

        /// <summary>
        /// Corrutina para ejecutar la peticiÃ³n de salud del servidor.
        /// </summary>
        private IEnumerator GetHealthRoutine(Action<AccountApiResult<HealthResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<HealthResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendJson(
                "GET",
                _config.HealthUrl,
                jsonBody: null,
                bearerToken: null,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<HealthResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<HealthResponseDto>(json);
                    onDone?.Invoke(AccountApiResult<HealthResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para serializar y enviar los datos de registro de usuario al backend.
        /// </summary>
        private IEnumerator RegisterRoutine(RegisterRequestDto body, Action<AccountApiResult<RegisterResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<RegisterResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            if (body == null)
                body = new RegisterRequestDto();

            yield return SendJson(
                "POST",
                _config.RegisterUrl,
                JsonUtility.ToJson(body),
                bearerToken: null,
                expectedSuccess: 201,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<RegisterResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<RegisterResponseDto>(json);
                    if (data == null || data.user == null)
                    {
                        onDone?.Invoke(AccountApiResult<RegisterResponseDto>.Fail(status, AccountApiErrorMessages.Parse, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Parse)));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<RegisterResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para autenticar credenciales de login en el backend.
        /// </summary>
        private IEnumerator LoginRoutine(string email, string password, Action<AccountApiResult<LoginResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<LoginResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            var body = new LoginRequestDto
            {
                email = email ?? "",
                password = password ?? ""
            };

            yield return SendJson(
                "POST",
                _config.LoginUrl,
                JsonUtility.ToJson(body),
                bearerToken: null,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<LoginResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<LoginResponseDto>(json);
                    if (data == null || data.user == null || string.IsNullOrEmpty(data.token))
                    {
                        onDone?.Invoke(AccountApiResult<LoginResponseDto>.Fail(status, AccountApiErrorMessages.Parse, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Parse)));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<LoginResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para consultar la identidad y datos del usuario autenticado mediante GET /me.
        /// </summary>
        private IEnumerator GetMeRoutine(string token, Action<AccountApiResult<MeResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<MeResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendJson(
                "GET",
                _config.MeUrl,
                jsonBody: null,
                bearerToken: token,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<MeResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<MeResponseDto>(json);
                    if (data == null || data.user == null)
                    {
                        onDone?.Invoke(AccountApiResult<MeResponseDto>.Fail(status, AccountApiErrorMessages.Parse, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Parse)));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<MeResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para modificar los datos de personalizaciÃ³n del perfil del usuario.
        /// </summary>
        private IEnumerator UpdateProfileRoutine(
            string token,
            UpdateProfileRequestDto body,
            Action<AccountApiResult<UpdateProfileResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<UpdateProfileResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            string jsonBody = body != null ? JsonUtility.ToJson(body) : "{}";

            yield return SendJson(
                "PUT",
                _config.MeProfileUrl,
                jsonBody,
                bearerToken: token,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<UpdateProfileResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<UpdateProfileResponseDto>(json);
                    if (data == null || data.user == null)
                    {
                        onDone?.Invoke(AccountApiResult<UpdateProfileResponseDto>.Fail(
                            status,
                            AccountApiErrorMessages.Parse,
                            AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Parse)));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<UpdateProfileResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para consultar la lista de salas disponibles desde el backend.
        /// </summary>
        private IEnumerator ListRoomsRoutine(string token, Action<AccountApiResult<RoomListResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<RoomListResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendJson(
                "GET",
                _config.RoomsUrl,
                jsonBody: null,
                bearerToken: token,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<RoomListResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<RoomListResponseDto>(json);
                    if (data == null)
                        data = new RoomListResponseDto();
                    if (data.rooms == null)
                        data.rooms = Array.Empty<RoomDto>();

                    onDone?.Invoke(AccountApiResult<RoomListResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para registrar una nueva sala en el backend.
        /// </summary>
        private IEnumerator CreateRoomRoutine(string token, CreateRoomRequestDto body, Action<AccountApiResult<RoomResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<RoomResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendJson(
                "POST",
                _config.RoomsUrl,
                body != null ? JsonUtility.ToJson(body) : "{}",
                bearerToken: token,
                expectedSuccess: 201,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<RoomResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<RoomResponseDto>(json);
                    if (data == null || data.room == null)
                    {
                        onDone?.Invoke(AccountApiResult<RoomResponseDto>.Fail(
                            status, AccountApiErrorMessages.Parse, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Parse)));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<RoomResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para procesar la entrada de un jugador en una sala remota.
        /// </summary>
        private IEnumerator JoinRoomRoutine(string token, string roomId, string password, Action<AccountApiResult<RoomResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<RoomResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            var body = new JoinRoomRequestDto { password = password ?? "" };

            yield return SendJson(
                "POST",
                _config.RoomJoinUrl(roomId),
                JsonUtility.ToJson(body),
                bearerToken: token,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<RoomResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<RoomResponseDto>(json);
                    if (data == null || data.room == null)
                    {
                        onDone?.Invoke(AccountApiResult<RoomResponseDto>.Fail(
                            status, AccountApiErrorMessages.Parse, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Parse)));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<RoomResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para notificar el abandono de una sala.
        /// </summary>
        private IEnumerator LeaveRoomRoutine(string token, string roomId, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendOkRoutine("POST", _config.RoomLeaveUrl(roomId), "{}", token, onDone);
        }

        /// <summary>
        /// Corrutina para borrar una sala del backend.
        /// </summary>
        private IEnumerator DeleteRoomRoutine(string token, string roomId, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendOkRoutine("DELETE", _config.RoomUrl(roomId), null, token, onDone);
        }

        /// <summary>
        /// Corrutina para emitir el latido (keepalive) periÃ³dico de una sala al backend.
        /// </summary>
        private IEnumerator HeartbeatRoomRoutine(string token, string roomId, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendOkRoutine("POST", _config.RoomHeartbeatUrl(roomId), "{}", token, onDone);
        }

        /// <summary>
        /// Corrutina para transmitir el informe de resultado del partido.
        /// </summary>
        private IEnumerator ReportMatchRoutine(string token, ReportMatchRequestDto body, Action<AccountApiResult<ReportMatchResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<ReportMatchResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendJson(
                "POST",
                _config.MatchReportUrl,
                body != null ? JsonUtility.ToJson(body) : "{}",
                bearerToken: token,
                expectedSuccess: 201,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<ReportMatchResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<ReportMatchResponseDto>(json);
                    if (data == null)
                        data = new ReportMatchResponseDto { status = "ok" };

                    onDone?.Invoke(AccountApiResult<ReportMatchResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina genÃ©rica para consultar tablas de clasificaciÃ³n en la URL dada.
        /// </summary>
        private IEnumerator GetRankingRoutine(string token, string url, Action<AccountApiResult<RankingResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<RankingResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                onDone?.Invoke(AccountApiResult<RankingResponseDto>.Fail(
                    0, AccountApiErrorMessages.Config, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Config)));
                yield break;
            }

            yield return SendJson(
                "GET",
                url,
                jsonBody: null,
                bearerToken: token,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<RankingResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = JsonUtility.FromJson<RankingResponseDto>(json);
                    if (data == null)
                        data = new RankingResponseDto();
                    if (data.entries == null)
                        data.entries = Array.Empty<RankingEntryDto>();

                    onDone?.Invoke(AccountApiResult<RankingResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina auxiliar para peticiones HTTP cuyo Ãºnico requisito de Ã©xito es recibir HTTP 200 OK.
        /// </summary>
        private IEnumerator SendOkRoutine(
            string method,
            string url,
            string jsonBody,
            string token,
            Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            yield return SendJson(
                method,
                url,
                jsonBody,
                bearerToken: token,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Success(status, new LogoutResponseDto { status = "ok" }));
                });
        }

        /// <summary>
        /// Corrutina para revocar la sesiÃ³n activa en POST /auth/logout.
        /// </summary>
        private IEnumerator LogoutRoutine(string token, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            yield return SendJson(
                "POST",
                _config.LogoutUrl,
                jsonBody: "{}",
                bearerToken: token,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    var data = string.IsNullOrWhiteSpace(json)
                        ? new LogoutResponseDto { status = "ok" }
                        : JsonUtility.FromJson<LogoutResponseDto>(json);

                    onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Success(status, data));
                });
        }

        /// <summary>
        /// Corrutina para enviar la peticiÃ³n de recuperaciÃ³n de contraseÃ±a.
        /// </summary>
        private IEnumerator ForgotPasswordRoutine(string email, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            var body = new ForgotPasswordRequestDto { email = email ?? "" };
            yield return SendJson(
                "POST",
                _config.ForgotPasswordUrl,
                JsonUtility.ToJson(body),
                bearerToken: null,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Success(status, new LogoutResponseDto { status = "ok" }));
                });
        }

        /// <summary>
        /// Corrutina para enviar la nueva contraseÃ±a junto con el cÃ³digo de confirmaciÃ³n.
        /// </summary>
        private IEnumerator ResetPasswordRoutine(string email, string code, string newPassword, Action<AccountApiResult<LogoutResponseDto>> onDone)
        {
            if (!TryGetConfig(out var fail))
            {
                onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(0, fail.errorCode, fail.userMessage));
                yield break;
            }

            var body = new ResetPasswordRequestDto
            {
                email = email ?? "",
                code = code ?? "",
                newPassword = newPassword ?? ""
            };

            yield return SendJson(
                "POST",
                _config.ResetPasswordUrl,
                JsonUtility.ToJson(body),
                bearerToken: null,
                expectedSuccess: 200,
                onDone: (status, json, result) =>
                {
                    if (!result.ok)
                    {
                        onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Fail(status, result.errorCode, result.userMessage));
                        return;
                    }

                    onDone?.Invoke(AccountApiResult<LogoutResponseDto>.Success(status, new LogoutResponseDto { status = "ok" }));
                });
        }

        /// <summary>
        /// Verifica que la configuraciÃ³n de backend estÃ© cargada y posea una URL base HTTP vÃ¡lida.
        /// </summary>
        private bool TryGetConfig(out AccountApiResult<object> fail)
        {
            if (_config == null)
                _config = BackendConfig.LoadDefault();

            if (_config == null || string.IsNullOrEmpty(_config.HttpBaseUrl))
            {
                fail = AccountApiResult<object>.Fail(0, AccountApiErrorMessages.Config, AccountApiErrorMessages.ForCode(AccountApiErrorMessages.Config));
                return false;
            }

            fail = null;
            return true;
        }

        /// <summary>
        /// Despachador de peticiones HTTP JSON genÃ©rico mediante UnityWebRequest.
        /// Configura los encabezados obligatorios de contenido, credenciales Bearer y X-Session-Token,
        /// asigna manejador de certificados TLS para entornos LAN, ejecuta la peticiÃ³n y gestiona timeouts o fallos de red.
        /// </summary>
        private IEnumerator SendJson(
            string method,
            string url,
            string jsonBody,
            string bearerToken,
            int expectedSuccess,
            Action<int, string, AccountApiResult<object>> onDone)
        {
            using (var req = new UnityWebRequest(url, method))
            {
                if (!string.IsNullOrEmpty(jsonBody))
                {
                    byte[] raw = Encoding.UTF8.GetBytes(jsonBody);
                    req.uploadHandler = new UploadHandlerRaw(raw);
                    req.SetRequestHeader("Content-Type", "application/json");
                }

                req.downloadHandler = new DownloadHandlerBuffer();
                req.timeout = _config.HttpTimeoutSeconds;
                req.method = method;
                if (_config.UseTls)
                {
                    req.certificateHandler = LanSelfSignedTls.CreateHandler();
                    req.disposeCertificateHandlerOnDispose = true;
                }

                if (!string.IsNullOrEmpty(bearerToken))
                {
                    // Relay/UGS puede sustituir Authorization por su JWT.
                    // X-Session-Token lleva siempre el token de CapsuleArena.
                    req.SetRequestHeader("Authorization", "Bearer " + bearerToken);
                    req.SetRequestHeader("X-Session-Token", bearerToken);
                }

                AuthTrace.Info(
                    $"HTTP â†’ {method} {url} timeout={_config.HttpTimeoutSeconds}s " +
                    $"host={_config.Host} port={_config.ActivePort} tls={_config.UseTls} " +
                    $"body={AuthTrace.RedactJson(jsonBody)} " +
                    $"auth={(string.IsNullOrEmpty(bearerToken) ? "no" : "Bearer " + AuthTrace.MaskToken(bearerToken))}");
                yield return req.SendWebRequest();

                int status = (int)req.responseCode;
                string text = req.downloadHandler != null ? req.downloadHandler.text : "";

                bool insecureBlocked = req.error != null &&
                    (req.error.IndexOf("insecure", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                     req.error.IndexOf("non-secure", System.StringComparison.OrdinalIgnoreCase) >= 0);

                bool connectionFailed =
                    req.result == UnityWebRequest.Result.ConnectionError ||
                    req.result == UnityWebRequest.Result.DataProcessingError ||
                    status == 0 ||
                    insecureBlocked;

                if (connectionFailed)
                {
                    bool timeout = req.error != null && req.error.ToLowerInvariant().Contains("timeout");
                    string code = timeout ? AccountApiErrorMessages.Timeout : AccountApiErrorMessages.Network;
                    AuthTrace.Warn($"{method} {url} FALLO red â†’ {code} result={req.result} error={req.error}");
                    onDone?.Invoke(status, text, AccountApiResult<object>.Fail(status, code, AccountApiErrorMessages.ForCode(code)));
                    yield break;
                }

                if (status == expectedSuccess)
                {
                    AuthTrace.Info($"{method} {url} â† HTTP {status} body={AuthTrace.RedactJson(text)}");
                    onDone?.Invoke(status, text, AccountApiResult<object>.Success(status, null));
                    yield break;
                }

                string errorCode = ReadErrorCode(text, status);
                string message = AccountApiErrorMessages.ForCode(errorCode);
                AuthTrace.Warn($"{method} {url} â† HTTP {status} error={errorCode} body={AuthTrace.RedactJson(text)}");
                onDone?.Invoke(status, text, AccountApiResult<object>.Fail(status, errorCode, message));
            }
        }

        /// <summary>
        /// Extrae el cÃ³digo de error devuelto en el cuerpo JSON { "error": "..." } o deduce
        /// un cÃ³digo de contingencia a partir del cÃ³digo de estado HTTP recibido.
        /// </summary>
        private static string ReadErrorCode(string json, int status)
        {
            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    var parsed = JsonUtility.FromJson<ApiErrorDto>(json);
                    if (parsed != null && !string.IsNullOrWhiteSpace(parsed.error))
                        return parsed.error.Trim();
                }
                catch
                {
                    // El cuerpo no era JSON de error; se usa el status HTTP.
                }
            }

            if (status == 401)
                return "UNAUTHORIZED";
            if (status == 400)
                return "VALIDATION_ERROR";
            if (status >= 500)
                return "INTERNAL_SERVER_ERROR";

            return "HTTP_" + status;
        }
    }
}