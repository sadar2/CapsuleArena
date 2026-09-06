using UnityEngine;
using UnityEngine.SceneManagement;

namespace CapsuleArena.Core.Auth.Gating
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Componente guardiÃ¡n o centinela de seguridad de escenas (Auth Gating).
    /// Verifica al inicio de la escena si el usuario cuenta con una sesiÃ³n autenticada vÃ¡lida en AuthSession.
    /// Si no existe sesiÃ³n o el token es nulo o invÃ¡lido, intercepta la ejecuciÃ³n y redirige inmediatamente
    /// al jugador a la escena de inicio de sesiÃ³n (Scene_Login).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta a un GameObject raÃ­z en todas las escenas protegidas que requieren usuario autenticado,
    /// tales como Scene_MainMenu, escenas de armario (Closet), salas multijugador o gameplay directo.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - loginSceneName: Nombre de la escena de login de destino (por defecto "Scene_Login").
    /// - AuthSession.Instance: Singleton de consulta de estado de autenticaciÃ³n.
    /// =================================================================================================
    /// </summary>
    public sealed class AuthGate : MonoBehaviour
    {
        [Tooltip("Nombre de la escena de autenticaciÃ³n a la que se redirigirÃ¡ al usuario si no tiene sesiÃ³n activa.")]
        [SerializeField] private string loginSceneName = "Scene_Login";

        /// <summary>
        /// Verifica la autenticaciÃ³n al iniciar la escena. Si el usuario no estÃ¡ autenticado, carga la escena de login.
        /// </summary>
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