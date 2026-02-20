using UnityEngine;
using UnityEngine.UI;
using TMPro;
using CapsuleArena.Core.Networking.Session;

namespace CapsuleArena.Core.Networking.UI
{
    public class OnlineSessionController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TMP_InputField passwordInput;
        [SerializeField] private Button hostButton;
        [SerializeField] private Button joinButton;
        [SerializeField] private Button shutdownButton;

        [Header("Feedback")]
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text errorText;

        private void Awake()
        {
            if (hostButton != null) hostButton.onClick.AddListener(OnHostClicked);
            if (joinButton != null) joinButton.onClick.AddListener(OnJoinClicked);
            if (shutdownButton != null) shutdownButton.onClick.AddListener(OnShutdownClicked);

            SetError("");
            SetStatus("Offline");
        }

        private void OnDestroy()
        {
            if (hostButton != null) hostButton.onClick.RemoveListener(OnHostClicked);
            if (joinButton != null) joinButton.onClick.RemoveListener(OnJoinClicked);
            if (shutdownButton != null) shutdownButton.onClick.RemoveListener(OnShutdownClicked);
        }

        private void OnHostClicked()
        {
            if (NetworkSessionManager.Instance == null)
            {
                SetError("NetworkSessionManager not available.");
                return;
            }

            var pw = passwordInput != null ? passwordInput.text : "";
            if (string.IsNullOrWhiteSpace(pw))
            {
                SetError("Password required.");
                return;
            }

            SetError("");
            bool ok = NetworkSessionManager.Instance.StartHostWithPassword(pw);
            SetStatus(ok ? "Hosting..." : "Host start failed.");
        }

        private void OnJoinClicked()
        {
            if (NetworkSessionManager.Instance == null)
            {
                SetError("NetworkSessionManager not available.");
                return;
            }

            var pw = passwordInput != null ? passwordInput.text : "";
            if (string.IsNullOrWhiteSpace(pw))
            {
                SetError("Password required.");
                return;
            }

            SetError("");
            bool ok = NetworkSessionManager.Instance.StartClientWithPassword(pw);
            SetStatus(ok ? "Joining..." : "Client start failed.");
        }

        private void OnShutdownClicked()
        {
            if (NetworkSessionManager.Instance == null)
            {
                SetError("NetworkSessionManager not available.");
                return;
            }

            SetError("");
            NetworkSessionManager.Instance.Shutdown();
            SetStatus("Offline");
        }

        private void SetStatus(string msg)
        {
            if (statusText != null) statusText.text = msg;
        }

        private void SetError(string msg)
        {
            if (errorText != null) errorText.text = msg;
        }
    }
}
