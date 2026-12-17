using System.Collections;
using Gameplay.Match.Hazards;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PROPÓSITO:
/// Generación e instanciación en tiempo de ejecución de la retícula de apuntado (Crosshair UI)
/// para el jugador local. Calcula la proyección de pantalla centrada en la cámara del jugador
/// y gestiona el ciclo de vida del Canvas overlay dedicado sin ensuciar la jerarquía de los proxies remotos.
///
/// DÓNDE SE COLOCA (UNITY):
/// Adjunto al GameObject raíz del prefab del jugador (<c>Player_Red.prefab</c>, <c>Player_Blue.prefab</c>).
/// Requiere la presencia de <see cref="PlayerMotor"/> en el mismo objeto.
///
/// DEPENDENCIAS E INSPECTOR:
/// - <see cref="PlayerMotor"/>: Componente requerido por atributo.
/// - <see cref="NetworkObject"/>: Verificado en runtime; si el jugador pertenece a un rival remoto
///   en red (<c>!net.IsOwner</c>), la construcción se aborta para evitar superposición de retículas.
/// - <see cref="HazardVfxCatalog"/>: ScriptableObject cargado desde recursos vía <see cref="HazardVfxCatalog.Load"/>
///   para suministrar la textura visual de la retícula (<see cref="HazardVfxCatalog.crosshair"/>).
/// - Jerarquía interna: Busca recursivamente una <see cref="Camera"/> hija habilitada.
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
    /// Inicia la corrutina asíncrona de espera y ensamblado de la retícula.
    /// </summary>
    private void Start()
    {
        StartCoroutine(BuildWhenReady());
    }

    /// <summary>
    /// Corrutina de sincronización previa al ensamblado del HUD de apuntado.
    ///
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// 1. Espera a que el <see cref="NetworkObject"/> local se haya spawneado en la sesión de red.
    /// 2. Si el objeto no es propiedad del cliente local (<c>!net.IsOwner</c>), finaliza inmediatamente
    ///    para no generar una retícula en clientes que observan a otros jugadores.
    /// 3. Sondea la jerarquía hija en busca de la <see cref="Camera"/> activa asignada a este jugador.
    /// 4. Una vez validada la cámara, invoca <see cref="Build"/> para instanciar los componentes gráficos.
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
    /// Mantiene la posición de la retícula alineada con el centro exacto del viewport de la cámara en pantalla.
    /// Ejecuta en LateUpdate para reflejar cualquier traslación o sacudida de la cámara calculada en el frame.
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
    /// Instancia programáticamente el árbol de objetos UI (Canvas independiente, CanvasScaler y RawImage).
    /// 
    /// FLUJO Y POR QUÃ‰ LLAMA A OTROS:
    /// - Consulta <see cref="HazardVfxCatalog.Load"/> para extraer el recurso gráfico configurado en el proyecto.
    /// - Si la textura no existe, aborta sin instanciar para evitar elementos visuales vacíos en blanco.
    /// - Configura el canvas en modo ScreenSpaceOverlay con orden 50 y escala dinámica a 1080p.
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
    /// Destruye el Canvas generado dinámicamente cuando el jugador es destruido o despawneado.
    /// </summary>
    private void OnDestroy()
    {
        if (_canvasRect != null)
            Destroy(_canvasRect.gameObject);
    }
}