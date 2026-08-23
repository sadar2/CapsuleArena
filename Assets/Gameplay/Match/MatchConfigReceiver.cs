using UnityEngine;

public class MatchConfigReceiver : MonoBehaviour
{
    public static MatchConfigReceiver Instance { get; private set; }
    public MatchConfig Config { get; private set; }

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
        {
            Config = MatchConfigStore.Current;
        }
        else
        {
            Debug.LogWarning("[MatchConfigReceiver] No MatchConfig found. Using defaults.");
            Config = new MatchConfig
            {
                sessionType = SessionType.Local,
                localMode = LocalMode.OneVsOne,
                arenaScene = "Training2Players",
                matchDurationMinutes = 2,
                player1Input = PlayerInputType.KeyboardMouse,
                player2Input = PlayerInputType.Gamepad
            };
        }

        Debug.Log($"[MatchConfigReceiver] Loaded config: P1={Config.player1Input}, P2={Config.player2Input}, Duration={Config.matchDurationMinutes}");
    }

    /// <summary>
    /// Relee MatchConfigStore (el Instance DDOL puede quedarse con una config antigua).
    /// </summary>
    public void RefreshFromStore()
    {
        if (!MatchConfigStore.HasConfig || MatchConfigStore.Current == null)
            return;

        Config = MatchConfigStore.Current;
        Debug.Log($"[MatchConfigReceiver] Refreshed from store: Duration={Config.matchDurationMinutes}");
    }
}
