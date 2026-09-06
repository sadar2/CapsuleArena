using UnityEngine;

/// <summary>
/// PROPÃ“SITO:
/// Contexto global ligero de la aplicaciÃ³n CapsuleArena.
/// Mantiene estados de sesiÃ³n de alto nivel que deben persistir entre transiciones de escena.
/// No contiene lÃ³gica de simulaciÃ³n fÃ­sica ni reglas de gameplay.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Singleton persistente (<see cref="Object.DontDestroyOnLoad"/>) adjunto al GameObject raÃ­z <c>AppContext</c>
/// en la escena inicial de arranque.
/// </summary>
public sealed class AppContext : MonoBehaviour
{
    public static AppContext Instance { get; private set; }

    /// <summary>
    /// ConfiguraciÃ³n de partida actualmente elegida desde los menÃºs de usuario.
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
    /// Establece la configuraciÃ³n activa para el siguiente partido.
    /// </summary>
    /// <param name="config">Objeto MatchConfig validado.</param>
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
    /// Restablece la configuraciÃ³n de partida a los valores por defecto.
    /// </summary>
    public void ClearMatchConfig()
    {
        CurrentMatchConfig = new MatchConfig();
    }
}