using CapsuleArena.Core.Audio;
using CapsuleArena.Core.Settings;
using CapsuleArena.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CapsuleArena.UI.Menus.Configuration
{
    /// <summary>
    /// =================================================================================================
    /// PROPÃ“SITO:
    /// Controlador del panel de configuraciÃ³n de opciones de audio (PanelConfiguration).
    /// Permite al jugador ajustar en tiempo real los volÃºmenes de mÃºsica y efectos sonoros (SFX):
    /// - Conecta dos deslizadores grÃ¡ficos (Slider) graduados de 0 a 100 con valor predeterminado de 80.
    /// - Actualiza dinÃ¡micamente las etiquetas numÃ©ricas adyacentes al mover los deslizadores.
    /// - Aplica el volumen inmediatamente al componente AudioSource de MusicService.
    /// - Persiste los valores modificados en PlayerPrefs mediante AudioSettingsStore al soltar el ratÃ³n o cerrar el panel.
    /// - Gestiona transiciones de pantalla con fundido suave hacia y desde PanelMainMenu.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject "PanelConfiguration" dentro de Scene_MainMenu o Canvas general.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - panelRoot: GameObject raÃ­z del panel de configuraciÃ³n.
    /// - openImage / closeImage: Botones para abrir y cerrar el panel.
    /// - musicSlider / sfxSlider: Sliders UI para modular mÃºsica y SFX.
    /// - musicValueLabel / sfxValueLabel: Textos donde se proyecta el porcentaje numÃ©rico.
    /// =================================================================================================
    /// </summary>
    public sealed class ConfigurationPanelController : MonoBehaviour
    {
        private const string PanelObjectName = "PanelConfiguration";
        private const string OpenButtonName = "ConfigButton";
        private const string CloseButtonName = "ReturnButton";
        private const string MusicSliderName = "MusicVolumeSlider";
        private const string SfxSliderName = "FXVolumeSlider";
        private const string MusicValueLabelName = "MusicVolumeValueLabel";
        private const string SfxValueLabelName = "FxVolumeValueLabel";
        private const string SfxValueLabelAltName = "FXVolumeValueLabel";
        private const string CameraSpeedSliderName = "CameraSpeedSlider";
        private const string CameraSpeedValueLabelName = "CameraSpeedValueLabel";

        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Graphic openImage;
        [SerializeField] private Graphic closeImage;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Slider cameraSpeedSlider;
        [SerializeField] private TMP_Text musicValueLabel;
        [SerializeField] private TMP_Text sfxValueLabel;
        [SerializeField] private TMP_Text cameraSpeedValueLabel;

        private bool _wired;

        /// <summary>Carga la configuración almacenada y resuelve referencias iniciales.</summary>
        private void Awake()
        {
            AudioSettingsStore.EnsureLoaded();
            CameraSettingsStore.EnsureLoaded();
            ResolveBindings();
            WireUi();

            if (panelRoot != null)
                panelRoot.SetActive(false);
        }

        /// <summary>Indica si el panel de configuraciÃ³n estÃ¡ actualmente abierto.</summary>
        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        /// <summary>Abre el panel de configuraciÃ³n sincronizando los valores de los sliders.</summary>
        public void Open()
        {
            ResolveBindings();
            WireUi();
            if (panelRoot == null)
            {
                Debug.LogError("[ConfigurationPanelController] No encuentro PanelConfiguration.");
                return;
            }

            if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
                return;

            PanelTransitionController.EnsureInstance().Transition(() =>
            {
                var mainMenu = FindNamed("PanelMainMenu");
                if (mainMenu != null)
                    mainMenu.SetActive(false);

                SyncSlidersFromStore();
                panelRoot.SetActive(true);
                panelRoot.transform.SetAsLastSibling();
            });
        }

        /// <summary>Cierra el panel guardando los valores de volumen y reactiva el menÃº principal.</summary>
        public void Close()
        {
            if (PanelTransitionController.Instance != null && PanelTransitionController.Instance.IsBusy)
                return;

            PersistCurrent();

            PanelTransitionController.EnsureInstance().Transition(() =>
            {
                if (panelRoot != null)
                    panelRoot.SetActive(false);

                var mainMenu = FindNamed("PanelMainMenu");
                if (mainMenu != null)
                    mainMenu.SetActive(true);
            });
        }

        private void ResolveBindings()
        {
            if (panelRoot == null)
                panelRoot = FindNamed(PanelObjectName);

            if (openImage == null)
                openImage = FindGraphicAnywhere(OpenButtonName);

            Transform root = panelRoot != null ? panelRoot.transform : null;
            if (root == null)
                return;

            if (closeImage == null)
                closeImage = FindGraphic(root, CloseButtonName);
            if (musicSlider == null)
                musicSlider = FindSlider(root, MusicSliderName);
            if (sfxSlider == null)
                sfxSlider = FindSlider(root, SfxSliderName);
            if (cameraSpeedSlider == null)
                cameraSpeedSlider = FindSlider(root, CameraSpeedSliderName);
            if (musicValueLabel == null)
                musicValueLabel = FindTmp(root, MusicValueLabelName);
            if (sfxValueLabel == null)
            {
                sfxValueLabel = FindTmp(root, SfxValueLabelName);
                if (sfxValueLabel == null)
                    sfxValueLabel = FindTmp(root, SfxValueLabelAltName);
            }
            if (cameraSpeedValueLabel == null)
                cameraSpeedValueLabel = FindTmp(root, CameraSpeedValueLabelName);
        }

        private void WireUi()
        {
            if (_wired)
                return;

            WireGraphicClick(openImage, Open);
            EnsureButtonFx(openImage);
            WireGraphicClick(closeImage, Close);
            EnsureButtonFx(closeImage);

            WireSlider(musicSlider, musicValueLabel, AudioSettingsStore.MinPercent, AudioSettingsStore.MaxPercent, (n, persist) =>
            {
                AudioSettingsStore.SetMusicPercent(n, persist);
                MusicService.EnsureInstance().ApplyOutputVolume();
            });

            WireSlider(sfxSlider, sfxValueLabel, AudioSettingsStore.MinPercent, AudioSettingsStore.MaxPercent, (n, persist) =>
            {
                AudioSettingsStore.SetSfxPercent(n, persist);
            });

            WireSlider(cameraSpeedSlider, cameraSpeedValueLabel, CameraSettingsStore.MinPercent, CameraSettingsStore.MaxPercent, (n, persist) =>
            {
                CameraSettingsStore.SetCameraSpeedPercent(n, persist);
            });

            _wired = true;
        }

        private void SyncSlidersFromStore()
        {
            int music = AudioSettingsStore.MusicPercent;
            int sfx = AudioSettingsStore.SfxPercent;
            int camSpeed = CameraSettingsStore.CameraSpeedPercent;
            SetSlider(musicSlider, music, musicValueLabel);
            SetSlider(sfxSlider, sfx, sfxValueLabel);
            SetSlider(cameraSpeedSlider, camSpeed, cameraSpeedValueLabel);
        }

        private void PersistCurrent()
        {
            if (musicSlider != null)
                AudioSettingsStore.SetMusicPercent(Mathf.RoundToInt(musicSlider.value), true);
            if (sfxSlider != null)
                AudioSettingsStore.SetSfxPercent(Mathf.RoundToInt(sfxSlider.value), true);
            if (cameraSpeedSlider != null)
                CameraSettingsStore.SetCameraSpeedPercent(Mathf.RoundToInt(cameraSpeedSlider.value), true);
            MusicService.EnsureInstance().ApplyOutputVolume();
        }

        private static void SetSlider(Slider slider, int value, TMP_Text label)
        {
            if (slider == null)
                return;
            slider.SetValueWithoutNotify(value);
            if (label != null)
                label.text = value.ToString();
        }

        private static void WireSlider(Slider slider, TMP_Text label, int min, int max, System.Action<int, bool> apply)
        {
            if (slider == null || apply == null)
                return;

            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;

            slider.onValueChanged.RemoveAllListeners();
            slider.onValueChanged.AddListener(v =>
            {
                int n = Mathf.RoundToInt(v);
                if (label != null)
                    label.text = n.ToString();
                apply(n, false);
            });

            AddPointerUp(slider.gameObject, () => apply(Mathf.RoundToInt(slider.value), true));
        }

        private static void AddPointerUp(GameObject go, UnityAction onUp)
        {
            var trigger = go.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = go.AddComponent<EventTrigger>();

            trigger.triggers.RemoveAll(e =>
                e.eventID == EventTriggerType.PointerUp || e.eventID == EventTriggerType.EndDrag);

            var up = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
            up.callback.AddListener(_ => onUp.Invoke());
            trigger.triggers.Add(up);

            var endDrag = new EventTrigger.Entry { eventID = EventTriggerType.EndDrag };
            endDrag.callback.AddListener(_ => onUp.Invoke());
            trigger.triggers.Add(endDrag);
        }

        private static void WireGraphicClick(Graphic graphic, UnityAction onClick)
        {
            if (graphic == null || onClick == null)
                return;

            graphic.raycastTarget = true;

            var trigger = graphic.GetComponent<EventTrigger>();
            if (trigger == null)
                trigger = graphic.gameObject.AddComponent<EventTrigger>();

            trigger.triggers.RemoveAll(e => e.eventID == EventTriggerType.PointerClick);
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            entry.callback.AddListener(_ => onClick.Invoke());
            trigger.triggers.Add(entry);
        }

        private static void EnsureButtonFx(Graphic graphic)
        {
            if (graphic == null)
                return;

            var go = graphic.gameObject;
            if (go.GetComponent<UIArcadeButtonFX>() == null)
                go.AddComponent<UIArcadeButtonFX>();
            if (go.GetComponent<UIHoverScaleAndPressTintLegacy>() == null)
                go.AddComponent<UIHoverScaleAndPressTintLegacy>();
        }

        private static GameObject FindNamed(string exactName)
        {
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null)
                    continue;
                var found = FindChildByName(canvases[i].transform, exactName);
                if (found != null)
                    return found.gameObject;
            }

            return null;
        }

        private static Graphic FindGraphicAnywhere(string exactName)
        {
            var go = FindNamed(exactName);
            return go != null ? go.GetComponent<Graphic>() : null;
        }

        private static Graphic FindGraphic(Transform root, string exactName)
        {
            var graphics = root.GetComponentsInChildren<Graphic>(true);
            for (int i = 0; i < graphics.Length; i++)
            {
                var g = graphics[i];
                if (g == null || g is TMP_Text)
                    continue;
                if (g.gameObject.name.Trim() == exactName)
                    return g;
            }

            return null;
        }

        private static Slider FindSlider(Transform root, string exactName)
        {
            var sliders = root.GetComponentsInChildren<Slider>(true);
            for (int i = 0; i < sliders.Length; i++)
            {
                if (sliders[i] != null && sliders[i].gameObject.name.Trim() == exactName)
                    return sliders[i];
            }

            return null;
        }

        private static TMP_Text FindTmp(Transform root, string exactName)
        {
            var texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].gameObject.name.Trim() == exactName)
                    return texts[i];
            }

            return null;
        }

        private static Transform FindChildByName(Transform root, string exactName)
        {
            if (root.name == exactName)
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildByName(root.GetChild(i), exactName);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}