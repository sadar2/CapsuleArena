using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using CapsuleArena.Core.Auth;
using CapsuleArena.Core.Profile;

namespace CapsuleArena.UI.Menus.Login
{
    public sealed class LoginMenuPresenter : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private TMP_InputField emailInput;
        [SerializeField] private TMP_InputField passwordInput;
        [SerializeField] private Button acceptButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Button registerButton;
        [SerializeField] private Button forgotPasswordButton;
        [SerializeField] private TMP_Text errorText;

        [Header("Scenes")]
        [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";

        private void Awake()
        {
            errorText.text = "";

            acceptButton.onClick.AddListener(OnAccept);
            quitButton.onClick.AddListener(OnQuit);

            registerButton.onClick.AddListener(() =>
            {
                Debug.Log("[Login] Register clicked (placeholder).");
                errorText.text = "Registro no implementado aun.";
            });

            forgotPasswordButton.onClick.AddListener(() =>
            {
                Debug.Log("[Login] Forgot password clicked (placeholder).");
                errorText.text = "Recuperacion no implementada aun.";
            });
        }

        private void OnAccept()
        {
            if (AuthSession.Instance == null)
            {
                errorText.text = "AuthSession no inicializada.";
                return;
            }

            bool ok = AuthSession.Instance.SignIn(
                emailInput.text,
                passwordInput.text,
                out string error
            );

            if (!ok)
            {
                errorText.text = error;
                return;
            }

            // Tras el login: asegura UserDataManager y carga (o crea) el perfil JSON del armario.
            var data = UserDataManager.EnsureInstance();
            data.LoadOrCreateForCurrentUser();

            Debug.Log($"[Login] Authenticated as {AuthSession.Instance.DisplayName}");

            SceneManager.LoadScene(mainMenuSceneName);
        }

        private void OnQuit()
        {
            Debug.Log("[Login] Quit game requested.");
            Application.Quit();
        }
    }
}
