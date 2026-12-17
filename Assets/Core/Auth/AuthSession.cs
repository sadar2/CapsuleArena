using System;
using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    /// <summary>
    /// Estados posibles del ciclo de vida de la sesión de autenticación del jugador.
    /// </summary>
    public enum AuthState
    {
        /// <summary>
        /// El usuario no ha iniciado sesión o su token ha expirado o sido invalidado.
        /// </summary>
        NotAuthenticated,

        /// <summary>
        /// El usuario ha sido validado exitosamente ante el backend y posee un token activo.
        /// </summary>
        Authenticated
    }

    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Singleton persistente que administra la sesión de cuenta del jugador en memoria (Fase 8.3.3).
    /// Mantiene el token de sesión opaco (X-Session-Token), la fecha de caducidad e identidad pública
    /// tras el inicio de sesión exitoso en el backend (POST /auth/login). Coordina la persistencia en
    /// disco mediante AuthTokenStore, la restauración de sesión al iniciar la aplicación mediante GET /me,
    /// y notifica cambios de estado a la interfaz de usuario y sistemas de emparejamiento.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Se adjunta a un GameObject raíz denominado "[AuthSession]" o "AuthManager" en la primera escena
    /// del juego (típicamente Scene_Login). Gracias a DontDestroyOnLoad, sobrevive a las transiciones
    /// de escena hacia Menú Principal, Salas y Gameplay.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - AuthTokenStore: Para guardar y borrar el token en el almacenamiento local del dispositivo.
    /// - AccountSessionWebSocketClient: Para desconectar el socket de sesión única en caso de logout.
    /// - LoginMenuPresenter / UserDataManager: Consumen el estado y actualizan datos de perfil.
    /// - Inspector: Expone variables de solo lectura en modo ejecución (state, userId, email, displayName, expiresAt).
    /// =================================================================================================
    /// </summary>
    public sealed class AuthSession : MonoBehaviour
    {
        /// <summary>
        /// Instancia única accesible globalmente (patrón Singleton).
        /// </summary>
        public static AuthSession Instance { get; private set; }

        private const string K_AuthFlag = "CA_AUTH_OK";
        private const string K_Email = "CA_AUTH_EMAIL";

        [Header("Runtime")]
        [Tooltip("Estado actual de autenticación del cliente.")]
        [SerializeField] private AuthState state = AuthState.NotAuthenticated;

        [Tooltip("Identificador único del usuario (UUID) asignado por la base de datos PostgreSQL.")]
        [SerializeField] private string userId;

        [Tooltip("Correo electrónico de la cuenta autenticada.")]
        [SerializeField] private string email;

        [Tooltip("Nombre público del jugador mostrado en partidas y clasificaciones.")]
        [SerializeField] private string displayName;

        [Tooltip("Fecha y hora ISO-8601 en la que expirará el token de autenticación.")]
        [SerializeField] private string expiresAt;

        /// <summary>
        /// Token de autenticación de sesión opaco enviado en el header X-Session-Token.
        /// </summary>
        private string _token;

        /// <summary>Estado actual de autenticación del jugador.</summary>
        public AuthState State => state;

        /// <summary>Indica si el jugador está autenticado y posee un token de sesión no nulo.</summary>
        public bool IsAuthenticated => state == AuthState.Authenticated && !string.IsNullOrEmpty(_token);

        /// <summary>Identificador único de usuario (UUID).</summary>
        public string UserId => userId;

        /// <summary>Correo electrónico asociado a la cuenta.</summary>
        public string Email => email;

        /// <summary>Nombre para mostrar del jugador.</summary>
        public string DisplayName => displayName;

        /// <summary>Marca de tiempo ISO-8601 de caducidad del token.</summary>
        public string ExpiresAt => expiresAt;

        /// <summary>Token opaco de sesión activa.</summary>
        public string Token => _token;

        /// <summary>
        /// Evento disparado cuando el estado de autenticación cambia (login o logout).
        /// </summary>
        public event Action<AuthState> OnAuthStateChanged;

        /// <summary>
        /// Actualiza en memoria el nombre público del jugador si se modifica remotamente o en el perfil.
        /// Invocado por UserDataManager cuando el backend confirma una actualización de perfil.
        /// </summary>
        /// <param name="newDisplayName">Nuevo nombre para mostrar del usuario.</param>
        public void SetDisplayName(string newDisplayName)
        {
            displayName = string.IsNullOrWhiteSpace(newDisplayName)
                ? displayName
                : newDisplayName.Trim();
        }

        /// <summary>
        /// Inicializa el singleton, garantiza la persistencia entre cargas de escena y limpia claves obsoletas.
        /// </summary>
        private void Awake()
        {
            if (Instance != null)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            ClearLegacyMockPrefs();
            AuthTrace.Info("AuthSession listo. Restauración de token: LoginMenuPresenter en Start.");
        }

        /// <summary>
        /// Registra la sesión activa a partir de la respuesta devuelta por POST /auth/login.
        /// Guarda el token en disco mediante AuthTokenStore y notifica a los observadores del cambio de estado.
        /// </summary>
        /// <param name="response">Objeto DTO con el usuario, token y fecha de expiración.</param>
        /// <param name="error">Mensaje descriptivo del error en caso de fallo.</param>
        /// <returns>True si los datos recibidos son válidos y la sesión fue establecida; False en caso contrario.</returns>
        public bool ApplyLoginResponse(LoginResponseDto response, out string error)
        {
            error = null;

            if (response == null || response.user == null || string.IsNullOrWhiteSpace(response.token))
            {
                error = "La respuesta de login no es válida.";
                return false;
            }

            _token = response.token.Trim();
            expiresAt = response.expiresAt;
            userId = response.user.id;
            email = response.user.email;
            displayName = response.user.displayName;

            SetState(AuthState.Authenticated);
            AuthTokenStore.Save(_token, expiresAt);
            AuthTrace.Info(
                $"Sesión en memoria â†’ userId={userId} email={email} displayName='{displayName}' " +
                $"expiresAt={expiresAt} token={AuthTrace.MaskToken(_token)}");
            return true;
        }

        /// <summary>
        /// Reconstruye la sesión activa tras una validación exitosa del token preexistente mediante GET /me.
        /// </summary>
        /// <param name="user">Datos del usuario autenticado devueltos por el backend.</param>
        /// <param name="token">Token recuperado del almacenamiento local.</param>
        /// <param name="storedExpiresAt">Caducidad recuperada del almacenamiento local.</param>
        /// <param name="error">Mensaje de error si la validación falla.</param>
        /// <returns>True si la restauración fue exitosa; False de lo contrario.</returns>
        public bool ApplyRestoredUser(AuthUserDto user, string token, string storedExpiresAt, out string error)
        {
            error = null;
            if (user == null || string.IsNullOrWhiteSpace(token))
            {
                error = "No se pudo restaurar la sesión.";
                return false;
            }

            var dto = new LoginResponseDto
            {
                user = user,
                token = token,
                expiresAt = storedExpiresAt
            };
            return ApplyLoginResponse(dto, out error);
        }

        /// <summary>
        /// Cierra la sesión activa del jugador, limpiando las variables en memoria y opcionalmente el token en disco.
        /// Si existe un WebSocket de sesión única conectado, solicita su desconexión inmediata.
        /// </summary>
        /// <param name="clearStoredToken">Indica si se debe eliminar el archivo de token en disco (false si solo hubo reconexión).</param>
        public void SignOut(bool clearStoredToken = true)
        {
            _token = null;
            expiresAt = null;
            userId = null;
            email = null;
            displayName = null;

            SetState(AuthState.NotAuthenticated);
            ClearLegacyMockPrefs();
            if (clearStoredToken)
                AuthTokenStore.Clear();

            AuthTrace.Info("SignOut: se limpia token y se cierra WebSocket.");
            if (AccountSessionWebSocketClient.Instance != null)
                AccountSessionWebSocketClient.Instance.Disconnect();
        }

        /// <summary>
        /// Elimina banderas y registros de fases previas (mock) en PlayerPrefs para asegurar que el flujo
        /// pase obligatoriamente por la pantalla de autenticación real.
        /// </summary>
        private static void ClearLegacyMockPrefs()
        {
            if (PlayerPrefs.HasKey(K_AuthFlag))
                PlayerPrefs.DeleteKey(K_AuthFlag);
            if (PlayerPrefs.HasKey(K_Email))
                PlayerPrefs.DeleteKey(K_Email);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Asigna un nuevo estado de autenticación y notifica a todos los suscriptores si hubo cambio.
        /// </summary>
        /// <param name="newState">Nuevo estado a establecer.</param>
        private void SetState(AuthState newState)
        {
            if (state == newState) return;
            state = newState;
            OnAuthStateChanged?.Invoke(state);
        }
    }
}