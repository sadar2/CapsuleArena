using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using CapsuleArena.Core.Auth;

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
                errorText.text = "Registro no implementado aún.";
            });

            forgotPasswordButton.onClick.AddListener(() =>
            {
                Debug.Log("[Login] Forgot password clicked (placeholder).");
                errorText.text = "Recuperación no implementada aún.";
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
