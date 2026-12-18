using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÓSITO:
    /// Controlador responsable de aplicar sobre la cápsula física del jugador los efectos
    /// derivados de los peligros ambientales activos:
    /// - Gravedad adicional en <see cref="FixedUpdate"/> para simular baja gravedad sobre su Rigidbody.
    /// - Derribo autoritativo por terremoto (<see cref="UniqueScenarioHazard.Rocks"/>),
    ///   ejecutado por orden del director en Local/Host (<see cref="TriggerAuthoritativeKnockdown"/>).
    /// - Derribo físico: tumba la cápsula 90 grados, congela controles y otorga inmunidad (<see cref="IsImmune"/>)
    ///   para evitar caídas recursivas mientras el avatar ya está derribado.
    /// - Efecto de ceguera o fogonazo rojizo en cámara (<see cref="FlashFire"/>) si es golpeado por una pelota de fuego.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// Adjunto al GameObject del jugador (requiere <see cref="Rigidbody"/>) en los prefabs "Player_A" y "Player_B".
    ///
    /// DEPENDENCIAS:
    /// - <see cref="Rigidbody"/> y <see cref="PlayerJump"/> del avatar.
    /// - <see cref="PlayerTeam"/> para comprobar ventaja en el marcador e incrementar la probabilidad si va ganando.
    /// - <see cref="ArenaHazardDirector.Tuning"/> para leer duraciones y porcentajes.
    /// - <see cref="CapsuleArena.Core.Audio.SfxService"/> para reproducir sonidos de caída.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ArenaHazardPlayerDriver : MonoBehaviour
    {
        private Rigidbody _rb;
        private PlayerMotor _motor;
        private NetworkPlayerInputGate _gate;
        private NetworkObject _netObj;
        private float _knockUntil = -1f;
        private float _uprightYaw;
        private RigidbodyConstraints _savedConstraints;
        private bool _knockedDown;
        private bool _hadLocalControl;
        private float _immuneUntil = -1f;
        private float _pendingImmunitySeconds = 3f;
        private float _serverKnockdownImmuneUntil = -1f;
        private float _respawnGraceUntil = -1f;
        private Image _fireOverlay;
        private float _fireUntil;

        /// <summary>Indica si el jugador se encuentra actualmente tumbado en el suelo como consecuencia de una caída.</summary>
        public bool IsKnockedDown => _knockedDown && Time.time < _knockUntil;

        private bool IsLocallyImmune =>
            _knockedDown || (Time.time < _knockUntil) || (Time.time < _immuneUntil)
            || (Time.time < _respawnGraceUntil);

        /// <summary>
        /// Determina si el jugador es inmune a nuevos derribos (mientras está caído, en periodo de inmunidad o en gracia de respawn).
        /// </summary>
        public bool IsImmune =>
            IsLocallyImmune || (Time.time < _serverKnockdownImmuneUntil);

        /// <summary>Indica si el estado actual del peligro bloquea el procesamiento del movimiento, salto, dash y ataques.</summary>
        public bool BlocksControl => IsKnockedDown;

        /// <summary>
        /// Cachea dependencias locales del jugador.
        /// </summary>
        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _motor = GetComponent<PlayerMotor>();
            _gate = GetComponentInParent<NetworkPlayerInputGate>();
            _netObj = GetComponent<NetworkObject>() ?? GetComponentInParent<NetworkObject>();
        }

        private bool HasLocalControlAuthority()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening)
                return true;
            return _netObj == null || (_netObj.IsSpawned && _netObj.IsOwner);
        }

        /// <summary>
        /// En cada paso de físicas, mantiene el estado de derribo si procede o aplica gravedad extra.
        /// </summary>
        private void FixedUpdate()
        {
            if (_rb == null || !HasLocalControlAuthority())
                return;

            if (_knockedDown)
            {
                TickKnockdown();
                return;
            }

            var t = HazardSettings.ResolveTuning();
            if (t == null)
                return;

            Vector3 extra = ArenaHazardGameplay.ExtraGravity(t);
            if (extra.sqrMagnitude > 0.0001f)
                _rb.AddForce(extra, ForceMode.Acceleration);
        }

        /// <summary>
        /// Modula la opacidad y fade out del overlay rojizo de ceguera por fuego sobre la cámara.
        /// </summary>
        private void Update()
        {
            if (_fireOverlay == null || !HasLocalControlAuthority())
                return;

            float a = 0f;
            if (_fireUntil > Time.unscaledTime)
            {
                var tuning = HazardSettings.ResolveTuning();
                float t = tuning != null ? tuning.fireScreenSeconds : 1.8f;
                a = Mathf.Clamp01((_fireUntil - Time.unscaledTime) / Mathf.Max(0.1f, t)) * 0.7f;
            }

            var c = _fireOverlay.color;
            c.a = a;
            _fireOverlay.color = c;
        }

        /// <summary>
        /// Dispara el efecto de flash de fuego en la pantalla del jugador durante el número de segundos especificado.
        /// </summary>
        /// <param name="seconds">Tiempo de permanencia del fogonazo.</param>
        public void FlashFire(float seconds)
        {
            if (!HasLocalControlAuthority())
                return;
            EnsureFireOverlay();
            _fireUntil = Time.unscaledTime + Mathf.Max(0.1f, seconds);
        }

        /// <summary>
        /// Comprueba si este jugador está en condiciones válidas para ser candidato en el sorteo del terremoto.
        /// </summary>
        public bool CanParticipateInEarthquake(
            PlayerRespawnManager respawnMgr,
            bool hasBounds,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            bool isOnline)
        {
            if (!enabled || !gameObject.activeInHierarchy || IsImmune || BlocksControl)
                return false;

            if (isOnline && (_netObj == null || !_netObj.IsSpawned))
                return false;

            Vector3 evalPos = (_gate != null && isOnline)
                ? _gate.GetServerEvaluationPosition(transform)
                : transform.position;

            if (!PlayerRespawnManager.IsFinitePosition(evalPos))
                return false;

            if (hasBounds && respawnMgr != null && respawnMgr.IsOutOfBounds(evalPos, minX, maxX, minZ, maxZ, 1.0f, -4.0f))
                return false;

            return true;
        }

        /// <summary>
        /// Reserva en el servidor la ventana combinada de derribo e inmunidad individual para evitar selecciones duplicadas.
        /// </summary>
        public void ReserveServerKnockdownWindow(float duration, float immunity)
        {
            _serverKnockdownImmuneUntil = Time.time + Mathf.Max(0.25f, duration) + Mathf.Max(0f, immunity);
        }

        /// <summary>
        /// Registra una ventana de gracia tras un teletransporte o respawn individual.
        /// </summary>
        public void NotifyRespawnGrace(float seconds)
        {
            _respawnGraceUntil = Mathf.Max(_respawnGraceUntil, Time.time + Mathf.Max(0f, seconds));
        }

        /// <summary>
        /// Ejecuta el derribo autoritativo ordenado por Local o por el Host en el jugador propietario.
        /// </summary>
        public void TriggerAuthoritativeKnockdown(float duration, float immunity)
        {
            if (!HasLocalControlAuthority() || _rb == null || IsLocallyImmune)
                return;

            BeginKnockdown(duration, immunity);
        }

        /// <summary>
        /// Limpia cualquier derribo activo al ejecutarse un respawn o teletransporte de emergencia.
        /// </summary>
        public void ClearKnockdownImmediate()
        {
            _serverKnockdownImmuneUntil = -1f;
            if (_knockedDown)
            {
                bool canRestoreLocal = (_netObj == null || _netObj.IsOwner)
                    && (_hadLocalControl || HasLocalControlAuthority());
                if (canRestoreLocal)
                    EndKnockdown();
                else
                {
                    _knockedDown = false;
                    _hadLocalControl = false;
                    _knockUntil = -1f;
                }
            }
            else
            {
                _hadLocalControl = false;
            }
        }

        /// <summary>
        /// Inicia el estado de derribo:
        /// 1. Tumba la cápsula 90 grados sobre el suelo manteniendo su orientación horizontal previa.
        /// 2. Detiene un dash activo y anula la inercia horizontal voluntaria previa preservando gravedad y fuerzas posteriores.
        /// 3. Congela la rotación automática física y programa su recuperación e inmunidad posterior.
        /// </summary>
        private void BeginKnockdown(float duration, float immunity)
        {
            if (_rb == null || _knockedDown)
                return;

            if (_motor == null)
                _motor = GetComponent<PlayerMotor>();
            _motor?.CancelDashForControlBlock();

            float dur = Mathf.Max(0.25f, duration);
            _uprightYaw = transform.eulerAngles.y;
            _savedConstraints = _rb.constraints;
            _knockUntil = Time.time + dur;
            _pendingImmunitySeconds = Mathf.Max(0f, immunity);
            _knockedDown = true;
            _hadLocalControl = true;

            _rb.constraints = RigidbodyConstraints.FreezeRotation;
            if (!_rb.isKinematic)
            {
                Vector3 v = _rb.linearVelocity;
                _rb.linearVelocity = new Vector3(0f, v.y, 0f);
                _rb.angularVelocity = Vector3.zero;
            }

            Quaternion down = Quaternion.Euler(0f, _uprightYaw, 90f);
            _rb.MoveRotation(down);
            transform.rotation = down;
            CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayFall();
            _gate?.PublishPoseImmediate();
        }

        /// <summary>
        /// Mantiene la rotación derribada de la cápsula durante la duración del derribo sin anular fuerzas externas ni gravedad.
        /// Al expirar el tiempo o congelarse el partido, llama a <see cref="EndKnockdown"/>.
        /// </summary>
        private void TickKnockdown()
        {
            if (GameStateManager.IsFrozenNow)
            {
                EndKnockdown();
                return;
            }

            if (Time.time < _knockUntil)
            {
                Quaternion down = Quaternion.Euler(0f, _uprightYaw, 90f);
                if (!_rb.isKinematic)
                {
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
        /// Restaura al jugador a la posición vertical erguida, recupera constraints físicos
        /// y otorga el periodo individual de inmunidad configurado.
        /// </summary>
        private void EndKnockdown()
        {
            _knockedDown = false;
            _hadLocalControl = false;
            _knockUntil = -1f;
            _immuneUntil = Time.time + Mathf.Max(0f, _pendingImmunitySeconds);
            Quaternion up = Quaternion.Euler(0f, _uprightYaw, 0f);
            if (_rb != null)
            {
                _rb.constraints = _savedConstraints;
                if (!_rb.isKinematic)
                {
                    _rb.angularVelocity = Vector3.zero;
                    _rb.MoveRotation(up);
                }
            }

            transform.rotation = up;
            _gate?.PublishPoseImmediate();
        }

        /// <summary>
        /// Asegura que el jugador recupere su postura erguida si el componente es deshabilitado.
        /// </summary>
        private void OnDisable()
        {
            ClearKnockdownImmediate();
        }

        /// <summary>
        /// Crea dinámicamente el Canvas y la imagen en pantalla fija para el fogonazo de fuego si aún no existe.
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