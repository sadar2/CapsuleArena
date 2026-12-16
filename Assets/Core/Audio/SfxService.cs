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
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Servicio global de reproducciÃ³n de efectos sonoros 2D (Singleton persistente con DontDestroyOnLoad).
    /// Coordina la emisiÃ³n no espacial de efectos de combate, impactos, caÃ­das, saltos y voces de cÃ¡psulas.
    /// Incorpora ademÃ¡s detecciÃ³n automÃ¡tica de clics en la interfaz grÃ¡fica: realiza un raycast sobre el
    /// EventSystem en cada pulsaciÃ³n de ratÃ³n o toque tÃ¡ctil para reproducir automÃ¡ticamente el efecto
    /// "Snap" sobre botones, toggles o elementos interactivos.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject global "SoundController" en Scene_Login junto a MusicService,
    /// ejecutÃ¡ndose con prioridad alta mediante [DefaultExecutionOrder(-40)].
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - SfxCatalog: CatÃ¡logo de clips de efectos de sonido.
    /// - sfxSource: AudioSource para efectos generales mediante PlayOneShot.
    /// - limitedSource: AudioSource secundario con corte de tiempo programado para sonidos delimitados (como el dash).
    /// - AudioSettingsStore: Proporciona la escala de volumen de SFX configurada por el usuario.
    /// =================================================================================================
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class SfxService : MonoBehaviour
    {
        /// <summary>Instancia singleton accesible globalmente.</summary>
        public static SfxService Instance { get; private set; }

        /// <summary>True durante el fotograma en que el jugador presionÃ³ un botÃ³n interactivo de la UI.</summary>
        public static bool UiButtonPressedThisFrame { get; private set; }

        [Tooltip("CatÃ¡logo de clips de efectos de sonido.")]
        [SerializeField] private SfxCatalog catalog;

        [Tooltip("AudioSource para reproducciÃ³n de efectos OneShot.")]
        [SerializeField] private AudioSource sfxSource;

        private AudioSource limitedSource;
        private readonly List<RaycastResult> _raycastHits = new List<RaycastResult>(16);

        /// <summary>
        /// Garantiza la existencia del singleton en la escena.
        /// </summary>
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

        /// <summary>
        /// Asegura que el componente SfxService estÃ© adjunto al GameObject anfitriÃ³n indicado.
        /// </summary>
        /// <param name="host">GameObject al que vincular el servicio de efectos.</param>
        public static SfxService EnsureOn(GameObject host)
        {
            if (host == null)
                return EnsureInstance();

            var sfx = host.GetComponent<SfxService>();
            if (sfx == null)
                sfx = host.AddComponent<SfxService>();
            return sfx;
        }

        /// <summary>
        /// Inicializa el singleton, crea y parametriza los dos componentes AudioSource necesarios.
        /// </summary>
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

        /// <summary>Libera la referencia singleton al destruirse el servicio.</summary>
        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        /// <summary>
        /// Verifica en cada frame si hubo interacciÃ³n sobre elementos interactivos de UI para emitir el sonido de clic.
        /// </summary>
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

        /// <summary>Reproduce el efecto de golpe flojo (QuickHit).</summary>
        public void PlayQuickHit() => Play(catalog != null ? catalog.quickHit : null, 0.85f);

        /// <summary>Reproduce el efecto de golpe cargado fuerte (StrongHit).</summary>
        public void PlayStrongHit() => Play(catalog != null ? catalog.strongHit : null, 0.95f);

        /// <summary>Reproduce el sonido de clic de botÃ³n de interfaz (Snap).</summary>
        public void PlaySnap() => Play(catalog != null ? catalog.snap : null, 0.7f);

        /// <summary>Reproduce el sting musical de fin de partido (EndGame).</summary>
        public void PlayEndGame() => Play(catalog != null ? catalog.endGame : null, 1f);

        /// <summary>Reproduce la fanfarria/efecto sonoro de celebración de gol (Goal).</summary>
        public void PlayGoal() => Play(catalog != null ? catalog.goal : null, 1f);

        private float _lastMorphingTime = -10f;

        /// <summary>Reproduce el efecto de transformación de pelota o respawn (Morphing) con cooldown anti-duplicado.</summary>
        public void PlayMorphing(float volume = 0.9f)
        {
            if (Time.unscaledTime - _lastMorphingTime < 0.25f)
                return;
            _lastMorphingTime = Time.unscaledTime;
            Play(catalog != null ? catalog.morphing : null, volume);
        }

        /// <summary>Reproduce el efecto de caÃ­da por terremoto (Fall).</summary>
        public void PlayFall() => Play(catalog != null ? catalog.fall : null, 1f);

        /// <summary>Reproduce el sonido de desplazamiento lateral delimitado a mÃ¡ximo 1 segundo de duraciÃ³n.</summary>
        public void PlayDash() => PlayLimited(catalog != null ? catalog.dash : null, 0.9f, 1f);

        /// <summary>Reproduce el efecto de salto del jugador (Jump).</summary>
        public void PlayJump() => Play(catalog != null ? catalog.jump : null, 0.85f);

        /// <summary>
        /// Reproduce una voz de impacto aleatoria seleccionada segÃºn el tipo de cÃ¡psula (hombre o mujer).
        /// </summary>
        /// <param name="woman">True si la cÃ¡psula corresponde a modelo femenino (azul/verde); False para masculino (rojo/amarillo).</param>
        public void PlayHitVoice(bool woman)
        {
            AudioClip[] pool = catalog == null
                ? null
                : (woman ? catalog.womanHit : catalog.manHit);
            PlayRandom(pool, 0.92f);
        }

        /// <summary>Escala de volumen lineal actual proveniente de AudioSettingsStore.</summary>
        public static float VolumeScale
        {
            get
            {
                AudioSettingsStore.EnsureLoaded();
                return AudioSettingsStore.SfxLinear;
            }
        }

        /// <summary>Configura las propiedades 2D de un AudioSource de efectos.</summary>
        private static void ConfigureSfxSource(AudioSource src)
        {
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            src.dopplerLevel = 0f;
        }

        /// <summary>Emite un clip OneShot escalado por el volumen maestro de efectos.</summary>
        private void Play(AudioClip clip, float volume)
        {
            if (clip == null || sfxSource == null)
                return;
            sfxSource.PlayOneShot(clip, volume * VolumeScale);
        }

        /// <summary>Elige y reproduce un clip aleatorio de un arreglo.</summary>
        private void PlayRandom(AudioClip[] pool, float volume)
        {
            AudioClip clip = PickRandom(pool);
            if (clip == null)
                return;
            Play(clip, volume);
        }

        /// <summary>Selecciona aleatoriamente un elemento no nulo de un arreglo de clips.</summary>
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

        /// <summary>
        /// Reproduce un clip programando su corte exacto tras un nÃºmero determinado de segundos mediante SetScheduledEndTime.
        /// </summary>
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

        /// <summary>Detecta si hubo una pulsaciÃ³n del botÃ³n izquierdo del ratÃ³n o un toque tÃ¡ctil en pantalla.</summary>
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

        /// <summary>Realiza un raycast sobre los elementos de UI del EventSystem para comprobar si se presionÃ³ un elemento clickeable.</summary>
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

        /// <summary>Determina si un GameObject de la jerarquÃ­a UI califica como interactivo y no como campo de texto o deslizador.</summary>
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

        /// <summary>Comprueba si el EventTrigger contiene una entrada registrada de tipo PointerClick.</summary>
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