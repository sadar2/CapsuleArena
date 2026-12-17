using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Controlador fÃ­sico, estÃ©tico y de comportamiento reactivo para los modificadores aplicables a la pelota:
    /// - Pelota de Hierro (<see cref="BallHazard.Iron"/>): Acumula velocidad incremental tras cada disparo de los jugadores
    ///   (<see cref="OnKicked"/> hasta el tope configurado), decae en velocidad cinÃ©tica tras rebotar en superficies sÃ³lidas,
    ///   y transmite retroceso violento (<see cref="HitPlayer"/>) a cualquier avatar que la reciba a alta velocidad.
    /// - Pelota de Fuego (<see cref="BallHazard.Fire"/>): Emite una densa nube de humo Ã­gneo (<see cref="EnsureSmoke"/>),
    ///   reproduce un bucle de audio llameante (<see cref="EnsureFireAudio"/>) y produce ceguera rojiza en pantalla
    ///   (<see cref="ArenaHazardPlayerDriver.FlashFire"/>) en el jugador que reciba el pelotazo.
    /// - Pelota Explosiva (<see cref="BallHazard.Explosive"/>): Se activa al ser pateada con golpe fuerte (<see cref="HitType.Strong"/>),
    ///   ignora temporalmente al lanzador y detona al chocar con otro jugador, pared o suelo (<see cref="TryExplodeAfterKick"/>,
    ///   <see cref="Explode"/>), aplicando una onda expansiva de fuerza radial (<see cref="Rigidbody.AddExplosionForce"/>),
    ///   sonido de detonaciÃ³n y partÃ­culas volumÃ©tricas de explosiÃ³n (<see cref="SpawnExplosionFx"/>).
    /// - Efectos comunes: DesvÃ­o continuo por aceleraciÃ³n de viento lateral (<see cref="ApplyWind"/>) y generaciÃ³n
    ///   de bocanadas de polvo al rebotar violentamente contra la arena (<see cref="TrySpawnImpactDust"/>).
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Adjunto al GameObject de la pelota de juego ("Ball", requiere <see cref="Rigidbody"/>).
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="Rigidbody"/> y <see cref="ballRenderer"/>: Para fÃ­sicas y sustituciÃ³n dinÃ¡mica de materiales.
    /// - <see cref="HazardVfxCatalog"/>: CatÃ¡logo de materiales, prefabs de humo/polvo/explosiÃ³n y clips de audio.
    /// - <see cref="ArenaHazardDirector"/>: Para consultar parÃ¡metros cinÃ©ticos y de daÃ±o.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ArenaHazardBallDriver : MonoBehaviour
    {
        [Tooltip("Sistema de partÃ­culas para el efecto de humo de fuego en la pelota.")]
        [SerializeField] private ParticleSystem smokeParticles;
        [Tooltip("Renderer de la malla de la pelota donde se aplican los materiales de los peligros.")]
        [SerializeField] private Renderer ballRenderer;
        [Tooltip("Factor de escala del emisor de partÃ­culas de humo de fuego.")]
        [SerializeField] private float fireSmokeScale = 1.35f;

        private GameObject _dustRoot;
        private ParticleSystem[] _dustSystems = System.Array.Empty<ParticleSystem>();
        private float _dustStopAt = -1f;
        private float _nextDustTime;

        private Rigidbody _rb;
        private BallController _ball;
        private Material _standardMat;
        private Material _metallicMat;
        private Material _bombMat;
        private Material _fireOverlayMat;
        private GameObject _fireOverlayGo;
        private AudioSource _fireSource;
        private GameStateManager _gameState;
        private float _ironCarrySpeed;
        private bool _ironDecaying;
        private bool _explosiveArmed;
        private bool _explodeOnGround;
        private float _explosiveIgnoreUntil;
        private int _missileOwnerId = int.MinValue;
        private readonly HashSet<int> _armIgnoreColliderIds = new HashSet<int>();
        private readonly Collider[] _armOverlap = new Collider[32];
        private static Material _fireSmokeMat;
        private BallHazard _lastEffectiveBallHazard = BallHazard.None;
        private bool _hasInitializedHazardState;

        /// <summary>
        /// Inicializa referencias fÃ­sicas, carga materiales del catÃ¡logo, prepara emisores de partÃ­culas y audio,
        /// y se suscribe a los cambios de peligros en <see cref="ArenaHazardRuntime"/>.
        /// </summary>
        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _ball = GetComponent<BallController>();
            if (ballRenderer == null)
                ballRenderer = GetComponentInChildren<Renderer>();

            LoadBallMaterials();
            EnsureFireAudio();
            EnsureSmoke();
            EnsureImpactDust();
            ArenaHazardRuntime.OnChanged += OnHazardChanged;
            _lastEffectiveBallHazard = !ArenaHazardRuntime.BallWarning ? ArenaHazardRuntime.Ball : BallHazard.None;
            _hasInitializedHazardState = true;
            ApplyBallMaterial();
        }

        /// <summary>
        /// Desvincula eventos, apaga emisores de audio y limpia objetos auxiliares al destruirse.
        /// </summary>
        private void OnDestroy()
        {
            ArenaHazardRuntime.OnChanged -= OnHazardChanged;
            SetFireAudio(false);
            ApplyStandardBallMaterial();
            if (_dustRoot != null)
                Destroy(_dustRoot);
        }

        /// <summary>
        /// Sobrecarga bÃ¡sica invocada al patear la pelota con golpe ligero.
        /// </summary>
        public float OnKicked(float requestedSpeed)
        {
            return OnKicked(requestedSpeed, null, HitType.Light);
        }

        /// <summary>
        /// NotificaciÃ³n recibida cuando un avatar impacta la pelota:
        /// - En pelota explosiva: se arma el proyectil (<see cref="_explosiveArmed"/>), registrando si fue golpe fuerte para detonar en suelo.
        /// - En pelota de hierro: acumula velocidad cinÃ©tica adicional sumando <see cref="ArenaHazardDirector.Tuning.ironSpeedPerHit"/>.
        /// </summary>
        /// <param name="requestedSpeed">Velocidad de salida solicitada por el jugador.</param>
        /// <param name="hitter">Avatar que ejecuta el disparo.</param>
        /// <param name="hitType">Tipo de impacto (Ligero o Fuerte).</param>
        /// <returns>Velocidad final de salida calculada.</returns>
        public float OnKicked(float requestedSpeed, PlayerMotor hitter, HitType hitType)
        {
            if (ArenaHazardRuntime.Ball == BallHazard.Explosive && !ArenaHazardRuntime.BallWarning)
            {
                _explosiveArmed = true;
                _explodeOnGround = hitType == HitType.Strong;
                _missileOwnerId = hitter != null ? hitter.GetInstanceID() : int.MinValue;
                float ignore = 0.3f;
                var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
                if (t != null)
                    ignore = Mathf.Max(0.22f, t.explosiveArmIgnoreSeconds);
                _explosiveIgnoreUntil = Time.time + ignore;
                SnapshotArmContacts();
            }

            if (ArenaHazardRuntime.Ball != BallHazard.Iron || ArenaHazardRuntime.BallWarning)
                return requestedSpeed;

            var ironTuning = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            if (ironTuning == null)
                return requestedSpeed;

            _ironDecaying = false;
            _ironCarrySpeed = Mathf.Min(
                ironTuning.ironMaxSpeed,
                Mathf.Max(_ironCarrySpeed, requestedSpeed) + ironTuning.ironSpeedPerHit);
            return _ironCarrySpeed;
        }

        /// <summary>
        /// Actualiza materiales, bucles de audio de fuego y estados de armado al cambiar los peligros globales.
        /// </summary>
        private void OnHazardChanged()
        {
            BallHazard currentEffectiveBall = !ArenaHazardRuntime.BallWarning
                ? ArenaHazardRuntime.Ball
                : BallHazard.None;

            if (_hasInitializedHazardState && currentEffectiveBall != _lastEffectiveBallHazard)
            {
                CapsuleArena.Core.Audio.SfxService.EnsureInstance()?.PlayMorphing();
            }

            _lastEffectiveBallHazard = currentEffectiveBall;
            _hasInitializedHazardState = true;

            ApplyBallMaterial();

            bool fireOn = ArenaHazardRuntime.Ball == BallHazard.Fire && !ArenaHazardRuntime.BallWarning;
            SetSmokePlaying(fireOn);
            SetFireAudio(fireOn);

            if (ArenaHazardRuntime.Ball != BallHazard.Iron)
            {
                _ironCarrySpeed = 0f;
                _ironDecaying = false;
            }

            if (ArenaHazardRuntime.Ball != BallHazard.Explosive)
            {
                _explosiveArmed = false;
                _explodeOnGround = false;
                _missileOwnerId = int.MinValue;
                _armIgnoreColliderIds.Clear();
            }
        }

        /// <summary>
        /// EvalÃºa si se autoriza a un jugador golpear la pelota segÃºn su estado;
        /// si estÃ¡ armada en modo explosivo, Ãºnicamente admite golpes fuertes.
        /// </summary>
        public bool AllowHit(PlayerMotor hitter, HitType hitType)
        {
            if (ArenaHazardRuntime.Ball != BallHazard.Explosive || ArenaHazardRuntime.BallWarning)
                return true;
            if (!_explosiveArmed)
                return true;
            return hitType == HitType.Strong;
        }

        /// <summary>
        /// Provoca la detonaciÃ³n inmediata de la pelota explosiva en el punto indicado.
        /// </summary>
        public void ExplodeAt(Vector3 point)
        {
            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            if (t == null)
            {
                SpawnExplosionFx(point);
                return;
            }

            _explosiveArmed = false;
            _explodeOnGround = false;
            Explode(point, t);
        }

        /// <summary>
        /// Emite exclusivamente el efecto visual y sonoro de explosiÃ³n sin aplicar fuerzas fÃ­sicas a los cuerpos.
        /// </summary>
        public static void PlayExplosionOnly(Vector3 point)
        {
            SpawnExplosionFx(point);
        }

        /// <summary>
        /// Registra una instantÃ¡nea de los colisionadores en contacto Ã­ntimo con la pelota en el momento del saque
        /// para que la detonaciÃ³n ignore colisiones accidentales inmediatas con el propio lanzador.
        /// </summary>
        public void SnapshotArmContacts()
        {
            _armIgnoreColliderIds.Clear();
            Collider self = GetComponent<Collider>();
            int n = Physics.OverlapSphereNonAlloc(transform.position, 0.7f, _armOverlap, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _armOverlap[i];
                if (c == null || c == self)
                    continue;
                _armIgnoreColliderIds.Add(c.GetInstanceID());
            }
        }

        /// <summary>
        /// Restablece los parÃ¡metros de detonaciÃ³n y seguridad tras un gol o reinicio de saque.
        /// </summary>
        public void ResetAfterKickoff()
        {
            _explosiveArmed = false;
            _explodeOnGround = false;
            _missileOwnerId = int.MinValue;
            _explosiveIgnoreUntil = -1f;
            _armIgnoreColliderIds.Clear();
        }

        /// <summary>
        /// En cada paso de fÃ­sicas: aplica la aceleraciÃ³n del viento sobre la pelota y calcula
        /// el decaimiento gradual de velocidad cinÃ©tica si la pelota de hierro estÃ¡ en fase de desaceleraciÃ³n.
        /// </summary>
        private void FixedUpdate()
        {
            ApplyWind();

            if (ArenaHazardRuntime.Ball != BallHazard.Iron || ArenaHazardRuntime.BallWarning)
                return;
            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            if (t == null || _rb == null || !_ironDecaying)
                return;

            Vector3 v = _rb.linearVelocity;
            Vector3 xz = new Vector3(v.x, 0f, v.z);
            float mag = xz.magnitude;
            if (mag < 0.05f)
                return;

            float newMag = Mathf.Max(0f, mag - t.ironDecayPerSecond * mag * Time.fixedDeltaTime);
            xz = xz / mag * newMag;
            _ironCarrySpeed = newMag;
            _rb.linearVelocity = new Vector3(xz.x, v.y, xz.z);
        }

        /// <summary>
        /// Empuja el Rigidbody de la pelota si el peligro de viento lateral estÃ¡ activo.
        /// </summary>
        private void ApplyWind()
        {
            if (_rb == null || _rb.isKinematic)
                return;
            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            Vector3 wind = ArenaHazardGameplay.WindAcceleration(t, forBall: true);
            if (wind.sqrMagnitude > 0.0001f)
                _rb.AddForce(wind, ForceMode.Acceleration);
        }

        /// <summary>
        /// Monitoriza la expiraciÃ³n de las partÃ­culas de polvo de impacto y pausa el audio de fuego durante pausas.
        /// </summary>
        private void Update()
        {
            if (_dustRoot != null && _dustRoot.activeSelf && _dustStopAt > 0f && Time.time >= _dustStopAt)
                StopImpactDust();

            if (_fireSource != null && _fireSource.clip != null
                && ArenaHazardRuntime.Ball == BallHazard.Fire
                && !ArenaHazardRuntime.BallWarning)
            {
                if (_gameState == null)
                    _gameState = FindFirstObjectByType<GameStateManager>();
                bool paused = _gameState != null && _gameState.IsPaused;
                if (paused)
                    _fireSource.Pause();
                else if (!_fireSource.isPlaying)
                    _fireSource.UnPause();
            }
        }

        /// <summary>
        /// Procesa colisiones de la pelota:
        /// - Desencadena polvo de impacto en choques duros contra la pista.
        /// - Reproduce efectos de voz de dolor en jugadores impactados.
        /// - Aplica retroceso severo si es de hierro o ceguera si es de fuego.
        /// - Comprueba si debe detonar si es explosiva.
        /// </summary>
        private void OnCollisionEnter(Collision collision)
        {
            var ball = _ball != null ? _ball : GetComponent<BallController>();
            if (ball != null && ball.IsCarried)
                return;

            var motor = collision.collider.GetComponentInParent<PlayerMotor>();
            bool environment = motor == null;
            if (environment)
                TrySpawnImpactDust(collision);

            if (motor != null)
            {
                float impact = collision.relativeVelocity.magnitude;
                if (_rb != null)
                    impact = Mathf.Max(impact, _rb.linearVelocity.magnitude);
                PlayerHitVoice.TryPlay(motor, impact);
            }

            if (environment)
                NotifyBallGroundContact(collision, ball);

            if (ArenaHazardRuntime.BallWarning || ArenaHazardRuntime.Ball == BallHazard.None)
                return;

            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            if (t == null)
                return;

            if (motor != null)
                HitPlayer(motor, t);

            if (environment && ArenaHazardRuntime.Ball == BallHazard.Iron)
            {
                if (!_ironDecaying && _rb != null)
                {
                    Vector3 v = _rb.linearVelocity;
                    Vector3 xz = new Vector3(v.x, 0f, v.z) * t.ironDecayOnSurface;
                    _rb.linearVelocity = new Vector3(xz.x, v.y, xz.z);
                    _ironCarrySpeed = xz.magnitude;
                }

                _ironDecaying = true;
            }

            if (ArenaHazardRuntime.Ball == BallHazard.Explosive)
                TryExplodeAfterKick(collision, t);
        }

        private void OnCollisionStay(Collision collision)
        {
            var ball = _ball != null ? _ball : GetComponent<BallController>();
            if (ball == null || ball.IsCarried || collision.contactCount <= 0)
                return;
            if (collision.GetContact(0).normal.y <= 0.45f)
                return;
            if (collision.collider.GetComponentInParent<PlayerMotor>() != null)
                return;

            ball.NotifyGroundHit();
        }

        private static void NotifyBallGroundContact(Collision collision, BallController ball)
        {
            if (ball == null || collision.contactCount <= 0)
                return;
            if (collision.GetContact(0).normal.y > 0.45f)
                ball.NotifyGroundHit();
        }

        /// <summary>
        /// Aplica los efectos mecÃ¡nicos resultantes de impactar a un jugador:
        /// retroceso de gran fuerza para pelota de hierro o fogonazo visual para pelota de fuego.
        /// </summary>
        private void HitPlayer(PlayerMotor motor, ArenaHazardDirector.Tuning t)
        {
            var prb = motor.GetComponent<Rigidbody>();
            if (prb == null)
                return;

            Vector3 away = motor.transform.position - transform.position;
            away.y = 0.15f;
            if (away.sqrMagnitude < 0.0001f)
                away = Vector3.up;
            away.Normalize();

            float speed = _rb != null ? _rb.linearVelocity.magnitude : 8f;

            if (ArenaHazardRuntime.Ball == BallHazard.Iron)
                prb.AddForce(away * (speed * t.ironKnockbackScale) + Vector3.up * 3f, ForceMode.VelocityChange);
            else if (ArenaHazardRuntime.Ball == BallHazard.Fire)
            {
                var driver = motor.GetComponent<ArenaHazardPlayerDriver>();
                driver?.FlashFire(t.fireScreenSeconds);
            }
        }

        private void OnCollisionExit(Collision collision)
        {
            if (collision == null || collision.collider == null)
                return;
            _armIgnoreColliderIds.Remove(collision.collider.GetInstanceID());
        }

        /// <summary>
        /// Comprueba si se cumplen las condiciones para detonar la pelota armada tras una colisiÃ³n.
        /// </summary>
        private void TryExplodeAfterKick(Collision collision, ArenaHazardDirector.Tuning t)
        {
            if (!_explosiveArmed || t == null)
                return;
            if (collision == null || collision.contactCount <= 0)
                return;

            var hitCol = collision.collider;
            var motor = hitCol != null ? hitCol.GetComponentInParent<PlayerMotor>() : null;
            if (motor != null && motor.GetInstanceID() == _missileOwnerId && Time.time < _explosiveIgnoreUntil)
                return;

            if (hitCol != null && _armIgnoreColliderIds.Contains(hitCol.GetInstanceID()))
                return;

            bool isGround = false;
            if (collision.contactCount > 0)
                isGround = collision.GetContact(0).normal.y > 0.45f;

            if (isGround && !_explodeOnGround)
                return;

            _explosiveArmed = false;
            _explodeOnGround = false;
            _armIgnoreColliderIds.Clear();
            Explode(collision.GetContact(0).point, t);
        }

        /// <summary>
        /// Ejecuta la onda expansiva: emite VFX de explosiÃ³n y aplica impulso de dispersiÃ³n
        /// (<see cref="Rigidbody.AddExplosionForce"/>) a todos los jugadores situados dentro del radio.
        /// </summary>
        private void Explode(Vector3 point, ArenaHazardDirector.Tuning t)
        {
            SpawnExplosionFx(point);

            var cols = Physics.OverlapSphere(point, t.explosiveRadius);
            for (int i = 0; i < cols.Length; i++)
            {
                var p = cols[i].GetComponentInParent<PlayerMotor>();
                if (p == null)
                    continue;
                var prb = p.GetComponent<Rigidbody>();
                if (prb == null)
                    continue;
                prb.AddExplosionForce(t.explosiveForce, point, t.explosiveRadius, t.explosiveUpBias, ForceMode.VelocityChange);
            }
        }

        /// <summary>
        /// Carga los materiales especiales de la pelota desde el catÃ¡logo <see cref="HazardVfxCatalog"/>.
        /// </summary>
        private void LoadBallMaterials()
        {
            var catalog = HazardVfxCatalog.Load();
            if (catalog != null)
            {
                _standardMat = catalog.standardBallMaterial;
                _metallicMat = catalog.metallicBallMaterial;
                _bombMat = catalog.bombBallMaterial;
                _fireOverlayMat = catalog.fireOverlayMaterial;
            }

            if (_standardMat == null && ballRenderer != null)
                _standardMat = ballRenderer.sharedMaterial;
        }

        /// <summary>
        /// Aplica sobre el Renderer de la pelota el material acorde al modificador activo (hierro, bomba o fuego).
        /// </summary>
        private void ApplyBallMaterial()
        {
            if (ballRenderer == null)
                return;

            bool active = !ArenaHazardRuntime.BallWarning;
            bool isFire = active && ArenaHazardRuntime.Ball == BallHazard.Fire;

            // En pelota de fuego, ocultamos la malla sólida para que la pelota sea invisible dentro del humo
            if (isFire)
            {
                ballRenderer.enabled = false;
                SetFireOverlayVisible(false);
                return;
            }

            // Para los demás peligros o modo normal, restauramos la visibilidad de la malla
            ballRenderer.enabled = true;

            Material baseMat = _standardMat;
            if (active && ArenaHazardRuntime.Ball == BallHazard.Iron && _metallicMat != null)
                baseMat = _metallicMat;
            else if (active && ArenaHazardRuntime.Ball == BallHazard.Explosive && _bombMat != null)
                baseMat = _bombMat;

            if (baseMat == null)
                baseMat = ballRenderer.sharedMaterial;

            if (baseMat != null)
                ballRenderer.sharedMaterial = baseMat;

            SetFireOverlayVisible(false);
        }

        private void ApplyStandardBallMaterial()
        {
            if (ballRenderer != null)
            {
                ballRenderer.enabled = true;
                if (_standardMat != null)
                    ballRenderer.sharedMaterial = _standardMat;
            }
            SetFireOverlayVisible(false);
        }

        private void SetFireOverlayVisible(bool on)
        {
            if (on)
                EnsureFireOverlay();
            if (_fireOverlayGo != null && _fireOverlayGo.activeSelf != on)
                _fireOverlayGo.SetActive(on);
        }

        private void EnsureFireOverlay()
        {
            if (_fireOverlayGo != null || _fireOverlayMat == null || ballRenderer == null)
                return;

            var meshFilter = ballRenderer.GetComponent<MeshFilter>();
            if (meshFilter == null || meshFilter.sharedMesh == null)
                return;

            _fireOverlayGo = new GameObject("FireMaterialOverlay");
            _fireOverlayGo.transform.SetParent(ballRenderer.transform, false);
            _fireOverlayGo.transform.localPosition = Vector3.zero;
            _fireOverlayGo.transform.localRotation = Quaternion.identity;
            _fireOverlayGo.transform.localScale = Vector3.one * 1.04f;

            var overlayFilter = _fireOverlayGo.AddComponent<MeshFilter>();
            overlayFilter.sharedMesh = meshFilter.sharedMesh;
            var overlayRenderer = _fireOverlayGo.AddComponent<MeshRenderer>();
            overlayRenderer.sharedMaterial = _fireOverlayMat;
            overlayRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            overlayRenderer.receiveShadows = false;
            _fireOverlayGo.SetActive(false);
        }

        private void EnsureFireAudio()
        {
            if (_fireSource == null)
            {
                _fireSource = GetComponent<AudioSource>();
                if (_fireSource == null)
                    _fireSource = gameObject.AddComponent<AudioSource>();
                _fireSource.playOnAwake = false;
                _fireSource.loop = true;
                _fireSource.spatialBlend = 1f;
                _fireSource.dopplerLevel = 0f;
                _fireSource.rolloffMode = AudioRolloffMode.Linear;
                _fireSource.minDistance = 2f;
                _fireSource.maxDistance = 28f;
                _fireSource.volume = 0.7f * CapsuleArena.Core.Audio.SfxService.VolumeScale;
            }

            if (_fireSource.clip == null)
            {
                var catalog = HazardVfxCatalog.Load();
                if (catalog != null)
                    _fireSource.clip = catalog.fireLoopClip;
            }
        }

        private void SetFireAudio(bool on)
        {
            EnsureFireAudio();
            if (_fireSource == null || _fireSource.clip == null)
                return;

            if (on)
            {
                _fireSource.volume = 0.7f * CapsuleArena.Core.Audio.SfxService.VolumeScale;
                if (!_fireSource.isPlaying)
                    _fireSource.Play();
            }
            else
            {
                _fireSource.Stop();
            }
        }

        private void SetSmokePlaying(bool on)
        {
            if (smokeParticles == null)
                return;

            var systems = smokeParticles.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null)
                    continue;
                var em = ps.emission;
                em.enabled = on;
                if (on)
                    ps.Play(true);
                else
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void EnsureSmoke()
        {
            if (smokeParticles != null)
                return;

            var catalog = HazardVfxCatalog.Load();
            GameObject prefab = catalog != null ? catalog.fireSmokePrefab : null;
            float baseScale = fireSmokeScale > 0.01f ? fireSmokeScale : 1.35f;
            // 50% más ancho en X/Z (1.5x) y 20% más alto en Y (1.2x) para ocultar y dificultar atinar al balón
            Vector3 smokeScale = new Vector3(baseScale * 1.5f, baseScale * 1.2f, baseScale * 1.5f);

            if (prefab != null)
            {
                var instance = Instantiate(prefab, transform);
                instance.name = "HazardFireSmoke";
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = smokeScale;
                smokeParticles = instance.GetComponent<ParticleSystem>()
                    ?? instance.GetComponentInChildren<ParticleSystem>(true);
                StyleFireSmokeCloud(instance);
                SetSmokePlaying(false);
                return;
            }

            var go = new GameObject("HazardFireSmoke");
            go.transform.SetParent(transform, false);
            go.transform.localScale = smokeScale;
            smokeParticles = go.AddComponent<ParticleSystem>();
            StyleFireSmokeCloud(go);
            smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void StyleFireSmokeCloud(GameObject root)
        {
            if (root == null)
                return;

            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            Material smokeMat = EnsureFireSmokeMaterial(systems);
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null)
                    continue;

                var main = ps.main;
                main.loop = true;
                main.playOnAwake = false;
                main.prewarm = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.startLifetime = 1.15f;
                main.startSpeed = 0.08f;
                main.startSize = 1.65f;
                main.startColor = new Color(0.02f, 0.02f, 0.02f, 0.9f);
                main.maxParticles = 380;
                main.gravityModifier = 0f;

                var emission = ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 135f;

                var shape = ps.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Sphere;
                shape.radius = 0.28f;
                shape.radiusThickness = 1f;
                shape.scale = new Vector3(1.5f, 1.2f, 1.5f);

                var vel = ps.velocityOverLifetime;
                vel.enabled = false;
                var force = ps.forceOverLifetime;
                force.enabled = false;

                var color = ps.colorOverLifetime;
                color.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(0.03f, 0.03f, 0.03f), 0f),
                        new GradientColorKey(new Color(0.06f, 0.06f, 0.06f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0.55f, 0f),
                        new GradientAlphaKey(0.92f, 0.22f),
                        new GradientAlphaKey(0.82f, 0.65f),
                        new GradientAlphaKey(0.22f, 1f)
                    });
                color.color = gradient;

                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, 1.35f);

                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                if (renderer != null)
                {
                    renderer.maxParticleSize = 3.5f;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    if (smokeMat != null)
                    {
                        var mats = renderer.sharedMaterials;
                        if (mats == null || mats.Length == 0)
                        {
                            renderer.sharedMaterial = smokeMat;
                        }
                        else
                        {
                            for (int m = 0; m < mats.Length; m++)
                                mats[m] = smokeMat;
                            renderer.sharedMaterials = mats;
                        }
                    }
                }
            }
        }

        private static Material EnsureFireSmokeMaterial(ParticleSystem[] systems)
        {
            if (_fireSmokeMat != null)
                return _fireSmokeMat;

            Texture tex = null;
            if (systems != null)
            {
                for (int i = 0; i < systems.Length && tex == null; i++)
                {
                    if (systems[i] == null)
                        continue;
                    tex = ExtractParticleTexture(systems[i].GetComponent<ParticleSystemRenderer>());
                }
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (shader == null)
                return null;

            _fireSmokeMat = new Material(shader)
            {
                name = "HazardFireSmoke",
                hideFlags = HideFlags.HideAndDontSave
            };

            if (tex != null)
            {
                _fireSmokeMat.mainTexture = tex;
                if (_fireSmokeMat.HasProperty("_BaseMap"))
                    _fireSmokeMat.SetTexture("_BaseMap", tex);
                if (_fireSmokeMat.HasProperty("_MainTex"))
                    _fireSmokeMat.SetTexture("_MainTex", tex);
            }

            ConfigureAlphaBlendUnlit(_fireSmokeMat);
            return _fireSmokeMat;
        }

        private static Texture ExtractParticleTexture(ParticleSystemRenderer renderer)
        {
            if (renderer == null)
                return null;
            var src = renderer.sharedMaterial;
            if (src == null)
                return null;
            if (src.HasProperty("_BaseMap"))
            {
                var tex = src.GetTexture("_BaseMap");
                if (tex != null)
                    return tex;
            }
            if (src.HasProperty("_MainTex"))
            {
                var tex = src.GetTexture("_MainTex");
                if (tex != null)
                    return tex;
            }
            return src.mainTexture;
        }

        private static void ConfigureAlphaBlendUnlit(Material mat)
        {
            if (mat == null)
                return;

            if (mat.HasProperty("_Surface"))
                mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend"))
                mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_ColorMode"))
                mat.SetFloat("_ColorMode", 0f);
            if (mat.HasProperty("_SrcBlend"))
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend"))
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_SrcBlendAlpha"))
                mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha"))
                mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite"))
                mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_AlphaClip"))
                mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BaseColorAddSubDiff"))
                mat.SetVector("_BaseColorAddSubDiff", Vector4.zero);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_COLOROVERLAY_ON");
            mat.DisableKeyword("_COLORCOLOR_ON");
            mat.DisableKeyword("_COLORADDSUBDIFF_ON");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;
            mat.SetShaderPassEnabled("DepthOnly", false);
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
        }

        private void TrySpawnImpactDust(Collision collision)
        {
            if (collision == null || collision.contactCount <= 0)
                return;
            if (Time.time < _nextDustTime)
                return;

            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            float minSpeed = t != null ? t.impactDustMinSpeed : 2.2f;
            float duration = t != null ? t.impactDustDuration : 0.5f;
            float scale = t != null ? t.impactDustScale : 0.67f;
            float cooldown = t != null ? t.impactDustCooldown : 0.12f;

            if (collision.relativeVelocity.magnitude < minSpeed)
                return;

            EnsureImpactDust();
            if (_dustRoot == null || _dustSystems.Length == 0)
                return;

            ContactPoint contact = collision.GetContact(0);
            Vector3 n = contact.normal.sqrMagnitude > 0.0001f ? contact.normal : Vector3.up;
            _dustRoot.transform.SetPositionAndRotation(
                contact.point + n * 0.04f,
                Quaternion.LookRotation(n));
            _dustRoot.transform.localScale = Vector3.one * Mathf.Max(0.05f, scale);
            _dustRoot.SetActive(true);

            for (int i = 0; i < _dustSystems.Length; i++)
            {
                var ps = _dustSystems[i];
                if (ps == null)
                    continue;

                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                main.duration = Mathf.Max(0.05f, duration);
                main.startLifetime = Mathf.Max(0.05f, duration);
                ps.Play(true);
            }

            _dustStopAt = Time.time + Mathf.Max(0.05f, duration);
            _nextDustTime = Time.time + Mathf.Max(0.02f, cooldown);
        }

        private void StopImpactDust()
        {
            _dustStopAt = -1f;
            for (int i = 0; i < _dustSystems.Length; i++)
            {
                if (_dustSystems[i] != null)
                    _dustSystems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (_dustRoot != null)
                _dustRoot.SetActive(false);
        }

        private void EnsureImpactDust()
        {
            if (_dustRoot != null)
                return;

            var catalog = HazardVfxCatalog.Load();
            GameObject prefab = catalog != null ? catalog.impactDustPrefab : null;
            if (prefab == null)
                return;

            _dustRoot = Instantiate(prefab);
            _dustRoot.name = "BallImpactDust";
            _dustRoot.transform.SetParent(null);
            _dustSystems = _dustRoot.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < _dustSystems.Length; i++)
            {
                var ps = _dustSystems[i];
                if (ps == null)
                    continue;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                main.prewarm = false;
            }

            _dustRoot.SetActive(false);
        }

        private static void SpawnExplosionFx(Vector3 point)
        {
            var catalog = HazardVfxCatalog.Load();
            if (catalog == null)
                return;

            GameObject prefab = PickExplosionPrefab(catalog);
            if (prefab != null)
            {
                var instance = Object.Instantiate(prefab, point, Quaternion.identity);
                instance.name = prefab.name;
                float scale = catalog.explosionVfxScale > 0.01f ? catalog.explosionVfxScale : 0.55f;
                instance.transform.localScale = Vector3.one * scale;
                PrepareExplosionParticles(instance);
                Object.Destroy(instance, 2.5f);

                if (catalog.explosionClip != null)
                {
                    var src = instance.GetComponent<AudioSource>();
                    if (src == null)
                        src = instance.AddComponent<AudioSource>();
                    src.playOnAwake = false;
                    src.loop = false;
                    src.spatialBlend = 1f;
                    src.dopplerLevel = 0f;
                    src.rolloffMode = AudioRolloffMode.Linear;
                    src.minDistance = 4f;
                    src.maxDistance = 42f;
                    src.volume = 0.9f * CapsuleArena.Core.Audio.SfxService.VolumeScale;
                    src.clip = catalog.explosionClip;
                    src.Play();
                }
            }
            else if (catalog.explosionClip != null)
            {
                AudioSource.PlayClipAtPoint(catalog.explosionClip, point, 0.9f * CapsuleArena.Core.Audio.SfxService.VolumeScale);
            }
        }

        private static GameObject PickExplosionPrefab(HazardVfxCatalog catalog)
        {
            var list = catalog.explosionVfxPrefabs;
            if (list == null || list.Length == 0)
                return null;

            int count = 0;
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] != null)
                    count++;
            }

            if (count == 0)
                return null;

            int pick = Random.Range(0, count);
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == null)
                    continue;
                if (pick == 0)
                    return list[i];
                pick--;
            }

            return null;
        }

        private static void PrepareExplosionParticles(GameObject root)
        {
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            var streams = new List<ParticleSystemVertexStream>(4)
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Normal,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV
            };

            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null)
                    continue;

                var sheet = ps.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = 8;
                sheet.numTilesY = 8;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                sheet.cycleCount = 1;
                sheet.startFrame = 0f;

                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                if (renderer != null)
                    renderer.SetActiveVertexStreams(streams);

                var main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Play(true);
            }
        }
    }
}