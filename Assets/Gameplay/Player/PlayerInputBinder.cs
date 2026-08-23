using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace Gameplay.Match
{
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerInputBinder : MonoBehaviour
    {
        public enum InputOwner
        {
            KeyboardMouse,
            Gamepad1,
            Gamepad2
        }

        [SerializeField] private InputOwner inputOwner = InputOwner.KeyboardMouse;

        private PlayerInput playerInput;

        private void Awake()
        {
            playerInput = GetComponent<PlayerInput>();
            if (playerInput == null)
                return;

            playerInput.neverAutoSwitchControlSchemes = true;
        }

        // ⛔️ Eliminamos OnEnable para evitar el binding “temprano” al instanciar

        public void SetOwner(InputOwner owner, bool rebindNow = true)
        {
            inputOwner = owner;
            if (rebindNow) BindDevices();
        }

        public void BindDevices()
        {
            if (playerInput == null || !gameObject.activeInHierarchy)
                return;

            playerInput.enabled = true;
            playerInput.DeactivateInput();

            if (playerInput.user.valid)
                playerInput.user.UnpairDevices();

            switch (inputOwner)
            {
                case InputOwner.KeyboardMouse:
                    PairKeyboardMouse();
                    break;

                case InputOwner.Gamepad1:
                    PairGamepadByIndex(0);
                    break;

                case InputOwner.Gamepad2:
                    PairGamepadByIndex(1);
                    break;
            }

            playerInput.ActivateInput();
        }

        private void PairKeyboardMouse()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;

            if (keyboard != null)
                InputUser.PerformPairingWithDevice(keyboard, user: playerInput.user);

            if (mouse != null)
                InputUser.PerformPairingWithDevice(mouse, user: playerInput.user);

            if (keyboard != null && mouse != null)
                playerInput.SwitchCurrentControlScheme("KeyboardMouse", keyboard, mouse);
            else if (keyboard != null)
                playerInput.SwitchCurrentControlScheme("KeyboardMouse", keyboard);
        }

        private void PairGamepadByIndex(int index)
        {
            if (Gamepad.all.Count <= index)
            {
                Debug.LogWarning(
                    $"[PlayerInputBinder] No hay Gamepad #{index + 1} conectado. owner={inputOwner}",
                    this);
                return;
            }

            var gp = Gamepad.all[index];
            InputUser.PerformPairingWithDevice(gp, user: playerInput.user);
            playerInput.SwitchCurrentControlScheme("Gamepad", gp);
        }
    }
}
