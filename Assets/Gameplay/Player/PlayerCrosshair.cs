using System.Collections;
using Gameplay.Match.Hazards;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PROPÃ“SITO:
/// GeneraciÃ³n e instanciaciÃ³n en tiempo de ejecuciÃ³n de la retÃ­cula de apuntado (Crosshair UI)
/// para el jugador local. Calcula la proyecciÃ³n de pantalla centrada en la cÃ¡mara del jugador
/// y gestiona el ciclo de vida del Canvas overlay dedicado sin ensuciar la jerarquÃ­a de los proxies remotos.
///
/// DÃ“NDE SE COLOCA (UNITY):
/// Adjunto al GameObject raÃ­z del prefab del jugador (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
/// Requiere la presencia de <see cref="PlayerMotor"/> en el mismo objeto.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="PlayerMotor"/>: Componente requerido por atributo.
/// - <see cref="NetworkObject"/>: Verificado en runtime; si el jugador pertenece a un rival remoto
///   en red (<c>!net.IsOwner</c>), la construcciÃ³n se aborta para evitar superposiciÃ³n de retÃ­culas.
/// - <see cref="HazardVfxCatalog"/>: ScriptableObject cargado desde recursos vÃ­a <see cref="HazardVfxCatalog.Load"/>
///   para suministrar la textura visual de la retÃ­cula (<see cref="HazardVfxCatalog.crosshair"/>).
/// - JerarquÃ­a interna: Busca recursivamente una <see cref="Camera"/> hija habilitada.
/// </summary>
[RequireComponent(typeof(PlayerMotor))]
public sealed class PlayerCrosshair : MonoBehaviour
{
    private const float Size = 48f;

    private Camera _cam;
    private RectTransform _canvasRect;
    private RectTransform _crosshairRect;
    private bool _built;

    /// <summary>
    /// Inicia la corrutina asÃ­ncrona de espera y ensamblado de la retÃ­cula.
    /// </summary>
    private void Start()
    {
        StartCoroutine(BuildWhenReady());
    }

    /// <summary>
    /// Corrutina de sincronizaciÃ³n previa al ensamblado del HUD de apuntado.
    ///
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// 1. Espera a que el <see cref="NetworkObject"/> local se haya spawneado en la sesiÃ³n de red.
    /// 2. Si el objeto no es propiedad del cliente local (<c>!net.IsOwner</c>), finaliza inmediatamente
    ///    para no generar una retÃ­cula en clientes que observan a otros jugadores.
    /// 3. Sondea la jerarquÃ­a hija en busca de la <see cref="Camera"/> activa asignada a este jugador.
    /// 4. Una vez validada la cÃ¡mara, invoca <see cref="Build"/> para instanciar los componentes grÃ¡ficos.
    /// </summary>
    private IEnumerator BuildWhenReady()
    {
        var net = GetComponent<NetworkObject>();
        float timeout = 3f;
        while (net != null && !net.IsSpawned && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (net != null && net.IsSpawned && !net.IsOwner)
            yield break;

        timeout = 2f;
        while (timeout > 0f)
        {
            _cam = GetComponentInChildren<Camera>(true);
            if (_cam != null && _cam.enabled && _cam.gameObject.activeInHierarchy)
                break;
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (_cam == null || !_cam.enabled)
            yield break;

        Build();
    }

    /// <summary>
    /// Mantiene la posiciÃ³n de la retÃ­cula alineada con el centro exacto del viewport de la cÃ¡mara en pantalla.
    /// Ejecuta en LateUpdate para reflejar cualquier traslaciÃ³n o sacudida de la cÃ¡mara calculada en el frame.
    /// </summary>
    private void LateUpdate()
    {
        if (!_built || _cam == null || _canvasRect == null || _crosshairRect == null)
            return;
        if (!_cam.enabled || !_cam.gameObject.activeInHierarchy)
            return;

        Rect pixel = _cam.pixelRect;
        Vector2 screen = new Vector2(pixel.x + pixel.width * 0.5f, pixel.y + pixel.height * 0.5f);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRect, screen, null, out Vector2 local))
            _crosshairRect.anchoredPosition = local;
    }

    /// <summary>
    /// Instancia programÃ¡ticamente el Ã¡rbol de objetos UI (Canvas independiente, CanvasScaler y RawImage).
    /// 
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// - Consulta <see cref="HazardVfxCatalog.Load"/> para extraer el recurso grÃ¡fico configurado en el proyecto.
    /// - Si la textura no existe, aborta sin instanciar para evitar elementos visuales vacÃ­os en blanco.
    /// - Configura el canvas en modo ScreenSpaceOverlay con orden 50 y escala dinÃ¡mica a 1080p.
    /// </summary>
    private void Build()
    {
        if (_built)
            return;

        var catalog = HazardVfxCatalog.Load();
        Texture tex = catalog != null ? catalog.crosshair : null;
        if (tex == null)
            return;

        var canvasGo = new GameObject("CrosshairCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(null, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _canvasRect = canvasGo.GetComponent<RectTransform>();

        var imgGo = new GameObject("Crosshair", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        imgGo.transform.SetParent(canvasGo.transform, false);
        _crosshairRect = imgGo.GetComponent<RectTransform>();
        _crosshairRect.anchorMin = new Vector2(0.5f, 0.5f);
        _crosshairRect.anchorMax = new Vector2(0.5f, 0.5f);
        _crosshairRect.pivot = new Vector2(0.5f, 0.5f);
        _crosshairRect.sizeDelta = new Vector2(Size, Size);

        var raw = imgGo.GetComponent<RawImage>();
        raw.texture = tex;
        raw.raycastTarget = false;
        raw.color = Color.white;

        _built = true;
    }

    /// <summary>
    /// Destruye el Canvas generado dinÃ¡micamente cuando el jugador es destruido o despawneado.
    /// </summary>
    private void OnDestroy()
    {
        if (_canvasRect != null)
            Destroy(_canvasRect.gameObject);
    }
}