using UnityEngine;

/// <summary>
/// PROPÓSITO:
/// Componente receptor y guardián persistente (<see cref="Object.DontDestroyOnLoad"/>) de la configuración de partida.
/// En su inicialización temprana (<c>Awake</c>), lee la configuración depositada en <see cref="MatchConfigStore"/>
/// o instaura valores predeterminados seguros de respaldo (1v1 Local, 2 minutos, Teclado vs Gamepad)
/// si la escena de partido se ejecutó directamente desde el Editor sin pasar por el menú.
///
/// DÓNDE SE COLOCA (UNITY):
/// Adjunto al GameObject gestor de configuración en la escena o instanciado dinámicamente como Singleton persistente.
/// </summary>
public class MatchConfigReceiver : MonoBehaviour
{
    public static MatchConfigReceiver Instance { get; private set; }

    /// <summary>Configuración activa de la partida en curso.</summary>
    public MatchConfig Config { get; private set; }

    /// <summary>
    /// Inicializa el singleton persistente y carga la configuración de partida.
    /// </summary>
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
    /// Re-lee la configuración desde <see cref="MatchConfigStore"/> para actualizar parámetros sin destruir el singleton.
    /// </summary>
    public void RefreshFromStore()
    {
        if (!MatchConfigStore.HasConfig || MatchConfigStore.Current == null)
            return;

        Config = MatchConfigStore.Current;
        Debug.Log($"[MatchConfigReceiver] Refreshed from store: Duration={Config.matchDurationMinutes}");
    }
}