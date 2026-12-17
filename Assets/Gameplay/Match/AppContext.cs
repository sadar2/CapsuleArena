using UnityEngine;

/// <summary>
/// PROPÓSITO:
/// Contexto global ligero de la aplicación CapsuleArena.
/// Mantiene estados de sesión de alto nivel que deben persistir entre transiciones de escena.
/// No contiene lógica de simulación física ni reglas de gameplay.
///
/// DÓNDE SE COLOCA (UNITY):
/// Singleton persistente (<see cref="Object.DontDestroyOnLoad"/>) adjunto al GameObject raíz <c>AppContext</c>
/// en la escena inicial de arranque.
/// </summary>
public sealed class AppContext : MonoBehaviour
{
    public static AppContext Instance { get; private set; }

    /// <summary>
    /// Configuración de partida actualmente elegida desde los menús de usuario.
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
    /// Establece la configuración activa para el siguiente partido.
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
    /// Restablece la configuración de partida a los valores por defecto.
    /// </summary>
    public void ClearMatchConfig()
    {
        CurrentMatchConfig = new MatchConfig();
    }
}