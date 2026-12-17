using UnityEngine;
using UnityEngine.SceneManagement;

namespace CapsuleArena.Core.Auth.Gating
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Componente guardián o centinela de seguridad de escenas (Auth Gating).
    /// Verifica al inicio de la escena si el usuario cuenta con una sesión autenticada válida en AuthSession.
    /// Si no existe sesión o el token es nulo o inválido, intercepta la ejecución y redirige inmediatamente
    /// al jugador a la escena de inicio de sesión (Scene_Login).
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Se adjunta a un GameObject raíz en todas las escenas protegidas que requieren usuario autenticado,
    /// tales como Scene_MainMenu, escenas de armario (Closet), salas multijugador o gameplay directo.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - loginSceneName: Nombre de la escena de login de destino (por defecto "Scene_Login").
    /// - AuthSession.Instance: Singleton de consulta de estado de autenticación.
    /// =================================================================================================
    /// </summary>
    public sealed class AuthGate : MonoBehaviour
    {
        [Tooltip("Nombre de la escena de autenticación a la que se redirigirá al usuario si no tiene sesión activa.")]
        [SerializeField] private string loginSceneName = "Scene_Login";

        /// <summary>
        /// Verifica la autenticación al iniciar la escena. Si el usuario no está autenticado, carga la escena de login.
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