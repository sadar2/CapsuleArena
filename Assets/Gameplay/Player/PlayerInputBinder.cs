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

            // MUY importante: evita que el PlayerInput se auto-cambie al pulsar teclado
            // (si tu versión no expone este campo, lo dejamos y lo activas en Inspector)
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
            if (playerInput == null) return;

            // Limpia emparejamientos previos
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
        }

        private void PairKeyboardMouse()
        {
            if (Keyboard.current != null)
                InputUser.PerformPairingWithDevice(Keyboard.current, user: playerInput.user);

            if (Mouse.current != null)
                InputUser.PerformPairingWithDevice(Mouse.current, user: playerInput.user);

            playerInput.SwitchCurrentControlScheme("KeyboardMouse", Keyboard.current, Mouse.current);
        }

        private void PairGamepadByIndex(int index)
        {
            if (Gamepad.all.Count <= index)
            {
                Debug.LogWarning($"[PlayerInputBinder] No existe Gamepad {index + 1}. Conecta otro mando.", this);
                return;
            }

            var gp = Gamepad.all[index];
            InputUser.PerformPairingWithDevice(gp, user: playerInput.user);

            playerInput.SwitchCurrentControlScheme("Gamepad", gp);
        }
    }
}
