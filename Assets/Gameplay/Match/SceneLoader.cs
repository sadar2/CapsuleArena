using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;

/// <summary>
/// PROPÃ“SITO:
/// Cargador centralizado de escenas para partidas locales y navegaciÃ³n de menÃºs.
/// Incorpora guardas de seguridad contra sesiones de red activas: impide utilizar
/// <see cref="SceneManager.LoadScene(string)"/> tradicional si una sesiÃ³n de Netcode estÃ¡ activa,
/// forzando a que las cargas multijugador se sincronicen autoritativamente vÃ­a NetworkSceneManager.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Singleton persistente (<see cref="Object.DontDestroyOnLoad"/>) adjunto al GameObject gestor de escenas.
/// </summary>
public class SceneLoader : MonoBehaviour
{
    public static SceneLoader Instance { get; private set; }

    [Header("Scene Names")]
    [Tooltip("Nombre de la escena del menÃº principal.")]
    [SerializeField] private string mainMenuScene = "Scene_MainMenu";

    [Tooltip("Nombre de la escena de arena para partidos locales.")]
    [SerializeField] private string arenaScene = "Training2players";

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// Carga la escena del menÃº principal asegurando que no haya sesiones online activas en escucha.
    /// </summary>
    public void LoadMainMenu()
    {
        if (IsOnlineSessionActive())
        {
            Debug.LogWarning("[SceneLoader] LoadMainMenu called during ONLINE session. Ignored (use Netcode SceneManager or Shutdown first).");
            return;
        }

        SceneManager.LoadScene(mainMenuScene);
    }

    /// <summary>
    /// Carga la escena de la arena para juego local.
    /// </summary>
    public void LoadArena()
    {
        if (IsOnlineSessionActive())
        {
            Debug.LogWarning("[SceneLoader] LoadArena called during ONLINE session. Ignored (online scenes must be loaded via NetworkManager.SceneManager).");
            return;
        }

        SceneManager.LoadScene(arenaScene);
    }

    /// <summary>
    /// Comprueba si existe una sesiÃ³n de Netcode activa en modo escucha (Host, Server o Cliente).
    /// </summary>
    private bool IsOnlineSessionActive()
    {
        var nm = NetworkManager.Singleton;
        return nm != null && nm.IsListening;
    }
}