using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÓSITO:
    /// Gestor responsable de particionar el viewport y configurar la pantalla dividida horizontal
    /// para partidas multijugador locales de 2 jugadores en la misma pantalla.
    /// Asigna a la cámara del Jugador A la mitad superior del viewport (<c>rect = (0, 0.5, 1, 0.5)</c>)
    /// y a la cámara del Jugador B la mitad inferior (<c>rect = (0, 0, 1, 0.5)</c>).
    /// Asimismo, garantiza que solo exista un <see cref="AudioListener"/> habilitado simultáneamente
    /// para evitar mensajes de advertencia del motor de audio de Unity.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// En el GameObject gestor de partido local o raíz del tema de arena ("LocalArenaBootstrap" / "ArenaTheme_*").
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="playerACamera"/>: Cámara del Jugador 1 / Equipo A.
    /// - <see cref="playerBCamera"/>: Cámara del Jugador 2 / Equipo B.
    /// </summary>
    public class SplitScreenConfigurator : MonoBehaviour
    {
        [Header("Cameras")]
        [Tooltip("Cámara del Jugador A (renderizará en la mitad superior).")]
        [SerializeField] private Camera playerACamera;
        [Tooltip("Cámara del Jugador B (renderizará en la mitad inferior).")]
        [SerializeField] private Camera playerBCamera;

        [Header("Settings")]
        [Tooltip("Si es false, utiliza una única cámara a pantalla completa.")]
        [SerializeField] private bool enableSplitScreen = true;

        /// <summary>
        /// Aplica la configuración de pantalla al iniciar si las cámaras ya han sido asignadas en el Inspector.
        /// En configuraciones dinámicas en runtime, <see cref="LocalMatchBootstrap"/> invoca <see cref="Apply"/> directamente.
        /// </summary>
        private void Start()
        {
            // LocalMatchBootstrap asigna cámaras después; no fallar si aún son null.
            if (playerACamera == null || playerBCamera == null)
                return;

            Apply();
        }

        /// <summary>
        /// Aplica los rectángulos de viewport sobre ambas cámaras:
        /// - Con pantalla dividida: Cámara A arriba (0.5 a 1.0) y Cámara B abajo (0.0 a 0.5).
        /// - Sin pantalla dividida: Cámara A ocupa toda la pantalla (0.0 a 1.0) y se desactiva la B.
        /// Desactiva el AudioListener secundario para mantener solo uno activo.
        /// </summary>
        public void Apply()
        {
            if (playerACamera == null || playerBCamera == null)
            {
                Debug.LogError("[SplitScreenConfigurator] Faltan referencias de cámaras.", this);
                return;
            }

            playerACamera.gameObject.SetActive(true);
            playerBCamera.gameObject.SetActive(true);

            if (!enableSplitScreen)
            {
                // Modo 1 cámara (por si lo necesitas)
                playerACamera.rect = new Rect(0f, 0f, 1f, 1f);
                playerBCamera.gameObject.SetActive(false);
                EnsureSingleAudioListener(playerACamera);
                return;
            }

            // Split horizontal: A arriba, B abajo
            playerACamera.rect = new Rect(0f, 0.5f, 1f, 0.5f);
            playerBCamera.rect = new Rect(0f, 0f, 1f, 0.5f);

            // Solo un AudioListener activo (Unity se queja si hay 2)
            EnsureSingleAudioListener(playerACamera);
            DisableExtraAudioListener(playerBCamera);
        }

        /// <summary>
        /// Habilita el AudioListener en la cámara principal si existe.
        /// </summary>
        private void EnsureSingleAudioListener(Camera cam)
        {
            var al = cam.GetComponent<AudioListener>();
            if (al != null) al.enabled = true;
        }

        /// <summary>
        /// Deshabilita el AudioListener redundante en la cámara secundaria.
        /// </summary>
        private void DisableExtraAudioListener(Camera cam)
        {
            var al = cam.GetComponent<AudioListener>();
            if (al != null) al.enabled = false;
        }

        /// <summary>
        /// Asigna dinámicamente las referencias de ambas cámaras desde el bootstrap local.
        /// </summary>
        /// <param name="a">Cámara del Jugador A.</param>
        /// <param name="b">Cámara del Jugador B.</param>
        public void SetCameras(Camera a, Camera b)
        {
            playerACamera = a;
            playerBCamera = b;
        }
    }
}