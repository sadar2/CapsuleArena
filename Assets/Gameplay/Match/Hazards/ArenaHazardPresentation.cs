using System.Collections.Generic;
using Gameplay.Match.Arenas;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// PROPÓSITO:
    /// Gestor responsable de la presentación visual, avisos en la interfaz (HUD) y ambientación acústica
    /// de todos los peligros ambientales de la arena en tiempo real:
    /// - Banner textual superior (<see cref="alertText"/>) que anuncia avisos preventivos ("¡CUIDADO!...")
    ///   y estados en vigor para peligros únicos, activables y de pelota.
    /// - Reproducción de clips acústicos de advertencia (<see cref="warningClip"/>).
    /// - Activación o instanciación procedural en tiempo de ejecución de props del escenario:
    ///   superficie de agua animada desde <see cref="HazardVfxCatalog.floodWaterPrefab"/> ("Hazard_Water"),
    ///   capa de hielo del catálogo (<see cref="HazardVfxCatalog.iceGroundPrefab"/>: "Hazard_IceGround"), partículas de nieve descendente (<see cref="HazardVfxCatalog.iceSnowVfxPrefab"/>: "Hazard_IceSnow")
    ///   y grietas de rocas para el terremoto ("Hazard_Stones").
    /// - Efectos volumétricos y sonido en bucle de ráfagas de viento lateral (<see cref="EnsureWindFx"/>, <see cref="OrientWindFx"/>).
    /// - Pausa sincronizada del audio ambiental durante interrupciones de partido.
    ///
    /// DÓNDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" o en el gestor de arena de las escenas de partido ("SceneOnlineMatch", "Training2players").
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="alertText"/>: Componente de texto para los mensajes de alerta (se autogenera si es null).
    /// - <see cref="audioSource"/> y <see cref="warningClip"/>: Emisor de audio para alertas.
    /// - <see cref="HazardVfxCatalog"/>: Catálogo de prefabs, shaders y clips de viento/agua.
    /// </summary>
    public sealed class ArenaHazardPresentation : MonoBehaviour
    {
        [Tooltip("Componente TextMeshPro para desplegar las alertas superiores de peligro.")]
        [SerializeField] private TMP_Text alertText;
        [Tooltip("Fuente de audio para reproducir la señal sonora de peligro inminente.")]
        [SerializeField] private AudioSource audioSource;
        [Tooltip("Clip acústico reproducido cuando un peligro ingresa en su fase de advertencia.")]
        [SerializeField] private AudioClip warningClip;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int TintColorId = Shader.PropertyToID("_TintColor");

        private struct DustEmitterSlot
        {
            public GameObject go;
            public ParticleSystem[] systems;
            public float stopAt;
        }

        private bool _wired;
        private Image _iceOverlay;
        private GameObject _iceGroundGo;
        private Renderer _iceGroundRenderer;
        private Material _iceGroundMatInstance;
        private GameObject _iceSnowGo;
        private ParticleSystem[] _iceSnowSystems = System.Array.Empty<ParticleSystem>();
        private bool _iceSnowPlaying;
        private bool _iceGroundActiveCache;
        private GameObject _lastIceThemeRoot;
        private MatchMode _lastIceLayoutMode;
        private ArenaConfigurator _cachedArenaConfigurator;
        private bool _loggedMissingIcePrefabs;
        private GameObject _floodGo;
        private Renderer _floodRenderer;
        private Material _floodMatInstance;
        private Vector2 _floodUvOffset;
        private bool _floodActiveCache;
        private GameObject _lastFloodThemeRoot;
        private MatchMode _lastFloodLayoutMode;
        private bool _loggedMissingFloodPrefab;
        private GameObject _earthquakeDustRoot;
        private Material _earthquakeDustFallbackMat;
        private DustEmitterSlot[] _earthquakeDustPool = System.Array.Empty<DustEmitterSlot>();
        private int _earthquakeDustCursor;
        private float _earthquakeDustEmitTimer;
        private bool _rocksActiveCache;
        private GameObject _lastRocksThemeRoot;
        private MatchMode _lastRocksLayoutMode;
        private Vector3 _rocksSurfaceCenter;
        private float _rocksPlayWidth = 40f;
        private float _rocksPlayDepth = 40f;
        private bool _loggedMissingRocksDustPrefab;
        private const int WindMaxParticlesPerEmitter = 80;
        private const float WindEmissionRatePerEmitter = 24f;
        private const float WindBaseVolume = 0.55f;

        private GameObject _windRoot;
        private AudioSource _windAudio;
        private ParticleSystem[] _windEmittingSystems = System.Array.Empty<ParticleSystem>();
        private bool _windActiveCache;
        private bool _windGustActiveCache;
        private int _lastWindDirIndex = -1;
        private GameObject _lastWindThemeRoot;
        private MatchMode _lastWindLayoutMode;
        private bool _lastWindAudioPaused;
        private bool _lastWindAudioGust;
        private float _lastWindAudioVolumeScale = -1f;
        private GameStateManager _gameState;
        private HazardVfxCatalog _catalog;
        private UniqueScenarioHazard _lastActiveUnique = UniqueScenarioHazard.None;

        /// <summary>
        /// Se suscribe a los cambios de estado de <see cref="ArenaHazardRuntime"/>, construye la UI si falta y actualiza los visuales.
        /// </summary>
        private void OnEnable()
        {
            _lastActiveUnique = UniqueScenarioHazard.None;
            ArenaHazardRuntime.OnChanged += HandleChanged;
            EnsureUi();
            HandleChanged();
        }

        /// <summary>
        /// Desvincula el evento, detiene reproducciones pendientes y apaga los efectos de hielo y viento al deshabilitar el componente.
        /// </summary>
        private void OnDisable()
        {
            ArenaHazardRuntime.OnChanged -= HandleChanged;
            if (audioSource != null)
                audioSource.Stop();
            StopAndClearIceVisuals();
            StopAndClearFloodVisuals();
            StopAndClearEarthquakeDust();
            StopAndClearWindVisuals();
            _lastActiveUnique = UniqueScenarioHazard.None;
            _gameState = null;
            _catalog = null;
        }

        /// <summary>
        /// Libera instancias auxiliares creadas para los efectos visuales al destruirse el componente.
        /// </summary>
        private void OnDestroy()
        {
            if (_iceGroundGo != null)
                Destroy(_iceGroundGo);
            if (_iceSnowGo != null)
                Destroy(_iceSnowGo);
            if (_iceGroundMatInstance != null)
                Destroy(_iceGroundMatInstance);
            if (_floodGo != null)
                Destroy(_floodGo);
            if (_floodMatInstance != null)
                Destroy(_floodMatInstance);
            if (_earthquakeDustRoot != null)
                Destroy(_earthquakeDustRoot);
            if (_earthquakeDustFallbackMat != null)
                Destroy(_earthquakeDustFallbackMat);
            if (_windRoot != null)
                Destroy(_windRoot);
            _iceGroundGo = null;
            _iceGroundRenderer = null;
            _iceGroundMatInstance = null;
            _iceSnowGo = null;
            _iceSnowSystems = System.Array.Empty<ParticleSystem>();
            _floodGo = null;
            _floodRenderer = null;
            _floodMatInstance = null;
            _floodUvOffset = Vector2.zero;
            _floodActiveCache = false;
            _lastFloodThemeRoot = null;
            _earthquakeDustRoot = null;
            _earthquakeDustFallbackMat = null;
            _earthquakeDustPool = System.Array.Empty<DustEmitterSlot>();
            _rocksActiveCache = false;
            _lastRocksThemeRoot = null;
            _windRoot = null;
            _windAudio = null;
            _windEmittingSystems = System.Array.Empty<ParticleSystem>();
            _lastWindThemeRoot = null;
            _lastWindDirIndex = -1;
            _cachedArenaConfigurator = null;
            _lastIceThemeRoot = null;
        }

        /// <summary>
        /// Actualiza la rotación de los emisores de viento hacia la dirección calculada
        /// y modula la pausa o detención del audio.
        /// </summary>
        private void Update()
        {
            var gsm = ResolveGameState();
            if (gsm != null && gsm.CurrentState == MatchState.PostMatch)
            {
                if (audioSource != null && audioSource.isPlaying)
                    audioSource.Stop();
                if (_windAudio != null && _windAudio.isPlaying)
                    _windAudio.Stop();
                StopAndClearIceVisuals();
                StopAndClearFloodVisuals();
                StopAndClearEarthquakeDust();
                StopAndClearWindVisuals();
                return;
            }

            if (ArenaHazardGameplay.RocksActive)
                UpdateEarthquakeDust(gsm);

            if (ArenaHazardGameplay.FloodActive)
                UpdateFloodUvAnimation(gsm);

            if (_windActiveCache)
                UpdateWindAudioPause(gsm);
        }

        /// <summary>
        /// Reacciona a modificaciones en <see cref="ArenaHazardRuntime"/>: actualiza el texto de advertencia,
        /// reproduce sonido si ingresó en fase de warning o activó un hazard de escenario y conmuta visuales.
        /// </summary>
        private void HandleChanged()
        {
            EnsureUi();
            if (alertText != null)
                alertText.text = BuildMessage();

            UniqueScenarioHazard currentActiveUnique =
                (ArenaHazardRuntime.Unique != UniqueScenarioHazard.None && !ArenaHazardRuntime.UniqueWarning)
                    ? ArenaHazardRuntime.Unique
                    : UniqueScenarioHazard.None;

            bool playScenarioActivation =
                currentActiveUnique != UniqueScenarioHazard.None && currentActiveUnique != _lastActiveUnique;
            _lastActiveUnique = currentActiveUnique;

            var gsm = ResolveGameState();
            bool matchEnded = gsm != null && gsm.CurrentState == MatchState.PostMatch;
            if (!matchEnded)
            {
                bool playWarning = ArenaHazardRuntime.UniqueWarning ||
                                   ArenaHazardRuntime.ActivatableWarning != ActivatableHazard.None ||
                                   ArenaHazardRuntime.BallWarning;
                if (playWarning && warningClip != null)
                {
                    float scale = CapsuleArena.Core.Audio.SfxService.VolumeScale;
                    if (scale > 0f)
                        EnsureAudioSource().PlayOneShot(warningClip, scale);
                }

                if (playScenarioActivation)
                    PlayScenarioActivationClip(currentActiveUnique);
            }

            ApplyThemeVisuals();
            SetWindActive(ArenaHazardRuntime.Has(ActivatableHazard.Wind));
        }

        private HazardVfxCatalog ResolveCatalog()
        {
            return _catalog != null ? _catalog : (_catalog = HazardVfxCatalog.Load());
        }

        private GameStateManager ResolveGameState()
        {
            if (_gameState == null)
                _gameState = FindFirstObjectByType<GameStateManager>();
            return _gameState;
        }

        private AudioSource EnsureAudioSource()
        {
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.loop = false;
            audioSource.spatialBlend = 0f;
            audioSource.dopplerLevel = 0f;
            return audioSource;
        }

        private void PlayScenarioActivationClip(UniqueScenarioHazard hazard)
        {
            var catalog = ResolveCatalog();
            if (catalog == null)
                return;

            AudioClip clip = null;
            float volume = 1f;
            switch (hazard)
            {
                case UniqueScenarioHazard.Rocks:
                    clip = catalog.earthquakeClip;
                    volume = catalog.earthquakeVolume;
                    break;
                case UniqueScenarioHazard.Ice:
                    clip = catalog.iceGroundClip;
                    volume = catalog.iceGroundVolume;
                    break;
                case UniqueScenarioHazard.Flood:
                    clip = catalog.waterFloodClip;
                    volume = catalog.waterFloodVolume;
                    break;
            }

            if (clip == null)
                return;

            float effectiveVolume = Mathf.Clamp01(volume) * CapsuleArena.Core.Audio.SfxService.VolumeScale;
            if (effectiveVolume <= 0f)
                return;

            EnsureAudioSource().PlayOneShot(clip, effectiveVolume);
        }

        /// <summary>
        /// Concatena los mensajes de advertencia o activación para los tres canales de peligro en un único string legible.
        /// </summary>
        private static string BuildMessage()
        {
            var parts = new List<string>(3);

            if (ArenaHazardRuntime.UniqueWarning)
                parts.Add(Prefix(ArenaHazardRuntime.Unique));
            else if (ArenaHazardRuntime.Unique != UniqueScenarioHazard.None)
                parts.Add(Label(ArenaHazardRuntime.Unique));

            if (ArenaHazardRuntime.ActivatableWarning != ActivatableHazard.None)
                parts.Add(Prefix(ArenaHazardRuntime.ActivatableWarning));
            else if (ArenaHazardRuntime.Activatable != ActivatableHazard.None)
                parts.Add(Label(ArenaHazardRuntime.Activatable));

            if (ArenaHazardRuntime.BallWarning)
                parts.Add(Prefix(ArenaHazardRuntime.Ball));
            else if (ArenaHazardRuntime.Ball != BallHazard.None)
                parts.Add(Label(ArenaHazardRuntime.Ball));

            return string.Join("  ·  ", parts);
        }

        private static string Prefix(UniqueScenarioHazard h) =>
            h == UniqueScenarioHazard.Rocks ? "¡CUIDADO! ¡Terremoto!" : "¡CUIDADO! " + Label(h);
        private static string Prefix(ActivatableHazard h) => "¡CUIDADO! " + Label(h);
        private static string Prefix(BallHazard h) => "¡CUIDADO! " + Label(h);

        private static string Label(UniqueScenarioHazard h)
        {
            switch (h)
            {
                case UniqueScenarioHazard.Rocks: return "¡Terremoto!";
                case UniqueScenarioHazard.Ice: return "El suelo se hiela";
                case UniqueScenarioHazard.Flood: return "Inundación";
                default: return string.Empty;
            }
        }

        private static string Label(ActivatableHazard h)
        {
            if (h == ActivatableHazard.Wind) return "Viento lateral";
            if (h == ActivatableHazard.LowGravity) return "Gravedad baja";
            if (h == ActivatableHazard.Fatigue) return "Cansancio";
            if (h == ActivatableHazard.EnergyDrink) return "Bebida energética";
            if (h == ActivatableHazard.Nausea) return "Náuseas";
            return string.Empty;
        }

        private static string Label(BallHazard h)
        {
            switch (h)
            {
                case BallHazard.Iron: return "Pelota de hierro";
                case BallHazard.Fire: return "Pelota de fuego";
                case BallHazard.Explosive: return "Pelota explosiva";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// Aplica los cambios visuales sobre la jerarquía de la arena activa: activa o desactiva
        /// las grietas de piedras, la capa visual de hielo, la nieve descendente y el plano de agua.
        /// </summary>
        private void ApplyThemeVisuals()
        {
            var root = ArenaThemeRuntime.ActiveThemeRoot;
            if (root == null)
                return;

            EnsureRuntimeVisuals(root.transform);

            bool rocksActive = ArenaHazardGameplay.RocksActive;
            bool iceActive = ArenaHazardGameplay.IceActive;
            bool floodActive = ArenaHazardGameplay.FloodActive;

            SetChildActive(root.transform, "Hazard_Stones", rocksActive);

            if (rocksActive && (!_rocksActiveCache || _lastRocksThemeRoot != root || _lastRocksLayoutMode != MatchRuntime.Mode))
            {
                EnsureEarthquakeDustPool(root.transform);
                UpdateEarthquakeDustLayout(root.transform);
                _earthquakeDustEmitTimer = 0f;
            }
            if (_rocksActiveCache && !rocksActive)
                StopAndClearEarthquakeDust();
            _rocksActiveCache = rocksActive;

            if (iceActive && (!_iceGroundActiveCache || _lastIceThemeRoot != root || _lastIceLayoutMode != MatchRuntime.Mode))
                ApplyIceVisualLayout(root.transform);
            _iceGroundActiveCache = iceActive;

            if (_iceGroundGo != null && _iceGroundGo.activeSelf != iceActive)
                _iceGroundGo.SetActive(iceActive);

            if (_iceOverlay != null)
            {
                var c = _iceOverlay.color;
                c.a = iceActive ? 0.22f : 0f;
                _iceOverlay.color = c;
            }

            SetIceSnowActive(iceActive);

            if (floodActive && (!_floodActiveCache || _lastFloodThemeRoot != root || _lastFloodLayoutMode != MatchRuntime.Mode))
            {
                EnsureFloodVisuals(root.transform);
                ApplyFloodVisualLayout(root.transform);
            }
            if (_floodActiveCache && !floodActive)
                ResetFloodUvOffset();
            _floodActiveCache = floodActive;

            if (_floodGo != null && _floodGo.activeSelf != floodActive)
                _floodGo.SetActive(floodActive);
        }

        private static bool IsUniqueShowing(UniqueScenarioHazard hazard)
        {
            return ArenaHazardRuntime.Unique == hazard;
        }

        /// <summary>
        /// Prepara una única vez el pool ligero de emisores de polvo sobre el suelo del escenario para el terremoto.
        /// </summary>
        private void EnsureEarthquakeDustPool(Transform root)
        {
            if (root == null)
                return;

            if (_lastRocksThemeRoot != null && _lastRocksThemeRoot != root.gameObject)
            {
                if (_earthquakeDustRoot != null)
                    Destroy(_earthquakeDustRoot);
                _earthquakeDustRoot = null;
                _earthquakeDustPool = System.Array.Empty<DustEmitterSlot>();
                _rocksActiveCache = false;
                _cachedArenaConfigurator = null;
            }

            if (_earthquakeDustRoot != null)
                return;

            var catalog = ResolveCatalog();
            if (catalog == null)
                return;

            GameObject prefab = catalog.earthquakeDustPrefab != null
                ? catalog.earthquakeDustPrefab
                : catalog.impactDustPrefab;
            if (prefab == null)
            {
                if (!_loggedMissingRocksDustPrefab)
                {
                    _loggedMissingRocksDustPrefab = true;
                    Debug.LogWarning("[ArenaHazardPresentation] Ni earthquakeDustPrefab ni impactDustPrefab están asignados en HazardVfxCatalog.");
                }
                return;
            }

            var tuning = HazardSettings.ResolveTuning();
            int count = tuning != null ? Mathf.Clamp(tuning.earthquakeDustEmitterCount, 0, 12) : 0;
            if (count <= 0)
                return;

            bool usingFallback = catalog.earthquakeDustPrefab == null;
            Transform scenario = root.Find("Scenario") ?? root;
            _earthquakeDustRoot = new GameObject("Hazard_EarthquakeDust");
            _earthquakeDustRoot.transform.SetParent(scenario, false);

            _earthquakeDustPool = new DustEmitterSlot[count];
            _earthquakeDustCursor = 0;

            for (int i = 0; i < count; i++)
            {
                GameObject instance = Instantiate(prefab, _earthquakeDustRoot.transform);
                instance.name = $"EarthquakeDust_{i}";
                StripPhysicsComponents(instance);
                if (usingFallback)
                    instance.transform.localScale = Vector3.one * 0.55f;

                var systems = instance.GetComponentsInChildren<ParticleSystem>(true);
                ConfigureEarthquakeDustSystems(systems, usingFallback);
                instance.SetActive(false);

                _earthquakeDustPool[i] = new DustEmitterSlot
                {
                    go = instance,
                    systems = systems,
                    stopAt = -1f
                };
            }

            UpdateEarthquakeDustLayout(root);
        }

        private void ConfigureEarthquakeDustSystems(ParticleSystem[] systems, bool usingFallback)
        {
            var tintRange = new ParticleSystem.MinMaxGradient(
                new Color(0.58f, 0.45f, 0.30f, 0.36f),
                new Color(0.78f, 0.66f, 0.48f, 0.50f));

            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null)
                    continue;

                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var main = ps.main;
                main.loop = false;
                main.prewarm = false;
                main.playOnAwake = false;
                if (usingFallback)
                {
                    main.duration = 0.65f;
                    main.startLifetime = 0.65f;
                    main.maxParticles = Mathf.Min(main.maxParticles, 20);
                    main.startColor = tintRange;
                }

                var col = ps.collision;
                col.enabled = false;
                var lights = ps.lights;
                lights.enabled = false;
                var trails = ps.trails;
                trails.enabled = false;

                if (usingFallback)
                {
                    var pr = ps.GetComponent<ParticleSystemRenderer>();
                    if (pr != null && pr.sharedMaterial != null)
                    {
                        if (_earthquakeDustFallbackMat == null)
                        {
                            _earthquakeDustFallbackMat = new Material(pr.sharedMaterial)
                            {
                                name = pr.sharedMaterial.name + "_EarthquakeDustInstance",
                                hideFlags = HideFlags.HideAndDontSave
                            };
                            var beige = new Color(0.66f, 0.53f, 0.37f, 0.55f);
                            if (_earthquakeDustFallbackMat.HasProperty(ColorId))
                                _earthquakeDustFallbackMat.SetColor(ColorId, beige);
                            if (_earthquakeDustFallbackMat.HasProperty(TintColorId))
                                _earthquakeDustFallbackMat.SetColor(TintColorId, beige);
                        }
                        pr.sharedMaterial = _earthquakeDustFallbackMat;
                    }
                }
            }
        }

        private void UpdateEarthquakeDustLayout(Transform root)
        {
            if (root == null)
                return;

            Transform scenario = root.Find("Scenario") ?? root;
            ResolvePlayArea(root, scenario, clampToModeBounds: true, out _rocksSurfaceCenter, out _rocksPlayWidth, out _rocksPlayDepth);
            _lastRocksThemeRoot = root.gameObject;
            _lastRocksLayoutMode = MatchRuntime.Mode;
        }

        private void UpdateEarthquakeDust(GameStateManager gsm)
        {
            if (_earthquakeDustPool.Length == 0 || _earthquakeDustRoot == null)
                return;
            if (gsm != null && gsm.IsPaused)
                return;

            float now = Time.time;
            for (int i = 0; i < _earthquakeDustPool.Length; i++)
            {
                if (_earthquakeDustPool[i].stopAt > 0f && now >= _earthquakeDustPool[i].stopAt)
                {
                    _earthquakeDustPool[i].stopAt = -1f;
                    var systems = _earthquakeDustPool[i].systems;
                    for (int s = 0; s < systems.Length; s++)
                    {
                        if (systems[s] != null)
                            systems[s].Stop(true, ParticleSystemStopBehavior.StopEmitting);
                    }
                    if (_earthquakeDustPool[i].go != null)
                        _earthquakeDustPool[i].go.SetActive(false);
                }
            }

            _earthquakeDustEmitTimer -= Time.deltaTime;
            if (_earthquakeDustEmitTimer > 0f)
                return;

            var tuning = HazardSettings.ResolveTuning();
            _earthquakeDustEmitTimer = tuning != null ? Mathf.Max(0.05f, tuning.earthquakeDustEmitInterval) : 0.45f;

            ref DustEmitterSlot slot = ref _earthquakeDustPool[_earthquakeDustCursor];
            _earthquakeDustCursor = (_earthquakeDustCursor + 1) % _earthquakeDustPool.Length;
            if (slot.go == null)
                return;

            float halfW = Mathf.Max(1f, _rocksPlayWidth * 0.5f - 1.5f);
            float halfD = Mathf.Max(1f, _rocksPlayDepth * 0.5f - 1.5f);
            Vector3 pos = new Vector3(
                _rocksSurfaceCenter.x + Random.Range(-halfW, halfW),
                _rocksSurfaceCenter.y + 0.04f,
                _rocksSurfaceCenter.z + Random.Range(-halfD, halfD));

            slot.go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.up));
            slot.go.SetActive(true);
            for (int i = 0; i < slot.systems.Length; i++)
            {
                var ps = slot.systems[i];
                if (ps == null)
                    continue;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.Play(true);
            }
            slot.stopAt = now + 0.65f;
        }

        private void StopAndClearEarthquakeDust()
        {
            _rocksActiveCache = false;
            _earthquakeDustEmitTimer = 0f;
            for (int i = 0; i < _earthquakeDustPool.Length; i++)
            {
                _earthquakeDustPool[i].stopAt = -1f;
                var systems = _earthquakeDustPool[i].systems;
                if (systems != null)
                {
                    for (int s = 0; s < systems.Length; s++)
                    {
                        if (systems[s] != null)
                            systems[s].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    }
                }
                if (_earthquakeDustPool[i].go != null && _earthquakeDustPool[i].go.activeSelf)
                    _earthquakeDustPool[i].go.SetActive(false);
            }
        }

        /// <summary>
        /// Garantiza la existencia de los componentes visuales de apoyo (inundación y hielo/nieve)
        /// creándolos una sola vez a partir de los prefabs del catálogo.
        /// </summary>
        private void EnsureRuntimeVisuals(Transform root)
        {
            bool shouldPrepareRocks =
                ArenaHazardGameplay.UniqueForArena(ArenaThemeRuntime.AppliedArenaId) == UniqueScenarioHazard.Rocks ||
                ArenaHazardRuntime.Unique == UniqueScenarioHazard.Rocks;
            if (shouldPrepareRocks)
                EnsureEarthquakeDustPool(root);

            bool shouldPrepareIce =
                ArenaHazardGameplay.UniqueForArena(ArenaThemeRuntime.AppliedArenaId) == UniqueScenarioHazard.Ice ||
                ArenaHazardRuntime.Unique == UniqueScenarioHazard.Ice;
            if (shouldPrepareIce)
                EnsureIceVisuals(root);

            bool shouldPrepareFlood =
                ArenaHazardGameplay.UniqueForArena(ArenaThemeRuntime.AppliedArenaId) == UniqueScenarioHazard.Flood ||
                ArenaHazardRuntime.Unique == UniqueScenarioHazard.Flood;
            if (shouldPrepareFlood)
                EnsureFloodVisuals(root);

            EnsureWindFx();
        }

        private static Transform FindNamed(Transform root, string name)
        {
            var t = root.Find(name);
            if (t != null)
                return t;
            var all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == name)
                    return all[i];
            }

            return null;
        }

        private static void SetChildActive(Transform root, string name, bool on)
        {
            var t = FindNamed(root, name);
            if (t != null && t.gameObject.activeSelf != on)
                t.gameObject.SetActive(on);
        }

        /// <summary>
        /// Instancia una única vez la superficie de agua para la inundación desde <see cref="HazardVfxCatalog.floodWaterPrefab"/>.
        /// </summary>
        private void EnsureFloodVisuals(Transform root)
        {
            if (root == null)
                return;

            if (_lastFloodThemeRoot != null && _lastFloodThemeRoot != root.gameObject)
            {
                if (_floodGo != null) Destroy(_floodGo);
                _floodGo = null;
                _floodRenderer = null;
                _floodUvOffset = Vector2.zero;
                _cachedArenaConfigurator = null;
            }

            if (_floodGo != null)
                return;

            Transform scenario = root.Find("Scenario") ?? root;
            var catalog = ResolveCatalog();
            if (catalog == null)
                return;

            if (catalog.floodWaterPrefab != null)
            {
                _floodGo = Instantiate(catalog.floodWaterPrefab, scenario);
                _floodGo.name = "Hazard_Water";
                StripPhysicsComponents(_floodGo);
                _floodRenderer = _floodGo.GetComponentInChildren<Renderer>(true);
                _floodMatInstance = AssignRuntimeMaterialInstance(_floodRenderer, _floodMatInstance);
                _floodUvOffset = Vector2.zero;
                if (_floodMatInstance != null)
                    ApplyTextureOffset(_floodMatInstance, _floodUvOffset);
                _floodGo.SetActive(false);
            }
            else if (!_loggedMissingFloodPrefab)
            {
                _loggedMissingFloodPrefab = true;
                Debug.LogWarning("[ArenaHazardPresentation] HazardVfxCatalog.floodWaterPrefab no asignado.");
            }

            ApplyFloodVisualLayout(root);
        }

        private void ApplyFloodVisualLayout(Transform root)
        {
            if (root == null)
                return;

            Transform scenario = root.Find("Scenario") ?? root;
            ResolvePlayArea(root, scenario, clampToModeBounds: true, out Vector3 surfaceCenter, out float width, out float depth);

            var tuning = HazardSettings.ResolveTuning();
            float visualDepth = tuning != null ? Mathf.Max(0.01f, tuning.floodVisualDepth) : 0.40f;

            if (_floodGo != null)
            {
                _floodGo.transform.position = new Vector3(
                    surfaceCenter.x,
                    surfaceCenter.y + visualDepth * 0.5f,
                    surfaceCenter.z);
                _floodGo.transform.rotation = scenario.rotation;
                _floodGo.transform.localScale = new Vector3(width, visualDepth, depth);

                if (_floodMatInstance != null)
                {
                    Vector2 tiling = new Vector2(width / 5f, depth / 5f);
                    ApplyTextureScale(_floodMatInstance, tiling);
                    ApplyTextureOffset(_floodMatInstance, _floodUvOffset);
                }
            }

            _lastFloodThemeRoot = root.gameObject;
            _lastFloodLayoutMode = MatchRuntime.Mode;
        }

        private void UpdateFloodUvAnimation(GameStateManager gsm)
        {
            if (_floodGo == null || !_floodGo.activeSelf || _floodMatInstance == null)
                return;
            if (gsm != null && gsm.IsPaused)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            var tuning = HazardSettings.ResolveTuning();
            float scrollX = tuning != null ? tuning.floodUvScrollX : 0.025f;
            float scrollY = tuning != null ? tuning.floodUvScrollY : 0.015f;

            _floodUvOffset.x = Mathf.Repeat(_floodUvOffset.x + scrollX * dt, 1f);
            _floodUvOffset.y = Mathf.Repeat(_floodUvOffset.y + scrollY * dt, 1f);
            ApplyTextureOffset(_floodMatInstance, _floodUvOffset);
        }

        private void ResetFloodUvOffset()
        {
            _floodUvOffset = Vector2.zero;
            if (_floodMatInstance != null)
                ApplyTextureOffset(_floodMatInstance, _floodUvOffset);
        }

        private void StopAndClearFloodVisuals()
        {
            _floodActiveCache = false;
            ResetFloodUvOffset();
            if (_floodGo != null && _floodGo.activeSelf)
                _floodGo.SetActive(false);
        }

        private static Material AssignRuntimeMaterialInstance(Renderer renderer, Material existingInstance)
        {
            if (renderer == null || renderer.sharedMaterial == null)
                return existingInstance;

            if (existingInstance == null)
            {
                existingInstance = new Material(renderer.sharedMaterial)
                {
                    name = renderer.sharedMaterial.name + "_RuntimeInstance",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            renderer.sharedMaterial = existingInstance;
            return existingInstance;
        }

        private static void ApplyTextureScale(Material mat, Vector2 tiling)
        {
            if (mat.HasProperty(BaseMapId))
                mat.SetTextureScale(BaseMapId, tiling);
            if (mat.HasProperty(MainTexId))
                mat.SetTextureScale(MainTexId, tiling);
        }

        private static void ApplyTextureOffset(Material mat, Vector2 offset)
        {
            if (mat.HasProperty(BaseMapId))
                mat.SetTextureOffset(BaseMapId, offset);
            if (mat.HasProperty(MainTexId))
                mat.SetTextureOffset(MainTexId, offset);
        }

        /// <summary>
        /// Instancia una única vez la superficie de hielo y las partículas de nieve configuradas en <see cref="HazardVfxCatalog"/>.
        /// </summary>
        private void EnsureIceVisuals(Transform root)
        {
            if (root == null)
                return;

            if (_lastIceThemeRoot != null && _lastIceThemeRoot != root.gameObject)
            {
                if (_iceGroundGo != null) Destroy(_iceGroundGo);
                if (_iceSnowGo != null) Destroy(_iceSnowGo);
                _iceGroundGo = null;
                _iceGroundRenderer = null;
                _iceSnowGo = null;
                _iceSnowSystems = System.Array.Empty<ParticleSystem>();
                _cachedArenaConfigurator = null;
                _iceSnowPlaying = false;
            }

            if (_iceGroundGo != null && _iceSnowGo != null)
                return;

            Transform scenario = root.Find("Scenario");
            if (scenario == null)
                scenario = root;

            var catalog = ResolveCatalog();
            if (catalog == null)
                return;

            if (_iceGroundGo == null)
            {
                if (catalog.iceGroundPrefab != null)
                {
                    _iceGroundGo = Instantiate(catalog.iceGroundPrefab, scenario);
                    _iceGroundGo.name = "Hazard_IceGround";
                    StripPhysicsComponents(_iceGroundGo);
                    _iceGroundRenderer = _iceGroundGo.GetComponentInChildren<Renderer>(true);
                    _iceGroundMatInstance = AssignRuntimeMaterialInstance(_iceGroundRenderer, _iceGroundMatInstance);
                    _iceGroundGo.SetActive(false);
                }
                else if (!_loggedMissingIcePrefabs)
                {
                    _loggedMissingIcePrefabs = true;
                    Debug.LogWarning("[ArenaHazardPresentation] HazardVfxCatalog.iceGroundPrefab no asignado.");
                }
            }

            if (_iceSnowGo == null)
            {
                if (catalog.iceSnowVfxPrefab != null)
                {
                    _iceSnowGo = Instantiate(catalog.iceSnowVfxPrefab, scenario);
                    _iceSnowGo.name = "Hazard_IceSnow";
                    _iceSnowGo.transform.localScale = Vector3.one;
                    _iceSnowSystems = _iceSnowGo.GetComponentsInChildren<ParticleSystem>(true);
                    ConfigureIceSnowStaticModules(_iceSnowSystems);
                    _iceSnowGo.SetActive(false);
                    _iceSnowPlaying = false;
                }
                else if (!_loggedMissingIcePrefabs)
                {
                    _loggedMissingIcePrefabs = true;
                    Debug.LogWarning("[ArenaHazardPresentation] HazardVfxCatalog.iceSnowVfxPrefab no asignado.");
                }
            }

            ApplyIceVisualLayout(root);
        }

        private static void StripPhysicsComponents(GameObject go)
        {
            var rbs = go.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < rbs.Length; i++)
            {
                if (rbs[i] != null)
                    Destroy(rbs[i]);
            }

            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                    Destroy(cols[i]);
            }
        }

        private static void ConfigureIceSnowStaticModules(ParticleSystem[] systems)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null)
                    continue;

                var main = ps.main;
                main.prewarm = false;
                main.playOnAwake = false;

                var col = ps.collision;
                col.enabled = false;

                var lights = ps.lights;
                lights.enabled = false;

                var trails = ps.trails;
                trails.enabled = false;

                var em = ps.emission;
                em.enabled = false;

                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void ApplyIceVisualLayout(Transform root)
        {
            if (root == null)
                return;

            Transform scenario = root.Find("Scenario") ?? root;
            ResolvePlayArea(root, scenario, clampToModeBounds: false, out Vector3 surfaceCenter, out float width, out float depth);

            var tuning = HazardSettings.ResolveTuning();
            float thickness = tuning != null ? Mathf.Max(0.01f, tuning.iceVisualThickness) : 0.20f;
            float snowHeight = tuning != null ? Mathf.Max(0.5f, tuning.iceSnowHeight) : 9f;

            if (_iceGroundGo != null)
            {
                _iceGroundGo.transform.position = new Vector3(
                    surfaceCenter.x,
                    surfaceCenter.y + thickness * 0.5f,
                    surfaceCenter.z);
                _iceGroundGo.transform.rotation = scenario.rotation;
                _iceGroundGo.transform.localScale = new Vector3(width, thickness, depth);

                if (_iceGroundMatInstance != null)
                    ApplyTextureScale(_iceGroundMatInstance, new Vector2(width / 5f, depth / 5f));
            }

            if (_iceSnowGo != null)
            {
                _iceSnowGo.transform.position = new Vector3(
                    surfaceCenter.x,
                    surfaceCenter.y + snowHeight,
                    surfaceCenter.z);
                _iceSnowGo.transform.rotation = scenario.rotation * Quaternion.Euler(90f, 0f, 0f);
                _iceSnowGo.transform.localScale = Vector3.one;

                for (int i = 0; i < _iceSnowSystems.Length; i++)
                {
                    var ps = _iceSnowSystems[i];
                    if (ps == null)
                        continue;

                    var shape = ps.shape;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    float shapeThicknessZ = shape.scale.z > 0.001f ? shape.scale.z : 0.1f;
                    shape.scale = new Vector3(width, depth, shapeThicknessZ);
                }
            }

            _lastIceThemeRoot = root.gameObject;
            _lastIceLayoutMode = MatchRuntime.Mode;
        }

        private void ResolvePlayArea(
            Transform root,
            Transform scenario,
            bool clampToModeBounds,
            out Vector3 surfaceCenter,
            out float width,
            out float depth)
        {
            Transform ground = scenario.Find("Ground") ?? FindNamed(root, "Ground");
            Vector3 center = scenario.position;
            float topY = scenario.position.y;

            if (ground != null)
            {
                var groundCol = ground.GetComponent<Collider>();
                if (groundCol != null && groundCol.enabled)
                {
                    center = groundCol.bounds.center;
                    topY = groundCol.bounds.max.y;
                }
                else
                {
                    var groundRenderer = ground.GetComponent<Renderer>();
                    if (groundRenderer != null)
                    {
                        center = groundRenderer.bounds.center;
                        topY = groundRenderer.bounds.max.y;
                    }
                    else
                    {
                        center = ground.position;
                        topY = ground.position.y + 0.5f * ground.lossyScale.y;
                    }
                }
            }

            if (_cachedArenaConfigurator == null || _cachedArenaConfigurator.transform.root != root.root)
                _cachedArenaConfigurator = root.GetComponent<ArenaConfigurator>() ?? root.GetComponentInChildren<ArenaConfigurator>(true);

            const float arenaPlayRectPad = 0.85f;
            float modeSize = MatchRuntime.Mode == MatchMode.TwoVsTwo ? 60f : 40f;
            if (_cachedArenaConfigurator != null &&
                _cachedArenaConfigurator.TryGetPlayRect(out float minX, out float maxX, out float minZ, out float maxZ))
            {
                width = Mathf.Max(1f, (maxX - minX) + arenaPlayRectPad * 2f);
                depth = Mathf.Max(1f, (maxZ - minZ) + arenaPlayRectPad * 2f);
                if (clampToModeBounds)
                {
                    width = Mathf.Min(width, modeSize);
                    depth = Mathf.Min(depth, modeSize);
                }
                center.x = (minX + maxX) * 0.5f;
                center.z = (minZ + maxZ) * 0.5f;
            }
            else
            {
                width = modeSize;
                depth = modeSize;
            }

            surfaceCenter = new Vector3(center.x, topY, center.z);
        }

        private void SetIceSnowActive(bool active)
        {
            if (_iceSnowGo == null)
                return;

            if (_iceSnowPlaying == active && _iceSnowGo.activeSelf == active)
                return;

            _iceSnowPlaying = active;

            if (active)
            {
                if (!_iceSnowGo.activeSelf)
                    _iceSnowGo.SetActive(true);

                for (int i = 0; i < _iceSnowSystems.Length; i++)
                {
                    var ps = _iceSnowSystems[i];
                    if (ps == null)
                        continue;

                    var em = ps.emission;
                    em.enabled = true;
                    ps.Play(true);
                }
            }
            else
            {
                for (int i = 0; i < _iceSnowSystems.Length; i++)
                {
                    var ps = _iceSnowSystems[i];
                    if (ps == null)
                        continue;

                    var em = ps.emission;
                    em.enabled = false;
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                if (_iceSnowGo.activeSelf)
                    _iceSnowGo.SetActive(false);
            }
        }

        private void StopAndClearIceVisuals()
        {
            _iceGroundActiveCache = false;
            if (_iceGroundGo != null && _iceGroundGo.activeSelf)
                _iceGroundGo.SetActive(false);

            if (_iceOverlay != null)
            {
                var c = _iceOverlay.color;
                if (c.a != 0f)
                {
                    c.a = 0f;
                    _iceOverlay.color = c;
                }
            }

            SetIceSnowActive(false);
        }

        /// <summary>
        /// Activa o detiene los efectos visuales y el bucle de sonido de las ráfagas de viento
        /// ejecutando Play/Stop y reorientación únicamente cuando cambia el estado real.
        /// </summary>
        private void SetWindActive(bool on)
        {
            if (on)
                EnsureWindFx();

            if (_windRoot == null)
                return;

            if (!on)
            {
                StopAndClearWindVisuals();
                return;
            }

            bool gustActive = ArenaHazardRuntime.IsWindGustActive;
            int dirIndex = ArenaHazardRuntime.NormalizeWindDirectionIndex(ArenaHazardRuntime.WindSign);
            GameObject activeTheme = ArenaThemeRuntime.ActiveThemeRoot;

            if (!_windActiveCache && !_windRoot.activeSelf)
                _windRoot.SetActive(true);

            bool needsLayout =
                !_windActiveCache ||
                _lastWindDirIndex != dirIndex ||
                _lastWindThemeRoot != activeTheme ||
                _lastWindLayoutMode != MatchRuntime.Mode;
            if (needsLayout)
                OrientWindFx(activeTheme, dirIndex);

            if (!_windActiveCache || _windGustActiveCache != gustActive)
                SetWindParticlesPlaying(gustActive);

            _windActiveCache = true;
            _windGustActiveCache = gustActive;
            UpdateWindAudioPause(ResolveGameState());
        }

        private void StopAndClearWindVisuals()
        {
            if (_windEmittingSystems.Length > 0)
            {
                for (int i = 0; i < _windEmittingSystems.Length; i++)
                {
                    var ps = _windEmittingSystems[i];
                    if (ps != null)
                        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (_windAudio != null && _windAudio.isPlaying)
                _windAudio.Stop();

            if (_windRoot != null && _windRoot.activeSelf)
                _windRoot.SetActive(false);

            _windActiveCache = false;
            _windGustActiveCache = false;
            _lastWindDirIndex = -1;
            _lastWindAudioPaused = false;
            _lastWindAudioGust = false;
            _lastWindAudioVolumeScale = -1f;
        }

        /// <summary>
        /// Instancia una sola copia por prefab de viento del catálogo <see cref="HazardVfxCatalog"/>,
        /// optimizando módulos y presupuesto de partículas en runtime sin modificar los prefabs originales.
        /// </summary>
        private void EnsureWindFx()
        {
            if (_windRoot != null)
                return;

            var catalog = ResolveCatalog();
            if (catalog == null)
                return;

            _windRoot = new GameObject("Hazard_WindVfx");
            _windRoot.SetActive(false);
            _windRoot.transform.SetParent(transform, false);

            var emitters = new List<ParticleSystem>(4);
            if (catalog.windVfxPrefabs != null)
            {
                for (int i = 0; i < catalog.windVfxPrefabs.Length; i++)
                {
                    var prefab = catalog.windVfxPrefabs[i];
                    if (prefab == null)
                        continue;

                    var instance = Instantiate(prefab, _windRoot.transform);
                    instance.name = prefab.name;
                    instance.transform.localPosition = Vector3.zero;
                    instance.transform.localRotation = Quaternion.identity;
                    instance.transform.localScale = Vector3.one;
                    StripPhysicsComponents(instance);
                    ConfigureWindParticles(instance, emitters);
                }
            }

            _windEmittingSystems = emitters.Count > 0 ? emitters.ToArray() : System.Array.Empty<ParticleSystem>();

            _windAudio = _windRoot.AddComponent<AudioSource>();
            _windAudio.playOnAwake = false;
            _windAudio.loop = true;
            _windAudio.spatialBlend = 0f;
            _windAudio.dopplerLevel = 0f;
            _windAudio.volume = WindBaseVolume * CapsuleArena.Core.Audio.SfxService.VolumeScale;
            _windAudio.clip = catalog.windLoopClip;
        }

        /// <summary>
        /// Alinea la rotación y cobertura del contenedor de viento hacia la dirección cardinal activa.
        /// </summary>
        private void OrientWindFx(GameObject arenaRoot, int dirIndex)
        {
            if (_windRoot == null)
                return;

            Vector3 center = Vector3.zero;
            float width = MatchRuntime.Mode == MatchMode.TwoVsTwo ? 60f : 40f;
            float depth = width;

            if (arenaRoot != null)
            {
                Transform t = arenaRoot.transform;
                Transform scenario = t.Find("Scenario") ?? t;
                ResolvePlayArea(t, scenario, clampToModeBounds: true, out center, out width, out depth);
            }

            _windRoot.transform.position = new Vector3(center.x, center.y + 1.8f, center.z);
            _windRoot.transform.localScale = Vector3.one;

            Vector3 dir = ArenaHazardGameplay.WindDirection();
            if (dir.sqrMagnitude > 0.0001f)
                _windRoot.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            bool alongZ = Mathf.Abs(dir.z) > 0.5f;
            float spanX = alongZ ? width : depth;
            float spanZ = alongZ ? depth : width;
            for (int i = 0; i < _windEmittingSystems.Length; i++)
            {
                var ps = _windEmittingSystems[i];
                if (ps == null)
                    continue;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(spanX, 4f, spanZ);
            }

            _lastWindDirIndex = dirIndex;
            _lastWindThemeRoot = arenaRoot;
            _lastWindLayoutMode = MatchRuntime.Mode;
        }

        private void SetWindParticlesPlaying(bool on)
        {
            for (int i = 0; i < _windEmittingSystems.Length; i++)
            {
                var ps = _windEmittingSystems[i];
                if (ps == null)
                    continue;
                if (on)
                {
                    if (!ps.isPlaying)
                        ps.Play(true);
                }
                else
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        private static void ConfigureWindParticles(GameObject root, List<ParticleSystem> emittingOut)
        {
            if (root == null)
                return;

            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null)
                    continue;

                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                var emission = ps.emission;
                bool emitsInPrefab = emission.enabled;

                var main = ps.main;
                main.prewarm = false;
                main.playOnAwake = false;

                var collision = ps.collision;
                collision.enabled = false;
                var lights = ps.lights;
                lights.enabled = false;
                var trails = ps.trails;
                trails.enabled = false;
                var noise = ps.noise;
                noise.enabled = false;

                if (emitsInPrefab)
                {
                    main.loop = true;
                    main.maxParticles = Mathf.Min(main.maxParticles, WindMaxParticlesPerEmitter);
                    emission.rateOverTime = WindEmissionRatePerEmitter;
                    emittingOut.Add(ps);
                }
                else
                {
                    main.loop = false;
                    emission.enabled = false;
                }
            }
        }

        /// <summary>
        /// Pausa o reanuda el audio del viento en consonancia con el estado de pausa del partido y las ráfagas activas.
        /// </summary>
        private void UpdateWindAudioPause(GameStateManager gsm)
        {
            if (_windAudio == null || _windAudio.clip == null)
                return;
            if (!ArenaHazardRuntime.Has(ActivatableHazard.Wind))
                return;

            bool paused = gsm != null && gsm.IsPaused;
            bool gustActive = ArenaHazardRuntime.IsWindGustActive;
            float volScale = CapsuleArena.Core.Audio.SfxService.VolumeScale;

            if (_lastWindAudioVolumeScale != volScale)
            {
                _windAudio.volume = WindBaseVolume * volScale;
                _lastWindAudioVolumeScale = volScale;
            }

            if (_lastWindAudioPaused == paused && _lastWindAudioGust == gustActive &&
                ((paused || !gustActive) ? !_windAudio.isPlaying : _windAudio.isPlaying))
                return;

            _lastWindAudioPaused = paused;
            _lastWindAudioGust = gustActive;

            if (paused || !gustActive)
            {
                if (_windAudio.isPlaying)
                    _windAudio.Pause();
            }
            else if (!_windAudio.isPlaying)
            {
                _windAudio.UnPause();
                if (!_windAudio.isPlaying)
                    _windAudio.Play();
            }
        }

        /// <summary>
        /// Genera procedimentalmente el Canvas y los componentes de texto para las alertas si no están configurados en el Inspector.
        /// </summary>
        private void EnsureUi()
        {
            if (_wired)
                return;
            _wired = true;

            if (alertText == null)
            {
                var canvasGo = new GameObject("HazardAlertCanvas", typeof(Canvas), typeof(CanvasScaler));
                var canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 80;
                canvasGo.transform.SetParent(transform, false);

                var scaler = canvasGo.GetComponent<CanvasScaler>();
                if (scaler != null)
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;
                }

                var textGo = new GameObject("HazardAlertText", typeof(RectTransform), typeof(TextMeshProUGUI));
                textGo.transform.SetParent(canvasGo.transform, false);
                var rt = textGo.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.12f, 0.82f);
                rt.anchorMax = new Vector2(0.88f, 0.94f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                alertText = textGo.GetComponent<TextMeshProUGUI>();
                alertText.alignment = TextAlignmentOptions.Center;
                alertText.fontSize = 36;
                alertText.fontStyle = FontStyles.Bold;
                alertText.textWrappingMode = TextWrappingModes.Normal;

                var iceGo = new GameObject("IceOverlay", typeof(RectTransform), typeof(Image));
                iceGo.transform.SetParent(canvasGo.transform, false);
                var iceRt = iceGo.GetComponent<RectTransform>();
                iceRt.anchorMin = Vector2.zero;
                iceRt.anchorMax = Vector2.one;
                iceRt.offsetMin = Vector2.zero;
                iceRt.offsetMax = Vector2.zero;
                _iceOverlay = iceGo.GetComponent<Image>();
                _iceOverlay.color = new Color(0.55f, 0.8f, 1f, 0f);
                _iceOverlay.raycastTarget = false;
            }

            if (alertText != null)
            {
                alertText.color = new Color32(0x00, 0xFF, 0x00, 0xFF); // #00FF00
            }
        }
    }
}