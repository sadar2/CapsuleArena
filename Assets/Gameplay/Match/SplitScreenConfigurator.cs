using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Gestor responsable de particionar el viewport y configurar la pantalla dividida horizontal
    /// para partidas multijugador locales de 2 jugadores en la misma pantalla.
    /// Asigna a la cÃ¡mara del Jugador A la mitad superior del viewport (<c>rect = (0, 0.5, 1, 0.5)</c>)
    /// y a la cÃ¡mara del Jugador B la mitad inferior (<c>rect = (0, 0, 1, 0.5)</c>).
    /// Asimismo, garantiza que solo exista un <see cref="AudioListener"/> habilitado simultÃ¡neamente
    /// para evitar mensajes de advertencia del motor de audio de Unity.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject gestor de partido local o raÃ­z del tema de arena ("LocalArenaBootstrap" / "ArenaTheme_*").
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="playerACamera"/>: CÃ¡mara del Jugador 1 / Equipo A.
    /// - <see cref="playerBCamera"/>: CÃ¡mara del Jugador 2 / Equipo B.
    /// </summary>
    public class SplitScreenConfigurator : MonoBehaviour
    {
        [Header("Cameras")]
        [Tooltip("CÃ¡mara del Jugador A (renderizarÃ¡ en la mitad superior).")]
        [SerializeField] private Camera playerACamera;
        [Tooltip("CÃ¡mara del Jugador B (renderizarÃ¡ en la mitad inferior).")]
        [SerializeField] private Camera playerBCamera;

        [Header("Settings")]
        [Tooltip("Si es false, utiliza una Ãºnica cÃ¡mara a pantalla completa.")]
        [SerializeField] private bool enableSplitScreen = true;

        /// <summary>
        /// Aplica la configuraciÃ³n de pantalla al iniciar si las cÃ¡maras ya han sido asignadas en el Inspector.
        /// En configuraciones dinÃ¡micas en runtime, <see cref="LocalMatchBootstrap"/> invoca <see cref="Apply"/> directamente.
        /// </summary>
        private void Start()
        {
            // LocalMatchBootstrap asigna cÃ¡maras despuÃ©s; no fallar si aÃºn son null.
            if (playerACamera == null || playerBCamera == null)
                return;

            Apply();
        }

        /// <summary>
        /// Aplica los rectÃ¡ngulos de viewport sobre ambas cÃ¡maras:
        /// - Con pantalla dividida: CÃ¡mara A arriba (0.5 a 1.0) y CÃ¡mara B abajo (0.0 a 0.5).
        /// - Sin pantalla dividida: CÃ¡mara A ocupa toda la pantalla (0.0 a 1.0) y se desactiva la B.
        /// Desactiva el AudioListener secundario para mantener solo uno activo.
        /// </summary>
        public void Apply()
        {
            if (playerACamera == null || playerBCamera == null)
            {
                Debug.LogError("[SplitScreenConfigurator] Faltan referencias de cÃ¡maras.", this);
                return;
            }

            playerACamera.gameObject.SetActive(true);
            playerBCamera.gameObject.SetActive(true);

            if (!enableSplitScreen)
            {
                // Modo 1 cÃ¡mara (por si lo necesitas)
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
        /// Habilita el AudioListener en la cÃ¡mara principal si existe.
        /// </summary>
        private void EnsureSingleAudioListener(Camera cam)
        {
            var al = cam.GetComponent<AudioListener>();
            if (al != null) al.enabled = true;
        }

        /// <summary>
        /// Deshabilita el AudioListener redundante en la cÃ¡mara secundaria.
        /// </summary>
        private void DisableExtraAudioListener(Camera cam)
        {
            var al = cam.GetComponent<AudioListener>();
            if (al != null) al.enabled = false;
        }

        /// <summary>
        /// Asigna dinÃ¡micamente las referencias de ambas cÃ¡maras desde el bootstrap local.
        /// </summary>
        /// <param name="a">CÃ¡mara del Jugador A.</param>
        /// <param name="b">CÃ¡mara del Jugador B.</param>
        public void SetCameras(Camera a, Camera b)
        {
            playerACamera = a;
            playerBCamera = b;
        }
    }
}