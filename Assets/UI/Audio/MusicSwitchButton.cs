using CapsuleArena.Core.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapsuleArena.UI.Audio
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Controlador interactivo para el botón de conmutación rápida de música (MusicSwitch) presente en
    /// la pantalla de menú principal (PanelMainMenu).
    /// Permite al jugador silenciar o reactivar la banda sonora global con un solo toque o clic:
    /// - Al hacer clic, invoca MusicService.ToggleMusicEnabled().
    /// - Actualiza el tintado cromático del gráfico (Graphic): color blanco normal si está encendida,
    ///   o color gris oscuro atenuado si está silenciada.
    /// - Escucha los cambios del evento OnMusicEnabledChanged para mantenerse sincronizado si la música
    ///   se modifica desde otros menús (como el panel de configuración).
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject "MusicSwitch" o "Button_MusicSwitch" dentro del panel UI PanelMainMenu
    /// en la escena Scene_MainMenu o Canvas general.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - targetGraphic: Componente gráfico (Image o RawImage) cuyo color se modificará según el estado.
    /// - enabledColor: Color cuando la música está activa (blanco por defecto).
    /// - disabledColor: Color atenuado cuando la música está desactivada (gris por defecto).
    /// - MusicService.Instance: Singleton que controla el estado global de la música.
    /// =================================================================================================
    /// </summary>
    public sealed class MusicSwitchButton : MonoBehaviour, IPointerClickHandler
    {
        [Tooltip("Componente Graphic (Image, RawImage) que cambiará de aspecto según el estado.")]
        [SerializeField] private Graphic targetGraphic;

        [Tooltip("Textura mostrada cuando la música está encendida (si targetGraphic es RawImage).")]
        [SerializeField] private Texture enabledTexture;

        [Tooltip("Textura mostrada cuando la música está apagada (si targetGraphic es RawImage).")]
        [SerializeField] private Texture disabledTexture;

        [Tooltip("Color aplicado al gráfico cuando la música está encendida.")]
        [SerializeField] private Color enabledColor = Color.white;

        [Tooltip("Color aplicado al gráfico cuando la música está silenciada (usado si no hay disabledTexture).")]
        [SerializeField] private Color disabledColor = new Color(0.45f, 0.45f, 0.45f, 1f);

        /// <summary>
        /// Obtiene el componente gráfico si no fue asignado, asegura que sea objetivo de raycast y refresca el color.
        /// </summary>
        private void Awake()
        {
            if (targetGraphic == null)
                targetGraphic = GetComponent<Graphic>();

            if (targetGraphic != null)
                targetGraphic.raycastTarget = true;

            MusicService.EnsureInstance();
            RefreshVisual();
        }

        /// <summary>
        /// Se suscribe al evento de cambio de estado de la música al activarse el objeto.
        /// </summary>
        private void OnEnable()
        {
            var music = MusicService.EnsureInstance();
            music.OnMusicEnabledChanged += HandleMusicEnabledChanged;
            RefreshVisual();
        }

        /// <summary>
        /// Desvincula el evento al desactivarse el componente.
        /// </summary>
        private void OnDisable()
        {
            if (MusicService.Instance != null)
                MusicService.Instance.OnMusicEnabledChanged -= HandleMusicEnabledChanged;
        }

        /// <summary>
        /// Responde al clic o toque del usuario alternando el estado de la música.
        /// </summary>
        /// <param name="eventData">Datos del puntero proporcionados por el EventSystem de Unity.</param>
        public void OnPointerClick(PointerEventData eventData)
        {
            MusicService.EnsureInstance().ToggleMusicEnabled();
            RefreshVisual();
        }

        /// <summary>Manejador disparado cuando el estado de la música cambia externamente.</summary>
        private void HandleMusicEnabledChanged(bool enabled)
        {
            RefreshVisual();
        }

        /// <summary>
        /// Aplica la textura correspondiente (pngegg / SinMusica) y color sobre targetGraphic según IsMusicEnabled.
        /// </summary>
        private void RefreshVisual()
        {
            if (targetGraphic == null)
                return;

            bool on = MusicService.Instance == null || MusicService.Instance.IsMusicEnabled;

            if (targetGraphic is RawImage rawImage)
            {
                if (enabledTexture == null && rawImage.texture != null)
                    enabledTexture = rawImage.texture;

                if (on && enabledTexture != null)
                    rawImage.texture = enabledTexture;
                else if (!on && disabledTexture != null)
                    rawImage.texture = disabledTexture;

                targetGraphic.color = (on || disabledTexture != null) ? enabledColor : disabledColor;
                return;
            }

            targetGraphic.color = on ? enabledColor : disabledColor;
        }
    }
}