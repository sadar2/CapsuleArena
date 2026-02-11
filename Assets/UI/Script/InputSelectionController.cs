using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;

public class InputSelectionController : MonoBehaviour
{
    [Header("Slots")]
    [SerializeField] private InputSlot player1Slot;
    [SerializeField] private InputSlot player2Slot;

    [Header("Palette Icons (center)")]
    [SerializeField] private DraggableDeviceIcon keyboardIcon;
    [SerializeField] private DraggableDeviceIcon gamepadIcon;

    [Header("Slot Sprites")]
    [SerializeField] private Sprite keyboardSprite;
    [SerializeField] private Sprite gamepadSprite;
    [SerializeField] private Sprite noneSprite;

    [Header("Palette Tints")]
    [SerializeField] private Color paletteNormal = Color.white;
    [SerializeField] private Color paletteDisabled = new Color(0.5f, 0.5f, 0.5f, 1f);

    [Header("Duration UI")]
    [SerializeField] private Slider durationSlider;
    [Tooltip("TextDurationMin: muestra el valor actual del slider (minutos).")]
    [SerializeField] private TMP_Text durationValueText;
    [SerializeField] private int minMinutes = 2;
    [SerializeField] private int maxMinutes = 15;
    [SerializeField] private bool showSuffixMin = true; // "2 min" vs "2"

    [Header("Clickable Images")]
    [SerializeField] private Image launchImage;              // Launch1vs1LocalButton (Image)
    [SerializeField] private Image returnImage;              // ReturnPanelInputButton (Image)

    [Header("Launch Visuals")]
    [SerializeField] private Color launchEnabledTint = Color.white;
    [SerializeField] private Color launchDisabledTint = new Color(0.5f, 0.5f, 0.5f, 1f);
    [SerializeField] private bool requireBothAssigned = true;

    public int SelectedMinutes { get; private set; } = 2;

    private MatchCreationController matchCreationController;
    private UIImageClick launchClick;
    private UIImageClick returnClick;

    private void Awake()
    {
        // Encontrar MatchCreationController (está en el padre PanelGameCreation)
        matchCreationController = GetComponentInParent<MatchCreationController>(true);

        // Slots
        player1Slot.Initialize(this);
        player2Slot.Initialize(this);

        SetSlot(player1Slot, InputDeviceType.None);
        SetSlot(player2Slot, InputDeviceType.None);

        // Slider 2..15 enteros, default 2
        ConfigureDurationSlider();

        // Palette
        SetKeyboardPaletteAvailable(true);
        SetGamepadPaletteAvailable(true);

        // Clickables (solo Images)
        BindImageClicks();

        RefreshLaunchState();
    }

    private void OnEnable()
    {
        // Cada vez que se abre, default 2 minutos (tal como pides)
        ConfigureDurationSlider();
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

        // Keyboard único: liberar el otro slot si tenía keyboard
        var other = (target == player1Slot) ? player2Slot : player1Slot;
        if (other.Current == InputDeviceType.Keyboard)
            SetSlot(other, InputDeviceType.None);

        // Keyboard asignado -> icono central bloqueado/oscurecido
        SetKeyboardPaletteAvailable(false);
    }

    private void AssignGamepad(InputSlot target)
    {
        bool targetHadKeyboard = target.Current == InputDeviceType.Keyboard;

        SetSlot(target, InputDeviceType.Gamepad);

        // Si se sustituyó el teclado, liberarlo (teclado vuelve a estar disponible)
        if (targetHadKeyboard)
        {
            bool anyKeyboard =
                player1Slot.Current == InputDeviceType.Keyboard ||
                player2Slot.Current == InputDeviceType.Keyboard;

            if (!anyKeyboard)
                SetKeyboardPaletteAvailable(true);
        }

        // Gamepad siempre disponible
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
                slot.SetDevice(InputDeviceType.None, noneSprite);
                break;
        }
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

    // ---------------- Slider ----------------

    private void ConfigureDurationSlider()
    {
        if (durationSlider == null) return;

        durationSlider.onValueChanged.RemoveListener(OnDurationChanged);

        durationSlider.minValue = minMinutes;
        durationSlider.maxValue = maxMinutes;
        durationSlider.wholeNumbers = true;

        durationSlider.value = minMinutes;
        SelectedMinutes = minMinutes;

        durationSlider.onValueChanged.AddListener(OnDurationChanged);

        RefreshDurationValueText();
    }

    private void OnDurationChanged(float value)
    {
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
        // Vuelve al panel anterior (MatchCreationController gestiona blocker/visibilidad)
        if (matchCreationController != null)
            matchCreationController.CloseInputSelectionPanel();
        else
            gameObject.SetActive(false);
    }

    private void OnLaunchClicked()
    {
        if (!CanLaunch())
            return;

        var cfg = new MatchConfig
        {
            sessionType = SessionType.Local,
            localMode = LocalMode.OneVsOne,
            arenaScene = "Training2players",
            arenaId = "Default",
            matchDurationMinutes = SelectedMinutes,
            player1Input = Convert(player1Slot.Current),
            player2Input = Convert(player2Slot.Current)
        };

        MatchConfigStore.Set(cfg);

        Debug.Log($"[InputSelection] Loading '{cfg.arenaScene}' | P1={cfg.player1Input} P2={cfg.player2Input} | {cfg.matchDurationMinutes} min");
        SceneManager.LoadScene(cfg.arenaScene);
        //SceneManager.LoadScene(1);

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
}
