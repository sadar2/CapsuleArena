using UnityEngine;

public class AppContext : MonoBehaviour
{
    public static AppContext Instance { get; private set; }

    public MatchConfig CurrentMatchConfig { get; private set; } = new MatchConfig();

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

    public void SetMatchConfig(MatchConfig config)
    {
        CurrentMatchConfig = config;
    }
}
