using System.Collections.Generic;
using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.Core.Platform;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CapsuleArena.UI.Networking;

namespace CapsuleArena.UI.Mobile
{
    /// <summary>
    /// Sistema de controles táctiles para móvil (Android online exclusivamente).
    /// Usa NetworkObject.IsOwner como criterio PRIMARIO para identificar al jugador local.
    /// Cachea la referencia al handler una vez por frame para evitar inconsistencias.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MobileTouchControls : MonoBehaviour
    {        private const int SortOrder = 5600;

        [Header("Config")]
        [SerializeField] private float cameraStickSensitivity = 1f;
        [SerializeField] private float cameraVerticalDampen = 0.55f;
        [SerializeField] private float sprintThreshold = 0.75f;
        [SerializeField] private bool forceShowInEditor = false;

        private Canvas _canvas;
        private Joystick _joystickLeft;
        private Joystick _joystickRight;
        private bool _built;
        private bool _resolved; // true si ResolveComponents ya fue llamado

        // Handler cacheado por frame — se resuelve UNA vez en Update y se reutiliza
        private PlayerInputHandler _cachedHandler;
        private int _cachedHandlerFrame = -1;

        // Estado de botones manejado por EventTriggers
        private bool _jumpHeld;
        private bool _lightHeld;
        private bool _strongHeld;
        
        // Dash vars
        private bool _wasJoyLeftNeutral = true;
        private float _lastLeftTapTime = -999f;
        private float _lastRightTapTime = -999f;

        // ─── Singleton bootstrap ───

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            MobilePlay.ApplyLandscapeLock();
            EnsureInstance();
        }

        public static MobileTouchControls EnsureInstance()
        {
            var existing = FindFirstObjectByType<MobileTouchControls>(FindObjectsInactive.Include);
            if (existing != null) return existing;

            var go = new GameObject("MobileTouchControls");
            DontDestroyOnLoad(go);
            return go.AddComponent<MobileTouchControls>();
        }

        private void Awake()
        {
            MobilePlay.ApplyLandscapeLock();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            MobilePlay.ApplyLandscapeLock();
            _canvas = null;
            _built = false;
            _resolved = false;
            _joystickLeft = null;
            _joystickRight = null;
            _cachedHandler = null;
            _cachedHandlerFrame = -1;
        }

        // ─── Identificación del jugador local ───

        /// <summary>
        /// Devuelve el PlayerInputHandler del jugador local, cacheado por frame.
        /// Usa NetworkObject.IsOwner como criterio primario, infalible en Netcode.
        /// </summary>
        private PlayerInputHandler GetLocalHandler()
        {
            if (_cachedHandlerFrame == Time.frameCount)
                return _cachedHandler;

            _cachedHandler = ResolveLocalHandler();
            _cachedHandlerFrame = Time.frameCount;
            return _cachedHandler;
        }

        private static PlayerInputHandler ResolveLocalHandler()
        {
            var nm = NetworkManager.Singleton;
            ulong localClientId = nm != null ? nm.LocalClientId : 999;

            var handlers = FindObjectsByType<PlayerInputHandler>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            if (Time.frameCount % 300 == 0) // Log cada ~5 segundos a 60fps
            {
                Debug.Log($"[MobileTouchControls] ResolveLocalHandler: LocalClientId={localClientId}, handlers encontrados={handlers.Length}");
            }

            PlayerInputHandler result = null;

            for (int i = 0; i < handlers.Length; i++)
            {
                var h = handlers[i];
                if (h == null) continue;

                var net = h.GetComponentInParent<NetworkObject>();
                if (net == null) continue;

                bool spawned = net.IsSpawned;
                bool owner = net.IsOwner;
                ulong ownerClientId = spawned ? net.OwnerClientId : 999;

                if (Time.frameCount % 300 == 0)
                {
                    Debug.Log($"[MobileTouchControls]   handler[{i}] '{h.gameObject.name}': Spawned={spawned} IsOwner={owner} OwnerClientId={ownerClientId} LocalClientId={localClientId}");
                }

                if (spawned && owner && result == null)
                {
                    result = h;
                }
            }

            return result;
        }

        // ─── Visibilidad ───

        private bool IsPlatformAndSessionAllowed()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return false;

#if UNITY_EDITOR
            // Apagado forzoso en el Editor de PC para evitar que cruce con el teclado/ratón.
            // (Si necesitas probar táctil en PC en el futuro, cambia este 'false' por 'true').
            return false;
#elif UNITY_ANDROID || UNITY_IOS
            return true;
#else
            return false;
#endif
        }

        private static bool IsEndGameReportVisible()
        {
            var panel = FindFirstObjectByType<OnlineMatchReportEndPanelController>(FindObjectsInactive.Include);
            return panel != null && panel.IsOpen;
        }

        // ─── Update principal ───

        private void Update()
        {
            bool isAllowed = IsPlatformAndSessionAllowed();
            var handler = GetLocalHandler();
            bool isEndGame = IsEndGameReportVisible();
            bool show = isAllowed && handler != null && !isEndGame;

            // Resolver HUD si existe en la escena pero aún no lo hemos enlazado
            if (_canvas == null && !_built)
            {
                var existingHud = GameObject.Find("MobileControlsHUD");
                if (existingHud != null)
                {
                    _canvas = existingHud.GetComponent<Canvas>()
                           ?? existingHud.GetComponentInParent<Canvas>()
                           ?? existingHud.GetComponentInChildren<Canvas>();
                    if (_canvas != null)
                    {
                        _built = true;
                        if (!_resolved) ResolveComponents(existingHud.transform);
                    }
                }
            }

            if (show && !_built)
                BuildHud();

            if (_canvas != null && _canvas.gameObject.activeSelf != show)
                _canvas.gameObject.SetActive(show);

            if (!show)
            {
                if (handler != null)
                {
                    handler.IsDrivenByMobile = false;
                    handler.ClearTouchMove();
                    handler.SetTouchSprint(false);
                    handler.SetTouchHitLightHeld(false);
                    handler.SetTouchHitStrongHeld(false);
                    handler.SetTouchJumpHeld(false);
                    handler.ClearLook();
                }
                return;
            }

            PollInputs(handler);
        }

        // ─── Construcción del HUD ───

        private void BuildHud()
        {
            _built = true;
            EnsureEventSystem();

            GameObject hudInstance = null;
            var existingHud = GameObject.Find("MobileControlsHUD");
            if (existingHud != null && existingHud.GetComponentInParent<Canvas>() != null)
                hudInstance = existingHud;
            else
            {
                GameObject prefab = null;
#if UNITY_EDITOR
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/MobileControlsHUD.prefab");
#endif
                if (prefab == null) prefab = Resources.Load<GameObject>("UI/MobileControlsHUD");
                if (prefab == null)
                {
                    Debug.LogError("[MobileTouchControls] No se encontro MobileControlsHUD.prefab");
                    return;
                }
                hudInstance = Instantiate(prefab, transform);
                hudInstance.name = "MobileControlsHUD";
            }

            _canvas = hudInstance.GetComponent<Canvas>()
                   ?? hudInstance.GetComponentInParent<Canvas>()
                   ?? hudInstance.GetComponentInChildren<Canvas>();
            if (_canvas != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = SortOrder;
                var images = hudInstance.GetComponentsInChildren<Image>(true);
                foreach (var img in images)
                {
                    if (img.color.a <= 0.01f) img.raycastTarget = false;
                }
            }

            if (!_resolved) ResolveComponents(hudInstance.transform);
        }

        private static void EnsureEventSystem()
        {
            var es = EventSystem.current ?? Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                var esGo = new GameObject("EventSystem");
                es = esGo.AddComponent<EventSystem>();
                esGo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                DontDestroyOnLoad(esGo);
            }
            else if (es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
            {
                es.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
        }

        // ─── Enlace de componentes del HUD ───

        private void ResolveComponents(Transform root)
        {
            _resolved = true;

            _joystickLeft = FindChildByName(root, "FixedJoystickLeft")?.GetComponent<Joystick>();
            _joystickRight = FindChildByName(root, "FixedJoystickRight")?.GetComponent<Joystick>();

            // --- RESTORE V14.1 ANCHOR/POSITION FIX ---
            if (_joystickLeft != null)
            {
                var rect = _joystickLeft.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.gameObject.SetActive(true);
                    rect.localScale = Vector3.one;
                    Vector3 lp = rect.localPosition;
                    lp.z = 0f;
                    rect.localPosition = lp;

                    if (rect.anchoredPosition.y < 0f || rect.anchoredPosition.x > 600f)
                    {
                        rect.anchorMin = Vector2.zero;
                        rect.anchorMax = Vector2.zero;
                        rect.pivot = new Vector2(0.5f, 0.5f);
                        rect.sizeDelta = new Vector2(256f, 256f);
                        rect.anchoredPosition = new Vector2(250f, 250f);
                    }
                }
            }

            if (_joystickRight != null)
            {
                var rect = _joystickRight.GetComponent<RectTransform>();
                if (rect != null)
                {
                    rect.gameObject.SetActive(true);
                    rect.localScale = Vector3.one;
                    Vector3 lp = rect.localPosition;
                    lp.z = 0f;
                    rect.localPosition = lp;

                    if (rect.anchoredPosition.x > 0f || rect.anchoredPosition.y < -300f)
                    {
                        rect.anchorMin = new Vector2(1f, 0.5f);
                        rect.anchorMax = new Vector2(1f, 0.5f);
                        rect.pivot = new Vector2(0.5f, 0.5f);
                        rect.sizeDelta = new Vector2(256f, 256f);
                        rect.anchoredPosition = new Vector2(-250f, -51f);
                    }
                }
            }
            // -----------------------------------------

            Debug.Log($"[MobileTouchControls] ResolveComponents: left={(_joystickLeft != null)} right={(_joystickRight != null)}");

            if (_joystickLeft == null) Debug.LogWarning("[MobileTouchControls] FixedJoystickLeft NO encontrado.");
            if (_joystickRight == null) Debug.LogWarning("[MobileTouchControls] FixedJoystickRight NO encontrado. La cámara no girará con el táctil.");

            BindButton(root, "JumpButton", OnJumpDown, OnJumpUp);
            BindButton(root, "QuickHitButton", OnLightDown, OnLightUp);
            BindButton(root, "StrongHitButton", OnStrongDown, OnStrongUp);
            BindButton(root, "PauseButton", OnPauseDown, null);
            BindButton(root, "CameraButton", OnCameraDown, null);
        }

        private Transform FindChildByName(Transform root, string exactName)
        {
            var transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (var t in transforms)
            {
                if (t.name == exactName) return t;
            }
            return null;
        }

        private void BindButton(Transform root, string btnName,
            UnityEngine.Events.UnityAction onDown, UnityEngine.Events.UnityAction onUp)
        {
            Transform t = FindChildByName(root, btnName);
            if (t == null)
            {
                Debug.LogWarning($"[MobileTouchControls] Botón '{btnName}' no encontrado en el HUD.");
                return;
            }

            // Asegurar que el botón pueda recibir toques
            var graphic = t.GetComponent<Graphic>();
            if (graphic != null) graphic.raycastTarget = true;

            var trigger = t.gameObject.GetComponent<EventTrigger>() ?? t.gameObject.AddComponent<EventTrigger>();
            trigger.triggers.Clear();

            if (onDown != null)
            {
                var entryDown = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
                entryDown.callback.AddListener((data) => { onDown(); });
                trigger.triggers.Add(entryDown);
            }

            if (onUp != null)
            {
                var entryUp = new EventTrigger.Entry { eventID = EventTriggerType.PointerUp };
                entryUp.callback.AddListener((data) => { onUp(); });
                trigger.triggers.Add(entryUp);
            }
        }

        // ─── Callbacks de botones (usan handler cacheado) ───

        private void OnJumpDown()
        {
            _jumpHeld = true;
            GetLocalHandler()?.NotifyTouchJump();
        }
        private void OnJumpUp() { _jumpHeld = false; }

        private void OnLightDown()
        {
            _lightHeld = true;
            GetLocalHandler()?.NotifyTouchHitLight();
        }
        private void OnLightUp() { _lightHeld = false; }

        private void OnStrongDown()
        {
            _strongHeld = true;
            GetLocalHandler()?.NotifyTouchHitStrong();
        }
        private void OnStrongUp() { _strongHeld = false; }

        private void OnPauseDown()
        {
            FindFirstObjectByType<LocalPauseController>()?.TogglePause();
        }

        private void OnCameraDown()
        {
            var handler = GetLocalHandler();
            if (handler != null)
            {
                var camCtrl = handler.GetComponentInChildren<CinemachineModeManager>()
                           ?? FindFirstObjectByType<CinemachineModeManager>();
                camCtrl?.CycleMode();
            }
        }

        // ─── Reset público ───

        public static void ResetTouchTracking()
        {
            var instance = FindFirstObjectByType<MobileTouchControls>(FindObjectsInactive.Include);
            if (instance != null)
            {
                instance._jumpHeld = false;
                instance._lightHeld = false;
                instance._strongHeld = false;
                instance._cachedHandler = null;
                instance._cachedHandlerFrame = -1;
            }
        }

        // ─── Polling de joysticks y estados held ───

        private void PollInputs(PlayerInputHandler handler)
        {
            if (handler == null) return;

            handler.IsDrivenByMobile = true;

            // 1. JOYSTICK IZQUIERDO: Movimiento y Dash
            if (_joystickLeft != null)
            {
                Vector2 dir = _joystickLeft.Direction;
                float mag = dir.magnitude;

                if (mag > 0.05f)
                {
                    bool sprint = mag >= sprintThreshold;
                    handler.SetTouchMove(sprint ? dir.normalized : dir / sprintThreshold);
                    handler.SetTouchSprint(sprint);
                }
                else
                {
                    handler.ClearTouchMove();
                    handler.SetTouchSprint(false);
                }

                // Dash (doble tap)
                float h = _joystickLeft.Horizontal;
                if (Mathf.Abs(h) > 0.75f && _wasJoyLeftNeutral)
                {
                    float now = Time.time;
                    if (h < -0.75f)
                    {
                        if (now - _lastLeftTapTime <= 0.35f) { handler.NotifyTouchDashLeft(); _lastLeftTapTime = -999f; }
                        else { _lastLeftTapTime = now; }
                    }
                    else if (h > 0.75f)
                    {
                        if (now - _lastRightTapTime <= 0.35f) { handler.NotifyTouchDashRight(); _lastRightTapTime = -999f; }
                        else { _lastRightTapTime = now; }
                    }
                    _wasJoyLeftNeutral = false;
                }
                else if (Mathf.Abs(h) < 0.2f)
                {
                    _wasJoyLeftNeutral = true;
                }
            }
            else
            {
                handler.ClearTouchMove();
                handler.SetTouchSprint(false);
            }

            // 2. JOYSTICK DERECHO: Cámara
            if (_joystickRight != null)
            {
                Vector2 rightDir = _joystickRight.Direction;
                if (rightDir.sqrMagnitude > 0.001f)
                {
                    Vector2 look = Vector2.ClampMagnitude(
                        new Vector2(rightDir.x, rightDir.y * cameraVerticalDampen), 1.0f);
                    Vector2 finalLook = look * cameraStickSensitivity;
                    if (Time.frameCount % 30 == 0)
                        Debug.Log($"[MobileTouchControls] Right Joystick Dir: {rightDir}, Final Look: {finalLook}");
                    handler.AddTouchLook(finalLook);
                }
                else
                {
                    // Joystick suelto: devolver control a EvaluatePhysicalLook (ratón/gamepad)
                    handler.ClearLook();
                }
            }

            // 3. ESTADOS HELD DE BOTONES
            handler.SetTouchHitLightHeld(_lightHeld);
            handler.SetTouchHitStrongHeld(_strongHeld);
            handler.SetTouchJumpHeld(_jumpHeld);
        }
    }
}