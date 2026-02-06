using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// Aplica pausa de gameplay a un Player (deshabilita scripts de movimiento/combate).
    /// No toca la cámara salvo que tú lo incluyas en la lista.
    /// </summary>
    public class GameplayPauseApplier : MonoBehaviour
    {
        [Header("Disable on Pause")]
        [Tooltip("Arrastra aquí PlayerMotor, PlayerJump, PlayerCombat/Avanzado, etc.")]
        [SerializeField] private Behaviour[] behavioursToDisable;

        [Header("Optional Physics Reset")]
        [SerializeField] private bool zeroVelocitiesOnPause = true;

        private Rigidbody cachedRb;

        private void Awake()
        {
            // Si tu RB está en PlayerBody, esto lo encuentra igualmente.
            cachedRb = GetComponentInChildren<Rigidbody>();
        }

        private void OnEnable()
        {
            GameStateManager.OnGameplayPauseChanged += ApplyPause;
        }

        private void OnDisable()
        {
            GameStateManager.OnGameplayPauseChanged -= ApplyPause;
        }

        private void ApplyPause(bool paused)
        {
            if (behavioursToDisable != null)
            {
                foreach (var b in behavioursToDisable)
                {
                    if (b != null) b.enabled = !paused;
                }
            }

            if (paused && zeroVelocitiesOnPause && cachedRb != null)
            {
                cachedRb.linearVelocity = Vector3.zero;   // Unity 6.x
                cachedRb.angularVelocity = Vector3.zero;
            }
        }
    }
}
