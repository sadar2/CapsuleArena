using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using Unity.Netcode;
using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.Core.Networking.Runtime;

/// <summary>
/// PROPÃ“SITO:
/// Gestor responsable de tramitar la salida del partido y el retorno al menÃº principal ("Scene_MainMenu").
/// - En partidas locales: reanuda la escala temporal (<see cref="Time.timeScale"/> = 1f), desbloquea el cursor
///   mediante <see cref="OnlineLobbyService2.RestoreMenuCursor"/>, limpia los datos transitorios de <see cref="MatchConfigStore"/>
///   y carga sÃ­ncronamente la escena de menÃº principal.
/// - En partidas multijugador online: delega en <see cref="OnlineLobbyService2.RequestLeave"/> para cursar
///   el abandono en el servidor backend, expulsar o avisar a los clientes y cerrar la sesiÃ³n Relay de forma limpia.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// En los paneles de UI de pausa o menÃºs de fin de partida (ej. botones "Button_ExitToMenu").
///
/// DEPENDENCIAS:
/// - <see cref="LocalPauseController"/> para descongelar la simulaciÃ³n si estaba pausada.
/// - <see cref="OnlineLobbyService2"/> para gestionar el abandono en red y el estado del cursor.
/// </summary>
public sealed class ExitToMenuHandler : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Controlador de pausa local para despausar el juego antes de la carga de escena.")]
    [SerializeField] private LocalPauseController pauseController;

    [Header("Scene")]
    [Tooltip("Nombre de la escena de menÃº principal a cargar.")]
    [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";

    /// <summary>Evento estÃ¡tico disparado justo antes de iniciar la rutina de salida.</summary>
    public static event Action OnExitRequested;

    /// <summary>
    /// Localiza el controlador de pausa en la escena si no fue asignado en el Inspector.
    /// </summary>
    private void Awake()
    {
        if (pauseController == null)
            pauseController = FindFirstObjectByType<LocalPauseController>();
    }

    /// <summary>
    /// Ejecuta la secuencia de abandono o salida:
    /// Notifica el evento <see cref="OnExitRequested"/>, restaura el tiempo, resetea la configuraciÃ³n y cambia de escena.
    /// </summary>
    public void ExitToMenu()
    {
        OnExitRequested?.Invoke();

        if (pauseController != null && pauseController.IsPaused)
            pauseController.Resume();
        else
            Time.timeScale = 1f;

        // Resume() vuelve a bloquear el cursor de partida; el menÃº lo necesita libre.
        OnlineLobbyService2.RestoreMenuCursor();
        MatchConfigStore.Clear();

        // Fase 7.5: salida online (borra sala / avisa host / mensaje UI)
        var nm = NetworkManager.Singleton;
        bool onlineActive = nm != null && (nm.IsListening || nm.IsConnectedClient || nm.IsServer || nm.IsClient);
        if (onlineActive && OnlineLobbyService2.Instance != null)
        {
            OnlineLobbyService2.Instance.RequestLeave();
            return;
        }

        OnlineLobbyService2.RestoreMenuCursor();
        SceneManager.LoadScene(mainMenuSceneName);
    }
}