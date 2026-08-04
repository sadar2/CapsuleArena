using System;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.GameLoop.Pause
{
    /// <summary>
    /// Pausa de sesión / menú Escape.
    /// - Local (split-screen): congela el mundo (Time.timeScale = 0).
    /// - Online: solo abre el menú; la simulación y la red siguen (anti-abuso).
    /// </summary>
    public sealed class LocalPauseController : MonoBehaviour
    {
        public static LocalPauseController Instance { get; private set; }

        /// <summary>True mientras el menú de pausa/salida está abierto.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>True si esta apertura congela el mundo (solo local).</summary>
        public bool IsWorldFrozen { get; private set; }

        public event Action OnPaused;
        public event Action OnResumed;

        [Header("Policy")]
        [Tooltip("Si true, en partidas LOCALES congela Time.timeScale. En online nunca congela.")]
        [SerializeField] private bool freezeWorldWhenLocal = true;

        [Tooltip("Si true, también pausa AudioListener (solo cuando congela mundo).")]
        [SerializeField] private bool pauseAudioListener = false;

        private float _prevTimeScale = 1f;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public static bool IsOnlineSessionActive()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return false;
            return nm.IsListening || nm.IsConnectedClient || nm.IsServer || nm.IsClient;
        }

        public void TogglePause()
        {
            if (IsPaused) Resume();
            else Pause();
        }

        public void Pause()
        {
            if (IsPaused) return;
            IsPaused = true;

            bool freeze = freezeWorldWhenLocal && !IsOnlineSessionActive();
            IsWorldFrozen = freeze;

            if (freeze)
            {
                _prevTimeScale = Time.timeScale;
                Time.timeScale = 0f;

                if (pauseAudioListener)
                    AudioListener.pause = true;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            Debug.Log(freeze
                ? "[LocalPauseController] Pause LOCAL (mundo congelado)."
                : "[LocalPauseController] Menu ONLINE (partida sigue).");

            OnPaused?.Invoke();
        }

        public void Resume()
        {
            if (!IsPaused) return;
            IsPaused = false;

            if (IsWorldFrozen)
            {
                Time.timeScale = Mathf.Approximately(_prevTimeScale, 0f) ? 1f : _prevTimeScale;
                if (pauseAudioListener)
                    AudioListener.pause = false;
            }

            IsWorldFrozen = false;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            OnResumed?.Invoke();
        }

        private void OnDisable()
        {
            if (IsPaused)
            {
                IsPaused = false;
                if (IsWorldFrozen)
                {
                    Time.timeScale = 1f;
                    if (pauseAudioListener)
                        AudioListener.pause = false;
                }
                IsWorldFrozen = false;
            }

            // Al salir de la escena de match, no dejar el cursor atrapado en el menú
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
