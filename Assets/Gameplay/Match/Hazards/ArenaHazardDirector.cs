using System;
using CapsuleArena.Core.Networking.Runtime;
using Gameplay.Match.Arenas;
using Unity.Netcode;
using UnityEngine;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// Tres pistas independientes: único de escenario, activables acumulables, bufo de pelota.
    /// Host tira los dados; clientes reciben snapshot. Nunca dos únicos a la vez.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class ArenaHazardDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class Tuning
        {
            [Header("Tiempos comunes")]
            public float warningSeconds = 3f;
            public float uniqueDuration = 25f;
            public float uniqueCooldownMin = 28f;
            public float uniqueCooldownMax = 42f;
            public float activatableDuration = 18f;
            public float activatableCooldownMin = 22f;
            public float activatableCooldownMax = 38f;
            public float ballDuration = 20f;
            public float ballCooldownMin = 30f;
            public float ballCooldownMax = 50f;

            [Header("Escenario — piedras")]
            [Tooltip("Probabilidad de caer el primer segundo. Sube cada segundo sin caer.")]
            [Range(0f, 1f)] public float rockTripChance = 0.12f;
            [Range(0f, 1f)] public float rockTripChanceLeaderBonus = 0.04f;
            [Tooltip("Cuánto sube la probabilidad cada segundo que aguanta sin caer.")]
            [Range(0f, 1f)] public float rockTripChanceRampPerSecond = 0.03f;
            [Range(0f, 1f)] public float rockTripChanceMax = 0.28f;
            [Tooltip("Probabilidad de caer al intentar saltar desde el suelo o al aterrizar durante el terremoto (34%).")]
            [Range(0f, 1f)] public float rockJumpTripChance = 0.34f;
            public float rockTripInterval = 1.8f;
            public float rockTripForce = 8f;
            public float rockKnockdownSeconds = 1f;

            [Header("Escenario — hielo")]
            [Tooltip("Acelerar / girar sobre hielo. Más bajo = más inercia.")]
            public float iceAccelerationMultiplier = 0.07f;
            [Tooltip("Frenar al soltar el stick. Más bajo = se desliza más.")]
            public float iceBrakeMultiplier = 0.03f;

            [Header("Escenario — inundación")]
            public float floodJumpMultiplier = 0.5f;
            public float floodMoveMultiplier = 0.55f;

            [Header("Activables")]
            [Tooltip("Empuje extra (pelota). Jugadores usan windDriftSpeed.")]
            public float windAcceleration = 12f;
            [Tooltip("Multiplicador del empuje de viento sobre la pelota.")]
            public float windBallScale = 0.5f;
            [Tooltip("Velocidad de deriva con viento. Sin caminar contra él, te arrastra.")]
            public float windDriftSpeed = 5f;
            public float lowGravityJumpMultiplier = 1.45f;
            public float lowGravityBodyMultiplier = 0.45f;
            public float energyAlwaysSprintMultiplier = 1.5f;
            public float energyPressedSprintMultiplier = 2f;
            public float normalSprintMultiplier = 1.5f;

            [Header("Pelota")]
            public float ironSpeedPerHit = 3.5f;
            public float ironMaxSpeed = 38f;
            public float ironDecayOnSurface = 0.82f;
            public float ironDecayPerSecond = 0.15f;
            public float ironKnockbackScale = 0.55f;
            public float fireScreenSeconds = 1.8f;
            public float explosiveRadius = 12f;
            public float explosiveForce = 42f;
            public float explosiveUpBias = 8f;
            public float explosiveArmIgnoreSeconds = 0.3f;
            public float ballSpinScale = 1f;

            [Header("Pelota — polvo al impactar (suelo/pared)")]
            public float impactDustDuration = 0.5f;
            public float impactDustScale = 0.67f;
            public float impactDustMinSpeed = 2.2f;
            public float impactDustCooldown = 0.12f;
        }

        public static ArenaHazardDirector Instance { get; private set; }

        [SerializeField] private Tuning tuning = new Tuning();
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
        private GameStateManager _gameState;

        private void OnEnable()
        {
            Instance = this;
            _uniqueCd = Rand(tuning.uniqueCooldownMin, tuning.uniqueCooldownMax) * 0.45f;
            _actCd = Rand(tuning.activatableCooldownMin, tuning.activatableCooldownMax) * 0.5f;
            _ballCd = Rand(tuning.ballCooldownMin, tuning.ballCooldownMax) * 0.4f;
            PushState();
        }

        private void OnDisable()
        {
            if (Instance == this)
                Instance = null;
            ArenaHazardRuntime.Clear();
        }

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

        private static bool IsAuthority()
        {
            var nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
                return nm.IsServer;
            return true;
        }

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

        private void TickActivatable(float dt)
        {
            if (_actActive > 0f)
            {
                _actActive -= dt;
                if (_actActive <= 0f)
                {
                    _activeAct = ActivatableHazard.None;
                    _actCd = Rand(tuning.activatableCooldownMin, tuning.activatableCooldownMax);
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

        private static ActivatableHazard RollActivatable()
        {
            ActivatableHazard[] pool =
            {
                ActivatableHazard.Wind,
                ActivatableHazard.LowGravity,
                ActivatableHazard.Fatigue,
                ActivatableHazard.EnergyDrink,
                ActivatableHazard.Nausea
            };
            return pool[UnityEngine.Random.Range(0, pool.Length)];
        }

        private static BallHazard RollBall()
        {
            BallHazard[] pool = { BallHazard.Iron, BallHazard.Fire, BallHazard.Explosive };
            return pool[UnityEngine.Random.Range(0, pool.Length)];
        }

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
                _windSign);

            if (changed)
            {
                NetworkMatchBootstrapOnline.Instance?.BroadcastHazardState(
                    (byte)uniqueShow, uniqueWarn,
                    (int)_activeAct, (int)actWarn,
                    (byte)ballShow, ballWarn,
                    _windSign);
            }
        }

        private static float Rand(float a, float b) => UnityEngine.Random.Range(a, b);
    }
}
