using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.GameLoop.Pause;

namespace CapsuleArena.UI.Menus.Pause
{
    /// <summary>
    /// Pure UI presenter for pause menu.
    /// Listens to LocalPauseController and shows/hides canvas.
    /// Does NOT control game state directly.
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

        private void OnEnable()
        {
            Debug.Log("[PauseMenuPresenter] OnEnable() - wiring buttons");
            Debug.Log($"[PauseMenuPresenter] Listeners wired. Continue={(btnContinue != null)} Exit={(btnExit != null)} Settings={(btnSettings != null)}");

            if (btnSettings != null)
                btnSettings.interactable = false;

            pauseController.OnPaused += HandlePaused;
            pauseController.OnResumed += HandleResumed;

            btnContinue.onClick.AddListener(OnContinueClicked);
            btnExit.onClick.AddListener(OnExitClicked);
            btnSettings.onClick.AddListener(OnSettingsClicked);
        }

        private void OnDisable()
        {
            pauseController.OnPaused -= HandlePaused;
            pauseController.OnResumed -= HandleResumed;

            btnContinue.onClick.RemoveAllListeners();
            btnExit.onClick.RemoveAllListeners();
            btnSettings.onClick.RemoveAllListeners();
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

            Debug.Log("[PauseMenuPresenter] Continue clicked");
            pauseController.Resume();
        }

        private void OnExitClicked()
        {
            // Solo UI por ahora.
            Debug.Log("[PauseMenuPresenter] Exit clicked");
            Debug.Log("[PauseMenu] Exit requested (logic in next step)");
            exitHandler?.ExitToMenu();
        }

        private void OnSettingsClicked()
        {
            Debug.Log("[PauseMenuPresenter] Settings clicked");
            Debug.Log("[PauseMenu] Settings (not implemented yet)");
        }
    }
}
