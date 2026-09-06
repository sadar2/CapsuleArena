using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using Gameplay.Match.Arenas;

/// <summary>
/// PROPÃ“SITO:
/// Gestiona la pantalla de configuraciÃ³n previa para partidos locales 1 vs 1 (PanelInputSelection).
/// Controla la asignaciÃ³n por drag-and-drop de perifÃ©ricos (Teclado / Gamepad) a los dos jugadores,
/// la selecciÃ³n de duraciÃ³n del partido en minutos con Slider, la previsualizaciÃ³n y elecciÃ³n de arena
/// desde ArenaCatalog, la validaciÃ³n para permitir iniciar el partido y el empaquetado final
/// de MatchConfig en MatchConfigStore antes de cargar la escena de juego.
/// 
/// DÃ“NDE SE COLOCA (UNITY):
/// Se ubica en el GameObject "PanelInputSelection" dentro de PanelGameCreation en el Canvas de menÃº.
/// 
/// DEPENDENCIAS E INSPECTOR:
/// - player1Slot / player2Slot: Componentes InputSlot donde se depositan los perifÃ©ricos.
/// - keyboardIcon / gamepadIcon: Iconos arrastrables de la paleta central (DraggableDeviceIcon).
/// - durationSlider / durationValueText: Elementos UI para la duraciÃ³n del encuentro.
/// - stageSlider / stageImage: Elementos UI para elegir y previsualizar el estadio.
/// - launchImage: BotÃ³n / imagen para arrancar la partida cuando ambos jugadores tienen mando/teclado.
/// - ArenaCatalog: CatÃ¡logo ScriptableObject de estadios y miniaturas.
/// - MatchConfigStore: AlmacÃ©n global donde se deposita la configuraciÃ³n antes de SceneManager.LoadScene.
/// </summary>
public class InputSelectionController : MonoBehaviour
{
    private const int DefaultMaxStageIndex = 2;

    [Header("Slots")]
    [Tooltip("Slot de asignaciÃ³n de perifÃ©rico para el Jugador 1.")]
    [SerializeField] private InputSlot player1Slot;
    [Tooltip("Slot de asignaciÃ³n de perifÃ©rico para el Jugador 2.")]
    [SerializeField] private InputSlot player2Slot;

    [Header("Palette Icons (center)")]
    [Tooltip("Icono arrastrable de teclado en la paleta central.")]
    [SerializeField] private DraggableDeviceIcon keyboardIcon;
    [Tooltip("Icono arrastrable de mando en la paleta central.")]
    [SerializeField] private DraggableDeviceIcon gamepadIcon;

    [Header("Slot Sprites")]
    [Tooltip("Sprite mostrado en un slot cuando se le asigna Teclado.")]
    [SerializeField] private Sprite keyboardSprite;
    [Tooltip("Sprite mostrado en un slot cuando se le asigna Mando.")]
    [SerializeField] private Sprite gamepadSprite;
    [Tooltip("Sprite por defecto del Slot 1 cuando estÃ¡ vacÃ­o.")]
    [SerializeField] private Sprite noneSprite1;
    [Tooltip("Sprite por defecto del Slot 2 cuando estÃ¡ vacÃ­o.")]
    [SerializeField] private Sprite noneSprite2;

    [Header("Palette Tints")]
    [Tooltip("Color del icono en la paleta cuando estÃ¡ disponible.")]
    [SerializeField] private Color paletteNormal = Color.white;
    [Tooltip("Color del icono en la paleta cuando no estÃ¡ disponible (ej. teclado ya en uso).")]
    [SerializeField] private Color paletteDisabled = new Color(0.5f, 0.5f, 0.5f, 1f);

    [Header("Duration UI")]
    [Tooltip("Slider para configurar la duraciÃ³n del partido.")]
    [SerializeField] private Slider durationSlider;
    [Tooltip("Texto que refleja el valor numÃ©rico de minutos.")]
    [SerializeField] private TMP_Text durationValueText;
    [Tooltip("DuraciÃ³n mÃ­nima configurable en minutos.")]
    [SerializeField] private int minMinutes = 2;
    [Tooltip("DuraciÃ³n mÃ¡xima configurable en minutos.")]
    [SerializeField] private int maxMinutes = 15;
    [Tooltip("Determina si el texto aÃ±ade el sufijo ' min'.")]
    [SerializeField] private bool showSuffixMin = true;

    [Header("Stage UI")]
    [Tooltip("Slider para recorrer los estadios disponibles.")]
    [SerializeField] private Slider stageSlider;
    [Tooltip("Imagen cruda que proyecta la captura en miniatura del estadio.")]
    [SerializeField] private RawImage stageImage;
    [Tooltip("Ãndice mÃ¡ximo por defecto para la selecciÃ³n de arena.")]
    [SerializeField] private int maxStageIndex = DefaultMaxStageIndex;

    [Header("Clickable Images")]
    [Tooltip("Imagen que actÃºa como botÃ³n de inicio (Launch1vs1LocalButton).")]
    [SerializeField] private Image launchImage;
    [Tooltip("Imagen que actÃºa como botÃ³n para volver al menÃº anterior.")]
    [SerializeField] private Image returnImage;

    [Header("Launch Visuals")]
    [Tooltip("Tinte del botÃ³n de inicio cuando los perifÃ©ricos estÃ¡n vÃ¡lidos.")]
    [SerializeField] private Color launchEnabledTint = Color.white;
    [Tooltip("Tinte del botÃ³n de inicio cuando faltan perifÃ©ricos por asignar.")]
    [SerializeField] private Color launchDisabledTint = new Color(0.5f, 0.5f, 0.5f, 1f);
    [Tooltip("Si es true, ambos jugadores deben tener un perifÃ©rico asignado para poder jugar.")]
    [SerializeField] private bool requireBothAssigned = true;

    /// <summary>Minutos seleccionados actualmente.</summary>
    public int SelectedMinutes { get; private set; } = 2;
    /// <summary>Ãndice de arena seleccionada actualmente.</summary>
    public int SelectedStageIndex { get; private set; }

    private MatchCreationController matchCreationController;
    private ArenaCatalog _arenaCatalog;
    private UIImageClick launchClick;
    private UIImageClick returnClick;
    private bool _suppressSliderEvents;

    /// <summary>
    /// Configura referencias, slots, sliders y vinculaciÃ³n de eventos de click.
    /// </summary>
    private void Awake()
    {
        matchCreationController = GetComponentInParent<MatchCreationController>(true);
        _arenaCatalog = ArenaCatalog.Load();
        TryAutoWireFromHierarchy();

        player1Slot.Initialize(this);
        player2Slot.Initialize(this);

        SetSlot(player1Slot, InputDeviceType.None);
        SetSlot(player2Slot, InputDeviceType.None);

        ConfigureDurationSlider();
        ConfigureStageSlider();

        SetKeyboardPaletteAvailable(true);
        SetGamepadPaletteAvailable(true);

        BindImageClicks();
        RefreshLaunchState();
    }

    /// <summary>
    /// Al reactivarse el panel, reconfigura valores iniciales de sliders y estado de lanzamiento.
    /// </summary>
    private void OnEnable()
    {
        ConfigureDurationSlider();
        ConfigureStageSlider();
        RefreshLaunchState();
    }

    /// <summary>
    /// Intenta asignar un perifÃ©rico a un slot objetivo.
    /// Controla la exclusividad: un teclado solo puede asignarse a un Ãºnico jugador a la vez.
    /// </summary>
    /// <param name="targetSlot">Slot que recibiÃ³ el dispositivo arrastrado.</param>
    /// <param name="device">Tipo de dispositivo arrastrado.</param>
    public void TryAssignDevice(InputSlot targetSlot, InputDeviceType device)
    {
        if (targetSlot == null) return;

        switch (device)
        {
            case InputDeviceType.Keyboard:
                AssignKeyboard(targetSlot);
                break;

            case InputDeviceType.Gamepad:
                AssignGamepad(targetSlot);
                break;
        }

        RefreshLaunchState();
    }

    /// <summary>
    /// Asigna el teclado al slot especificado. Si el otro jugador lo tenÃ­a, se lo retira.
    /// </summary>
    private void AssignKeyboard(InputSlot target)
    {
        SetSlot(target, InputDeviceType.Keyboard);

        var other = (target == player1Slot) ? player2Slot : player1Slot;
        if (other.Current == InputDeviceType.Keyboard)
            SetSlot(other, InputDeviceType.None);

        SetKeyboardPaletteAvailable(false);
    }

    /// <summary>
    /// Asigna un mando al slot especificado. Si el slot tenÃ­a teclado, libera el teclado para la paleta.
    /// </summary>
    private void AssignGamepad(InputSlot target)
    {
        bool targetHadKeyboard = target.Current == InputDeviceType.Keyboard;

        SetSlot(target, InputDeviceType.Gamepad);

        if (targetHadKeyboard)
        {
            bool anyKeyboard =
                player1Slot.Current == InputDeviceType.Keyboard ||
                player2Slot.Current == InputDeviceType.Keyboard;

            if (!anyKeyboard)
                SetKeyboardPaletteAvailable(true);
        }

        SetGamepadPaletteAvailable(true);
    }

    /// <summary>
    /// Aplica el dispositivo al slot y actualiza su representaciÃ³n visual.
    /// </summary>
    private void SetSlot(InputSlot slot, InputDeviceType device)
    {
        switch (device)
        {
            case InputDeviceType.Keyboard:
                slot.SetDevice(device, keyboardSprite);
                break;

            case InputDeviceType.Gamepad:
                slot.SetDevice(device, gamepadSprite);
                break;

            default:
                slot.SetDevice(InputDeviceType.None, GetNoneSpriteForSlot(slot));
                break;
        }
    }

    /// <summary>
    /// Devuelve el sprite representativo para un slot desocupado.
    /// </summary>
    private Sprite GetNoneSpriteForSlot(InputSlot slot)
    {
        if (slot == player1Slot)
            return noneSprite1 != null ? noneSprite1 : noneSprite2;
        if (slot == player2Slot)
            return noneSprite2 != null ? noneSprite2 : noneSprite1;
        return noneSprite1 != null ? noneSprite1 : noneSprite2;
    }

    /// <summary>
    /// Ajusta la disponibilidad del icono de teclado en la paleta central.
    /// </summary>
    private void SetKeyboardPaletteAvailable(bool available)
    {
        if (keyboardIcon == null) return;
        keyboardIcon.SetInteractable(available, available ? paletteNormal : paletteDisabled);
    }

    /// <summary>
    /// Ajusta la disponibilidad del icono de mando en la paleta central (siempre disponible para mÃºltiples mandos).
    /// </summary>
    private void SetGamepadPaletteAvailable(bool available)
    {
        if (gamepadIcon == null) return;
        gamepadIcon.SetInteractable(available, paletteNormal);
    }

    /// <summary>
    /// Configura los rangos y listeners del slider de duraciÃ³n de partido.
    /// </summary>
    private void ConfigureDurationSlider()
    {
        if (durationSlider == null) return;

        durationSlider.onValueChanged.RemoveListener(OnDurationChanged);

        durationSlider.minValue = minMinutes;
        durationSlider.maxValue = maxMinutes;
        durationSlider.wholeNumbers = true;

        _suppressSliderEvents = true;
        try
        {
            durationSlider.SetValueWithoutNotify(minMinutes);
        }
        finally
        {
            _suppressSliderEvents = false;
        }

        SelectedMinutes = minMinutes;
        durationSlider.onValueChanged.AddListener(OnDurationChanged);
        RefreshDurationValueText();
    }

    /// <summary>
    /// Callback al modificar el valor del slider de duraciÃ³n.
    /// </summary>
    private void OnDurationChanged(float value)
    {
        if (_suppressSliderEvents)
            return;

        SelectedMinutes = Mathf.RoundToInt(value);
        RefreshDurationValueText();
    }

    /// <summary>
    /// Actualiza el texto con los minutos seleccionados.
    /// </summary>
    private void RefreshDurationValueText()
    {
        if (durationValueText == null) return;

        durationValueText.text = showSuffixMin
            ? $"{SelectedMinutes} min"
            : SelectedMinutes.ToString();
    }

    /// <summary>
    /// Configura el slider de selecciÃ³n de estadio consultando el ArenaCatalog.
    /// </summary>
    private void ConfigureStageSlider()
    {
        if (_arenaCatalog == null)
            _arenaCatalog = ArenaCatalog.Load();

        int maxIndex = maxStageIndex;
        if (_arenaCatalog != null)
            maxIndex = Mathf.Min(maxStageIndex, _arenaCatalog.MaxEnabledIndex);

        if (stageSlider != null)
        {
            stageSlider.onValueChanged.RemoveListener(OnStageChanged);
            stageSlider.minValue = 0;
            stageSlider.maxValue = Mathf.Max(0, maxIndex);
            stageSlider.wholeNumbers = true;

            _suppressSliderEvents = true;
            try
            {
                stageSlider.SetValueWithoutNotify(0);
            }
            finally
            {
                _suppressSliderEvents = false;
            }

            stageSlider.onValueChanged.AddListener(OnStageChanged);
        }

        SelectedStageIndex = 0;
        ApplyStagePreview(SelectedStageIndex);
    }

    /// <summary>
    /// Callback al deslizar la selecciÃ³n de estadio.
    /// </summary>
    private void OnStageChanged(float value)
    {
        if (_suppressSliderEvents)
            return;

        SelectedStageIndex = Mathf.RoundToInt(value);
        ApplyStagePreview(SelectedStageIndex);
    }

    /// <summary>
    /// Carga y proyecta la textura en miniatura del estadio seleccionado.
    /// </summary>
    private void ApplyStagePreview(int stageIndex)
    {
        if (stageImage == null)
            return;

        if (_arenaCatalog == null)
            _arenaCatalog = ArenaCatalog.Load();

        Texture2D tex = _arenaCatalog != null
            ? _arenaCatalog.GetPreviewByIndex(stageIndex)
            : null;

        stageImage.texture = tex;
        stageImage.color = Color.white;
        stageImage.enabled = tex != null;
    }

    /// <summary>
    /// Resuelve el identificador de arena en texto segÃºn el catÃ¡logo.
    /// </summary>
    private string ResolveSelectedArenaId()
    {
        if (_arenaCatalog == null)
            _arenaCatalog = ArenaCatalog.Load();

        if (_arenaCatalog == null)
            return ArenaCatalog.DefaultArenaId;

        return _arenaCatalog.GetArenaIdByIndex(SelectedStageIndex);
    }

    /// <summary>
    /// Enlaza componentes UIImageClick en las imÃ¡genes de lanzar y retroceder.
    /// </summary>
    private void BindImageClicks()
    {
        if (launchImage != null)
        {
            launchImage.raycastTarget = true;

            launchClick = launchImage.GetComponent<UIImageClick>();
            if (launchClick == null) launchClick = launchImage.gameObject.AddComponent<UIImageClick>();

            launchClick.Bind(OnLaunchClicked);
        }

        if (returnImage != null)
        {
            returnImage.raycastTarget = true;

            returnClick = returnImage.GetComponent<UIImageClick>();
            if (returnClick == null) returnClick = returnImage.gameObject.AddComponent<UIImageClick>();

            returnClick.Bind(OnReturnClicked);
        }
    }

    /// <summary>
    /// AcciÃ³n de click en botÃ³n de retorno: delega en MatchCreationController.
    /// </summary>
    private void OnReturnClicked()
    {
        if (matchCreationController != null)
            matchCreationController.CloseInputSelectionPanel();
        else
            gameObject.SetActive(false);
    }

    /// <summary>
    /// Inicia la partida local 1 vs 1 empaquetando MatchConfig y llamando a SceneManager.
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// - Verifica CanLaunch(): ambos jugadores deben tener perifÃ©ricos.
    /// - Convierte InputDeviceType a PlayerInputType para el motor de juego.
    /// - Guarda la configuraciÃ³n en MatchConfigStore.Set(cfg) para que LocalMatchBootstrap la lea.
    /// - Llama a OnlineMatchReportEndPanelController.PreservePanelAcrossMatch() para asegurar la persistencia del panel de informe de partido.
    /// - Ejecuta SceneManager.LoadScene() cargando la escena de arena "Training2players".
    /// </summary>
    private void OnLaunchClicked()
    {
        if (!CanLaunch())
            return;

        string arenaId = ResolveSelectedArenaId();

        var cfg = new MatchConfig
        {
            sessionType = SessionType.Local,
            localMode = LocalMode.OneVsOne,
            arenaScene = "Training2players",
            arenaId = arenaId,
            matchDurationMinutes = SelectedMinutes,
            player1Input = Convert(player1Slot.Current),
            player2Input = Convert(player2Slot.Current)
        };

        MatchConfigStore.Set(cfg);

        CapsuleArena.UI.Networking.OnlineMatchReportEndPanelController.PreservePanelAcrossMatch();

        Debug.Log(
            $"[InputSelection] Loading '{cfg.arenaScene}' arenaId={cfg.arenaId} " +
            $"P1={cfg.player1Input} P2={cfg.player2Input} | {cfg.matchDurationMinutes} min");
        SceneManager.LoadScene(cfg.arenaScene);
    }

    /// <summary>
    /// Mapea el tipo de dispositivo de UI al tipo utilizado en el subsistema de input del jugador.
    /// </summary>
    private PlayerInputType Convert(InputDeviceType t)
    {
        return t switch
        {
            InputDeviceType.Keyboard => PlayerInputType.KeyboardMouse,
            InputDeviceType.Gamepad => PlayerInputType.Gamepad,
            _ => PlayerInputType.None
        };
    }

    /// <summary>
    /// Comprueba si se cumplen las condiciones para lanzar el encuentro local.
    /// </summary>
    private bool CanLaunch()
    {
        if (!requireBothAssigned) return true;

        bool p1Ok = player1Slot.Current != InputDeviceType.None;
        bool p2Ok = player2Slot.Current != InputDeviceType.None;

        return p1Ok && p2Ok;
    }

    /// <summary>
    /// Actualiza el color del botÃ³n de lanzar segÃºn si CanLaunch es vÃ¡lido.
    /// </summary>
    private void RefreshLaunchState()
    {
        bool enabled = CanLaunch();

        if (launchImage != null)
            launchImage.color = enabled ? launchEnabledTint : launchDisabledTint;
    }

    /// <summary>
    /// BÃºsqueda automÃ¡tica en la jerarquÃ­a de los sliders e imÃ¡genes si no se asignaron en Inspector.
    /// </summary>
    private void TryAutoWireFromHierarchy()
    {
        var root = transform;

        if (durationSlider == null)
        {
            var t = FindDeepChild(root, "GameDurationSlider");
            if (t != null)
                durationSlider = t.GetComponent<Slider>();
        }

        if (durationValueText == null)
        {
            var t = FindDeepChild(root, "GameDurationSliderText");
            if (t != null)
                durationValueText = t.GetComponent<TMP_Text>();
        }

        if (stageSlider == null)
        {
            var t = FindDeepChild(root, "GameStageSlider");
            if (t != null)
                stageSlider = t.GetComponent<Slider>();
        }

        if (stageImage == null)
        {
            var t = FindDeepChild(root, "GameStageImage");
            if (t != null)
                stageImage = t.GetComponent<RawImage>();
        }
    }

    /// <summary>
    /// BÃºsqueda en profundidad por nombre de Transform hijo.
    /// </summary>
    private static Transform FindDeepChild(Transform parent, string exactName)
    {
        if (parent == null || string.IsNullOrEmpty(exactName))
            return null;

        if (parent.name == exactName)
            return parent;

        for (int i = 0; i < parent.childCount; i++)
        {
            var found = FindDeepChild(parent.GetChild(i), exactName);
            if (found != null)
                return found;
        }

        return null;
    }
}