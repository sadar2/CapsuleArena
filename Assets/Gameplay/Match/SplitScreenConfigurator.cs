using UnityEngine;

namespace Gameplay.Match
{
    public class SplitScreenConfigurator : MonoBehaviour
    {
        [Header("Cameras")]
        [SerializeField] private Camera playerACamera;
        [SerializeField] private Camera playerBCamera;

        [Header("Settings")]
        [SerializeField] private bool enableSplitScreen = true;

        private void Start()
        {
            // LocalMatchBootstrap asigna cámaras después; no fallar si aún son null.
            if (playerACamera == null || playerBCamera == null)
                return;

            Apply();
        }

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

        private void EnsureSingleAudioListener(Camera cam)
        {
            var al = cam.GetComponent<AudioListener>();
            if (al != null) al.enabled = true;
        }

        private void DisableExtraAudioListener(Camera cam)
        {
            var al = cam.GetComponent<AudioListener>();
            if (al != null) al.enabled = false;
        }

        public void SetCameras(Camera a, Camera b)
        {
            playerACamera = a;
            playerBCamera = b;
        }
    }
}
