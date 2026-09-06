using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Controlador responsable de aplicar sobre la cÃ¡psula fÃ­sica del jugador los efectos
    /// derivados de los peligros ambientales activos:
    /// - Gravedad adicional en <see cref="FixedUpdate"/> para simular baja gravedad sobre su Rigidbody.
    /// - DetecciÃ³n de tropiezo y caÃ­da por terremoto (<see cref="UniqueScenarioHazard.Rocks"/>),
    ///   evaluando probabilidades al saltar (<see cref="TryTripOnJumpTakeoff"/>), al aterrizar (<see cref="TryTripOnLanding"/>)
    ///   o periÃ³dicamente mientras permanece en el suelo (<see cref="TryRockTrip"/>).
    /// - Derribo fÃ­sico: tumba la cÃ¡psula 90 grados, congela controles y otorga inmunidad (<see cref="IsImmune"/>)
    ///   para evitar caÃ­das recursivas mientras el avatar ya estÃ¡ derribado.
    /// - Efecto de ceguera o fogonazo rojizo en cÃ¡mara (<see cref="FlashFire"/>) si es golpeado por una pelota de fuego.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Adjunto al GameObject del jugador (requiere <see cref="Rigidbody"/>) en los prefabs "Player_A" y "Player_B".
    ///
    /// DEPENDENCIAS:
    /// - <see cref="Rigidbody"/> y <see cref="PlayerJump"/> del avatar.
    /// - <see cref="PlayerTeam"/> para comprobar ventaja en el marcador e incrementar la probabilidad si va ganando.
    /// - <see cref="ArenaHazardDirector.Tuning"/> para leer duraciones y porcentajes.
    /// - <see cref="CapsuleArena.Core.Audio.SfxService"/> para reproducir sonidos de caÃ­da.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ArenaHazardPlayerDriver : MonoBehaviour
    {
        private Rigidbody _rb;
        private PlayerJump _jump;
        private PlayerTeam _team;
        private float _nextTripCheck;
        private float _tripRamp;
        private float _knockUntil = -1f;
        private float _uprightYaw;
        private RigidbodyConstraints _savedConstraints;
        private bool _knockedDown;
        private float _immuneUntil = -1f;
        private Image _fireOverlay;
        private float _fireUntil;

        /// <summary>Indica si el jugador se encuentra actualmente tumbado en el suelo como consecuencia de una caÃ­da.</summary>
        public bool IsKnockedDown => _knockedDown && Time.time < _knockUntil;

        /// <summary>
        /// Determina si el jugador es inmune a nuevas caÃ­das (mientras estÃ¡ caÃ­do o durante el tiempo de gracia posterior).
        /// </summary>
        public bool IsImmune => _knockedDown || (Time.time < _knockUntil) || (Time.time < _immuneUntil);

        /// <summary>Indica si el estado actual del peligro bloquea el procesamiento del movimiento del jugador.</summary>
        public bool BlocksControl => IsKnockedDown;

        /// <summary>
        /// Cachea dependencias locales y se suscribe al evento de cambio de peligros de arena.
        /// </summary>
        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _jump = GetComponent<PlayerJump>();
            _team = GetComponent<PlayerTeam>() ?? GetComponentInParent<PlayerTeam>();
            ArenaHazardRuntime.OnChanged += HandleHazardChanged;
        }

        /// <summary>
        /// Desvincula el evento al destruirse el objeto.
        /// </summary>
        private void OnDestroy()
        {
            ArenaHazardRuntime.OnChanged -= HandleHazardChanged;
        }

        /// <summary>
        /// Reinicia la rampa acumulada de probabilidad de tropiezo cuando finaliza el peligro de terremoto.
        /// </summary>
        private void HandleHazardChanged()
        {
            bool rocksOn = ArenaHazardRuntime.Unique == UniqueScenarioHazard.Rocks
                           && !ArenaHazardRuntime.UniqueWarning;
            if (!rocksOn)
                _tripRamp = 0f;
        }

        /// <summary>
        /// En cada paso de fÃ­sicas, mantiene el estado de derribo si procede o aplica gravedad extra y chequeos de tropiezo.
        /// </summary>
        private void FixedUpdate()
        {
            if (_rb == null)
                return;

            if (_knockedDown)
            {
                TickKnockdown();
                return;
            }

            var t = ArenaHazardDirector.Instance != null
                ? ArenaHazardDirector.Instance.Settings
                : null;
            if (t == null)
                return;

            Vector3 extra = ArenaHazardGameplay.ExtraGravity(t);
            if (extra.sqrMagnitude > 0.0001f)
                _rb.AddForce(extra, ForceMode.Acceleration);

            TryRockTrip(t);
        }

        /// <summary>
        /// Modula la opacidad y fade out del overlay rojizo de ceguera por fuego sobre la cÃ¡mara.
        /// </summary>
        private void Update()
        {
            if (_fireOverlay == null)
                return;

            float a = 0f;
            if (_fireUntil > Time.unscaledTime)
            {
                float t = ArenaHazardDirector.Instance != null
                    ? ArenaHazardDirector.Instance.Settings.fireScreenSeconds
                    : 1.8f;
                a = Mathf.Clamp01((_fireUntil - Time.unscaledTime) / Mathf.Max(0.1f, t)) * 0.7f;
            }

            var c = _fireOverlay.color;
            c.a = a;
            _fireOverlay.color = c;
        }

        /// <summary>
        /// Dispara el efecto de flash de fuego en la pantalla del jugador durante el nÃºmero de segundos especificado.
        /// </summary>
        /// <param name="seconds">Tiempo de permanencia del fogonazo.</param>
        public void FlashFire(float seconds)
        {
            EnsureFireOverlay();
            _fireUntil = Time.unscaledTime + Mathf.Max(0.1f, seconds);
        }

        /// <summary>
        /// EvalÃºa la probabilidad (ej. 34%) de tropezar y caer justo en el instante de despegar para saltar.
        /// Si cae, cancela el salto, reproduce sonido de impacto y activa el derribo.
        /// </summary>
        /// <returns>True si el jugador tropezÃ³ y debe cancelarse el salto; False si salta con Ã©xito.</returns>
        public bool TryTripOnJumpTakeoff()
        {
            if (ArenaHazardRuntime.Unique != UniqueScenarioHazard.Rocks || ArenaHazardRuntime.UniqueWarning)
                return false;
            if (IsImmune)
                return false;

            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            float chance = t != null ? t.rockJumpTripChance : 0.34f;

            if (Random.value < chance)
            {
                BeginKnockdown(t);
                CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayFall();
                return true;
            }

            return false;
        }

        /// <summary>
        /// EvalÃºa la probabilidad de tropezar justo al aterrizar tras un salto si el terremoto sigue activo.
        /// </summary>
        public void TryTripOnLanding()
        {
            if (ArenaHazardRuntime.Unique != UniqueScenarioHazard.Rocks || ArenaHazardRuntime.UniqueWarning)
                return;
            if (IsImmune)
                return;

            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            float chance = t != null ? t.rockJumpTripChance : 0.34f;

            if (Random.value < chance)
            {
                BeginKnockdown(t);
                CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayFall();
            }
        }

        /// <summary>
        /// ComprobaciÃ³n periÃ³dica de tropiezo para un jugador que camina o permanece sobre el suelo.
        /// Incrementa la probabilidad rampa cada segundo que el avatar aguanta sin caer.
        /// </summary>
        private void TryRockTrip(ArenaHazardDirector.Tuning t)
        {
            if (ArenaHazardRuntime.Unique != UniqueScenarioHazard.Rocks || ArenaHazardRuntime.UniqueWarning)
                return;
            if (IsImmune)
                return;
            if (_jump != null && !_jump.IsGroundedStable)
                return;
            if (Time.time < _nextTripCheck)
                return;

            _nextTripCheck = Time.time + Mathf.Max(0.25f, t.rockTripInterval);
            float chance = t.rockTripChance + _tripRamp;
            if (ArenaHazardGameplay.IsLeader(_team))
                chance += t.rockTripChanceLeaderBonus;
            chance = Mathf.Clamp(chance, 0f, t.rockTripChanceMax);

            if (Random.value > chance)
            {
                _tripRamp += t.rockTripChanceRampPerSecond;
                return;
            }

            _tripRamp = 0f;
            BeginKnockdown(t);
            CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayFall();
        }

        /// <summary>
        /// Inicia el estado de derribo:
        /// 1. Tumba la cÃ¡psula 90 grados horizontalmente sobre el suelo.
        /// 2. Cancela velocidades inerciales del Rigidbody.
        /// 3. Congela la rotaciÃ³n en el eje Y.
        /// 4. Establece la marca de tiempo de finalizaciÃ³n.
        /// </summary>
        private void BeginKnockdown(ArenaHazardDirector.Tuning t)
        {
            if (_rb == null)
                return;

            float dur = t != null ? Mathf.Max(0.35f, t.rockKnockdownSeconds) : 1f;
            if (_knockedDown && Time.time < _knockUntil)
                return;

            _uprightYaw = transform.eulerAngles.y;
            _savedConstraints = _rb.constraints;
            _knockUntil = Time.time + dur;
            _knockedDown = true;
            _nextTripCheck = Time.time + dur + 1.2f;

            _rb.constraints = RigidbodyConstraints.FreezeRotationY;
            if (!_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            Quaternion down = Quaternion.Euler(0f, _uprightYaw, 90f);
            _rb.MoveRotation(down);
            transform.rotation = down;
        }

        /// <summary>
        /// Mantiene la rotaciÃ³n derribada de la cÃ¡psula durante la duraciÃ³n del derribo.
        /// Al expirar el tiempo, llama a <see cref="EndKnockdown"/>.
        /// </summary>
        private void TickKnockdown()
        {
            if (Time.time < _knockUntil)
            {
                Quaternion down = Quaternion.Euler(0f, _uprightYaw, 90f);
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                    _rb.MoveRotation(down);
                }
                else
                    transform.rotation = down;
                return;
            }

            EndKnockdown();
        }

        /// <summary>
        /// Restaura al jugador a la posiciÃ³n vertical erguida, restaura constraints fÃ­sicos
        /// y otorga un periodo de inmunidad transitorio para incorporarse sin caer de nuevo.
        /// </summary>
        private void EndKnockdown()
        {
            _knockedDown = false;
            _knockUntil = -1f;
            _immuneUntil = Time.time + 1.2f;
            Quaternion up = Quaternion.Euler(0f, _uprightYaw, 0f);
            if (_rb != null)
            {
                _rb.constraints = _savedConstraints;
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                    _rb.MoveRotation(up);
                }
            }

            transform.rotation = up;
        }

        /// <summary>
        /// Asegura que el jugador recupere su postura erguida si el componente es deshabilitado.
        /// </summary>
        private void OnDisable()
        {
            if (_knockedDown)
                EndKnockdown();
        }

        /// <summary>
        /// Crea dinÃ¡micamente el Canvas y la imagen en pantalla fija para el fogonazo de fuego si aÃºn no existe.
        /// </summary>
        private void EnsureFireOverlay()
        {
            if (_fireOverlay != null)
                return;

            Camera cam = GetComponentInChildren<Camera>(true);
            if (cam == null)
                return;

            var canvasGo = new GameObject("FireHitCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(cam.transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.2f;
            canvas.sortingOrder = 90;

            var imgGo = new GameObject("FireHit", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rt = imgGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _fireOverlay = imgGo.GetComponent<Image>();
            _fireOverlay.color = new Color(1f, 0.22f, 0.04f, 0f);
            _fireOverlay.raycastTarget = false;
        }
    }
}