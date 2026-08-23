using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using Gameplay.Match.Arenas;

public class InputSelectionController : MonoBehaviour
{
    private const int DefaultMaxStageIndex = 2;

    [Header("Slots")]
    [SerializeField] private InputSlot player1Slot;
    [SerializeField] private InputSlot player2Slot;

    [Header("Palette Icons (center)")]
    [SerializeField] private DraggableDeviceIcon keyboardIcon;
    [SerializeField] private DraggableDeviceIcon gamepadIcon;

    [Header("Slot Sprites")]
    [SerializeField] private Sprite keyboardSprite;
    [SerializeField] private Sprite gamepadSprite;
    [SerializeField] private Sprite noneSprite1;
    [SerializeField] private Sprite noneSprite2;

    [Header("Palette Tints")]
    [SerializeField] private Color paletteNormal = Color.white;
    [SerializeField] private Color paletteDisabled = new Color(0.5f, 0.5f, 0.5f, 1f);

    [Header("Duration UI")]
    [SerializeField] private Slider durationSlider;
    [Tooltip("GameDurationSliderText: muestra el valor actual del slider (minutos).")]
    [SerializeField] private TMP_Text durationValueText;
    [SerializeField] private int minMinutes = 2;
    [SerializeField] private int maxMinutes = 15;
    [SerializeField] private bool showSuffixMin = true; // "2 min" vs "2"

    [Header("Stage UI")]
    [SerializeField] private Slider stageSlider;
    [SerializeField] private RawImage stageImage;
    [SerializeField] private int maxStageIndex = DefaultMaxStageIndex;

    [Header("Clickable Images")]
    [SerializeField] private Image launchImage;              // Launch1vs1LocalButton (Image)
    [SerializeField] private Image returnImage;              // ReturnPanelInputButton (Image)

    [Header("Launch Visuals")]
    [SerializeField] private Color launchEnabledTint = Color.white;
    [SerializeField] private Color launchDisabledTint = new Color(0.5f, 0.5f, 0.5f, 1f);
    [SerializeField] private bool requireBothAssigned = true;

    public int SelectedMinutes { get; private set; } = 2;
    public int SelectedStageIndex { get; private set; }

    private MatchCreationController matchCreationController;
    private ArenaCatalog _arenaCatalog;
    private UIImageClick launchClick;
    private UIImageClick returnClick;
    private bool _suppressSliderEvents;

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

    private void OnEnable()
    {
        ConfigureDurationSlider();
        ConfigureStageSlider();
        RefreshLaunchState();
    }

    // ---------------- Drag & Drop API (called by InputSlot) ----------------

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

    private void AssignKeyboard(InputSlot target)
    {
        SetSlot(target, InputDeviceType.Keyboard);

        var other = (target == player1Slot) ? player2Slot : player1Slot;
        if (other.Current == InputDeviceType.Keyboard)
            SetSlot(other, InputDeviceType.None);

        SetKeyboardPaletteAvailable(false);
    }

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

    private Sprite GetNoneSpriteForSlot(InputSlot slot)
    {
        if (slot == player1Slot)
            return noneSprite1 != null ? noneSprite1 : noneSprite2;
        if (slot == player2Slot)
            return noneSprite2 != null ? noneSprite2 : noneSprite1;
        return noneSprite1 != null ? noneSprite1 : noneSprite2;
    }

    private void SetKeyboardPaletteAvailable(bool available)
    {
        if (keyboardIcon == null) return;
        keyboardIcon.SetInteractable(available, available ? paletteNormal : paletteDisabled);
    }

    private void SetGamepadPaletteAvailable(bool available)
    {
        if (gamepadIcon == null) return;
        gamepadIcon.SetInteractable(available, paletteNormal);
    }

    // ---------------- Duration slider ----------------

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

    private void OnDurationChanged(float value)
    {
        if (_suppressSliderEvents)
            return;

        SelectedMinutes = Mathf.RoundToInt(value);
        RefreshDurationValueText();
    }

    private void RefreshDurationValueText()
    {
        if (durationValueText == null) return;

        durationValueText.text = showSuffixMin
            ? $"{SelectedMinutes} min"
            : SelectedMinutes.ToString();
    }

    // ---------------- Stage slider ----------------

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

    private void OnStageChanged(float value)
    {
        if (_suppressSliderEvents)
            return;

        SelectedStageIndex = Mathf.RoundToInt(value);
        ApplyStagePreview(SelectedStageIndex);
    }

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

    private string ResolveSelectedArenaId()
    {
        if (_arenaCatalog == null)
            _arenaCatalog = ArenaCatalog.Load();

        if (_arenaCatalog == null)
            return ArenaCatalog.DefaultArenaId;

        return _arenaCatalog.GetArenaIdByIndex(SelectedStageIndex);
    }

    // ---------------- Image clicks ----------------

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

    private void OnReturnClicked()
    {
        if (matchCreationController != null)
            matchCreationController.CloseInputSelectionPanel();
        else
            gameObject.SetActive(false);
    }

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

    private PlayerInputType Convert(InputDeviceType t)
    {
        return t switch
        {
            InputDeviceType.Keyboard => PlayerInputType.KeyboardMouse,
            InputDeviceType.Gamepad => PlayerInputType.Gamepad,
            _ => PlayerInputType.None
        };
    }

    private bool CanLaunch()
    {
        if (!requireBothAssigned) return true;

        bool p1Ok = player1Slot.Current != InputDeviceType.None;
        bool p2Ok = player2Slot.Current != InputDeviceType.None;

        return p1Ok && p2Ok;
    }

    private void RefreshLaunchState()
    {
        bool enabled = CanLaunch();

        if (launchImage != null)
            launchImage.color = enabled ? launchEnabledTint : launchDisabledTint;
    }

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
