using UnityEngine;
using UnityEngine.InputSystem;
using CapsuleArena.Core.GameLoop.Pause;

namespace CapsuleArena.Core.Input.Session
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Gestor de captura de entrada a nivel de sesiÃ³n para alternar la pausa del juego.
    /// Soporta tanto acciones configuradas del nuevo Input System (<see cref="InputActionReference"/>)
    /// como sondeo directo por teclado (tecla Escape) y gamepad (botÃ³n Start) para garantizar operatividad
    /// en escenas donde no se hayan cableado las referencias de acciones en el Inspector.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el mismo GameObject que <see cref="LocalPauseController"/> o en el gestor de input de sesiÃ³n.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="pauseController"/>: Referencia al controlador de pausa de la escena.
    /// - <see cref="pauseAction"/>: AcciÃ³n opcional del Input Action Asset.
    /// </summary>
    public sealed class SessionPauseInputHandler : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Controlador de pausa al que se notificarÃ¡ la orden de alternar menÃº.")]
        [SerializeField] private LocalPauseController pauseController;

        [Header("Input")]
        [Tooltip("AcciÃ³n de entrada del nuevo Input System (opcional; si falta, usa sondeo de Escape/Start).")]
        [SerializeField] private InputActionReference pauseAction;

        /// <summary>
        /// Localiza automÃ¡ticamente el LocalPauseController en el GameObject o en la escena.
        /// </summary>
        private void Awake()
        {
            if (pauseController == null)
                pauseController = GetComponent<LocalPauseController>();
            if (pauseController == null)
                pauseController = FindFirstObjectByType<LocalPauseController>();
        }

        /// <summary>
        /// Suscribe y habilita la acciÃ³n del Input System si fue asignada en el Inspector.
        /// </summary>
        private void OnEnable()
        {
            if (pauseAction != null && pauseAction.action != null)
            {
                pauseAction.action.performed += OnPausePerformed;
                pauseAction.action.Enable();
            }
        }

        /// <summary>
        /// Desvincula y deshabilita la acciÃ³n al desactivar el componente.
        /// </summary>
        private void OnDisable()
        {
            if (pauseAction != null && pauseAction.action != null)
            {
                pauseAction.action.performed -= OnPausePerformed;
                pauseAction.action.Disable();
            }
        }

        /// <summary>
        /// Sondeo manual de teclado (Escape) y mando (Start) si no se configurÃ³ una acciÃ³n enlazada.
        /// </summary>
        private void Update()
        {
            // Fallback si no hay InputActionReference cableada (p.ej. SceneOnlineMatch)
            if (pauseAction != null && pauseAction.action != null)
                return;

            bool pressed = false;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                pressed = true;
            if (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame)
                pressed = true;

            if (pressed)
                pauseController?.TogglePause();
        }

        /// <summary>
        /// Callback ejecutado cuando la acciÃ³n del Input System es activada.
        /// </summary>
        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            pauseController?.TogglePause();
        }
    }
}