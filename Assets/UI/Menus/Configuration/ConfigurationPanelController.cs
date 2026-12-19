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
    /// PROPÓSITO:
    /// Controlador del panel de configuración de opciones de audio (PanelConfiguration).
    /// Permite al jugador ajustar en tiempo real los volúmenes de música y efectos sonoros (SFX):
    /// - Conecta dos deslizadores gráficos (Slider) graduados de 0 a 100 con valor predeterminado de 80.
    /// - Actualiza dinámicamente las etiquetas numéricas adyacentes al mover los deslizadores.
    /// - Aplica el volumen inmediatamente al componente AudioSource de MusicService.
    /// - Persiste los valores modificados en PlayerPrefs mediante AudioSettingsStore al soltar el ratón o cerrar el panel.
    /// - Gestiona transiciones de pantalla con fundido suave hacia y desde PanelMainMenu.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Se adjunta al GameObject "PanelConfiguration" dentro de Scene_MainMenu o Canvas general.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - panelRoot: GameObject raíz del panel de configuración.
    /// - openImage / closeImage: Botones para abrir y cerrar el panel.
    /// - musicSlider / sfxSlider: Sliders UI para modular música y SFX.
    /// - musicValueLabel / sfxValueLabel: Textos donde se proyecta el porcentaje numérico.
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

        // Nombres de Pestañas Principales (General, Controles y Guía)
        private const string TabGeneralContentName = "TabGeneralContent";
        private const string TabControlsContentName = "TabControlsContent";
        private const string TabGuideContentName = "TabGuideContent";
        private const string TabGeneralButtonName = "TabGeneralButton";
        private const string TabControlsButtonName = "TabControlsButton";
        private const string TabGuideButtonName = "TabGuideButton";

        // Nombres de Sub-Pestañas de Controles (Teclado, Gamepad, Táctil)
        private const string SubTabKeyboardContentName = "SubTabKeyboardContent";
        private const string SubTabKeyboardContentAltName = "SubTabkeyboardContent";
        private const string SubTabGamepadContentName = "SubTabGamepadContent";
        private const string SubTabTouchContentName = "SubTabTouchContent";

        private const string SubTabKeyboardButtonName = "SubTabKeyBoardButton";
        private const string SubTabKeyboardButtonAltName = "SubTabKeyboardButton";
        private const string SubTabGamepadButtonName = "SubTabGamepadButton";
        private const string SubTabTouchButtonName = "SubTabTouchButtons";
        private const string SubTabTouchButtonAltName = "SubTabTouchButton";

        // Nombres de Sub-Pestañas de Guía (Movimiento, Acciones, Hazards, Pelotas)
        private const string SubTabMovesContentName = "SubTabMovesContent";
        private const string SubTabActionsContentName = "SubTabActionsContent";
        private const string SubTabHazardsContentName = "SubTabHazardsContent";
        private const string SubTabBallsContentName = "SubTabBallsContent";

        private const string SubTabMovesButtonName = "SubTabMovesButton";
        private const string SubTabActionsButtonName = "SubTabActionsButton";
        private const string SubTabHazardsButtonName = "SubTabHazardsButton";
        private const string SubTabBallsButtonName = "SubTabBallsButton";

        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Graphic openImage;
        [SerializeField] private Graphic closeImage;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private Slider cameraSpeedSlider;
        [SerializeField] private TMP_Text musicValueLabel;
        [SerializeField] private TMP_Text sfxValueLabel;
        [SerializeField] private TMP_Text cameraSpeedValueLabel;

        [Header("Tabs (General, Controls & Guide)")]
        [SerializeField] private GameObject tabGeneralContent;
        [SerializeField] private GameObject tabControlsContent;
        [SerializeField] private GameObject tabGuideContent;
        [SerializeField] private GameObject tabGeneralButtonObj;
        [SerializeField] private GameObject tabControlsButtonObj;
        [SerializeField] private GameObject tabGuideButtonObj;

        [Header("Controls Sub-Tabs (Keyboard, Gamepad, Touch)")]
        [SerializeField] private GameObject subTabKeyboardContent;
        [SerializeField] private GameObject subTabGamepadContent;
        [SerializeField] private GameObject subTabTouchContent;
        [SerializeField] private GameObject subTabKeyboardButtonObj;
        [SerializeField] private GameObject subTabGamepadButtonObj;
        [SerializeField] private GameObject subTabTouchButtonObj;

        [Header("Guide Sub-Tabs (Moves, Actions, Hazards, Balls)")]
        [SerializeField] private GameObject subTabMovesContent;
        [SerializeField] private GameObject subTabActionsContent;
        [SerializeField] private GameObject subTabHazardsContent;
        [SerializeField] private GameObject subTabBallsContent;
        [SerializeField] private GameObject subTabMovesButtonObj;
        [SerializeField] private GameObject subTabActionsButtonObj;
        [SerializeField] private GameObject subTabHazardsButtonObj;
        [SerializeField] private GameObject subTabBallsButtonObj;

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

        /// <summary>Indica si el panel de configuración está actualmente abierto.</summary>
        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        /// <summary>Abre el panel de configuración sincronizando los valores de los sliders.</summary>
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
                ShowRootSelectionMenu();
                panelRoot.SetActive(true);
                panelRoot.transform.SetAsLastSibling();
            });
        }

        /// <summary>
        /// Gestiona el botón ReturnButton con doble función:
        /// - Si hay una sub-sección abierta (General o Controles), la oculta y vuelve al menú de selección (TabGeneralButton / TabControlsButton).
        /// - Si ya estamos en el menú de selección, cierra PanelConfiguration y vuelve a PanelMainMenu.
        /// </summary>
        public void OnReturnClicked()
        {
            bool inSubMenu = (tabGeneralContent != null && tabGeneralContent.activeSelf)
                          || (tabControlsContent != null && tabControlsContent.activeSelf)
                          || (tabGuideContent != null && tabGuideContent.activeSelf);

            if (inSubMenu)
            {
                PersistCurrent();
                ShowRootSelectionMenu();
                return;
            }

            Close();
        }

        /// <summary>Cierra el panel guardando los valores de volumen y reactiva el menú principal.</summary>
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

            // Resolver contenedores de pestañas principales
            if (tabGeneralContent == null)
                tabGeneralContent = FindChildGameObject(root, TabGeneralContentName);
            if (tabControlsContent == null)
                tabControlsContent = FindChildGameObject(root, TabControlsContentName);
            if (tabGuideContent == null)
                tabGuideContent = FindChildGameObject(root, TabGuideContentName);

            // Resolver botones de pestañas principales
            if (tabGeneralButtonObj == null)
                tabGeneralButtonObj = FindChildGameObject(root, TabGeneralButtonName);
            if (tabControlsButtonObj == null)
                tabControlsButtonObj = FindChildGameObject(root, TabControlsButtonName);
            if (tabGuideButtonObj == null)
                tabGuideButtonObj = FindChildGameObject(root, TabGuideButtonName);

            // Resolver contenidos de sub-pestañas de controles
            if (subTabKeyboardContent == null)
            {
                subTabKeyboardContent = FindChildGameObject(root, SubTabKeyboardContentName)
                                     ?? FindChildGameObject(root, SubTabKeyboardContentAltName);
            }
            if (subTabGamepadContent == null)
                subTabGamepadContent = FindChildGameObject(root, SubTabGamepadContentName);
            if (subTabTouchContent == null)
                subTabTouchContent = FindChildGameObject(root, SubTabTouchContentName);

            // Resolver botones de sub-pestañas de controles
            if (subTabKeyboardButtonObj == null)
            {
                subTabKeyboardButtonObj = FindChildGameObject(root, SubTabKeyboardButtonName)
                                       ?? FindChildGameObject(root, SubTabKeyboardButtonAltName);
            }
            if (subTabGamepadButtonObj == null)
                subTabGamepadButtonObj = FindChildGameObject(root, SubTabGamepadButtonName);
            if (subTabTouchButtonObj == null)
            {
                subTabTouchButtonObj = FindChildGameObject(root, SubTabTouchButtonName)
                                    ?? FindChildGameObject(root, SubTabTouchButtonAltName);
            }

            // Resolver contenidos de sub-pestañas de guía
            if (subTabMovesContent == null)
                subTabMovesContent = FindChildGameObject(root, SubTabMovesContentName);
            if (subTabActionsContent == null)
                subTabActionsContent = FindChildGameObject(root, SubTabActionsContentName);
            if (subTabHazardsContent == null)
                subTabHazardsContent = FindChildGameObject(root, SubTabHazardsContentName);
            if (subTabBallsContent == null)
                subTabBallsContent = FindChildGameObject(root, SubTabBallsContentName);

            // Resolver botones de sub-pestañas de guía
            if (subTabMovesButtonObj == null)
                subTabMovesButtonObj = FindChildGameObject(root, SubTabMovesButtonName);
            if (subTabActionsButtonObj == null)
                subTabActionsButtonObj = FindChildGameObject(root, SubTabActionsButtonName);
            if (subTabHazardsButtonObj == null)
                subTabHazardsButtonObj = FindChildGameObject(root, SubTabHazardsButtonName);
            if (subTabBallsButtonObj == null)
                subTabBallsButtonObj = FindChildGameObject(root, SubTabBallsButtonName);
        }

        private void WireUi()
        {
            if (_wired)
                return;

            WireGraphicClick(openImage, Open);
            EnsureButtonFx(openImage);
            WireGraphicClick(closeImage, OnReturnClicked);
            EnsureButtonFx(closeImage);

            // Botones de selección principal (General, Controles y Guía)
            WireInteractiveObject(tabGeneralButtonObj, ShowGeneralTab);
            WireInteractiveObject(tabControlsButtonObj, ShowControlsTab);
            WireInteractiveObject(tabGuideButtonObj, ShowGuideTab);

            // Botones de sub-pestañas de controles (Teclado, Gamepad, Táctil)
            WireInteractiveObject(subTabKeyboardButtonObj, ShowKeyboardSubTab);
            WireInteractiveObject(subTabGamepadButtonObj, ShowGamepadSubTab);
            WireInteractiveObject(subTabTouchButtonObj, ShowTouchSubTab);

            // Botones de sub-pestañas de guía (Movimiento, Acciones, Hazards, Pelotas)
            WireInteractiveObject(subTabMovesButtonObj, ShowMovesSubTab);
            WireInteractiveObject(subTabActionsButtonObj, ShowActionsSubTab);
            WireInteractiveObject(subTabHazardsButtonObj, ShowHazardsSubTab);
            WireInteractiveObject(subTabBallsButtonObj, ShowBallsSubTab);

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

        /// <summary>
        /// Estado raíz del panel de configuración:
        /// Muestra únicamente los botones principales (TabGeneralButton, TabControlsButton y TabGuideButton)
        /// y oculta TabGeneralContent, TabControlsContent y TabGuideContent.
        /// </summary>
        public void ShowRootSelectionMenu()
        {
            if (tabGeneralContent != null) tabGeneralContent.SetActive(false);
            if (tabControlsContent != null) tabControlsContent.SetActive(false);
            if (tabGuideContent != null) tabGuideContent.SetActive(false);

            if (tabGeneralButtonObj != null) tabGeneralButtonObj.SetActive(true);
            if (tabControlsButtonObj != null) tabControlsButtonObj.SetActive(true);
            if (tabGuideButtonObj != null) tabGuideButtonObj.SetActive(true);
        }

        /// <summary>
        /// Entra en la sección General (Audio y Cámara):
        /// Oculta los botones de selección iniciales y muestra TabGeneralContent.
        /// </summary>
        public void ShowGeneralTab()
        {
            SyncSlidersFromStore();

            if (tabGeneralButtonObj != null) tabGeneralButtonObj.SetActive(false);
            if (tabControlsButtonObj != null) tabControlsButtonObj.SetActive(false);
            if (tabGuideButtonObj != null) tabGuideButtonObj.SetActive(false);

            if (tabGeneralContent != null) tabGeneralContent.SetActive(true);
            if (tabControlsContent != null) tabControlsContent.SetActive(false);
            if (tabGuideContent != null) tabGuideContent.SetActive(false);
        }

        /// <summary>
        /// Entra en la sección de Controles:
        /// Oculta los botones de selección iniciales, activa TabControlsContent,
        /// enciende los 3 botones de sub-pestaña y deja las 3 imágenes apagadas hasta que pulse una.
        /// </summary>
        public void ShowControlsTab()
        {
            if (tabGeneralButtonObj != null) tabGeneralButtonObj.SetActive(false);
            if (tabControlsButtonObj != null) tabControlsButtonObj.SetActive(false);
            if (tabGuideButtonObj != null) tabGuideButtonObj.SetActive(false);

            if (tabGeneralContent != null) tabGeneralContent.SetActive(false);
            if (tabControlsContent != null) tabControlsContent.SetActive(true);
            if (tabGuideContent != null) tabGuideContent.SetActive(false);

            // Asegurar que los 3 botones de sub-pestaña estén visibles y activos cuando se abre TabControlsContent
            if (subTabKeyboardButtonObj != null) subTabKeyboardButtonObj.SetActive(true);
            if (subTabGamepadButtonObj != null) subTabGamepadButtonObj.SetActive(true);
            if (subTabTouchButtonObj != null) subTabTouchButtonObj.SetActive(true);

            // Al entrar en Controles, dejamos todas las imágenes apagadas hasta que pulse un botón
            if (subTabKeyboardContent != null) subTabKeyboardContent.SetActive(false);
            if (subTabGamepadContent != null) subTabGamepadContent.SetActive(false);
            if (subTabTouchContent != null) subTabTouchContent.SetActive(false);

            SetTabButtonHighlight(subTabKeyboardButtonObj, true);
            SetTabButtonHighlight(subTabGamepadButtonObj, true);
            SetTabButtonHighlight(subTabTouchButtonObj, true);
        }

        /// <summary>Muestra únicamente el esquema de controles de Teclado y Ratón.</summary>
        public void ShowKeyboardSubTab()
        {
            SetActiveSubTab(0);
        }

        /// <summary>Muestra únicamente el esquema de controles de Gamepad.</summary>
        public void ShowGamepadSubTab()
        {
            SetActiveSubTab(1);
        }

        /// <summary>Muestra únicamente el esquema de controles Táctiles (Móvil).</summary>
        public void ShowTouchSubTab()
        {
            SetActiveSubTab(2);
        }

        private void SetActiveSubTab(int subTabIndex)
        {
            if (subTabKeyboardContent != null) subTabKeyboardContent.SetActive(subTabIndex == 1);
            if (subTabGamepadContent != null) subTabGamepadContent.SetActive(subTabIndex == 0);
            if (subTabTouchContent != null) subTabTouchContent.SetActive(subTabIndex == 2);

            SetTabButtonHighlight(subTabKeyboardButtonObj, subTabIndex == 0);
            SetTabButtonHighlight(subTabGamepadButtonObj, subTabIndex == 1);
            SetTabButtonHighlight(subTabTouchButtonObj, subTabIndex == 2);
        }

        /// <summary>
        /// Entra en la sección de Guía visual de mecánicas:
        /// Oculta los botones de selección iniciales, activa TabGuideContent,
        /// enciende los 4 botones de sub-pestaña y muestra Movimiento por defecto.
        /// </summary>
        public void ShowGuideTab()
        {
            if (tabGeneralButtonObj != null) tabGeneralButtonObj.SetActive(false);
            if (tabControlsButtonObj != null) tabControlsButtonObj.SetActive(false);
            if (tabGuideButtonObj != null) tabGuideButtonObj.SetActive(false);

            if (tabGeneralContent != null) tabGeneralContent.SetActive(false);
            if (tabControlsContent != null) tabControlsContent.SetActive(false);
            if (tabGuideContent != null) tabGuideContent.SetActive(true);

            if (subTabMovesButtonObj != null) subTabMovesButtonObj.SetActive(true);
            if (subTabActionsButtonObj != null) subTabActionsButtonObj.SetActive(true);
            if (subTabHazardsButtonObj != null) subTabHazardsButtonObj.SetActive(true);
            if (subTabBallsButtonObj != null) subTabBallsButtonObj.SetActive(true);

            ShowMovesSubTab();
        }

        /// <summary>Muestra únicamente la infografía de Movimiento.</summary>
        public void ShowMovesSubTab()
        {
            SetActiveGuideSubTab(0);
        }

        /// <summary>Muestra únicamente la infografía de Acciones.</summary>
        public void ShowActionsSubTab()
        {
            SetActiveGuideSubTab(1);
        }

        /// <summary>Muestra únicamente la infografía de Hazards.</summary>
        public void ShowHazardsSubTab()
        {
            SetActiveGuideSubTab(2);
        }

        /// <summary>Muestra únicamente la infografía de Pelotas.</summary>
        public void ShowBallsSubTab()
        {
            SetActiveGuideSubTab(3);
        }

        private void SetActiveGuideSubTab(int subTabIndex)
        {
            if (subTabMovesContent != null) subTabMovesContent.SetActive(subTabIndex == 0);
            if (subTabActionsContent != null) subTabActionsContent.SetActive(subTabIndex == 1);
            if (subTabHazardsContent != null) subTabHazardsContent.SetActive(subTabIndex == 2);
            if (subTabBallsContent != null) subTabBallsContent.SetActive(subTabIndex == 3);

            SetTabButtonHighlight(subTabMovesButtonObj, subTabIndex == 0);
            SetTabButtonHighlight(subTabActionsButtonObj, subTabIndex == 1);
            SetTabButtonHighlight(subTabHazardsButtonObj, subTabIndex == 2);
            SetTabButtonHighlight(subTabBallsButtonObj, subTabIndex == 3);
        }

        private static void SetTabButtonHighlight(GameObject buttonObj, bool active)
        {
            if (buttonObj == null)
                return;

            var graphic = buttonObj.GetComponent<Graphic>();
            if (graphic != null)
            {
                var c = graphic.color;
                c.a = active ? 1f : 0.65f;
                graphic.color = c;
            }
        }

        private static void WireInteractiveObject(GameObject go, UnityAction onClick)
        {
            if (go == null || onClick == null)
                return;

            // 1. Si tiene componente Button nativo de Unity UI, enlazamos su onClick
            var btn = go.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveListener(onClick);
                btn.onClick.AddListener(onClick);
            }

            // 2. Aseguramos también EventTrigger sobre el Graphic raíz y que los textos hijos no bloqueen el clic
            var rootGraphic = go.GetComponent<Graphic>();
            if (rootGraphic != null)
            {
                rootGraphic.raycastTarget = true;
                EnsureButtonFx(rootGraphic);
            }

            var childTexts = go.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < childTexts.Length; i++)
            {
                if (childTexts[i] != null && childTexts[i].gameObject != go)
                    childTexts[i].raycastTarget = false;
            }

            // Si no tenía componente Button, usamos EventTrigger (PointerClick) en el propio GameObject
            if (btn == null)
            {
                var trigger = go.GetComponent<EventTrigger>();
                if (trigger == null)
                    trigger = go.AddComponent<EventTrigger>();

                trigger.triggers.RemoveAll(e => e.eventID == EventTriggerType.PointerClick);
                var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                entry.callback.AddListener(_ => onClick.Invoke());
                trigger.triggers.Add(entry);
            }
        }

        private static GameObject FindChildGameObject(Transform root, string exactName)
        {
            if (root == null)
                return null;
            var found = FindChildByNameIgnoreCase(root, exactName);
            return found != null ? found.gameObject : null;
        }

        private static Transform FindChildByNameIgnoreCase(Transform root, string targetName)
        {
            if (string.Equals(root.name.Trim(), targetName, System.StringComparison.OrdinalIgnoreCase))
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildByNameIgnoreCase(root.GetChild(i), targetName);
                if (found != null)
                    return found;
            }

            return null;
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
            if (go.GetComponent<UIArcadeButtonFX>() != null)
                return;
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