using System.Collections;
using Gameplay.Match.Hazards;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(PlayerMotor))]
public sealed class PlayerCrosshair : MonoBehaviour
{
    private const float Size = 48f;

    private Camera _cam;
    private RectTransform _canvasRect;
    private RectTransform _crosshairRect;
    private bool _built;

    private void Start()
    {
        StartCoroutine(BuildWhenReady());
    }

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

    private void OnDestroy()
    {
        if (_canvasRect != null)
            Destroy(_canvasRect.gameObject);
    }
}
