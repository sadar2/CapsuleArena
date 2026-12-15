using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// PROPÓSITO:
/// Recorre las escenas en juego y añade UIHoverScaleAndPressTintLegacy a los controles
/// que se pulsan (Button, Toggle, Dropdown, imágenes con UIImageClick o ModeOptionClick,
/// y gráficos con EventTrigger de clic) cuando todavía no tienen animación de hover.
/// Así el mismo crecimiento al pasar el ratón cubre menús, paneles creados en código
/// y botones que aparecen al abrir un panel.
///
/// DÓNDE SE COLOCA (UNITY):
/// No se asigna a mano. Se crea solo al entrar en Play mediante RuntimeInitializeOnLoadMethod
/// y persiste entre escenas.
///
/// DEPENDENCIAS:
/// - UIHoverScaleAndPressTintLegacy: efecto que se añade.
/// - UIArcadeButtonFX: si ya está en el objeto, no se duplica la animación. Si conviven los dos,
///   se apaga el arcade para que un solo script controle la escala.
/// No se aplica a Slider, Scrollbar, campos de texto ni Joystick.
/// </summary>
public sealed class UIHoverScaleBinder : MonoBehaviour
{
    /// <summary>
    /// Arranca el aplicador una vez por sesión de juego, después de cargar la primera escena.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject(nameof(UIHoverScaleBinder));
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<UIHoverScaleBinder>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        Scan();
        StartCoroutine(ScanLoop());
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Scan();
    }

    /// <summary>
    /// Repite el barrido para alcanzar botones que los paneles crean al abrirse.
    /// </summary>
    private IEnumerator ScanLoop()
    {
        var wait = new WaitForSecondsRealtime(0.5f);
        while (true)
        {
            yield return wait;
            Scan();
        }
    }

    private void Scan()
    {
        var selectables = FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var imageClicks = FindObjectsByType<UIImageClick>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var modeOptions = FindObjectsByType<ModeOptionClick>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var triggers = FindObjectsByType<EventTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < selectables.Length; i++)
        {
            var selectable = selectables[i];
            if (selectable == null)
                continue;
            if (selectable is Slider || selectable is Scrollbar || selectable is InputField)
                continue;
            if (selectable is not Button && selectable is not Toggle && selectable is not Dropdown)
                continue;

            ApplySelectable(selectable);
        }

        var dropdowns = FindObjectsByType<TMP_Dropdown>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < dropdowns.Length; i++)
            ApplySelectable(dropdowns[i]);

        for (int i = 0; i < imageClicks.Length; i++)
        {
            if (imageClicks[i] != null)
                ApplyTo(imageClicks[i].gameObject);
        }

        for (int i = 0; i < modeOptions.Length; i++)
        {
            if (modeOptions[i] != null)
                ApplyTo(modeOptions[i].gameObject);
        }

        var musicSwitches = FindObjectsByType<CapsuleArena.UI.Audio.MusicSwitchButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < musicSwitches.Length; i++)
        {
            var music = musicSwitches[i];
            if (music == null)
                continue;

            var graphic = music.GetComponent<Graphic>();
            if (graphic == null)
                graphic = music.GetComponentInChildren<Graphic>(true);
            ApplyTo(graphic != null ? graphic.gameObject : music.gameObject);
        }

        for (int i = 0; i < triggers.Length; i++)
        {
            var trigger = triggers[i];
            if (trigger == null || !HasClickOrPress(trigger))
                continue;
            ApplyTo(trigger.gameObject);
        }
    }

    private static void ApplySelectable(Selectable selectable)
    {
        if (selectable == null)
            return;

        var go = selectable.gameObject;
        if (go.GetComponent<Graphic>() != null)
        {
            ApplyTo(go);
            return;
        }

        if (selectable.targetGraphic != null)
            ApplyTo(selectable.targetGraphic.gameObject);
    }

    /// <summary>
    /// Añade el hover si el objeto es un gráfico clicable y ningún padre lo anima ya.
    /// </summary>
    public static void ApplyTo(GameObject go)
    {
        if (go == null || IsExcluded(go.transform) || AncestorAlreadyAnimates(go.transform))
            return;

        var hovers = go.GetComponents<UIHoverScaleAndPressTintLegacy>();
        var arcade = go.GetComponent<UIArcadeButtonFX>();

        if (hovers.Length > 0)
        {
            for (int i = 1; i < hovers.Length; i++)
                hovers[i].enabled = false;

            if (arcade != null)
                arcade.enabled = false;
            return;
        }

        if (arcade != null)
            return;

        if (go.GetComponent<Graphic>() == null)
            return;

        go.AddComponent<UIHoverScaleAndPressTintLegacy>();
    }

    private static bool HasClickOrPress(EventTrigger trigger)
    {
        var entries = trigger.triggers;
        for (int i = 0; i < entries.Count; i++)
        {
            var id = entries[i].eventID;
            if (id == EventTriggerType.PointerClick || id == EventTriggerType.PointerDown)
                return true;
        }

        return false;
    }

    private static bool IsExcluded(Transform t)
    {
        if (t.GetComponentInParent<Slider>(true) != null)
            return true;
        if (t.GetComponentInParent<Scrollbar>(true) != null)
            return true;
        if (t.GetComponentInParent<InputField>(true) != null)
            return true;
        if (t.GetComponentInParent<TMP_InputField>(true) != null)
            return true;
        if (t.GetComponentInParent<Joystick>(true) != null)
            return true;
        return false;
    }

    private static bool AncestorAlreadyAnimates(Transform t)
    {
        var parent = t.parent;
        while (parent != null)
        {
            if (parent.GetComponent<UIHoverScaleAndPressTintLegacy>() != null)
                return true;
            if (parent.GetComponent<UIArcadeButtonFX>() != null)
                return true;
            parent = parent.parent;
        }

        return false;
    }
}
