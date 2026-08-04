using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using Unity.Netcode;
using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.Core.Networking.Runtime;

public sealed class ExitToMenuHandler : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private LocalPauseController pauseController;

    [Header("Scene")]
    [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";
    public static event Action OnExitRequested;

    private void Awake()
    {
        if (pauseController == null)
            pauseController = FindFirstObjectByType<LocalPauseController>();
    }

    public void ExitToMenu()
    {
        OnExitRequested?.Invoke();

        if (pauseController != null && pauseController.IsPaused)
            pauseController.Resume();
        else
            Time.timeScale = 1f;

        // Resume() vuelve a bloquear el cursor de partida; el menú lo necesita libre.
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
