using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÓSITO:
    /// Asignador y enlazador explícito de dispositivos físicos de entrada (Input Device Pairing)
    /// para partidas locales compartidas (multijugador en la misma máquina).
    /// Permite asociar de manera aislada el Teclado/Ratón a un jugador y mandos específicos
    /// (Gamepad 1, Gamepad 2) a otros, evitando que los periféricos colisionen o cambien
    /// automáticamente de esquema a mitad de partida.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Adjunto al GameObject raíz del jugador (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>)
    /// en escenas con soporte para juego local versus o pruebas directas en el Editor.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="PlayerInput"/>: Componente nativo de Unity requerido obligatoriamente.
    ///   Este script bloquea el auto-intercambio de esquemas (<c>neverAutoSwitchControlSchemes = true</c>)
    ///   para mantener la asignación fija establecida por el lobby local.
    /// - <see cref="InputUser"/>: API de bajo nivel de Unity Input System para desemparejar y reemparejar
    ///   mandos a usuarios virtuales independientes.
    /// </summary>
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerInputBinder : MonoBehaviour
    {
        /// <summary>
        /// Periférico o mando asignado como propietario de la cápsula del jugador.
        /// </summary>
        public enum InputOwner
        {
            /// <summary>Control exclusivo mediante teclado y ratón del sistema.</summary>
            KeyboardMouse,
            /// <summary>Primer mando detectado por el sistema operativo.</summary>
            Gamepad1,
            /// <summary>Segundo mando detectado por el sistema operativo.</summary>
            Gamepad2,
            /// <summary>Lee todo (Teclado, Ratón y Gamepads) a la vez. Útil para el modo Online.</summary>
            Global
        }

        [Tooltip("Propietario de entrada asignado a este jugador.")]
        [SerializeField] private InputOwner inputOwner = InputOwner.Global;

        /// <summary>Propietario de entrada asignado actualmente a este jugador.</summary>
        public InputOwner Owner => inputOwner;

        private PlayerInput playerInput;
        private bool hasClonedActions;

        /// <summary>
        /// Obtiene el componente PlayerInput y desactiva el cambio automático de esquemas de control.
        /// </summary>
        private void Awake()
        {
            playerInput = GetComponent<PlayerInput>();
            if (playerInput == null)
                return;

            // Si estamos en una sesión Online, forzar modo Global para poder usar Teclado+Ratón y Gamepad a la vez
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                inputOwner = InputOwner.Global;
            }

            if (inputOwner == InputOwner.Global)
            {
                playerInput.neverAutoSwitchControlSchemes = false;
                if (playerInput.user.valid)
                {
                    playerInput.user.UnpairDevices();
                }
            }
            else
            {
                playerInput.neverAutoSwitchControlSchemes = true;
            }
        }

        // NOTA: Se evita enlazar en OnEnable para no forzar emparejamientos prematuros durante la instanciación.

        /// <summary>
        /// Establece el dispositivo propietario y opcionalmente re-ejecuta el emparejamiento de hardware.
        /// </summary>
        /// <param name="owner">Dispositivo asignado (Teclado/Ratón o Gamepad 1/2).</param>
        /// <param name="rebindNow">Si es verdadero, desenlaza periféricos previos y enlaza el nuevo de inmediato.</param>
        public void SetOwner(InputOwner owner, bool rebindNow = true)
        {
            inputOwner = owner;
            if (rebindNow) BindDevices();
        }

        /// <summary>
        /// Ejecuta el proceso de desvinculación y reasignación limpia del hardware físico
        /// sobre el <see cref="InputUser"/> asociado al <see cref="PlayerInput"/>.
        /// 
        /// FLUJO Y POR QUÃ‰:
        /// 1. Desactiva temporalmente la recepción de entradas para evitar procesar pulsaciones espurias.
        /// 2. Desempareja cualquier dispositivo previamente enlazado al usuario (<see cref="InputUser.UnpairDevices"/>).
        /// 3. Ejecuta la vinculación específica según <see cref="inputOwner"/>:
        ///    - <see cref="PairKeyboardMouse"/> para teclado/ratón.
        ///    - <see cref="PairGamepadByIndex"/> para mandos físicos numerados.
        /// 4. Reactiva el subsistema de entradas (<see cref="PlayerInput.ActivateInput"/>).
        /// </summary>
        public void BindDevices()
        {
            if (playerInput == null)
                playerInput = GetComponent<PlayerInput>();

            if (playerInput == null || !gameObject.activeInHierarchy)
                return;

            // En partidas locales (no Global), clonar el InputActionAsset por jugador para que dos cápsulas
            // locales nunca compartan la misma instancia de acciones en memoria.
            if (inputOwner != InputOwner.Global && !hasClonedActions && playerInput.actions != null)
            {
                playerInput.actions = Instantiate(playerInput.actions);
                hasClonedActions = true;
            }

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

            var inputHandler = GetComponent<PlayerInputHandler>();
            if (inputHandler != null)
                inputHandler.RebindActions();
        }

        /// <summary>
        /// Vincula el teclado y ratón actuales del sistema al InputUser y activa el esquema 'KeyboardMouse'.
        /// </summary>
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

        /// <summary>
        /// Vincula un mando de juegos por su índice de conexión en la lista de Gamepads del sistema.
        /// </summary>
        /// <param name="index">Índice del mando en la lista <see cref="Gamepad.all"/> (0 para Gamepad 1, 1 para Gamepad 2).</param>
        private void PairGamepadByIndex(int index)
        {
            InputDevice targetDevice = null;
            if (index == 0)
            {
                if (Gamepad.all.Count > 0)
                    targetDevice = Gamepad.all[0];
                else if (Gamepad.current != null)
                    targetDevice = Gamepad.current;
                else
                {
                    for (int i = 0; i < InputSystem.devices.Count; i++)
                    {
                        var d = InputSystem.devices[i];
                        if (!(d is Keyboard) && !(d is Mouse) && !(d is Touchscreen))
                        {
                            targetDevice = d;
                            break;
                        }
                    }
                }
            }
            else if (index == 1)
            {
                if (Gamepad.all.Count > 1)
                    targetDevice = Gamepad.all[1];
                else
                {
                    int devCount = 0;
                    for (int i = 0; i < InputSystem.devices.Count; i++)
                    {
                        var d = InputSystem.devices[i];
                        if (!(d is Keyboard) && !(d is Mouse) && !(d is Touchscreen))
                        {
                            if (devCount == 1)
                            {
                                targetDevice = d;
                                break;
                            }
                            devCount++;
                        }
                    }
                }
            }

            if (targetDevice == null)
            {
                Debug.LogWarning(
                    $"[PlayerInputBinder] No hay Gamepad #{index + 1} conectado. owner={inputOwner}",
                    this);
                return;
            }

            InputUser.PerformPairingWithDevice(targetDevice, user: playerInput.user);
            try
            {
                playerInput.SwitchCurrentControlScheme("Gamepad", targetDevice);
            }
            catch
            {
                try { playerInput.user.ActivateControlScheme("Gamepad"); } catch { }
            }
        }
    }
}