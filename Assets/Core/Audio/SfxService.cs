using System.Collections.Generic;
using CapsuleArena.UI.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CapsuleArena.Core.Audio
{
    /// <summary>
    /// SFX 2D (DontDestroyOnLoad, junto a SoundController).
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class SfxService : MonoBehaviour
    {
        public static SfxService Instance { get; private set; }

        /// <summary>True este frame si el clic fue sobre un botón de UI (Snap).</summary>
        public static bool UiButtonPressedThisFrame { get; private set; }

        [SerializeField] private SfxCatalog catalog;
        [SerializeField] private AudioSource sfxSource;
        private AudioSource limitedSource;

        private readonly List<RaycastResult> _raycastHits = new List<RaycastResult>(16);

        public static SfxService EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var existing = FindFirstObjectByType<SfxService>();
            if (existing != null)
                return existing;

            var music = MusicService.EnsureInstance();
            return EnsureOn(music.gameObject);
        }

        public static SfxService EnsureOn(GameObject host)
        {
            if (host == null)
                return EnsureInstance();

            var sfx = host.GetComponent<SfxService>();
            if (sfx == null)
                sfx = host.AddComponent<SfxService>();
            return sfx;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;

            sfxSource = gameObject.AddComponent<AudioSource>();
            ConfigureSfxSource(sfxSource);
            limitedSource = gameObject.AddComponent<AudioSource>();
            ConfigureSfxSource(limitedSource);

            if (catalog == null)
                catalog = SfxCatalog.Load();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            UiButtonPressedThisFrame = false;
            if (!TryGetPointerPress(out Vector2 screenPos))
                return;
            if (!IsPointerOverClickableUi(screenPos))
                return;

            UiButtonPressedThisFrame = true;
            PlaySnap();
        }

        public void PlayQuickHit() => Play(catalog != null ? catalog.quickHit : null, 0.85f);
        public void PlayStrongHit() => Play(catalog != null ? catalog.strongHit : null, 0.95f);
        public void PlaySnap() => Play(catalog != null ? catalog.snap : null, 0.7f);
        public void PlayEndGame() => Play(catalog != null ? catalog.endGame : null, 1f);
        public void PlayFall() => Play(catalog != null ? catalog.fall : null, 1f);
        public void PlayDash() => PlayLimited(catalog != null ? catalog.dash : null, 0.9f, 1f);
        public void PlayJump() => Play(catalog != null ? catalog.jump : null, 0.85f);

        public void PlayHitVoice(bool woman)
        {
            AudioClip[] pool = catalog == null
                ? null
                : (woman ? catalog.womanHit : catalog.manHit);
            PlayRandom(pool, 0.92f);
        }

        public static float VolumeScale
        {
            get
            {
                AudioSettingsStore.EnsureLoaded();
                return AudioSettingsStore.SfxLinear;
            }
        }

        private static void ConfigureSfxSource(AudioSource src)
        {
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            src.dopplerLevel = 0f;
        }

        private void Play(AudioClip clip, float volume)
        {
            if (clip == null || sfxSource == null)
                return;
            sfxSource.PlayOneShot(clip, volume * VolumeScale);
        }

        private void PlayRandom(AudioClip[] pool, float volume)
        {
            AudioClip clip = PickRandom(pool);
            if (clip == null)
                return;
            Play(clip, volume);
        }

        private static AudioClip PickRandom(AudioClip[] pool)
        {
            if (pool == null || pool.Length == 0)
                return null;

            int count = 0;
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] != null)
                    count++;
            }
            if (count <= 0)
                return null;

            int pick = Random.Range(0, count);
            for (int i = 0; i < pool.Length; i++)
            {
                if (pool[i] == null)
                    continue;
                if (pick == 0)
                    return pool[i];
                pick--;
            }
            return null;
        }

        private void PlayLimited(AudioClip clip, float volume, float maxSeconds)
        {
            if (clip == null || limitedSource == null)
                return;

            limitedSource.Stop();
            limitedSource.clip = clip;
            limitedSource.volume = volume * VolumeScale;
            limitedSource.time = 0f;
            limitedSource.Play();
            if (maxSeconds > 0f && clip.length > maxSeconds)
                limitedSource.SetScheduledEndTime(AudioSettings.dspTime + maxSeconds);
        }

        private static bool TryGetPointerPress(out Vector2 screenPos)
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                screenPos = Mouse.current.position.ReadValue();
                return true;
            }

            if (Touchscreen.current != null &&
                Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                screenPos = Touchscreen.current.primaryTouch.position.ReadValue();
                return true;
            }

            screenPos = default;
            return false;
        }

        private bool IsPointerOverClickableUi(Vector2 screenPos)
        {
            if (EventSystem.current == null)
                return false;

            var ped = new PointerEventData(EventSystem.current) { position = screenPos };
            _raycastHits.Clear();
            EventSystem.current.RaycastAll(ped, _raycastHits);
            for (int i = 0; i < _raycastHits.Count; i++)
            {
                var go = _raycastHits[i].gameObject;
                if (IsClickableUi(go))
                    return true;
            }

            return false;
        }

        private static bool IsClickableUi(GameObject go)
        {
            if (go == null)
                return false;

            if (go.GetComponentInParent<TMP_InputField>() != null)
                return false;
            if (go.GetComponentInParent<InputField>() != null)
                return false;
            if (go.GetComponentInParent<Slider>() != null)
                return false;
            if (go.GetComponentInParent<Scrollbar>() != null)
                return false;

            var button = go.GetComponentInParent<Button>();
            if (button != null && button.IsInteractable() && button.gameObject.activeInHierarchy)
                return true;

            var toggle = go.GetComponentInParent<Toggle>();
            if (toggle != null && toggle.IsInteractable() && toggle.gameObject.activeInHierarchy)
                return true;

            if (go.GetComponentInParent<UIImageClick>() != null)
                return true;
            if (go.GetComponentInParent<ModeOptionClick>() != null)
                return true;
            if (go.GetComponentInParent<MusicSwitchButton>() != null)
                return true;

            var trigger = go.GetComponentInParent<EventTrigger>();
            if (trigger != null && HasPointerClick(trigger) && trigger.gameObject.activeInHierarchy)
                return true;

            return false;
        }

        private static bool HasPointerClick(EventTrigger trigger)
        {
            var list = trigger.triggers;
            if (list == null)
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].eventID == EventTriggerType.PointerClick)
                    return true;
            }

            return false;
        }
    }
}
