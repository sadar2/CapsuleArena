using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Netcode;

public class SceneLoader : MonoBehaviour
{
    public static SceneLoader Instance { get; private set; }

    [Header("Scene Names")]
    [SerializeField] private string mainMenuScene = "Scene_MainMenu";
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
    /// Carga el menú principal. Para ONLINE, esto debería hacerse SOLO cuando
    /// hayas cerrado la sesión (Shutdown). Si hay sesión activa, bloqueamos.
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
    /// Carga la arena LOCAL (no online). Si hay sesión de Netcode activa,
    /// NO usamos SceneManager.LoadScene porque rompe el flujo online.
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
    /// True si hay un NetworkManager y está escuchando (host/server/client).
    /// </summary>
    private bool IsOnlineSessionActive()
    {
        var nm = NetworkManager.Singleton;
        return nm != null && nm.IsListening;
    }
}