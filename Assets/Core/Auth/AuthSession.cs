using System;
using UnityEngine;

namespace CapsuleArena.Core.Auth
{
    public enum AuthState
    {
        NotAuthenticated,
        Authenticated
    }

    public sealed class AuthSession : MonoBehaviour
    {
        public static AuthSession Instance { get; private set; }

        private const string K_AuthFlag = "CA_AUTH_OK";
        private const string K_Email = "CA_AUTH_EMAIL";

        [Header("Runtime")]
        [SerializeField] private AuthState state = AuthState.NotAuthenticated;
        [SerializeField] private string userId;
        [SerializeField] private string displayName;

        public AuthState State => state;
        public bool IsAuthenticated => state == AuthState.Authenticated;
        public string UserId => userId;
        public string DisplayName => displayName;

        public event Action<AuthState> OnAuthStateChanged;

        /// <summary>
        /// Actualiza el displayName en sesi�n (lo llama UserDataManager tras cargar/guardar perfil).
        /// No persiste aqu�: la fuente de verdad del nombre es el JSON de perfil.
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

            // Restore mock session (robust against reloads)
            TryRestoreFromPrefs();
        }

        public bool SignIn(string email, string password, out string error)
        {
            email = (email ?? "").Trim();
            password = password ?? "";

            if (email.Length < 4 || !email.Contains("@"))
            {
                error = "Email inv�lido.";
                return false;
            }

            if (password.Length < 4)
            {
                error = "Contrase�a demasiado corta.";
                return false;
            }

            userId = $"mock_{Math.Abs(email.GetHashCode())}";
            displayName = email.Split('@')[0];

            SetState(AuthState.Authenticated);

            // Persist mock auth
            PlayerPrefs.SetInt(K_AuthFlag, 1);
            PlayerPrefs.SetString(K_Email, email);
            PlayerPrefs.Save();

            error = null;
            return true;
        }

        public void SignOut()
        {
            userId = null;
            displayName = null;

            SetState(AuthState.NotAuthenticated);

            PlayerPrefs.DeleteKey(K_AuthFlag);
            PlayerPrefs.DeleteKey(K_Email);
            PlayerPrefs.Save();
        }

        private void TryRestoreFromPrefs()
        {
            if (PlayerPrefs.GetInt(K_AuthFlag, 0) != 1)
                return;

            var email = PlayerPrefs.GetString(K_Email, "");
            if (string.IsNullOrWhiteSpace(email) || !email.Contains("@"))
                return;

            userId = $"mock_{Math.Abs(email.GetHashCode())}";
            displayName = email.Split('@')[0];

            SetState(AuthState.Authenticated);
        }

        private void SetState(AuthState newState)
        {
            if (state == newState) return;
            state = newState;
            OnAuthStateChanged?.Invoke(state);
        }
    }
}
