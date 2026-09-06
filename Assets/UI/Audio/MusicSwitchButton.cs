using CapsuleArena.Core.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapsuleArena.UI.Audio
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Controlador interactivo para el botÃ³n de conmutaciÃ³n rÃ¡pida de mÃºsica (MusicSwitch) presente en
    /// la pantalla de menÃº principal (PanelMainMenu).
    /// Permite al jugador silenciar o reactivar la banda sonora global con un solo toque o clic:
    /// - Al hacer clic, invoca MusicService.ToggleMusicEnabled().
    /// - Actualiza el tintado cromÃ¡tico del grÃ¡fico (Graphic): color blanco normal si estÃ¡ encendida,
    ///   o color gris oscuro atenuado si estÃ¡ silenciada.
    /// - Escucha los cambios del evento OnMusicEnabledChanged para mantenerse sincronizado si la mÃºsica
    ///   se modifica desde otros menÃºs (como el panel de configuraciÃ³n).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject "MusicSwitch" o "Button_MusicSwitch" dentro del panel UI PanelMainMenu
    /// en la escena Scene_MainMenu o Canvas general.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - targetGraphic: Componente grÃ¡fico (Image o RawImage) cuyo color se modificarÃ¡ segÃºn el estado.
    /// - enabledColor: Color cuando la mÃºsica estÃ¡ activa (blanco por defecto).
    /// - disabledColor: Color atenuado cuando la mÃºsica estÃ¡ desactivada (gris por defecto).
    /// - MusicService.Instance: Singleton que controla el estado global de la mÃºsica.
    /// =================================================================================================
    /// </summary>
    public sealed class MusicSwitchButton : MonoBehaviour, IPointerClickHandler
    {
        [Tooltip("Componente Graphic (Image, RawImage) que cambiarÃ¡ de color segÃºn el estado.")]
        [SerializeField] private Graphic targetGraphic;

        [Tooltip("Color aplicado al grÃ¡fico cuando la mÃºsica estÃ¡ encendida.")]
        [SerializeField] private Color enabledColor = Color.white;

        [Tooltip("Color aplicado al grÃ¡fico cuando la mÃºsica estÃ¡ silenciada.")]
        [SerializeField] private Color disabledColor = new Color(0.45f, 0.45f, 0.45f, 1f);

        /// <summary>
        /// Obtiene el componente grÃ¡fico si no fue asignado, asegura que sea objetivo de raycast y refresca el color.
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
        /// Se suscribe al evento de cambio de estado de la mÃºsica al activarse el objeto.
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
        /// Responde al clic o toque del usuario alternando el estado de la mÃºsica.
        /// </summary>
        /// <param name="eventData">Datos del puntero proporcionados por el EventSystem de Unity.</param>
        public void OnPointerClick(PointerEventData eventData)
        {
            MusicService.EnsureInstance().ToggleMusicEnabled();
            RefreshVisual();
        }

        /// <summary>Manejador disparado cuando el estado de la mÃºsica cambia externamente.</summary>
        private void HandleMusicEnabledChanged(bool enabled)
        {
            RefreshVisual();
        }

        /// <summary>
        /// Aplica enabledColor o disabledColor sobre targetGraphic segÃºn IsMusicEnabled.
        /// </summary>
        private void RefreshVisual()
        {
            if (targetGraphic == null)
                return;

            bool on = MusicService.Instance == null || MusicService.Instance.IsMusicEnabled;
            targetGraphic.color = on ? enabledColor : disabledColor;
        }
    }
}