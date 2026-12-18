using System;
using System.Collections.Generic;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match.Arenas;
using Unity.Netcode;
using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÓSITO:
    /// Orquestador autoritativo (ejecutado por el Host en red o localmente) de los peligros de la arena.
    /// Administra tres pistas temporales independientes:
    /// 1. Peligro Único de Escenario (<see cref="UniqueScenarioHazard"/>: Rocas/Terremoto, Hielo, Inundación).
    /// 2. Peligros Activables acumulables (<see cref="ActivatableHazard"/>: Viento, Baja Gravedad, Fatiga, etc.).
    /// 3. Modificador de Pelota (<see cref="BallHazard"/>: Hierro, Fuego, Explosiva).
    /// Controla intervalos aleatorios de enfriamiento, periodo de advertencia previa y tiempo de duración
    /// individualizados mediante <see cref="HazardSettings"/> / <see cref="Tuning"/>. Difunde el estado a <see cref="ArenaHazardRuntime"/> y lo transmite a clientes
    /// mediante <see cref="NetworkMatchBootstrapOnline.BroadcastHazardState"/>.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" o gestor de partido con prioridad de ejecución alta (<see cref="DefaultExecutionOrder"/> -40).
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="settings"/>: Asset <see cref="HazardSettings"/> opcional (por defecto <c>Resources/HazardSettings</c>).
    /// - <see cref="GameStateManager"/>: Para congelar los contadores durante pausas de partido.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class ArenaHazardDirector : MonoBehaviour
    {
        /// <summary>
        /// Configuración individual de activación, peso, aviso previo, duración y cooldown para un hazard.
        /// </summary>
        [Serializable]
        public sealed class HazardScheduleConfig
        {
            [Tooltip("Si está desactivado, este hazard queda excluido de la rotación.")]
            public bool enabled = true;
            [Tooltip("Peso relativo en el sorteo aleatorio entre los hazards habilitados de su canal.")]
            [Min(0f)] public float weight = 1f;
            [Tooltip("Segundos de advertencia previa antes de activar el efecto.")]
            [Min(0f)] public float warningSeconds = 3f;
            [Tooltip("Duración en segundos mientras el hazard permanece activo.")]
            [Min(0f)] public float duration = 15f;
            [Tooltip("Tiempo mínimo de espera (cooldown) tras finalizar este hazard.")]
            [Min(0f)] public float cooldownMin = 20f;
            [Tooltip("Tiempo máximo de espera (cooldown) tras finalizar este hazard.")]
            [Min(0f)] public float cooldownMax = 32f;

            public HazardScheduleConfig() { }

            public HazardScheduleConfig(
                bool enabled,
                float weight,
                float warningSeconds,
                float duration,
                float cooldownMin,
                float cooldownMax)
            {
                this.enabled = enabled;
                this.weight = weight;
                this.warningSeconds = warningSeconds;
                this.duration = duration;
                this.cooldownMin = cooldownMin;
                this.cooldownMax = cooldownMax;
            }
        }

        /// <summary>
        /// Parámetros de configuración y balanceo para todos los peligros de la arena.
        /// </summary>
        [Serializable]
        public sealed class Tuning
        {
            [Header("Escenario — terremoto / piedras (Castillo Chino)")]
            public HazardScheduleConfig rocks = new HazardScheduleConfig(true, 1f, 2f, 8f, 35f, 55f);
            [Tooltip("Duración en segundos que el avatar permanece derribado e inmovilizado en el suelo.")]
            [Min(0.1f)] public float rockKnockdownSeconds = 1f;
            [Tooltip("Intervalo en segundos entre intentos de seleccionar a un jugador para derribo durante el terremoto.")]
            [Min(0.25f)] public float rockKnockdownInterval = 2f;
            [Tooltip("Probabilidad de ejecutar un derribo en cada intento del terremoto.")]
            [Range(0f, 1f)] public float rockKnockdownChance = 0.65f;
            [Tooltip("Segundos de inmunidad individual tras recuperarse de un derribo por terremoto.")]
            [Min(0f)] public float rockKnockdownImmunitySeconds = 3f;
            [Tooltip("Peso de selección para jugadores del equipo que va ganando en el marcador (1 = sin compensación).")]
            [Min(0f)] public float rockWinningTeamWeight = 1.5f;
            [Tooltip("Intensidad máxima de la sacudida visual de cámara al iniciarse el terremoto.")]
            [Min(0f)] public float earthquakeShakeIntensity = 0.12f;
            [Tooltip("Frecuencia del ruido Perlin aplicado a la vibración de cámara durante el terremoto.")]
            [Min(0.1f)] public float earthquakeShakeFrequency = 26f;
            [Tooltip("Duración en segundos de la sacudida de cámara al comenzar el terremoto.")]
            [Min(0f)] public float earthquakeShakeDuration = 2f;
            [Tooltip("Número de emisores reutilizables de nubes de polvo generados sobre el suelo del escenario (0 = desactivado).")]
            [Range(0, 12)] public int earthquakeDustEmitterCount = 0;
            [Tooltip("Intervalo en segundos entre emisiones sucesivas de polvo durante el terremoto.")]
            [Min(0.05f)] public float earthquakeDustEmitInterval = 0.45f;

            [Header("Escenario — hielo (Japón)")]
            public HazardScheduleConfig ice = new HazardScheduleConfig(true, 1f, 2f, 12f, 30f, 50f);
            [Tooltip("Duración en segundos del deslizamiento progresivo al soltar controles tras caminar.")]
            [Min(0f)] public float iceWalkSlideDuration = 2f;
            [Tooltip("Duración en segundos del deslizamiento progresivo al soltar controles tras correr.")]
            [Min(0f)] public float iceSprintSlideDuration = 3f;
            [Tooltip("Velocidad inicial en m/s del deslizamiento al soltar controles tras caminar.")]
            [Min(0f)] public float iceWalkSlideInitialSpeed = 6f;
            [Tooltip("Velocidad inicial en m/s del deslizamiento al soltar controles tras correr.")]
            [Min(0f)] public float iceSprintSlideInitialSpeed = 9f;
            [Tooltip("Altura en metros sobre la superficie del terreno donde se emiten los copos de nieve.")]
            [Min(0.5f)] public float iceSnowHeight = 9f;
            [Tooltip("Grosor vertical en metros de la capa visual de hielo sobre el suelo.")]
            [Min(0.01f)] public float iceVisualThickness = 0.20f;

            [Header("Escenario — inundación (Ruinas)")]
            public HazardScheduleConfig flood = new HazardScheduleConfig(true, 1f, 2f, 12f, 30f, 50f);
            [Tooltip("Multiplicador de velocidad inicial de salto y doble salto bajo el agua.")]
            [Min(0f)] public float floodJumpMultiplier = 0.60f;
            [Tooltip("Multiplicador de velocidad de desplazamiento normal y sprint bajo el agua.")]
            [Min(0f)] public float floodMoveMultiplier = 0.60f;
            [Tooltip("Multiplicador de velocidad de lanzamiento de pelota mientras la inundación está activa.")]
            [Min(0f)] public float floodShotMultiplier = 0.70f;
            [Tooltip("Profundidad o grosor vertical en metros de la superficie visual de agua.")]
            [Min(0.01f)] public float floodVisualDepth = 0.40f;
            [Tooltip("Desplazamiento horizontal de coordenadas UV por segundo en la superficie del agua.")]
            public float floodUvScrollX = 0.025f;
            [Tooltip("Desplazamiento vertical de coordenadas UV por segundo en la superficie del agua.")]
            public float floodUvScrollY = 0.015f;

            [Header("Activable — viento")]
            public HazardScheduleConfig wind = new HazardScheduleConfig(true, 1f, 2f, 8f, 35f, 55f);
            [Tooltip("Duración mínima en segundos de una oleada de viento (ráfaga activa).")]
            public float windGustDurationMin = 2f;
            [Tooltip("Duración máxima en segundos de una oleada de viento (ráfaga activa).")]
            public float windGustDurationMax = 2f;
            [Tooltip("Duración mínima en segundos de una pausa entre oleadas (calma).")]
            public float windPauseDurationMin = 1f;
            [Tooltip("Duración máxima en segundos de una pausa entre oleadas (calma).")]
            public float windPauseDurationMax = 1f;
            [Tooltip("Empuje extra (pelota). Jugadores usan windDriftSpeed.")]
            public float windAcceleration = 12f;
            [Tooltip("Multiplicador del empuje de viento sobre la pelota.")]
            public float windBallScale = 0.5f;
            [Tooltip("Velocidad de deriva con viento. Sin caminar contra él, te arrastra.")]
            public float windDriftSpeed = 3f;

            [Header("Activable — baja gravedad")]
            public HazardScheduleConfig lowGravity = new HazardScheduleConfig(false, 1f, 3f, 20f, 18f, 28f);
            [Tooltip("Multiplicador de salto en baja gravedad.")]
            public float lowGravityJumpMultiplier = 1.45f;
            [Tooltip("Multiplicador de gravedad efectiva sobre los cuerpos.")]
            public float lowGravityBodyMultiplier = 0.45f;

            [Header("Activable — cansancio")]
            public HazardScheduleConfig fatigue = new HazardScheduleConfig(true, 1f, 3f, 20f, 18f, 28f);

            [Header("Activable — bebida energética")]
            public HazardScheduleConfig energyDrink = new HazardScheduleConfig(true, 1f, 3f, 20f, 18f, 28f);
            [Tooltip("Velocidad base bajo efecto de bebida energética.")]
            public float energyAlwaysSprintMultiplier = 1.5f;
            [Tooltip("Multiplicador si se pulsa esprint con bebida energética.")]
            public float energyPressedSprintMultiplier = 2f;
            [Tooltip("Multiplicador de esprint normal.")]
            public float normalSprintMultiplier = 1.5f;

            [Header("Activable — náuseas")]
            public HazardScheduleConfig nausea = new HazardScheduleConfig(true, 1f, 3f, 20f, 18f, 28f);

            [Header("Pelota — hierro")]
            public HazardScheduleConfig iron = new HazardScheduleConfig(true, 1f, 3f, 14f, 20f, 32f);
            [Tooltip("Incremento de velocidad por golpe en pelota de hierro.")]
            public float ironSpeedPerHit = 3.5f;
            [Tooltip("Velocidad máxima alcanzable por la pelota de hierro.")]
            public float ironMaxSpeed = 38f;
            [Tooltip("Decaimiento de velocidad en hierro al rebotar contra superficies.")]
            public float ironDecayOnSurface = 0.82f;
            [Tooltip("Decaimiento de velocidad de hierro por segundo.")]
            public float ironDecayPerSecond = 0.15f;
            [Tooltip("Multiplicador de retroceso recibido por quien intente golpear hierro a alta velocidad.")]
            public float ironKnockbackScale = 0.55f;

            [Header("Pelota — fuego")]
            public HazardScheduleConfig fire = new HazardScheduleConfig(true, 1f, 3f, 14f, 20f, 32f);
            [Tooltip("Duración del efecto de ceguera en pantalla por pelota de fuego.")]
            public float fireScreenSeconds = 1.8f;

            [Header("Pelota — explosiva")]
            public HazardScheduleConfig explosive = new HazardScheduleConfig(true, 1f, 3f, 14f, 20f, 32f);
            [Tooltip("Radio de alcance de la onda expansiva en pelota explosiva.")]
            public float explosiveRadius = 12f;
            [Tooltip("Fuerza de empuje de la explosión.")]
            public float explosiveForce = 42f;
            [Tooltip("Sesgo de elevación vertical para lanzar jugadores por los aires.")]
            public float explosiveUpBias = 8f;
            [Tooltip("Tiempo de gracia inicial durante el cual la bomba no detona con quien la pateó.")]
            public float explosiveArmIgnoreSeconds = 0.3f;
            [Tooltip("Factor de giro de la pelota.")]
            public float ballSpinScale = 1f;

            [Header("Pelota — polvo al impactar (suelo/pared)")]
            [Tooltip("Duración de la emisión de partículas de polvo tras un impacto violento.")]
            public float impactDustDuration = 0.5f;
            [Tooltip("Escala de las partículas de polvo.")]
            public float impactDustScale = 0.67f;
            [Tooltip("Velocidad mínima requerida en la pelota para generar polvo al colisionar.")]
            public float impactDustMinSpeed = 2.2f;
            [Tooltip("Tiempo mínimo entre emisiones sucesivas de polvo.")]
            public float impactDustCooldown = 0.12f;

            /// <summary>Obtiene la configuración temporal del peligro de escenario indicado.</summary>
            public HazardScheduleConfig GetUniqueSettings(UniqueScenarioHazard hazard)
            {
                switch (hazard)
                {
                    case UniqueScenarioHazard.Rocks: return rocks;
                    case UniqueScenarioHazard.Ice: return ice;
                    case UniqueScenarioHazard.Flood: return flood;
                    default: return null;
                }
            }

            /// <summary>Obtiene la configuración temporal del peligro activable indicado.</summary>
            public HazardScheduleConfig GetActivatableSettings(ActivatableHazard hazard)
            {
                switch (hazard)
                {
                    case ActivatableHazard.Wind: return wind;
                    case ActivatableHazard.LowGravity: return lowGravity;
                    case ActivatableHazard.Fatigue: return fatigue;
                    case ActivatableHazard.EnergyDrink: return energyDrink;
                    case ActivatableHazard.Nausea: return nausea;
                    default: return null;
                }
            }

            /// <summary>Obtiene la configuración temporal del modificador de pelota indicado.</summary>
            public HazardScheduleConfig GetBallSettings(BallHazard hazard)
            {
                switch (hazard)
                {
                    case BallHazard.Iron: return iron;
                    case BallHazard.Fire: return fire;
                    case BallHazard.Explosive: return explosive;
                    default: return null;
                }
            }
        }

        private static readonly ActivatableHazard[] ActivatablePool =
        {
            ActivatableHazard.Wind,
            ActivatableHazard.LowGravity,
            ActivatableHazard.Fatigue,
            ActivatableHazard.EnergyDrink,
            ActivatableHazard.Nausea
        };

        private static readonly BallHazard[] BallPool =
        {
            BallHazard.Iron,
            BallHazard.Fire,
            BallHazard.Explosive
        };

        /// <summary>Instancia activa del director de peligros en la escena.</summary>
        public static ArenaHazardDirector Instance { get; private set; }

        [Tooltip("Asset centralizado de configuración. Si es null se carga automáticamente Resources/HazardSettings.")]
        [SerializeField] private HazardSettings settings;

        private HazardSettings _resolvedSettings;

        /// <summary>Acceso público a la configuración de parámetros de peligros.</summary>
        public Tuning Settings => ResolveSettings().Tuning;

        private HazardSettings ResolveSettings()
        {
            if (_resolvedSettings != null)
                return _resolvedSettings;

            _resolvedSettings = settings != null ? settings : HazardSettings.Load();
            return _resolvedSettings;
        }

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
        private float _windSign;
        private int _lastWindDirectionIndex = -1;
        private bool _isWindGustActive;
        private float _windGustTimer;
        private float _rockAttemptTimer;
        private GameStateManager _gameState;
        private ScoreManager _scoreManager;
        private readonly List<(ArenaHazardPlayerDriver driver, float weight)> _rockCandidates = new();

        /// <summary>
        /// Inicializa la instancia singleton, calcula los cooldowns iniciales desfasados
        /// para que los tres peligros no coincidan al inicio y publica el estado inicial.
        /// </summary>
        private void OnEnable()
        {
            Instance = this;
            Tuning t = Settings;
            var uniqueAllowed = ArenaHazardGameplay.UniqueForArena(ArenaThemeRuntime.AppliedArenaId);
            _uniqueCd = RandCooldown(t.GetUniqueSettings(uniqueAllowed), 20f, 32f);
            _actCd = EstimateInitialCooldown(t, isBall: false);
            _ballCd = EstimateInitialCooldown(t, isBall: true);
            PushState();
        }

        /// <summary>
        /// Limpia referencias y resetea el estado estático al destruirse.
        /// </summary>
        private void OnDisable()
        {
            if (Instance == this)
                Instance = null;
            _gameState = null;
            _scoreManager = null;
            _resolvedSettings = null;
            _rockAttemptTimer = 0f;
            _lastWindDirectionIndex = -1;
            _isWindGustActive = false;
            _rockCandidates.Clear();
            ArenaHazardRuntime.Clear();
        }

        /// <summary>
        /// Actualiza los temporizadores de los tres canales si se posee la autoridad del Host y el juego no está en pausa.
        /// </summary>
        private void Update()
        {
            if (!IsAuthority())
                return;

            var gsm = _gameState != null ? _gameState : (_gameState = FindFirstObjectByType<GameStateManager>());
            if (gsm != null && gsm.IsPaused)
                return;

            float dt = Time.deltaTime;
            Tuning t = Settings;
            TickUnique(dt, t);
            TickActivatable(dt, t);
            TickBall(dt, t);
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
        /// Avanza la máquina de estados del Peligro Único (cooldown -> aviso preliminar -> duración activa).
        /// </summary>
        private void TickUnique(float dt, Tuning t)
        {
            var allowed = ArenaHazardGameplay.UniqueForArena(ArenaThemeRuntime.AppliedArenaId);
            HazardScheduleConfig allowedCfg = t.GetUniqueSettings(allowed);
            if (allowed == UniqueScenarioHazard.None || allowedCfg == null || !allowedCfg.enabled || allowedCfg.weight <= 0f)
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
                    HazardScheduleConfig finishedCfg = t.GetUniqueSettings(_activeUnique) ?? allowedCfg;
                    _activeUnique = UniqueScenarioHazard.None;
                    _rockAttemptTimer = 0f;
                    _uniqueCd = RandCooldown(finishedCfg, 20f, 32f);
                }
                else if (_activeUnique == UniqueScenarioHazard.Rocks)
                {
                    TickRocksAttempt(dt, t);
                }
                return;
            }

            if (_uniqueWarn > 0f)
            {
                _uniqueWarn -= dt;
                if (_uniqueWarn <= 0f)
                    ActivateUnique(_pendingUnique, t.GetUniqueSettings(_pendingUnique) ?? allowedCfg);
                return;
            }

            _uniqueCd -= dt;
            if (_uniqueCd > 0f)
                return;

            float warn = Mathf.Max(0f, allowedCfg.warningSeconds);
            if (warn > 0f)
            {
                _pendingUnique = allowed;
                _uniqueWarn = warn;
            }
            else
            {
                ActivateUnique(allowed, allowedCfg);
            }
        }

        private void ActivateUnique(UniqueScenarioHazard hazard, HazardScheduleConfig cfg)
        {
            _pendingUnique = UniqueScenarioHazard.None;
            float dur = cfg != null ? Mathf.Max(0f, cfg.duration) : 15f;
            if (dur <= 0f)
            {
                _activeUnique = UniqueScenarioHazard.None;
                _uniqueActive = 0f;
                _uniqueCd = RandCooldown(cfg, 20f, 32f);
                return;
            }

            _activeUnique = hazard;
            _uniqueActive = dur;
            if (_activeUnique == UniqueScenarioHazard.Rocks)
            {
                Tuning t = Settings;
                _rockAttemptTimer = t != null ? Mathf.Max(0.25f, t.rockKnockdownInterval) : 2f;
            }
            else
            {
                _rockAttemptTimer = 0f;
            }
        }

        /// <summary>
        /// Evalúa periódicamente en la autoridad (Local o Host) el sorteo ponderado de derribo del terremoto,
        /// afectando como máximo a un jugador elegible por intento y ponderando al equipo que va ganando.
        /// </summary>
        private void TickRocksAttempt(float dt, Tuning t)
        {
            if (t == null)
                return;

            _rockAttemptTimer -= dt;
            if (_rockAttemptTimer > 0f)
                return;

            _rockAttemptTimer = Mathf.Max(0.25f, t.rockKnockdownInterval);
            if (GameStateManager.IsFrozenNow)
                return;

            if (UnityEngine.Random.value > Mathf.Clamp01(t.rockKnockdownChance))
                return;

            if (_scoreManager == null)
                _scoreManager = FindFirstObjectByType<ScoreManager>();

            int lead = _scoreManager != null ? (_scoreManager.ScoreTeamA - _scoreManager.ScoreTeamB) : 0;
            bool hasLeader = lead != 0;
            Team leadingTeam = lead > 0 ? Team.TeamA : Team.TeamB;
            float winWeight = Mathf.Max(0f, t.rockWinningTeamWeight);

            var respawnMgr = PlayerRespawnManager.ResolveActive();
            float minX = 0f;
            float maxX = 0f;
            float minZ = 0f;
            float maxZ = 0f;
            bool hasBounds = false;
            if (respawnMgr != null && respawnMgr.TryGetPlayBounds(out float rectMinX, out float rectMaxX, out float rectMinZ, out float rectMaxZ))
            {
                if (rectMaxX > rectMinX && rectMaxZ > rectMinZ)
                {
                    minX = rectMinX;
                    maxX = rectMaxX;
                    minZ = rectMinZ;
                    maxZ = rectMaxZ;
                    hasBounds = true;
                }
            }

            var nm = NetworkManager.Singleton;
            bool isOnline = nm != null && nm.IsListening;
            var drivers = FindObjectsByType<ArenaHazardPlayerDriver>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            _rockCandidates.Clear();
            float totalWeight = 0f;
            for (int i = 0; i < drivers.Length; i++)
            {
                var driver = drivers[i];
                if (driver == null || !driver.CanParticipateInEarthquake(respawnMgr, hasBounds, minX, maxX, minZ, maxZ, isOnline))
                    continue;

                float w = 1f;
                if (hasLeader && TryResolveDriverTeam(driver, isOnline, out Team team) && team == leadingTeam)
                    w = winWeight;

                if (w <= 0f)
                    continue;

                _rockCandidates.Add((driver, w));
                totalWeight += w;
            }

            if (_rockCandidates.Count == 0 || totalWeight <= 0f)
                return;

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float acc = 0f;
            ArenaHazardPlayerDriver selected = _rockCandidates[_rockCandidates.Count - 1].driver;
            for (int i = 0; i < _rockCandidates.Count; i++)
            {
                acc += _rockCandidates[i].weight;
                if (roll <= acc)
                {
                    selected = _rockCandidates[i].driver;
                    break;
                }
            }

            float knockdownDur = Mathf.Max(0.25f, t.rockKnockdownSeconds);
            float immunityDur = Mathf.Max(0f, t.rockKnockdownImmunitySeconds);

            if (isOnline)
            {
                var gate = selected.GetComponentInParent<NetworkPlayerInputGate>();
                if (gate != null && gate.IsSpawned)
                {
                    if (gate.IsOwner)
                        selected.TriggerAuthoritativeKnockdown(knockdownDur, immunityDur);
                    else
                        gate.TriggerEarthquakeKnockdownRpc(knockdownDur, immunityDur);
                    selected.ReserveServerKnockdownWindow(knockdownDur, immunityDur);
                    return;
                }
            }

            selected.TriggerAuthoritativeKnockdown(knockdownDur, immunityDur);
            selected.ReserveServerKnockdownWindow(knockdownDur, immunityDur);
        }

        private static bool TryResolveDriverTeam(ArenaHazardPlayerDriver driver, bool isOnline, out Team team)
        {
            if (isOnline)
            {
                var identity = driver.GetComponentInParent<NetworkPlayerIdentity>();
                if (identity != null && identity.IsSpawned)
                {
                    team = (Team)identity.TeamValue.Value;
                    return true;
                }
            }

            var pt = driver.GetComponent<PlayerTeam>() ?? driver.GetComponentInParent<PlayerTeam>();
            if (pt != null)
            {
                team = pt.Team;
                return true;
            }

            team = Team.TeamA;
            return false;
        }

        /// <summary>
        /// Avanza la máquina de estados de los Peligros Activables acumulables.
        /// </summary>
        private void TickActivatable(float dt, Tuning t)
        {
            if (_actActive > 0f)
            {
                _actActive -= dt;
                if (_actActive <= 0f)
                {
                    HazardScheduleConfig finishedCfg = t.GetActivatableSettings(_activeAct);
                    _activeAct = ActivatableHazard.None;
                    _isWindGustActive = false;
                    _actCd = RandCooldown(finishedCfg, 18f, 28f);
                }
                else if (_activeAct == ActivatableHazard.Wind)
                {
                    TickWindGusts(dt, t);
                }
                return;
            }

            if (_actWarn > 0f)
            {
                _actWarn -= dt;
                if (_actWarn <= 0f)
                    ActivateActivatable(_pendingAct, t);
                return;
            }

            _actCd -= dt;
            if (_actCd > 0f)
                return;

            ActivatableHazard picked = RollActivatable(t);
            if (picked == ActivatableHazard.None)
            {
                _actCd = 1f;
                return;
            }

            if (picked == ActivatableHazard.Wind)
                _windSign = PickNextWindDirection();

            HazardScheduleConfig cfg = t.GetActivatableSettings(picked);
            float warn = cfg != null ? Mathf.Max(0f, cfg.warningSeconds) : 3f;
            if (warn > 0f)
            {
                _pendingAct = picked;
                _actWarn = warn;
            }
            else
            {
                ActivateActivatable(picked, t);
            }
        }

        private void ActivateActivatable(ActivatableHazard hazard, Tuning t)
        {
            _pendingAct = ActivatableHazard.None;
            HazardScheduleConfig cfg = t.GetActivatableSettings(hazard);
            float dur = cfg != null ? Mathf.Max(0f, cfg.duration) : 20f;
            if (dur <= 0f)
            {
                _activeAct = ActivatableHazard.None;
                _isWindGustActive = false;
                _actActive = 0f;
                _actCd = RandCooldown(cfg, 18f, 28f);
                return;
            }

            _activeAct = hazard;
            _actActive = dur;
            if (_activeAct == ActivatableHazard.Wind)
            {
                if (_lastWindDirectionIndex < 0)
                    _windSign = PickNextWindDirection();
                _isWindGustActive = true;
                _windGustTimer = Rand(t.windGustDurationMin, t.windGustDurationMax);
            }
            else
            {
                _isWindGustActive = false;
            }
        }

        /// <summary>
        /// Alterna el viento en oleadas de ráfagas activas y pausas de calma, cambiando entre
        /// las cuatro direcciones cardinales del mundo (N/S/E/O) evitando repetir la inmediatamente anterior.
        /// </summary>
        private void TickWindGusts(float dt, Tuning t)
        {
            _windGustTimer -= dt;
            if (_windGustTimer > 0f)
                return;

            _isWindGustActive = !_isWindGustActive;
            if (_isWindGustActive)
            {
                _windGustTimer = Rand(t.windGustDurationMin, t.windGustDurationMax);
                _windSign = PickNextWindDirection();
            }
            else
            {
                _windGustTimer = Rand(t.windPauseDurationMin, t.windPauseDurationMax);
            }
        }

        private float PickNextWindDirection()
        {
            int next;
            if (_lastWindDirectionIndex >= 0 && _lastWindDirectionIndex <= 3)
            {
                int offset = UnityEngine.Random.Range(1, 4);
                next = (_lastWindDirectionIndex + offset) % 4;
            }
            else
            {
                next = UnityEngine.Random.Range(0, 4);
            }

            _lastWindDirectionIndex = next;
            return next;
        }

        /// <summary>
        /// Avanza la máquina de estados del Peligro de Pelota.
        /// </summary>
        private void TickBall(float dt, Tuning t)
        {
            if (_ballActive > 0f)
            {
                _ballActive -= dt;
                if (_ballActive <= 0f)
                {
                    HazardScheduleConfig finishedCfg = t.GetBallSettings(_activeBall);
                    _activeBall = BallHazard.None;
                    _ballCd = RandCooldown(finishedCfg, 20f, 32f);
                }
                return;
            }

            if (_ballWarn > 0f)
            {
                _ballWarn -= dt;
                if (_ballWarn <= 0f)
                    ActivateBall(_pendingBall, t);
                return;
            }

            _ballCd -= dt;
            if (_ballCd > 0f)
                return;

            BallHazard picked = RollBall(t);
            if (picked == BallHazard.None)
            {
                _ballCd = 1f;
                return;
            }

            HazardScheduleConfig cfg = t.GetBallSettings(picked);
            float warn = cfg != null ? Mathf.Max(0f, cfg.warningSeconds) : 3f;
            if (warn > 0f)
            {
                _pendingBall = picked;
                _ballWarn = warn;
            }
            else
            {
                ActivateBall(picked, t);
            }
        }

        private void ActivateBall(BallHazard hazard, Tuning t)
        {
            _pendingBall = BallHazard.None;
            HazardScheduleConfig cfg = t.GetBallSettings(hazard);
            float dur = cfg != null ? Mathf.Max(0f, cfg.duration) : 14f;
            if (dur <= 0f)
            {
                _activeBall = BallHazard.None;
                _ballActive = 0f;
                _ballCd = RandCooldown(cfg, 20f, 32f);
                return;
            }

            _activeBall = hazard;
            _ballActive = dur;
        }

        /// <summary>
        /// Selecciona aleatoriamente un peligro activable habilitado ponderando por su peso configurado.
        /// </summary>
        private static ActivatableHazard RollActivatable(Tuning t)
        {
            float totalWeight = 0f;
            for (int i = 0; i < ActivatablePool.Length; i++)
            {
                HazardScheduleConfig cfg = t.GetActivatableSettings(ActivatablePool[i]);
                if (cfg != null && cfg.enabled && cfg.weight > 0f)
                    totalWeight += cfg.weight;
            }

            if (totalWeight <= 0f)
                return ActivatableHazard.None;

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float acc = 0f;
            ActivatableHazard lastValid = ActivatableHazard.None;
            for (int i = 0; i < ActivatablePool.Length; i++)
            {
                ActivatableHazard h = ActivatablePool[i];
                HazardScheduleConfig cfg = t.GetActivatableSettings(h);
                if (cfg == null || !cfg.enabled || cfg.weight <= 0f)
                    continue;

                lastValid = h;
                acc += cfg.weight;
                if (roll <= acc)
                    return h;
            }

            return lastValid;
        }

        /// <summary>
        /// Selecciona aleatoriamente un modificador de pelota habilitado ponderando por su peso configurado.
        /// </summary>
        private static BallHazard RollBall(Tuning t)
        {
            float totalWeight = 0f;
            for (int i = 0; i < BallPool.Length; i++)
            {
                HazardScheduleConfig cfg = t.GetBallSettings(BallPool[i]);
                if (cfg != null && cfg.enabled && cfg.weight > 0f)
                    totalWeight += cfg.weight;
            }

            if (totalWeight <= 0f)
                return BallHazard.None;

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float acc = 0f;
            BallHazard lastValid = BallHazard.None;
            for (int i = 0; i < BallPool.Length; i++)
            {
                BallHazard h = BallPool[i];
                HazardScheduleConfig cfg = t.GetBallSettings(h);
                if (cfg == null || !cfg.enabled || cfg.weight <= 0f)
                    continue;

                lastValid = h;
                acc += cfg.weight;
                if (roll <= acc)
                    return h;
            }

            return lastValid;
        }

        private static float RandCooldown(HazardScheduleConfig cfg, float fallbackMin, float fallbackMax)
        {
            if (cfg == null)
                return Rand(fallbackMin, fallbackMax);
            float min = Mathf.Max(0f, cfg.cooldownMin);
            float max = Mathf.Max(min, cfg.cooldownMax);
            return Rand(min, max);
        }

        private static float EstimateInitialCooldown(Tuning t, bool isBall)
        {
            float fallbackMin = isBall ? 20f : 18f;
            float fallbackMax = isBall ? 32f : 28f;
            float sumMin = 0f;
            float sumMax = 0f;
            int count = 0;

            int len = isBall ? BallPool.Length : ActivatablePool.Length;
            for (int i = 0; i < len; i++)
            {
                HazardScheduleConfig cfg = isBall
                    ? t.GetBallSettings(BallPool[i])
                    : t.GetActivatableSettings(ActivatablePool[i]);
                if (cfg == null || !cfg.enabled || cfg.weight <= 0f)
                    continue;

                float min = Mathf.Max(0f, cfg.cooldownMin);
                float max = Mathf.Max(min, cfg.cooldownMax);
                sumMin += min;
                sumMax += max;
                count++;
            }

            if (count == 0)
                return Rand(fallbackMin, fallbackMax);

            return Rand(sumMin / count, sumMax / count);
        }

        /// <summary>
        /// Construye y publica la instantánea de los tres canales a <see cref="ArenaHazardRuntime"/>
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