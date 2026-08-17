using System;
using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    public enum AuthState
    {
        NotAuthenticated,
        Authenticated
    }

    /// <summary>
    /// Sesión de cuenta en memoria (Fase 8.3.3).
    ///
    /// Guarda token opaco, caducidad e identidad pública tras POST /auth/login.
    /// El token se persiste en disco (AuthTokenStore) y se valida con GET /me al arrancar.
    /// </summary>
    public sealed class AuthSession : MonoBehaviour
    {
        public static AuthSession Instance { get; private set; }

        private const string K_AuthFlag = "CA_AUTH_OK";
        private const string K_Email = "CA_AUTH_EMAIL";

        [Header("Runtime")]
        [SerializeField] private AuthState state = AuthState.NotAuthenticated;
        [SerializeField] private string userId;
        [SerializeField] private string email;
        [SerializeField] private string displayName;
        [SerializeField] private string expiresAt;

        private string _token;

        public AuthState State => state;
        public bool IsAuthenticated => state == AuthState.Authenticated && !string.IsNullOrEmpty(_token);
        public string UserId => userId;
        public string Email => email;
        public string DisplayName => displayName;
        public string ExpiresAt => expiresAt;
        public string Token => _token;

        public event Action<AuthState> OnAuthStateChanged;

        /// <summary>
        /// Lo llama UserDataManager si el perfil del servidor cambia el nombre.
        /// </summary>
        public void SetDisplayName(string newDisplayName)
        {
            displayName = string.IsNullOrWhiteSpace(newDisplayName)
                ? displayName
                : newDisplayName.Trim();
        }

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
        /// Aplica la respuesta de POST /auth/login. No valida credenciales (eso es el API).
        /// </summary>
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
                $"Sesión en memoria → userId={userId} email={email} displayName='{displayName}' " +
                $"expiresAt={expiresAt} token={AuthTrace.MaskToken(_token)}");
            return true;
        }

        /// <summary>
        /// Restaura identidad tras GET /me (el token ya estaba en disco).
        /// </summary>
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

        /// <param name="clearStoredToken">false si solo falló el WebSocket y el token sigue siendo válido.</param>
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

        /// <summary>Limpia el flag mock de fases anteriores para no saltarse Scene_Login.</summary>
        private static void ClearLegacyMockPrefs()
        {
            if (PlayerPrefs.HasKey(K_AuthFlag))
                PlayerPrefs.DeleteKey(K_AuthFlag);
            if (PlayerPrefs.HasKey(K_Email))
                PlayerPrefs.DeleteKey(K_Email);
            PlayerPrefs.Save();
        }

        private void SetState(AuthState newState)
        {
            if (state == newState) return;
            state = newState;
            OnAuthStateChanged?.Invoke(state);
        }
    }
}
