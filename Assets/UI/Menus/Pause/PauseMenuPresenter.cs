using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.GameLoop.Pause;

namespace CapsuleArena.UI.Menus.Pause
{
    /// <summary>
    /// UI del menú de pausa. No decide si se congela el mundo
    /// (eso lo hace LocalPauseController: local sí / online no).
    /// </summary>
    public sealed class PauseMenuPresenter : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private LocalPauseController pauseController;

        [SerializeField] private GameObject rootCanvas;
        [SerializeField] private Button btnContinue;
        [SerializeField] private Button btnExit;
        [SerializeField] private Button btnSettings;

        [SerializeField] private ExitToMenuHandler exitHandler;

        private void Awake()
        {
            if (pauseController == null)
                pauseController = FindFirstObjectByType<LocalPauseController>();

            if (rootCanvas != null)
                rootCanvas.SetActive(false);

            if (exitHandler == null)
                exitHandler = FindFirstObjectByType<ExitToMenuHandler>();
        }

        /// <summary>Usado por OnlineMatchPauseBootstrap (UI creada en runtime).</summary>
        public void WireRuntime(
            LocalPauseController pause,
            GameObject canvas,
            Button continueBtn,
            Button exitBtn,
            ExitToMenuHandler exit)
        {
            pauseController = pause;
            rootCanvas = canvas;
            btnContinue = continueBtn;
            btnExit = exitBtn;
            exitHandler = exit;

            if (rootCanvas != null)
                rootCanvas.SetActive(false);

            Subscribe();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            Unsubscribe();

            if (pauseController != null)
            {
                pauseController.OnPaused += HandlePaused;
                pauseController.OnResumed += HandleResumed;
            }

            if (btnContinue != null)
                btnContinue.onClick.AddListener(OnContinueClicked);
            if (btnExit != null)
                btnExit.onClick.AddListener(OnExitClicked);
            if (btnSettings != null)
            {
                btnSettings.interactable = false;
                btnSettings.onClick.AddListener(OnSettingsClicked);
            }
        }

        private void Unsubscribe()
        {
            if (pauseController != null)
            {
                pauseController.OnPaused -= HandlePaused;
                pauseController.OnResumed -= HandleResumed;
            }

            if (btnContinue != null) btnContinue.onClick.RemoveListener(OnContinueClicked);
            if (btnExit != null) btnExit.onClick.RemoveListener(OnExitClicked);
            if (btnSettings != null) btnSettings.onClick.RemoveListener(OnSettingsClicked);
        }

        private void HandlePaused()
        {
            if (rootCanvas != null)
                rootCanvas.SetActive(true);
        }

        private void HandleResumed()
        {
            if (rootCanvas != null)
                rootCanvas.SetActive(false);
        }

        private void OnContinueClicked()
        {
            pauseController?.Resume();
        }

        private void OnExitClicked()
        {
            Debug.Log("[PauseMenuPresenter] Exit / Abandonar");
            // En online RequestLeave vía ExitToMenuHandler; no hace falta Resume previo
            // (el teardown restaura timeScale). En local sí conviene reanudar.
            if (pauseController != null && pauseController.IsWorldFrozen)
                pauseController.Resume();

            exitHandler?.ExitToMenu();
        }

        private void OnSettingsClicked()
        {
            Debug.Log("[PauseMenuPresenter] Settings (not implemented yet)");
        }
    }
}
