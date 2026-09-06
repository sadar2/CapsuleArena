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
    /// PROPÃ“SITO:
    /// ImplementaciÃ³n canÃ³nica del sistema de controles tÃ¡ctiles para Android (Fase 13.2 y 13.3).
    /// Instancia y cablea en runtime el prefab MobileControlsHUD.prefab:
    /// - LeftJoyStick: Movimiento analÃ³gico (caminar si magnitud &lt; 0.65, correr si &gt;= 0.65)
    ///   y doble toque en extremos para Dash izquierdo o derecho.
    /// - QuickHitButton: Golpe dÃ©bil y soporte de "Hold para catch" (retenciÃ³n para atrapar/lanzar el balÃ³n).
    /// - StrongHitButton: Golpe fuerte y carga de golpe.
    /// - JumpButton: Salto del jugador.
    /// - PauseButton: MenÃº de pausa y desconexiÃ³n para salir de la partida.
    /// - CameraButton: Ciclo entre modos de cÃ¡mara (1Âª persona -> 2Âª persona -> 3Âª persona).
    /// - Mitad derecha de la pantalla: Giro tÃ¡ctil libre de la cÃ¡mara (delta touch).
    /// - Liveness check continuo: Evita orfandad del joystick al rotar cÃ¡mara tÃ¡ctil simultÃ¡neamente.
    /// - OcultaciÃ³n automÃ¡tica durante la cinemÃ¡tica de Game Over y el panel PanelReportEndGame.
    /// 
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Se inicializa automÃ¡ticamente en runtime mediante [RuntimeInitializeOnLoadMethod(AfterSceneLoad)]
    /// sobre un GameObject persistente DontDestroyOnLoad("MobileTouchControls").
    /// Tiene [DefaultExecutionOrder(-50)] para alimentarse antes del motor y la cÃ¡mara.
    /// 
    /// DEPENDENCIAS E INSPECTOR:
    /// - PlayerInputHandler: Recibe las inyecciones de movimiento, miradas y botones.
    /// - MobilePlay: Determina si la sesiÃ³n actual es en dispositivo tÃ¡ctil (IsTouchPlay).
    /// - CameraModeController: Ejecuta el ciclo de perspectiva de cÃ¡mara.
    /// - LocalPauseController: Alterna el menÃº de pausa de la sesiÃ³n.
    /// - OnlineMatchReportEndPanelController / MatchCinematicOverlay: Consultados para ocultaciÃ³n.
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

            // 0. ComprobaciÃ³n de liveness de fingers retenidos:
            // Si el dedo asignado ya no estÃ¡ pulsando activamente la pantalla, liberarlo de inmediato
            bool joyStillHeld = false;
            bool lightStillHeld = false;
            bool strongStillHeld = false;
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
                    if (_joystickFingerId >= 0 && id == _joystickFingerId) joyStillHeld = true;
                    if (_lightFingerId >= 0 && id == _lightFingerId) lightStillHeld = true;
                    if (_strongFingerId >= 0 && id == _strongFingerId) strongStillHeld = true;
                }
            }

            if (Application.isEditor && Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                if (_joystickFingerId == 999) joyStillHeld = true;
                if (_lightFingerId == 999) lightStillHeld = true;
                if (_strongFingerId == 999) strongStillHeld = true;
            }

            if (!joyStillHeld) _joystickFingerId = -1;
            if (!lightStillHeld) _lightFingerId = -1;
            if (!strongStillHeld) _strongFingerId = -1;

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
        /// EvalÃºa la posiciÃ³n y el delta de un puntero especÃ­fico frente a los botones, el joystick y la zona de cÃ¡mara.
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

            if (IsInsideCircleOrRect(_btnPause, screenPos))
            {
                if (began) pause = true;
                return;
            }

            if (IsInsideCircleOrRect(_btnCamera, screenPos))
            {
                if (began) cameraCycle = true;
                return;
            }

            if (IsInsideCircleOrRect(_btnJump, screenPos))
            {
                if (began) jump = true;
                return;
            }

            if (IsInsideCircleOrRect(_btnStrong, screenPos))
            {
                _strongFingerId = fingerId;
                strongHeld = true;
                if (began) strong = true;
                return;
            }

            if (IsInsideCircleOrRect(_btnLight, screenPos))
            {
                _lightFingerId = fingerId;
                lightHeld = true;
                if (began) light = true;
                return;
            }

            if (_joyStick != null)
            {
                bool isThisJoy = (_joystickFingerId == fingerId);

                if (!isThisJoy)
                {
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_joyStick, screenPos, null, out Vector2 startLocal))
                    {
                        float joyRad = _joyStick.rect.width * 0.5f;
                        if (startLocal.magnitude <= joyRad * 1.35f)
                        {
                            if (began || _joystickFingerId == -1)
                            {
                                _joystickFingerId = fingerId;
                                isThisJoy = true;
                            }
                        }
                    }
                }

                if (isThisJoy)
                {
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
                    return;
                }
            }

            // Mitad derecha de pantalla reservada para giro de cÃ¡mara libre
            if (screenPos.x > Screen.width * 0.35f)
            {
                look += delta;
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