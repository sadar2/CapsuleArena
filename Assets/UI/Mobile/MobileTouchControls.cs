using System.Collections.Generic;
using CapsuleArena.Core.GameLoop.Pause;
using CapsuleArena.Core.Platform;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CapsuleArena.UI.Networking;

namespace CapsuleArena.UI.Mobile
{
    /// <summary>
    /// PROPÓSITO:
    /// Implementación canónica del sistema de controles táctiles para Android (Fase 13.2 y 13.3).
    /// Instancia y cablea en runtime el prefab MobileControlsHUD.prefab:
    /// - LeftJoyStick: Movimiento analógico (caminar si magnitud &lt; 0.65, correr si &gt;= 0.65)
    ///   y doble toque en extremos para Dash izquierdo o derecho.
    /// - QuickHitButton: Golpe débil y soporte de "Hold para catch" (retención para atrapar/lanzar el balón).
    /// - StrongHitButton: Golpe fuerte y carga de golpe.
    /// - JumpButton: Salto del jugador.
    /// - PauseButton: Menú de pausa y desconexión para salir de la partida.
    /// - CameraButton: Ciclo entre modos de cámara (1ª persona -> 2ª persona -> 3ª persona).
    /// - Pantalla completa excepto botones y joystick: Giro táctil libre de la cámara (delta touch).
    /// - Liveness check continuo: Evita orfandad del joystick al rotar cámara táctil simultáneamente.
    /// - Ocultación automática durante la cinemática de Game Over y el panel PanelReportEndGame.
    /// 
    /// DÓNDE SE COLOCA (UNITY):
    /// Se inicializa automáticamente en runtime mediante [RuntimeInitializeOnLoadMethod(AfterSceneLoad)]
    /// sobre un GameObject persistente DontDestroyOnLoad("MobileTouchControls").
    /// Tiene [DefaultExecutionOrder(-50)] para alimentarse antes del motor y la cámara.
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - PlayerInputHandler: Recibe las inyecciones de movimiento, miradas y botones.
    /// - MobilePlay: Determina si la sesión actual es en dispositivo táctil (IsTouchPlay).
    /// - CameraModeController: Ejecuta el ciclo de perspectiva de cámara.
    /// - LocalPauseController: Alterna el menú de pausa de la sesión.
    /// - OnlineMatchReportEndPanelController / MatchCinematicOverlay: Consultados para ocultación.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class MobileTouchControls : MonoBehaviour
    {
        private const int SortOrder = 5600;

        private Canvas _canvas;
        private RectTransform _joyStick;
        private RectTransform _btnStrong;
        private RectTransform _btnLight;
        private RectTransform _btnJump;
        private RectTransform _btnPause;
        private RectTransform _btnCamera;
        private bool _built;

        private int _joystickFingerId = -1;
        private int _lightFingerId = -1;
        private int _strongFingerId = -1;
        private readonly HashSet<int> _cameraFingers = new HashSet<int>();
        private readonly HashSet<int> _activeTouchIds = new HashSet<int>();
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
        }

        /// <summary>
        /// Controla la visibilidad del HUD segÃºn la plataforma y la presencia de jugadores o reportes finales.
        /// Procesa los eventos tÃ¡ctiles si el HUD debe estar activo.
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
                if (_joystickFingerId != -1 || _lightFingerId != -1 || _strongFingerId != -1 || _cameraFingers.Count > 0)
                {
                    var handler = FindLocalHandler();
                    if (handler != null)
                    {
                        handler.ClearTouchMove();
                        handler.SetTouchSprint(false);
                        handler.SetTouchHitLightHeld(false);
                        handler.SetTouchHitStrongHeld(false);
                    }
                    _joystickFingerId = -1;
                    _lightFingerId = -1;
                    _strongFingerId = -1;
                    _cameraFingers.Clear();
                }
                return;
            }

            PollTouches();
        }

        /// <summary>
        /// Carga e instancia el prefab MobileControlsHUD.prefab configurando su Canvas y CanvasScaler.
        /// </summary>
        private void BuildHud()
        {
            _built = true;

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

            var hudInstance = Instantiate(prefab, transform);
            hudInstance.name = "MobileControlsHUD";

            _canvas = hudInstance.GetComponent<Canvas>();
            if (_canvas == null)
                _canvas = hudInstance.GetComponentInChildren<Canvas>();

            if (_canvas != null)
            {
                _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                _canvas.sortingOrder = SortOrder;

                var scaler = _canvas.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(2960f, 1440f);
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

            _joyStick = FindRect(hudInstance.transform, "LeftJoyStick");
            _btnStrong = FindRect(hudInstance.transform, "StrongHitButton");
            _btnLight = FindRect(hudInstance.transform, "QuickHitButton");
            _btnJump = FindRect(hudInstance.transform, "JumpButton");
            _btnPause = FindRect(hudInstance.transform, "PauseButton");
            _btnCamera = FindRect(hudInstance.transform, "CameraButton");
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
        /// Muestrea todos los contactos de pantalla activa, verifica la vitalidad de los dedos retenidos,
        /// procesa joystick, botones y giros, e inyecta los resultados en PlayerInputHandler.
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

            // 0. Comprobación de liveness de fingers retenidos:
            // Si el dedo asignado ya no está pulsando activamente la pantalla, liberarlo de inmediato
            bool joyStillHeld = false;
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
                    if (_joystickFingerId >= 0 && id == _joystickFingerId) joyStillHeld = true;
                    if (_lightFingerId >= 0 && id == _lightFingerId) lightStillHeld = true;
                    if (_strongFingerId >= 0 && id == _strongFingerId) strongStillHeld = true;
                }
            }

            if (Application.isEditor && Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                _activeTouchIds.Add(999);
                if (_joystickFingerId == 999) joyStillHeld = true;
                if (_lightFingerId == 999) lightStillHeld = true;
                if (_strongFingerId == 999) strongStillHeld = true;
            }

            if (!joyStillHeld) _joystickFingerId = -1;
            if (!lightStillHeld) _lightFingerId = -1;
            if (!strongStillHeld) _strongFingerId = -1;
            _cameraFingers.RemoveWhere(id => !_activeTouchIds.Contains(id));

            bool hadTouch = false;
            if (ts != null)
            {
                foreach (TouchControl touch in ts.touches)
                {
                    if (touch == null)
                        continue;
                    var phase = touch.phase.ReadValue();
                    if (phase == UnityEngine.InputSystem.TouchPhase.None)
                        continue;

                    int fingerId = touch.touchId.ReadValue();

                    if (phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                        phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    {
                        if (_joystickFingerId == fingerId) _joystickFingerId = -1;
                        if (_lightFingerId == fingerId) _lightFingerId = -1;
                        if (_strongFingerId == fingerId) _strongFingerId = -1;
                        _cameraFingers.Remove(fingerId);
                        continue;
                    }

                    hadTouch = true;
                    Vector2 pos = touch.position.ReadValue();
                    bool began = phase == UnityEngine.InputSystem.TouchPhase.Began ||
                                 touch.press.wasPressedThisFrame;
                    Vector2 delta = touch.delta.ReadValue();

                    ProcessPointer(fingerId, pos, delta, began,
                        ref haveMove, ref move, ref sprint,
                        ref look, ref light, ref strong, ref jump,
                        ref pause, ref cameraCycle, ref dashLeft, ref dashRight,
                        ref lightHeld, ref strongHeld);
                }
            }

            if (!hadTouch && Application.isEditor && Mouse.current != null)
            {
                if (Mouse.current.leftButton.isPressed)
                {
                    Vector2 pos = Mouse.current.position.ReadValue();
                    bool began = Mouse.current.leftButton.wasPressedThisFrame;
                    Vector2 delta = Mouse.current.delta.ReadValue();

                    ProcessPointer(999, pos, delta, began,
                        ref haveMove, ref move, ref sprint,
                        ref look, ref light, ref strong, ref jump,
                        ref pause, ref cameraCycle, ref dashLeft, ref dashRight,
                        ref lightHeld, ref strongHeld);
                }
                else
                {
                    _joystickFingerId = -1;
                    _lightFingerId = -1;
                    _strongFingerId = -1;
                    _cameraFingers.Clear();
                }
            }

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

            if (look.sqrMagnitude > 0.01f)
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

        /// <summary>
        /// Reinicia de inmediato el estado de toques táctiles e inyecciones de movimiento/botones.
        /// Se invoca tras teletransportes o respawns para evitar que dedos o acciones queden congelados.
        /// </summary>
        public static void ResetTouchTracking()
        {
            var instance = FindFirstObjectByType<MobileTouchControls>(FindObjectsInactive.Include);
            if (instance != null)
            {
                instance._joystickFingerId = -1;
                instance._lightFingerId = -1;
                instance._strongFingerId = -1;
                instance._cameraFingers.Clear();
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
        /// Evalúa la posición y el delta de un puntero específico frente a los botones, el joystick y la zona de cámara.
        /// </summary>
        private void ProcessPointer(
            int fingerId,
            Vector2 screenPos,
            Vector2 delta,
            bool began,
            ref bool haveMove,
            ref Vector2 move,
            ref bool sprint,
            ref Vector2 look,
            ref bool light,
            ref bool strong,
            ref bool jump,
            ref bool pause,
            ref bool cameraCycle,
            ref bool dashLeft,
            ref bool dashRight,
            ref bool lightHeld,
            ref bool strongHeld)
        {
            if (_strongFingerId == fingerId)
            {
                strongHeld = true;
                return;
            }

            if (_lightFingerId == fingerId)
            {
                lightHeld = true;
                return;
            }

            if (_joystickFingerId == fingerId && _joyStick != null)
            {
                ProcessJoystickMove(screenPos, began, ref haveMove, ref move, ref sprint, ref dashLeft, ref dashRight);
                return;
            }

            if (_cameraFingers.Contains(fingerId))
            {
                look += delta;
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

                if (_joyStick != null && IsInsideJoystickArea(_joyStick, screenPos))
                {
                    _joystickFingerId = fingerId;
                    ProcessJoystickMove(screenPos, began, ref haveMove, ref move, ref sprint, ref dashLeft, ref dashRight);
                    return;
                }

                // Toque iniciado en espacio libre: se asigna a rotación de cámara
                _cameraFingers.Add(fingerId);
                look += delta;
                return;
            }

            // Si began == false y no estaba asignado a ningún control:
            if (IsInsideCircleOrRect(_btnPause, screenPos) ||
                IsInsideCircleOrRect(_btnCamera, screenPos) ||
                IsInsideCircleOrRect(_btnJump, screenPos) ||
                IsInsideCircleOrRect(_btnStrong, screenPos) ||
                IsInsideCircleOrRect(_btnLight, screenPos) ||
                (_joyStick != null && IsInsideJoystickArea(_joyStick, screenPos)))
            {
                return;
            }

            _cameraFingers.Add(fingerId);
            look += delta;
        }

        private static bool IsInsideJoystickArea(RectTransform joyStick, Vector2 screenPos)
        {
            if (joyStick == null) return false;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(joyStick, screenPos, null, out Vector2 local))
                return false;
            float joyRad = joyStick.rect.width * 0.5f;
            return local.sqrMagnitude <= (joyRad * 1.35f) * (joyRad * 1.35f);
        }

        private void ProcessJoystickMove(
            Vector2 screenPos,
            bool began,
            ref bool haveMove,
            ref Vector2 move,
            ref bool sprint,
            ref bool dashLeft,
            ref bool dashRight)
        {
            if (_joyStick == null) return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_joyStick, screenPos, null, out Vector2 joyLocal))
            {
                float joyRad = _joyStick.rect.width * 0.5f;

                if (began)
                {
                    float now = Time.time;
                    if (joyLocal.x < -35f)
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
                    else if (joyLocal.x > 35f)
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
                }

                float dist = joyLocal.magnitude;
                float norm = Mathf.Clamp01(dist / joyRad);
                if (norm >= 0.12f)
                {
                    haveMove = true;
                    Vector2 dir = joyLocal.normalized;
                    if (norm >= 0.65f)
                    {
                        move = dir;
                        sprint = true;
                    }
                    else
                    {
                        move = dir * (norm / 0.65f);
                        sprint = false;
                    }
                }
                else
                {
                    haveMove = true;
                    move = Vector2.zero;
                    sprint = false;
                }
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