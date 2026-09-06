using UnityEngine;

/// <summary>
/// PROPÃ“SITO:
/// Garantiza la persistencia inter-escenas del GameObject que alberga la infraestructura de red
/// central (<see cref="Unity.Netcode.NetworkManager"/> y transportes asociados).
/// Ejecuta <see cref="Object.DontDestroyOnLoad"/> en su fase de inicializaciÃ³n temprana (<c>Awake</c>)
/// impidiendo que el gestor de red sea destruido al transicionar entre el menÃº principal,
/// la sala previa (staging) y las escenas de partida.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto al GameObject raÃ­z del subsistema de red (e.g. <c>NetworkBootstrap</c> o <c>NetworkManager</c>)
/// ubicado en la escena inicial de arranque del juego (<c>Scene_Startup</c> o <c>Scene_MainMenu</c>).
/// </summary>
public class NetworkBootstrap : MonoBehaviour
{
    /// <summary>
    /// Marca el GameObject portador como inmune a la descarga de escenas de Unity.
    /// </summary>
    private void Awake()
    {
        DontDestroyOnLoad(gameObject);
    }
}