using System.Collections.Generic;
using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÓSITO:
    /// Receptor de eventos de congelación de jugabilidad (<see cref="GameStateManager.OnGameplayPauseChanged"/>).
    /// Se acopla a las entidades dinámicas (cápsula del jugador o balón) para deshabilitar temporalmente
    /// sus scripts de control (<see cref="behavioursToDisable"/>) y anular velocidades inerciales
    /// (<see cref="zeroVelocitiesOnPause"/>) durante las transiciones de gol, cinemáticas o pausas de menú.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Adjunto a los prefabs de jugador (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>)
    /// y opcionalmente al balón de juego.
    /// </summary>
    public sealed class GameplayPauseApplier : MonoBehaviour
    {
        [Tooltip("Lista de componentes (PlayerMotor, PlayerJump, PlayerCombat, etc.) que se desactivan al congelar.")]
        [SerializeField] private List<Behaviour> behavioursToDisable = new();

        [Tooltip("Si es verdadero, anula las velocidades lineales y angulares del Rigidbody al pausar.")]
        [SerializeField] private bool zeroVelocitiesOnPause = true;

        private Rigidbody cachedRb;

        private void Awake()
        {
            cachedRb = GetComponent<Rigidbody>();
            if (cachedRb == null)
                cachedRb = GetComponentInChildren<Rigidbody>();
        }

        private void OnEnable()
        {
            GameStateManager.OnGameplayPauseChanged += HandlePauseChanged;
            if (GameStateManager.Instance != null)
                HandlePauseChanged(GameStateManager.Instance.IsGameplayFrozen);
        }

        private void OnDisable()
        {
            GameStateManager.OnGameplayPauseChanged -= HandlePauseChanged;
        }

        /// <summary>
        /// Aplica la deshabilitación de componentes y el frenado de velocidades físicas según el estado de pausa.
        /// </summary>
        private void HandlePauseChanged(bool paused)
        {
            if (behavioursToDisable != null)
            {
                foreach (var b in behavioursToDisable)
                {
                    if (b != null) b.enabled = !paused;
                }
            }

            if (paused && zeroVelocitiesOnPause && cachedRb != null && !cachedRb.isKinematic)
            {
                cachedRb.linearVelocity = Vector3.zero;
                cachedRb.angularVelocity = Vector3.zero;
            }
        }
    }
}