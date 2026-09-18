using System.Collections.Generic;
using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.Core.Platform;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CapsuleArena.UI.Networking;

namespace CapsuleArena.UI.Mobile
{
    /// <summary>
    /// PROPÓSITO:
    /// Implementación del sistema de controles táctiles para móvil con soporte para dos Joysticks (Joystick Pack):
    /// - FixedJoystickLeft: Control analógico de locomoción del personaje (caminar, correr al empujar a fondo y dash por doble tap).
    /// - FixedJoystickRight: Control analógico de rotación de la cámara (sustituye el giro por arrastre en pantalla libre).
    /// - QuickHitButton / StrongHitButton / JumpButton / PauseButton / CameraButton: Botones de acción táctiles.
    /// - Garantiza la existencia de EventSystem para que los joysticks virtuales reciban eventos de puntero en cualquier escena.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MobileTouchControls : MonoBehaviour
    {
        private const int SortOrder = 5600;

        [Header("Joysticks (Joystick Pack)")]
        [Tooltip("Joystick virtual para desplazamiento y carrera.")]
        [SerializeField] private Joystick _joystickLeft;

        [Tooltip("Joystick virtual para rotación de cámara.")]
        [SerializeField] private Joystick _joystickRight;

        [Tooltip("Sensibilidad de rotación de cámara aplicada desde el joystick derecho.")]
        [SerializeField] private float cameraStickSensitivity = 2.0f;

        [Tooltip("Umbral de deflexión del joystick izquierdo para activar el sprint (0..1).")]
        [SerializeField] private float sprintThreshold = 0.75f;

        private Canvas _canvas;
        private RectTransform _rectJoyLeft;
        private RectTransform _rectJoyRight;
        private RectTransform _btnStrong;
        private RectTransform _btnLight;
        private RectTransform _btnJump;
        private RectTransform _btnPause;
        private RectTransform _btnCamera;
        private bool _built;

        private int _lightFingerId = -1;
        private int _strongFingerId = -1;
        private readonly HashSet<int> _activeTouchIds = new HashSet<int>();

        private bool _wasJoyLeftNeutral = true;
        private float _lastLeftTapTime = -999f;
        private float _lastRightTapTime = -999f;

        /// <summary>
        /// Inicializador de arranque automÃ¡tico tras la carga de la primera escena.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            MobilePlay.ApplyLandscapeLock();
            EnsureInstance();
        }

        /// <summary>
        /// Garantiza la existencia del singleton persistente en la aplicaciÃ³n.
        /// </summary>
        public static MobileTouchControls EnsureInstance()
        {
            var existing = FindFirstObjectByType<MobileTouchControls>(FindObjectsInactive.Include);
            if (existing != null)
                return existing;

            var go = new GameObject("MobileTouchControls");
            DontDestroyOnLoad(go);
            return go.AddComponent<MobileTouchControls>();
        }

        /// <summary>
        /// Bloquea la orientaciÃ³n a horizontal (Landscape) y suscribe eventos de cambio de escena.
        /// </summary>
        private void Awake()
        {
            MobilePlay.ApplyLandscapeLock();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        /// <summary>
        /// Limpia eventos al destruirse.
        /// </summary>
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        /// <summary>
        /// Re-aplica el bloqueo de orientaciÃ³n horizontal en cada cambio de escena.
        /// </summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            MobilePlay.ApplyLandscapeLock();
            _canvas = null;
            _built = false;
        }

        /// <summary>
        /// Controla la visibilidad del HUD según la plataforma y la presencia de jugadores o reportes finales.
        /// Procesa los eventos táctiles si el HUD debe estar activo.
        /// </summary>
        private void Update()
        {
            bool show = MobilePlay.IsTouchPlay && FindLocalHandler() != null && !IsEndGameReportVisible();
            if (_canvas == null)
                _built = false;

            if (show && !_built)
                BuildHud();

            if (_canvas != null)
                _canvas.gameObject.SetActive(show);

            if (!show)
            {
                if (_lightFingerId != -1 || _strongFingerId != -1 ||
                    (_joystickLeft != null && _joystickLeft.Direction.sqrMagnitude > 0f) ||
                    (_joystickRight != null && _joystickRight.Direction.sqrMagnitude > 0f))
                {
                    var handler = FindLocalHandler();
                    if (handler != null)
                    {
                        handler.ClearTouchMove();
                        handler.SetTouchSprint(false);
                        handler.SetTouchHitLightHeld(false);
                        handler.SetTouchHitStrongHeld(false);
                        handler.ClearLook();
                    }
                    _lightFingerId = -1;
                    _strongFingerId = -1;
                }
                return;
            }

            PollTouches();
        }

        /// <summary>
        /// Carga e instancia el prefab MobileControlsHUD.prefab configurando su Canvas y resolviendo joysticks y botones.
        /// </summary>
        private void BuildHud()
        {
            _built = true;

            EnsureEventSystem();

            // Verificar si ya existe un MobileControlsHUD en la escena activa (e.g. MobileControlsHUD.unity)
            GameObject hudInstance = null;
            var existingHud = GameObject.Find("MobileControlsHUD");
            if (existingHud != null && existingHud.GetComponentInParent<Canvas>() != null)
            {
                hudInstance = existingHud;
            }
            else
            {
                GameObject prefab = null;
#if UNITY_EDITOR
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/MobileControlsHUD.prefab");
#endif
                if (prefab == null)
                    prefab = Resources.Load<GameObject>("UI/MobileControlsHUD");

                if (prefab == null)
                {
                    Debug.LogError("[MobileTouchControls] No se pudo encontrar MobileControlsHUD.prefab ni en Prefabs ni en Resources.");
                    return;
                }

                hudInstance = Instantiate(prefab, transform);
                hudInstance.name = "MobileControlsHUD";
            }

            _canvas = hudInstance.GetComponent<Canvas>() ?? hudInstance.GetComponentInParent<Canvas>() ?? hudInstance.GetComponentInChildren<Canvas>();

            if (_canvas != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = SortOrder;

                var scaler = _canvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = 0.5f;
                }

                var images = hudInstance.GetComponentsInChildren<Image>(true);
                for (int i = 0; i < images.Length; i++)
                {
                    if (images[i].color.a <= 0.01f)
                        images[i].raycastTarget = false;
                }
            }

            ResolveJoysticks(hudInstance.transform);

            _btnStrong = FindRect(hudInstance.transform, "StrongHitButton");
            _btnLight = FindRect(hudInstance.transform, "QuickHitButton");
            _btnJump = FindRect(hudInstance.transform, "JumpButton");
            _btnPause = FindRect(hudInstance.transform, "PauseButton");
            _btnCamera = FindRect(hudInstance.transform, "CameraButton");
        }

        /// <summary>
        /// Asegura la existencia de un EventSystem en la escena para que los FixedJoysticks reciban eventos de arrastre.
        /// </summary>
        private static void EnsureEventSystem()
        {
            if (EventSystem.current == null)
            {
                var existing = Object.FindFirstObjectByType<EventSystem>();
                if (existing == null)
                {
                    var esGo = new GameObject("EventSystem");
                    esGo.AddComponent<EventSystem>();
                    esGo.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
                    DontDestroyOnLoad(esGo);
                }
            }
        }

        /// <summary>
        /// Localiza y asigna los dos joysticks (izquierdo para movimiento, derecho para cámara).
        /// </summary>
        private void ResolveJoysticks(Transform root)
        {
            var joysticks = root.GetComponentsInChildren<Joystick>(true);
            foreach (var j in joysticks)
            {
                string n = j.gameObject.name;
                if (n.IndexOf("Left", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Move", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _joystickLeft = j;
                    _rectJoyLeft = j.GetComponent<RectTransform>();
                }
                else if (n.IndexOf("Right", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("Look", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                         n.IndexOf("Cam", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _joystickRight = j;
                    _rectJoyRight = j.GetComponent<RectTransform>();
                }
            }

            if (_joystickLeft == null)
            {
                var rt = FindRect(root, "FixedJoystickLeft") ?? FindRect(root, "FixedJoyLeft") ?? FindRect(root, "LeftJoyStick");
                if (rt != null)
                {
                    _joystickLeft = rt.GetComponent<Joystick>() ?? rt.GetComponentInChildren<Joystick>();
                    _rectJoyLeft = rt;
                }
            }

            if (_joystickRight == null)
            {
                var rt = FindRect(root, "FixedJoystickRight") ?? FindRect(root, "FixedJoyRight") ?? FindRect(root, "RightJoyStick");
                if (rt != null)
                {
                    _joystickRight = rt.GetComponent<Joystick>() ?? rt.GetComponentInChildren<Joystick>();
                    _rectJoyRight = rt;
                }
            }

            if (_joystickLeft == null && joysticks.Length > 0)
            {
                _joystickLeft = joysticks[0];
                _rectJoyLeft = joysticks[0].GetComponent<RectTransform>();
            }
            if (_joystickRight == null && joysticks.Length > 1)
            {
                _joystickRight = joysticks[1];
                _rectJoyRight = joysticks[1].GetComponent<RectTransform>();
            }

            Debug.Log($"[MobileTouchControls] Joysticks vinculados: Izq={_joystickLeft?.name}, Der={_joystickRight?.name}");
        }

        /// <summary>
        /// BÃºsqueda recursiva de RectTransform por nombre en la jerarquÃ­a del HUD.
        /// </summary>
        private static RectTransform FindRect(Transform root, string targetName)
        {
            if (root.name == targetName)
                return root as RectTransform;

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindRect(root.GetChild(i), targetName);
                if (found != null)
                    return found;
            }
            return null;
        }

        /// <summary>
        /// Muestrea el joystick izquierdo para mover/correr/dash, el joystick derecho para girar cámara,
        /// y los toques en pantalla exclusivamente para botones de acción (sin arrastre de cámara en pantalla libre).
        /// </summary>
        private void PollTouches()
        {
            var handler = FindLocalHandler();
            if (handler == null)
                return;

            Vector2 move = Vector2.zero;
            bool haveMove = false;
            bool sprint = false;
            Vector2 look = Vector2.zero;
            bool light = false;
            bool strong = false;
            bool jump = false;
            bool pause = false;
            bool cameraCycle = false;
            bool dashLeft = false;
            bool dashRight = false;
            bool lightHeld = false;
            bool strongHeld = false;

            // 1. JOYSTICK IZQUIERDO: MOVIMIENTO, SPRINT Y DASH
            if (_joystickLeft != null)
            {
                Vector2 dir = _joystickLeft.Direction;
                float mag = dir.magnitude;
                if (mag > 0.05f)
                {
                    haveMove = true;
                    if (mag >= sprintThreshold)
                    {
                        move = dir.normalized;
                        sprint = true;
                    }
                    else
                    {
                        move = dir / sprintThreshold;
                        sprint = false;
                    }
                }
                else
                {
                    haveMove = true;
                    move = Vector2.zero;
                    sprint = false;
                }

                // Detección de doble toque horizontal para Dash
                float h = _joystickLeft.Horizontal;
                if (Mathf.Abs(h) > 0.75f && _wasJoyLeftNeutral)
                {
                    float now = Time.time;
                    if (h < -0.75f)
                    {
                        if (now - _lastLeftTapTime <= 0.35f)
                        {
                            dashLeft = true;
                            _lastLeftTapTime = -999f;
                        }
                        else
                        {
                            _lastLeftTapTime = now;
                        }
                    }
                    else if (h > 0.75f)
                    {
                        if (now - _lastRightTapTime <= 0.35f)
                        {
                            dashRight = true;
                            _lastRightTapTime = -999f;
                        }
                        else
                        {
                            _lastRightTapTime = now;
                        }
                    }
                    _wasJoyLeftNeutral = false;
                }
                else if (Mathf.Abs(h) < 0.2f)
                {
                    _wasJoyLeftNeutral = true;
                }
            }

            // 2. JOYSTICK DERECHO: GIRO DE CÁMARA ANALÓGICO
            if (_joystickRight != null)
            {
                Vector2 rightDir = _joystickRight.Direction;
                if (rightDir.sqrMagnitude > 0.001f)
                {
                    look = new Vector2(rightDir.x, rightDir.y) * cameraStickSensitivity;
                }
            }

            // 3. BOTONES DE ACCIÓN: MUESTREO DE TOQUES / CLICS
            bool lightStillHeld = false;
            bool strongStillHeld = false;
            _activeTouchIds.Clear();

            var ts = Touchscreen.current;
            if (ts != null)
            {
                foreach (TouchControl touch in ts.touches)
                {
                    if (touch == null) continue;
                    var phase = touch.phase.ReadValue();
                    if (phase == UnityEngine.InputSystem.TouchPhase.None ||
                        phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                        phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                        continue;

                    int id = touch.touchId.ReadValue();
                    _activeTouchIds.Add(id);
                    if (_lightFingerId >= 0 && id == _lightFingerId) lightStillHeld = true;
                    if (_strongFingerId >= 0 && id == _strongFingerId) strongStillHeld = true;
                }
            }

            if (Application.isEditor && Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                _activeTouchIds.Add(999);
                if (_lightFingerId == 999) lightStillHeld = true;
                if (_strongFingerId == 999) strongStillHeld = true;
            }

            if (!lightStillHeld) _lightFingerId = -1;
            if (!strongStillHeld) _strongFingerId = -1;

            bool hadTouch = false;
            if (ts != null)
            {
                foreach (TouchControl touch in ts.touches)
                {
                    if (touch == null) continue;
                    var phase = touch.phase.ReadValue();
                    if (phase == UnityEngine.InputSystem.TouchPhase.None) continue;

                    int fingerId = touch.touchId.ReadValue();
                    if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                        phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    {
                        if (_lightFingerId == fingerId) _lightFingerId = -1;
                        if (_strongFingerId == fingerId) _strongFingerId = -1;
                        continue;
                    }

                    hadTouch = true;
                    Vector2 pos = touch.position.ReadValue();
                    bool began = phase == UnityEngine.InputSystem.TouchPhase.Began || touch.press.wasPressedThisFrame;

                    ProcessButtons(fingerId, pos, began,
                        ref light, ref strong, ref jump, ref pause, ref cameraCycle,
                        ref lightHeld, ref strongHeld);
                }
            }

            if (!hadTouch && Application.isEditor && Mouse.current != null)
            {
                if (Mouse.current.leftButton.isPressed)
                {
                    Vector2 pos = Mouse.current.position.ReadValue();
                    bool began = Mouse.current.leftButton.wasPressedThisFrame;

                    ProcessButtons(999, pos, began,
                        ref light, ref strong, ref jump, ref pause, ref cameraCycle,
                        ref lightHeld, ref strongHeld);
                }
                else
                {
                    _lightFingerId = -1;
                    _strongFingerId = -1;
                }
            }

            // 4. INYECTAR ENTRADAS EN EL HANDLER
            if (haveMove)
            {
                handler.SetTouchMove(move);
                handler.SetTouchSprint(sprint);
            }
            else
            {
                handler.ClearTouchMove();
                handler.SetTouchSprint(false);
            }

            if (dashLeft)
                handler.NotifyTouchDashLeft();
            if (dashRight)
                handler.NotifyTouchDashRight();

            if (look.sqrMagnitude > 0.0001f)
                handler.AddTouchLook(look);

            if (light)
                handler.NotifyTouchHitLight();
            if (strong)
                handler.NotifyTouchHitStrong();
            if (jump)
                handler.NotifyTouchJump();

            handler.SetTouchHitLightHeld(lightHeld);
            handler.SetTouchHitStrongHeld(strongHeld);

            if (pause)
            {
                if (LocalPauseController.Instance != null)
                    LocalPauseController.Instance.TogglePause();
                else
                    FindFirstObjectByType<LocalPauseController>()?.TogglePause();
            }

            if (cameraCycle)
            {
                var camCtrl = handler.GetComponentInChildren<CameraModeController>()
                              ?? FindFirstObjectByType<CameraModeController>();
                camCtrl?.CycleMode();
            }
        }

        private void ProcessButtons(
            int fingerId,
            Vector2 screenPos,
            bool began,
            ref bool light,
            ref bool strong,
            ref bool jump,
            ref bool pause,
            ref bool cameraCycle,
            ref bool lightHeld,
            ref bool strongHeld)
        {
            if (_lightFingerId == fingerId)
            {
                lightHeld = true;
                return;
            }

            if (_strongFingerId == fingerId)
            {
                strongHeld = true;
                return;
            }

            if (began)
            {
                if (IsInsideCircleOrRect(_btnPause, screenPos))
                {
                    pause = true;
                    return;
                }

                if (IsInsideCircleOrRect(_btnCamera, screenPos))
                {
                    cameraCycle = true;
                    return;
                }

                if (IsInsideCircleOrRect(_btnJump, screenPos))
                {
                    jump = true;
                    return;
                }

                if (IsInsideCircleOrRect(_btnStrong, screenPos))
                {
                    _strongFingerId = fingerId;
                    strongHeld = true;
                    strong = true;
                    return;
                }

                if (IsInsideCircleOrRect(_btnLight, screenPos))
                {
                    _lightFingerId = fingerId;
                    lightHeld = true;
                    light = true;
                    return;
                }
            }
        }

        /// <summary>
        /// Reinicia de inmediato el estado de toques táctiles e inyecciones de movimiento/botones.
        /// Se invoca tras teletransportes o respawns para evitar que dedos o acciones queden congelados.
        /// </summary>
        public static void ResetTouchTracking()
        {
            var instance = FindFirstObjectByType<MobileTouchControls>(FindObjectsInactive.Include);
            if (instance != null)
            {
                instance._lightFingerId = -1;
                instance._strongFingerId = -1;
                instance._activeTouchIds.Clear();
            }

            var handler = FindLocalHandler();
            if (handler != null)
            {
                handler.ClearLook();
                handler.ClearTouchMove();
                handler.SetTouchSprint(false);
                handler.SetTouchHitLightHeld(false);
                handler.SetTouchHitStrongHeld(false);
            }
        }

        /// <summary>
        /// Comprueba si un punto de pantalla se encuentra contenido dentro del radio circular del botÃ³n.
        /// </summary>
        private static bool IsInsideCircleOrRect(RectTransform rt, Vector2 screenPos)
        {
            if (rt == null)
                return false;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out Vector2 local))
                return false;

            float radius = Mathf.Max(rt.rect.width, rt.rect.height) * 0.5f;
            return local.sqrMagnitude <= radius * radius;
        }

        /// <summary>
        /// Localiza el PlayerInputHandler del jugador local (dueÃ±o de red o local).
        /// </summary>
        private static PlayerInputHandler FindLocalHandler()
        {
            var handlers = FindObjectsByType<PlayerInputHandler>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            PlayerInputHandler fallback = null;
            for (int i = 0; i < handlers.Length; i++)
            {
                var h = handlers[i];
                if (h == null || !h.isActiveAndEnabled)
                    continue;
                fallback ??= h;
                var net = h.GetComponentInParent<NetworkObject>();
                if (net == null || !net.IsSpawned || net.IsOwner)
                    return h;
            }

            return fallback;
        }

        /// <summary>
        /// Comprueba si el informe de fin de juego o la cinemÃ¡tica estÃ¡n activos para ocultar los botones tÃ¡ctiles.
        /// </summary>
        private static bool IsEndGameReportVisible()
        {
            if (Gameplay.Match.MatchCinematicOverlay.IsVisible)
                return true;

            if (OnlineMatchReportEndPanelController.Instance != null &&
                OnlineMatchReportEndPanelController.Instance.IsOpen)
                return true;

            if (OnlineMatchReportEndPanelController.Instance != null &&
                OnlineMatchReportEndPanelController.Instance.PanelRoot != null &&
                OnlineMatchReportEndPanelController.Instance.PanelRoot.activeInHierarchy)
                return true;

            var go = GameObject.Find("PanelReportEndGame");
            if (go != null && go.activeInHierarchy)
                return true;

            return false;
        }
    }
}