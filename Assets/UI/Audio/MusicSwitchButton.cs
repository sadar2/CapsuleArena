using CapsuleArena.Core.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapsuleArena.UI.Audio
{
    /// <summary>
    /// Botón MusicSwitch del PanelMainMenu: enciende/apaga la música.
    /// Apagado → tintado gris; encendido → color original.
    /// </summary>
    public sealed class MusicSwitchButton : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] private Graphic targetGraphic;
        [SerializeField] private Color enabledColor = Color.white;
        [SerializeField] private Color disabledColor = new Color(0.45f, 0.45f, 0.45f, 1f);

        private void Awake()
        {
            if (targetGraphic == null)
                targetGraphic = GetComponent<Graphic>();

            if (targetGraphic != null)
                targetGraphic.raycastTarget = true;

            MusicService.EnsureInstance();
            RefreshVisual();
        }

        private void OnEnable()
        {
            var music = MusicService.EnsureInstance();
            music.OnMusicEnabledChanged += HandleMusicEnabledChanged;
            RefreshVisual();
        }

        private void OnDisable()
        {
            if (MusicService.Instance != null)
                MusicService.Instance.OnMusicEnabledChanged -= HandleMusicEnabledChanged;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            MusicService.EnsureInstance().ToggleMusicEnabled();
            RefreshVisual();
        }

        private void HandleMusicEnabledChanged(bool enabled)
        {
            RefreshVisual();
        }

        private void RefreshVisual()
        {
            if (targetGraphic == null)
                return;

            bool on = MusicService.Instance == null || MusicService.Instance.IsMusicEnabled;
            targetGraphic.color = on ? enabledColor : disabledColor;
        }
    }
}
