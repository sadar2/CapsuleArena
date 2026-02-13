using UnityEngine;
using UnityEngine.InputSystem;
using CapsuleArena.Core.GameLoop.Pause;

namespace CapsuleArena.Core.Input.Session
{
    /// <summary>
    /// Session-level pause input (not player-level). Local only.
    /// Uses New Input System via an InputActionReference.
    /// </summary>
    public sealed class SessionPauseInputHandler : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private LocalPauseController pauseController;

        [Header("Input")]
        [Tooltip("InputActionReference that triggers pause (e.g., ESC / Gamepad Start).")]
        [SerializeField] private InputActionReference pauseAction;

        private void Awake()
        {
            if (pauseController == null)
                pauseController = GetComponent<LocalPauseController>();
        }

        private void OnEnable()
        {
            if (pauseAction == null || pauseAction.action == null)
            {
                Debug.LogError("[SessionPauseInputHandler] pauseAction is not assigned.", this);
                enabled = false;
                return;
            }

            pauseAction.action.performed += OnPausePerformed;
            pauseAction.action.Enable();
        }

        private void OnDisable()
        {
            if (pauseAction != null && pauseAction.action != null)
            {
                pauseAction.action.performed -= OnPausePerformed;
                pauseAction.action.Disable();
            }
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            // Local policy: toggle freeze pause.
            pauseController?.TogglePause();
        }
    }
}
