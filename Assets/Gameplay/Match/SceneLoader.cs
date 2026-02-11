using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    public static SceneLoader Instance { get; private set; }

    [Header("Scene Names")]
    [SerializeField] private string mainMenuScene = "Scene_MainMenu";   // Asegúrate de que estos nombres coincidan con los nombres de tus escenas en el Build Settings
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

    public void LoadMainMenu()
    {
        SceneManager.LoadScene(mainMenuScene);
    }

    public void LoadArena()
    {
        SceneManager.LoadScene(arenaScene);
    }
}
