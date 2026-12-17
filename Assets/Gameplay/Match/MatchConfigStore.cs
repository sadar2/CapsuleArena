/// <summary>
/// PROPÓSITO:
/// Almacén estático en memoria para la transferencia de <see cref="MatchConfig"/> entre escenas.
/// Permite que las pantallas de configuración de menú establezcan los parámetros de la partida
/// antes de invocar <see cref="UnityEngine.SceneManagement.SceneManager.LoadScene"/>, garantizando
/// que los scripts bootstrap de la escena destino puedan consumirlos de forma limpia.
/// </summary>
public static class MatchConfigStore
{
    /// <summary>Indica si existe actualmente una configuración de partida activa en el almacén.</summary>
    public static bool HasConfig { get; private set; }

    /// <summary>Configuración de partida activa actualmente almacenada.</summary>
    public static MatchConfig Current { get; private set; }

    /// <summary>
    /// Establece la configuración activa para el siguiente partido.
    /// </summary>
    /// <param name="cfg">Instancia de MatchConfig configurada.</param>
    public static void Set(MatchConfig cfg)
    {
        Current = cfg;
        HasConfig = true;
    }

    /// <summary>
    /// Limpia la configuración almacenada.
    /// </summary>
    public static void Clear()
    {
        Current = null;
        HasConfig = false;
    }
}