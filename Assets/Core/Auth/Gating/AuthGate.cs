using UnityEngine;
using UnityEngine.SceneManagement;

namespace CapsuleArena.Core.Auth.Gating
{
    /// <summary>
    /// Scene gate: if not authenticated, redirects to login.
    /// Keep this in scenes that require authentication (e.g., Scene_MainMenu).
    /// </summary>
    public sealed class AuthGate : MonoBehaviour
    {
        [SerializeField] private string loginSceneName = "Scene_Login";

        private void Start()
        {
            // If AuthSession isn't present, treat as not authenticated.
            if (CapsuleArena.Core.Auth.AuthSession.Instance == null ||
                !CapsuleArena.Core.Auth.AuthSession.Instance.IsAuthenticated)
            {
                SceneManager.LoadScene(loginSceneName);
            }
        }
    }
}
