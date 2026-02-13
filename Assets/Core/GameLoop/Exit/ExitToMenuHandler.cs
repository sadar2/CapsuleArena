using UnityEngine;
using UnityEngine.SceneManagement;
using System;

using CapsuleArena.Core.GameLoop.Pause;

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
        // Seguridad: restaurar tiempo si estaba pausado
        if (pauseController != null && pauseController.IsPaused)
            pauseController.Resume();
        else
            Time.timeScale = 1f;

        // Limpia configuración actual
        MatchConfigStore.Clear();

        SceneManager.LoadScene(mainMenuSceneName);
    }
}
