using UnityEngine;
using UnityEngine.InputSystem;
using CapsuleArena.Core.GameLoop.Pause;

namespace CapsuleArena.Core.Input.Session
{
    /// <summary>
    /// Input de pausa a nivel de sesión (Escape / Start).
    /// Local: congela. Online: solo menú (ver LocalPauseController).
    /// </summary>
    public sealed class SessionPauseInputHandler : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private LocalPauseController pauseController;

        [Header("Input")]
        [Tooltip("Opcional. Si falta, usa Escape / Gamepad Start por defecto.")]
        [SerializeField] private InputActionReference pauseAction;

        private void Awake()
        {
            if (pauseController == null)
                pauseController = GetComponent<LocalPauseController>();
            if (pauseController == null)
                pauseController = FindFirstObjectByType<LocalPauseController>();
        }

        private void OnEnable()
        {
            if (pauseAction != null && pauseAction.action != null)
            {
                pauseAction.action.performed += OnPausePerformed;
                pauseAction.action.Enable();
            }
        }

        private void OnDisable()
        {
            if (pauseAction != null && pauseAction.action != null)
            {
                pauseAction.action.performed -= OnPausePerformed;
                pauseAction.action.Disable();
            }
        }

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

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            pauseController?.TogglePause();
        }
    }
}
