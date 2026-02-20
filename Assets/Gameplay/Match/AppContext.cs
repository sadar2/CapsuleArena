using UnityEngine;

/// <summary>
/// Global lightweight application context.
/// Holds runtime session data that must persist between scenes.
/// Does NOT contain gameplay logic.
/// </summary>
public sealed class AppContext : MonoBehaviour
{
    public static AppContext Instance { get; private set; }

    /// <summary>
    /// Current match configuration selected from UI.
    /// This is separate from MatchConfigStore (which is scene-transition oriented).
    /// </summary>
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

    /// <summary>
    /// Sets the active match configuration for the next match.
    /// </summary>
    public void SetMatchConfig(MatchConfig config)
    {
        if (config == null)
        {
            Debug.LogWarning("[AppContext] Attempted to set null MatchConfig.");
            return;
        }

        CurrentMatchConfig = config;
    }

    /// <summary>
    /// Clears runtime match configuration (does not affect persisted records).
    /// </summary>
    public void ClearMatchConfig()
    {
        CurrentMatchConfig = new MatchConfig();
    }
}
