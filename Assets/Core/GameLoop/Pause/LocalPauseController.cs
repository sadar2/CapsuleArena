using System;
using UnityEngine;

namespace CapsuleArena.Core.GameLoop.Pause
{
    /// <summary>
    /// Local-only pause. Freezes world via Time.timeScale and exposes pause events.
    /// UI will be added later as a subscriber.
    /// </summary>
    public sealed class LocalPauseController : MonoBehaviour
    {
        public bool IsPaused { get; private set; }

        public event Action OnPaused;
        public event Action OnResumed;

        [Header("Policy")]
        [Tooltip("If true, sets Time.timeScale = 0 when paused (freezes physics/gameplay).")]
        [SerializeField] private bool freezeWorld = true;

        [Tooltip("If true, also pauses audio listener. Optional.")]
        [SerializeField] private bool pauseAudioListener = false;

        private float _prevTimeScale = 1f;

        public void TogglePause()
        {
            if (IsPaused) Resume();
            else Pause();
        }

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;

            if (freezeWorld)
            {
                _prevTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }

            // FORCE UI cursor while paused
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (pauseAudioListener)
                AudioListener.pause = true;

            OnPaused?.Invoke();
        }


        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;

            if (freezeWorld)
                Time.timeScale = Mathf.Approximately(_prevTimeScale, 0f) ? 1f : _prevTimeScale;

            // Restore gameplay cursor policy
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            if (pauseAudioListener)
                AudioListener.pause = false;

            OnResumed?.Invoke();
        }

        private void OnDisable()
        {
            // Safety: if this component gets disabled while paused, restore timescale.
            if (IsPaused)
            {
                IsPaused = false;
                if (freezeWorld) Time.timeScale = 1f;
                if (pauseAudioListener) AudioListener.pause = false;
            }
        }
    }
}
