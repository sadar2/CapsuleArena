using UnityEngine;
using UnityEngine.UI;
using CapsuleArena.Core.GameLoop.Pause;

namespace CapsuleArena.UI.Menus.Pause
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Presentador de interfaz de usuario del menÃº de pausa durante las partidas (locales y online).
    /// Se suscribe a los eventos OnPaused y OnResumed emitidos por LocalPauseController para mostrar u
    /// ocultar el Canvas del menÃº de pausa:
    /// - BotÃ³n Continuar (btnContinue): Invoca LocalPauseController.Resume().
    /// - BotÃ³n Abandonar / Salir (btnExit): Notifica la salida y delega la ejecuciÃ³n en ExitToMenuHandler.ExitToMenu().
    ///   En partidas locales restaura el timeScale, mientras que en online invoca la salida ordenada del Relay/Lobby.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject de interfaz de pausa en las escenas de juego (LocalMatch, OnlineMatch).
    /// Admite configuraciÃ³n en tiempo de diseÃ±o o inyecciÃ³n en runtime mediante WireRuntime() desde
    /// OnlineMatchPauseBootstrap.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - pauseController: Instancia de LocalPauseController que gobierna la lÃ³gica de pausa.
    /// - rootCanvas: GameObject raÃ­z del panel de pausa que se activa/desactiva.
    /// - btnContinue, btnExit, btnSettings: Botones interactivos de la interfaz.
    /// - exitHandler: Instancia de ExitToMenuHandler para retornar al menÃº principal.
    /// =================================================================================================
    /// </summary>
    public sealed class PauseMenuPresenter : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Controlador de pausa local.")]
        [SerializeField] private LocalPauseController pauseController;

        [Tooltip("Canvas o GameObject raÃ­z del panel de pausa.")]
        [SerializeField] private GameObject rootCanvas;

        [Tooltip("BotÃ³n para reanudar el partido.")]
        [SerializeField] private Button btnContinue;

        [Tooltip("BotÃ³n para abandonar el partido.")]
        [SerializeField] private Button btnExit;

        [Tooltip("BotÃ³n de ajustes (deshabilitado actualmente).")]
        [SerializeField] private Button btnSettings;

        [Tooltip("Manejador de salida al menÃº principal.")]
        [SerializeField] private ExitToMenuHandler exitHandler;

        private void Awake()
        {
            if (pauseController == null || !pauseController.gameObject.activeInHierarchy)
                pauseController = FindFirstObjectByType<LocalPauseController>();

            if (rootCanvas != null)
                rootCanvas.SetActive(false);

            if (exitHandler == null || !exitHandler.gameObject.activeInHierarchy)
                exitHandler = FindFirstObjectByType<ExitToMenuHandler>();
        }

        /// <summary>
        /// Reasigna en tiempo de ejecución el controlador de pausa y el manejador de salida activos
        /// (utilizado por LocalArenaBootstrap tras desactivar los MatchSystems embebidos en los prefabs de arena).
        /// </summary>
        public void BindControllers(LocalPauseController pause, ExitToMenuHandler exit)
        {
            Unsubscribe();
            pauseController = pause;
            exitHandler = exit;
            Subscribe();
        }

        /// <summary>
        /// InyecciÃ³n y cableado de dependencias en tiempo de ejecuciÃ³n utilizado por OnlineMatchPauseBootstrap.
        /// </summary>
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

        /// <summary>Suscribe los eventos de pausa y botones interactivos.</summary>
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

        /// <summary>Desvincula los eventos para evitar fugas de memoria.</summary>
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