/// <summary>
/// PROPÃ“SITO:
/// AlmacÃ©n estÃ¡tico en memoria para la transferencia de <see cref="MatchConfig"/> entre escenas.
/// Permite que las pantallas de configuraciÃ³n de menÃº establezcan los parÃ¡metros de la partida
/// antes de invocar <see cref="UnityEngine.SceneManagement.SceneManager.LoadScene"/>, garantizando
/// que los scripts bootstrap de la escena destino puedan consumirlos de forma limpia.
/// </summary>
public static class MatchConfigStore
{
    /// <summary>Indica si existe actualmente una configuraciÃ³n de partida activa en el almacÃ©n.</summary>
    public static bool HasConfig { get; private set; }

    /// <summary>ConfiguraciÃ³n de partida activa actualmente almacenada.</summary>
    public static MatchConfig Current { get; private set; }

    /// <summary>
    /// Establece la configuraciÃ³n activa para el siguiente partido.
    /// </summary>
    /// <param name="cfg">Instancia de MatchConfig configurada.</param>
    public static void Set(MatchConfig cfg)
    {
        Current = cfg;
        HasConfig = true;
    }

    /// <summary>
    /// Limpia la configuraciÃ³n almacenada.
    /// </summary>
    public static void Clear()
    {
        Current = null;
        HasConfig = false;
    }
}