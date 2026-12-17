using System;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match.Arenas;
using Unity.Netcode;
using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Orquestador autoritativo (ejecutado por el Host en red o localmente) de los peligros de la arena.
    /// Administra tres pistas temporales independientes:
    /// 1. Peligro Ãšnico de Escenario (<see cref="UniqueScenarioHazard"/>: Rocas/Terremoto, Hielo, InundaciÃ³n).
    /// 2. Peligros Activables acumulables (<see cref="ActivatableHazard"/>: Viento, Baja Gravedad, Fatiga, etc.).
    /// 3. Modificador de Pelota (<see cref="BallHazard"/>: Hierro, Fuego, Explosiva).
    /// Controla intervalos aleatorios de enfriamiento, periodo de advertencia previa (<see cref="Tuning.warningSeconds"/>)
    /// y tiempo de duraciÃ³n activo. Difunde el estado a <see cref="ArenaHazardRuntime"/> y lo transmite a clientes
    /// mediante <see cref="NetworkMatchBootstrapOnline.BroadcastHazardState"/>.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" o gestor de partido con prioridad de ejecuciÃ³n alta (<see cref="DefaultExecutionOrder"/> -40).
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="tuning"/>: Contenedor con los parÃ¡metros de probabilidad, tiempos y fuerzas fÃ­sicas.
    /// - <see cref="GameStateManager"/>: Para congelar los contadores durante pausas de partido.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class ArenaHazardDirector : MonoBehaviour
    {
        /// <summary>
        /// ParÃ¡metros de configuraciÃ³n y balanceo para todos los peligros de la arena.
        /// </summary>
        [Serializable]
        public sealed class Tuning
        {
            [Header("Tiempos comunes")]
            [Tooltip("Segundos que dura el aviso previo antes de activar plenamente un peligro.")]
            public float warningSeconds = 3f;
            [Tooltip("Duración en segundos del peligro único de escenario (acortado para mayor dinamismo).")]
            public float uniqueDuration = 15f;
            [Tooltip("Tiempo mínimo de espera entre peligros únicos.")]
            public float uniqueCooldownMin = 20f;
            [Tooltip("Tiempo máximo de espera entre peligros únicos.")]
            public float uniqueCooldownMax = 32f;
            [Tooltip("Duración en segundos de los peligros activables (viento, baja gravedad, etc.).")]
            public float activatableDuration = 20f;
            [Tooltip("Tiempo mínimo de espera entre activables.")]
            public float activatableCooldownMin = 18f;
            [Tooltip("Tiempo máximo de espera entre activables.")]
            public float activatableCooldownMax = 28f;
            [Tooltip("Duración en segundos del modificador de pelota (fuego, hierro, explosiva).")]
            public float ballDuration = 14f;
            [Tooltip("Tiempo mínimo de espera entre bufos de pelota.")]
            public float ballCooldownMin = 20f;
            [Tooltip("Tiempo máximo de espera entre bufos de pelota.")]
            public float ballCooldownMax = 32f;

            [Header("Viento — oleadas y pausas")]
            [Tooltip("Duración mínima en segundos de una oleada de viento (ráfaga activa).")]
            public float windGustDurationMin = 4.5f;
            [Tooltip("Duración máxima en segundos de una oleada de viento (ráfaga activa).")]
            public float windGustDurationMax = 5.5f;
            [Tooltip("Duración mínima en segundos de una pausa entre oleadas (calma).")]
            public float windPauseDurationMin = 4.5f;
            [Tooltip("Duración máxima en segundos de una pausa entre oleadas (calma).")]
            public float windPauseDurationMax = 5.5f;

            [Header("Escenario â€” piedras")]
            [Tooltip("Probabilidad de caer el primer segundo. Sube cada segundo sin caer.")]
            [Range(0f, 1f)] public float rockTripChance = 0.12f;
            [Tooltip("Probabilidad extra de caÃ­da si el equipo va liderando el marcador.")]
            [Range(0f, 1f)] public float rockTripChanceLeaderBonus = 0.04f;
            [Tooltip("CuÃ¡nto sube la probabilidad cada segundo que aguanta sin caer.")]
            [Range(0f, 1f)] public float rockTripChanceRampPerSecond = 0.03f;
            [Tooltip("LÃ­mite mÃ¡ximo de probabilidad acumulada de tropiezo.")]
            [Range(0f, 1f)] public float rockTripChanceMax = 0.28f;
            [Tooltip("Probabilidad de caer al intentar saltar desde el suelo o al aterrizar durante el terremoto (34%).")]
            [Range(0f, 1f)] public float rockJumpTripChance = 0.34f;
            [Tooltip("Intervalo en segundos entre evaluaciones de tropiezo para un jugador en tierra.")]
            public float rockTripInterval = 1.8f;
            [Tooltip("Fuerza fÃ­sica de caÃ­da o impulso al tropezar.")]
            public float rockTripForce = 8f;
            [Tooltip("DuraciÃ³n en segundos que el avatar permanece derribado e inmovilizado en el suelo.")]
            public float rockKnockdownSeconds = 1f;

            [Header("Escenario â€” hielo")]
            [Tooltip("Acelerar / girar sobre hielo. MÃ¡s bajo = mÃ¡s inercia.")]
            public float iceAccelerationMultiplier = 0.07f;
            [Tooltip("Frenar al soltar el stick. MÃ¡s bajo = se desliza mÃ¡s.")]
            public float iceBrakeMultiplier = 0.03f;

            [Header("Escenario â€” inundaciÃ³n")]
            [Tooltip("Multiplicador de salto bajo el agua.")]
            public float floodJumpMultiplier = 0.5f;
            [Tooltip("Multiplicador de velocidad de desplazamiento sobre el agua.")]
            public float floodMoveMultiplier = 0.55f;

            [Header("Activables")]
            [Tooltip("Incluye el evento de baja gravedad en la rotación aleatoria de activables.")]
            public bool enableLowGravity = false;
            [Tooltip("Empuje extra (pelota). Jugadores usan windDriftSpeed.")]
            public float windAcceleration = 12f;
            [Tooltip("Multiplicador del empuje de viento sobre la pelota.")]
            public float windBallScale = 0.5f;
            [Tooltip("Velocidad de deriva con viento. Sin caminar contra Ã©l, te arrastra.")]
            public float windDriftSpeed = 5f;
            [Tooltip("Multiplicador de salto en baja gravedad.")]
            public float lowGravityJumpMultiplier = 1.45f;
            [Tooltip("Multiplicador de gravedad efectiva sobre los cuerpos.")]
            public float lowGravityBodyMultiplier = 0.45f;
            [Tooltip("Velocidad base bajo efecto de bebida energÃ©tica.")]
            public float energyAlwaysSprintMultiplier = 1.5f;
            [Tooltip("Multiplicador si se pulsa esprint con bebida energÃ©tica.")]
            public float energyPressedSprintMultiplier = 2f;
            [Tooltip("Multiplicador de esprint normal.")]
            public float normalSprintMultiplier = 1.5f;

            [Header("Pelota")]
            [Tooltip("Incremento de velocidad por golpe en pelota de hierro.")]
            public float ironSpeedPerHit = 3.5f;
            [Tooltip("Velocidad mÃ¡xima alcanzable por la pelota de hierro.")]
            public float ironMaxSpeed = 38f;
            [Tooltip("Decaimiento de velocidad en hierro al rebotar contra superficies.")]
            public float ironDecayOnSurface = 0.82f;
            [Tooltip("Decaimiento de velocidad de hierro por segundo.")]
            public float ironDecayPerSecond = 0.15f;
            [Tooltip("Multiplicador de retroceso recibido por quien intente golpear hierro a alta velocidad.")]
            public float ironKnockbackScale = 0.55f;
            [Tooltip("DuraciÃ³n del efecto de ceguera en pantalla por pelota de fuego.")]
            public float fireScreenSeconds = 1.8f;
            [Tooltip("Radio de alcance de la onda expansiva en pelota explosiva.")]
            public float explosiveRadius = 12f;
            [Tooltip("Fuerza de empuje de la explosiÃ³n.")]
            public float explosiveForce = 42f;
            [Tooltip("Sesgo de elevaciÃ³n vertical para lanzar jugadores por los aires.")]
            public float explosiveUpBias = 8f;
            [Tooltip("Tiempo de gracia inicial durante el cual la bomba no detona con quien la pateÃ³.")]
            public float explosiveArmIgnoreSeconds = 0.3f;
            [Tooltip("Factor de giro de la pelota.")]
            public float ballSpinScale = 1f;

            [Header("Pelota â€” polvo al impactar (suelo/pared)")]
            [Tooltip("DuraciÃ³n de la emisiÃ³n de partÃ­culas de polvo tras un impacto violento.")]
            public float impactDustDuration = 0.5f;
            [Tooltip("Escala de las partÃ­culas de polvo.")]
            public float impactDustScale = 0.67f;
            [Tooltip("Velocidad mÃ­nima requerida en la pelota para generar polvo al colisionar.")]
            public float impactDustMinSpeed = 2.2f;
            [Tooltip("Tiempo mÃ­nimo entre emisiones sucesivas de polvo.")]
            public float impactDustCooldown = 0.12f;
        }

        /// <summary>Instancia activa del director de peligros en la escena.</summary>
        public static ArenaHazardDirector Instance { get; private set; }

        [SerializeField] private Tuning tuning = new Tuning();
        /// <summary>Acceso pÃºblico a la configuraciÃ³n de parÃ¡metros de peligros.</summary>
        public Tuning Settings => tuning;

        private float _uniqueCd;
        private float _uniqueWarn;
        private float _uniqueActive;
        private UniqueScenarioHazard _pendingUnique;
        private UniqueScenarioHazard _activeUnique;

        private float _actCd;
        private float _actWarn;
        private float _actActive;
        private ActivatableHazard _pendingAct;
        private ActivatableHazard _activeAct;

        private float _ballCd;
        private float _ballWarn;
        private float _ballActive;
        private BallHazard _pendingBall;
        private BallHazard _activeBall;
        private float _windSign = 1f;
        private bool _isWindGustActive;
        private float _windGustTimer;
        private GameStateManager _gameState;

        /// <summary>
        /// Inicializa la instancia singleton, calcula los cooldowns iniciales desfasados
        /// para que los tres peligros no coincidan al inicio y publica el estado inicial.
        /// </summary>
        private void OnEnable()
        {
            Instance = this;
            _uniqueCd = Rand(tuning.uniqueCooldownMin, tuning.uniqueCooldownMax) * 0.45f;
            _actCd = Rand(tuning.activatableCooldownMin, tuning.activatableCooldownMax) * 0.5f;
            _ballCd = Rand(tuning.ballCooldownMin, tuning.ballCooldownMax) * 0.4f;
            PushState();
        }

        /// <summary>
        /// Limpia referencias y resetea el estado estÃ¡tico al destruirse.
        /// </summary>
        private void OnDisable()
        {
            if (Instance == this)
                Instance = null;
            ArenaHazardRuntime.Clear();
        }

        /// <summary>
        /// Actualiza los temporizadores de los tres canales si se posee la autoridad del Host y el juego no estÃ¡ en pausa.
        /// </summary>
        private void Update()
        {
            if (!IsAuthority())
                return;

            var gsm = _gameState != null ? _gameState : (_gameState = FindFirstObjectByType<GameStateManager>());
            if (gsm != null && gsm.IsPaused)
                return;

            float dt = Time.deltaTime;
            TickUnique(dt);
            TickActivatable(dt);
            TickBall(dt);
            PushState();
        }

        /// <summary>
        /// Determina si esta instancia tiene autoridad para calcular los peligros (Host o modo local).
        /// </summary>
        private static bool IsAuthority()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
                return nm.IsServer;
            return true;
        }

        /// <summary>
        /// Avanza la mÃ¡quina de estados del Peligro Ãšnico (cooldown -> aviso preliminar -> duraciÃ³n activa).
        /// </summary>
        private void TickUnique(float dt)
        {
            var allowed = ArenaHazardGameplay.UniqueForArena(ArenaThemeRuntime.AppliedArenaId);
            if (allowed == UniqueScenarioHazard.None)
            {
                _activeUnique = UniqueScenarioHazard.None;
                _pendingUnique = UniqueScenarioHazard.None;
                _uniqueWarn = 0f;
                _uniqueActive = 0f;
                return;
            }

            if (_uniqueActive > 0f)
            {
                _uniqueActive -= dt;
                if (_uniqueActive <= 0f)
                {
                    _activeUnique = UniqueScenarioHazard.None;
                    _uniqueCd = Rand(tuning.uniqueCooldownMin, tuning.uniqueCooldownMax);
                }
                return;
            }

            if (_uniqueWarn > 0f)
            {
                _uniqueWarn -= dt;
                if (_uniqueWarn <= 0f)
                {
                    _activeUnique = _pendingUnique;
                    _pendingUnique = UniqueScenarioHazard.None;
                    _uniqueActive = tuning.uniqueDuration;
                }
                return;
            }

            _uniqueCd -= dt;
            if (_uniqueCd > 0f)
                return;

            _pendingUnique = allowed;
            _uniqueWarn = tuning.warningSeconds;
        }

        /// <summary>
        /// Avanza la mÃ¡quina de estados de los Peligros Activables acumulables.
        /// </summary>
        private void TickActivatable(float dt)
        {
            if (_actActive > 0f)
            {
                _actActive -= dt;
                if (_actActive <= 0f)
                {
                    _activeAct = ActivatableHazard.None;
                    _isWindGustActive = false;
                    _actCd = Rand(tuning.activatableCooldownMin, tuning.activatableCooldownMax);
                }
                else if (_activeAct == ActivatableHazard.Wind)
                {
                    TickWindGusts(dt);
                }
                return;
            }

            if (_actWarn > 0f)
            {
                _actWarn -= dt;
                if (_actWarn <= 0f)
                {
                    _activeAct = _pendingAct;
                    _pendingAct = ActivatableHazard.None;
                    _actActive = tuning.activatableDuration;
                    if (_activeAct == ActivatableHazard.Wind)
                    {
                        _isWindGustActive = true;
                        _windGustTimer = Rand(tuning.windGustDurationMin, tuning.windGustDurationMax);
                    }
                    else
                    {
                        _isWindGustActive = false;
                    }
                }
                return;
            }

            _actCd -= dt;
            if (_actCd > 0f)
                return;

            _pendingAct = RollActivatable();
            if (_pendingAct == ActivatableHazard.Wind)
                _windSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            _actWarn = tuning.warningSeconds;
        }

        /// <summary>
        /// Alterna el viento en oleadas de ráfagas activas y pausas de calma (~5s cada una).
        /// </summary>
        private void TickWindGusts(float dt)
        {
            _windGustTimer -= dt;
            if (_windGustTimer > 0f)
                return;

            _isWindGustActive = !_isWindGustActive;
            if (_isWindGustActive)
            {
                // Inicia nueva oleada: el viento vuelve a soplar
                _windGustTimer = Rand(tuning.windGustDurationMin, tuning.windGustDurationMax);
                if (UnityEngine.Random.value < 0.35f)
                    _windSign = -_windSign;
            }
            else
            {
                // Inicia pausa de calma: el viento descansa
                _windGustTimer = Rand(tuning.windPauseDurationMin, tuning.windPauseDurationMax);
            }
        }

        /// <summary>
        /// Avanza la mÃ¡quina de estados del Peligro de Pelota.
        /// </summary>
        private void TickBall(float dt)
        {
            if (_ballActive > 0f)
            {
                _ballActive -= dt;
                if (_ballActive <= 0f)
                {
                    _activeBall = BallHazard.None;
                    _ballCd = Rand(tuning.ballCooldownMin, tuning.ballCooldownMax);
                }
                return;
            }

            if (_ballWarn > 0f)
            {
                _ballWarn -= dt;
                if (_ballWarn <= 0f)
                {
                    _activeBall = _pendingBall;
                    _pendingBall = BallHazard.None;
                    _ballActive = tuning.ballDuration;
                }
                return;
            }

            _ballCd -= dt;
            if (_ballCd > 0f)
                return;

            _pendingBall = RollBall();
            _ballWarn = tuning.warningSeconds;
        }

        /// <summary>
        /// Selecciona aleatoriamente un peligro activable del grupo disponible.
        /// </summary>
        private ActivatableHazard RollActivatable()
        {
            if (tuning != null && tuning.enableLowGravity)
            {
                ActivatableHazard[] fullPool =
                {
                    ActivatableHazard.Wind,
                    ActivatableHazard.LowGravity,
                    ActivatableHazard.Fatigue,
                    ActivatableHazard.EnergyDrink,
                    ActivatableHazard.Nausea
                };
                return fullPool[UnityEngine.Random.Range(0, fullPool.Length)];
            }

            ActivatableHazard[] pool =
            {
                ActivatableHazard.Wind,
                ActivatableHazard.Fatigue,
                ActivatableHazard.EnergyDrink,
                ActivatableHazard.Nausea
            };
            return pool[UnityEngine.Random.Range(0, pool.Length)];
        }

        /// <summary>
        /// Selecciona aleatoriamente un modificador de pelota del grupo disponible.
        /// </summary>
        private static BallHazard RollBall()
        {
            BallHazard[] pool = { BallHazard.Iron, BallHazard.Fire, BallHazard.Explosive };
            return pool[UnityEngine.Random.Range(0, pool.Length)];
        }

        /// <summary>
        /// Construye y publica la instantÃ¡nea de los tres canales a <see cref="ArenaHazardRuntime"/>
        /// y, si hubo cambios, emite un mensaje de red RPC mediante <see cref="NetworkMatchBootstrapOnline.BroadcastHazardState"/>.
        /// </summary>
        private void PushState()
        {
            bool uniqueWarn = _uniqueWarn > 0f && _activeUnique == UniqueScenarioHazard.None;
            bool ballWarn = _ballWarn > 0f && _activeBall == BallHazard.None;
            ActivatableHazard actWarn = _actWarn > 0f && _activeAct == ActivatableHazard.None
                ? _pendingAct
                : ActivatableHazard.None;

            UniqueScenarioHazard uniqueShow = uniqueWarn ? _pendingUnique : _activeUnique;
            BallHazard ballShow = ballWarn ? _pendingBall : _activeBall;

            bool changed = ArenaHazardRuntime.ApplySnapshot(
                uniqueShow, uniqueWarn,
                _activeAct, actWarn,
                ballShow, ballWarn,
                _windSign,
                _isWindGustActive);

            if (changed)
            {
                NetworkMatchBootstrapOnline.Instance?.BroadcastHazardState(
                    (byte)uniqueShow, uniqueWarn,
                    (int)_activeAct, (int)actWarn,
                    (byte)ballShow, ballWarn,
                    _windSign,
                    _isWindGustActive);
            }
        }

        private static float Rand(float a, float b) => UnityEngine.Random.Range(a, b);
    }
}