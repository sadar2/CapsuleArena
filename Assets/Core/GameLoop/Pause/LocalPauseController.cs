using System;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.GameLoop.Pause
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Controlador central de la pausa de sesiÃ³n y despliegue del menÃº Escape.
    /// Implementa una polÃ­tica estricta de dos comportamientos:
    /// - Partidas Locales (pantalla dividida / entrenamiento): congela fÃ­sicamente el mundo (<see cref="Time.timeScale"/> = 0)
    ///   y opcionalmente pausa el <see cref="AudioListener"/>.
    /// - Partidas Multijugador Online: NO congela el tiempo ni las fÃ­sicas (anti-abuso / anti-desincronizaciÃ³n),
    ///   Ãºnicamente abre el menÃº de opciones/salida y libera el cursor del ratÃ³n mientras la partida continÃºa en segundo plano.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject gestor de interfaz o sistemas de juego ("LocalPauseController") en las escenas de juego.
    ///
    /// DEPENDENCIAS:
    /// - Singleton pÃºblico <see cref="Instance"/>.
    /// - MÃ©todos <see cref="CapsuleArena.Core.Platform.MobilePlay.ApplyCursorForMenus"/> y <see cref="CapsuleArena.Core.Platform.MobilePlay.ApplyCursorForGameplay"/>.
    /// </summary>
    public sealed class LocalPauseController : MonoBehaviour
    {
        /// <summary>Instancia singleton accesible en la escena activa.</summary>
        public static LocalPauseController Instance { get; private set; }

        /// <summary>True mientras el menÃº de pausa o desconexiÃ³n permanece abierto en pantalla.</summary>
        public bool IsPaused { get; private set; }

        /// <summary>True si la pausa actual ha congelado la escala temporal (Ãºnicamente en local).</summary>
        public bool IsWorldFrozen { get; private set; }

        /// <summary>Evento emitido al pausar el juego o abrir el menÃº.</summary>
        public event Action OnPaused;
        /// <summary>Evento emitido al reanudar la partida o cerrar el menÃº.</summary>
        public event Action OnResumed;

        [Header("Policy")]
        [Tooltip("Si es true, en partidas locales congela Time.timeScale a 0. En online nunca congela.")]
        [SerializeField] private bool freezeWorldWhenLocal = true;

        [Tooltip("Si es true, silencia el AudioListener global mientras el mundo estÃ¡ congelado.")]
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

        /// <summary>
        /// Comprueba si existe una sesiÃ³n de Netcode activa conectada a la red.
        /// </summary>
        public static bool IsOnlineSessionActive()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null) return false;
            return nm.IsListening || nm.IsConnectedClient || nm.IsServer || nm.IsClient;
        }

        /// <summary>
        /// Alterna entre los estados de pausa y reanudaciÃ³n.
        /// </summary>
        public void TogglePause()
        {
            if (IsPaused) Resume();
            else Pause();
        }

        /// <summary>
        /// Despliega el menÃº de pausa:
        /// Si la partida es local, almacena la escala temporal y congela el mundo (<c>Time.timeScale = 0</c>).
        /// Habilita el cursor del ratÃ³n para interactuar con la UI.
        /// </summary>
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

            CapsuleArena.Core.Platform.MobilePlay.ApplyCursorForMenus();

            Debug.Log(freeze
                ? "[LocalPauseController] Pause LOCAL (mundo congelado)."
                : "[LocalPauseController] Menu ONLINE (partida sigue).");

            OnPaused?.Invoke();
        }

        /// <summary>
        /// Cierra el menÃº de pausa y devuelve el control:
        /// Restaura la escala de tiempo previa y bloquea nuevamente el cursor para el gameplay.
        /// </summary>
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

            CapsuleArena.Core.Platform.MobilePlay.ApplyCursorForGameplay();

            OnResumed?.Invoke();
        }

        /// <summary>
        /// Limpia el estado de congelaciÃ³n y asegura que el cursor no quede atrapado al salir de la escena.
        /// </summary>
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

            // Al salir de la escena de match, no dejar el cursor atrapado en el menÃº
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}