using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// Aplica pausa de gameplay a un Player (deshabilita scripts de movimiento/combate).
    /// No toca la c�mara salvo que t� lo incluyas en la lista.
    /// </summary>
    public class GameplayPauseApplier : MonoBehaviour
    {
        [Header("Disable on Pause")]
        [Tooltip("Arrastra aqu� PlayerMotor, PlayerJump, PlayerCombat/Avanzado, etc.")]
        [SerializeField] private Behaviour[] behavioursToDisable;

        [Header("Optional Physics Reset")]
        [SerializeField] private bool zeroVelocitiesOnPause = true;

        private Rigidbody cachedRb;

        private void Awake()
        {
            var body = transform.Find("PlayerBody");
            if (body != null)
                cachedRb = body.GetComponent<Rigidbody>();
            if (cachedRb == null)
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

            if (paused && zeroVelocitiesOnPause && cachedRb != null && !cachedRb.isKinematic)
            {
                cachedRb.linearVelocity = Vector3.zero;   // Unity 6.x
                cachedRb.angularVelocity = Vector3.zero;
            }
        }
    }
}
