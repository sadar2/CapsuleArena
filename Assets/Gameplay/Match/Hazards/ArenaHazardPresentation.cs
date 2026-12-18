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
    ///   agua con shader URP y cámara de reflexión para la inundación ("Hazard_Water"),
    ///   tinte de suelo para la pista de hielo ("Hazard_IceTint"), partículas de nieve adosadas a las cámaras ("Hazard_Snow")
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

        private bool _wired;
        private Image _iceOverlay;
        private readonly List<ParticleSystem> _snow = new List<ParticleSystem>();
        private GameObject _windRoot;
        private AudioSource _windAudio;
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
        /// Desvincula el evento, detiene reproducciones pendientes y apaga los efectos de viento al deshabilitar el componente.
        /// </summary>
        private void OnDisable()
        {
            ArenaHazardRuntime.OnChanged -= HandleChanged;
            if (audioSource != null)
                audioSource.Stop();
            SetWindActive(false);
            _lastActiveUnique = UniqueScenarioHazard.None;
            _gameState = null;
            _catalog = null;
        }

        /// <summary>
        /// Comprueba en cada fotograma si es necesario instanciar la nieve en cámaras,
        /// actualiza la rotación de los emisores de viento hacia la dirección calculada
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
                return;
            }

            if (ArenaHazardRuntime.Unique == UniqueScenarioHazard.Ice && _snow.Count == 0)
                CreateCameraSnow();

            if (ArenaHazardRuntime.Has(ActivatableHazard.Wind) && _windRoot != null)
            {
                OrientWindFx();
                bool gustActive = ArenaHazardRuntime.IsWindGustActive;
                SetParticlePlaying(_windRoot, gustActive);
            }

            UpdateWindAudioPause();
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

        private static string Prefix(UniqueScenarioHazard h) => "¡CUIDADO! " + Label(h);
        private static string Prefix(ActivatableHazard h) => "¡CUIDADO! " + Label(h);
        private static string Prefix(BallHazard h) => "¡CUIDADO! " + Label(h);

        private static string Label(UniqueScenarioHazard h)
        {
            switch (h)
            {
                case UniqueScenarioHazard.Rocks: return "El suelo se agrieta";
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
        /// las grietas de piedras, el plano de hielo, el plano de agua y modula la nieve y overlay azulado.
        /// </summary>
        private void ApplyThemeVisuals()
        {
            var root = ArenaThemeRuntime.ActiveThemeRoot;
            if (root == null)
                return;

            EnsureRuntimeVisuals(root.transform);

            bool rocksOn = IsUniqueShowing(UniqueScenarioHazard.Rocks);
            bool iceOn = IsUniqueShowing(UniqueScenarioHazard.Ice);
            bool floodOn = IsUniqueShowing(UniqueScenarioHazard.Flood);

            SetChildActive(root.transform, "Hazard_Stones", rocksOn);
            SetChildActive(root.transform, "Hazard_IceTint", iceOn);
            SetChildActive(root.transform, "Hazard_Snow", iceOn);
            SetChildActive(root.transform, "Hazard_Water", floodOn);

            if (_iceOverlay != null)
            {
                var c = _iceOverlay.color;
                c.a = iceOn ? 0.22f : 0f;
                _iceOverlay.color = c;
            }

            for (int i = 0; i < _snow.Count; i++)
            {
                if (_snow[i] == null)
                    continue;
                var em = _snow[i].emission;
                em.enabled = iceOn;
                if (iceOn && !_snow[i].isPlaying)
                    _snow[i].Play();
                else if (!iceOn)
                    _snow[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static bool IsUniqueShowing(UniqueScenarioHazard hazard)
        {
            return ArenaHazardRuntime.Unique == hazard;
        }

        /// <summary>
        /// Garantiza la existencia de los componentes visuales de apoyo (agua, tinte de hielo, nieve en cámaras)
        /// creándolos procedimentalmente si el tema instanciado carece de ellos en su prefab.
        /// </summary>
        private void EnsureRuntimeVisuals(Transform root)
        {
            if (FindNamed(root, "Hazard_Water") == null)
                CreateWater(root);
            if (FindNamed(root, "Hazard_IceTint") == null)
                CreateIceTint(root);
            if (_snow.Count == 0)
                CreateCameraSnow();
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
        /// Instancia el plano de agua para la inundación a partir del prefab en catálogo o un plano procedimental URP.
        /// </summary>
        private static void CreateWater(Transform root)
        {
            Transform parent = root.Find("Scenario");
            if (parent == null)
                parent = root;

            GameObject go = null;
            var catalog = HazardVfxCatalog.Load();
            if (catalog != null && catalog.floodWaterPrefab != null)
            {
                go = Object.Instantiate(catalog.floodWaterPrefab, parent);
                go.name = "Hazard_Water";
                go.transform.localRotation = Quaternion.identity;
                // WaterBlock_50m â†’ 60Ã—60 para cubrir el Ground 2v2.
                go.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
                go.transform.localPosition = new Vector3(0f, 0.55f, 0f);

                if (catalog.floodReflectionCameraPrefab != null)
                {
                    var cam = Object.Instantiate(catalog.floodReflectionCameraPrefab, go.transform);
                    cam.name = "WaterReflectionCamera";
                    cam.transform.localPosition = Vector3.zero;
                    cam.transform.localRotation = Quaternion.identity;
                    var reflection = cam.GetComponent<WaterReflection>();
                    if (reflection != null)
                        reflection.reflectionPlane = go.transform;
                }
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Plane);
                go.name = "Hazard_Water";
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                go.transform.localScale = new Vector3(6f, 1f, 6f);

                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.color = new Color(0.15f, 0.45f, 0.75f, 0.45f);
                    if (mat.HasProperty("_Surface"))
                        mat.SetFloat("_Surface", 1f);
                    SetTransparent(mat);
                    go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                }
            }

            var cols = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                    cols[i].enabled = false;
            }

            go.SetActive(false);
        }

        /// <summary>
        /// Instancia procedimentalmente un plano semitransparente azulado para reflejar la superficie helada.
        /// </summary>
        private static void CreateIceTint(Transform root)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "Hazard_IceTint";
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            go.transform.localScale = new Vector3(8f, 1f, 8f);
            var col = go.GetComponent<Collider>();
            if (col != null)
                col.enabled = false;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader != null)
            {
                var mat = new Material(shader);
                mat.color = new Color(0.55f, 0.78f, 1f, 0.35f);
                SetTransparent(mat);
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }

            go.SetActive(false);
        }

        private static void SetTransparent(Material mat)
        {
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3000;
        }

        /// <summary>
        /// Acopla un sistema de partículas de nieve volumétrica delante de cada cámara activa en la escena.
        /// </summary>
        private void CreateCameraSnow()
        {
            var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] == null || !cams[i].enabled)
                    continue;
                if (cams[i].CompareTag("MainCamera") == false && cams[i].GetComponentInParent<PlayerMotor>() == null)
                    continue;

                var go = new GameObject("Hazard_Snow");
                go.transform.SetParent(cams[i].transform, false);
                go.transform.localPosition = new Vector3(0f, 1.2f, 1.5f);
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.loop = true;
                main.startLifetime = 2.2f;
                main.startSpeed = 1.4f;
                main.startSize = 0.06f;
                main.startColor = Color.white;
                main.maxParticles = 120;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = ps.emission;
                emission.rateOverTime = 35f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(6f, 0.2f, 6f);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.y = new ParticleSystem.MinMaxCurve(-1.8f);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _snow.Add(ps);
            }
        }

        /// <summary>
        /// Activa o detiene los efectos visuales y el bucle de sonido de las ráfagas de viento.
        /// </summary>
        private void SetWindActive(bool on)
        {
            if (on)
                EnsureWindFx();

            if (_windRoot == null)
                return;

            bool gustActive = on && ArenaHazardRuntime.IsWindGustActive;

            if (on)
            {
                if (!_windRoot.activeSelf)
                    _windRoot.SetActive(true);
                OrientWindFx();
                SetParticlePlaying(_windRoot, gustActive);
                if (_windAudio != null && _windAudio.clip != null)
                {
                    if (gustActive && !_windAudio.isPlaying)
                        _windAudio.Play();
                    else if (!gustActive && _windAudio.isPlaying)
                        _windAudio.Pause();
                }
            }
            else
            {
                SetParticlePlaying(_windRoot, false);
                if (_windAudio != null)
                    _windAudio.Stop();
                if (_windRoot.activeSelf)
                    _windRoot.SetActive(false);
            }
        }

        /// <summary>
        /// Instancia la red de prefabs emisores de partículas de viento procedentes del catálogo <see cref="HazardVfxCatalog"/>.
        /// </summary>
        private void EnsureWindFx()
        {
            if (_windRoot != null)
                return;

            var catalog = HazardVfxCatalog.Load();
            if (catalog == null)
                return;

            _windRoot = new GameObject("Hazard_WindVfx");
            _windRoot.SetActive(false);
            _windRoot.transform.SetParent(transform, false);

            if (catalog.windVfxPrefabs != null)
            {
                Vector3[] offsets =
                {
                    Vector3.zero,
                    new Vector3(9f, 0f, 0f),
                    new Vector3(-9f, 0f, 0f),
                    new Vector3(0f, 0f, 7f),
                    new Vector3(0f, 0f, -7f)
                };

                for (int i = 0; i < catalog.windVfxPrefabs.Length; i++)
                {
                    var prefab = catalog.windVfxPrefabs[i];
                    if (prefab == null)
                        continue;
                    for (int o = 0; o < offsets.Length; o++)
                    {
                        var instance = Instantiate(prefab, _windRoot.transform);
                        instance.name = prefab.name;
                        instance.transform.localPosition = offsets[o];
                        instance.transform.localRotation = Quaternion.identity;
                        instance.transform.localScale = Vector3.one * 1.25f;
                        BoostWindParticles(instance);
                    }
                }
            }

            _windAudio = _windRoot.AddComponent<AudioSource>();
            _windAudio.playOnAwake = false;
            _windAudio.loop = true;
            _windAudio.spatialBlend = 0f;
            _windAudio.dopplerLevel = 0f;
            _windAudio.volume = 0.55f * CapsuleArena.Core.Audio.SfxService.VolumeScale;
            _windAudio.clip = catalog.windLoopClip;
        }

        /// <summary>
        /// Alinea la rotación del contenedor de viento hacia el vector director obtenido en <see cref="ArenaHazardGameplay.WindDirection"/>.
        /// </summary>
        private void OrientWindFx()
        {
            if (_windRoot == null)
                return;

            Transform arena = ArenaThemeRuntime.ActiveThemeRoot != null
                ? ArenaThemeRuntime.ActiveThemeRoot.transform
                : null;
            Vector3 pos = arena != null ? arena.position : Vector3.zero;
            pos.y += 1.4f;
            _windRoot.transform.position = pos;
            _windRoot.transform.localScale = Vector3.one;

            Vector3 dir = ArenaHazardGameplay.WindDirection();
            if (dir.sqrMagnitude > 0.0001f)
                _windRoot.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        private static void SetParticlePlaying(GameObject root, bool on)
        {
            if (root == null)
                return;
            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null)
                    continue;
                if (on)
                {
                    if (!ps.isPlaying)
                        ps.Play(true);
                }
                else
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private static void BoostWindParticles(GameObject root)
        {
            if (root == null)
                return;

            var systems = root.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null)
                    continue;

                var main = ps.main;
                main.loop = true;
                main.prewarm = true;
                main.maxParticles = Mathf.Max(main.maxParticles * 8, 500);

                var emission = ps.emission;
                emission.enabled = true;
                emission.rateOverTime = 48f;
            }
        }

        /// <summary>
        /// Pausa o reanuda el audio del viento en consonancia con el estado de pausa del partido.
        /// </summary>
        private void UpdateWindAudioPause()
        {
            if (_windAudio == null || _windAudio.clip == null)
                return;
            if (!ArenaHazardRuntime.Has(ActivatableHazard.Wind))
                return;

            var gsm = ResolveGameState();
            bool paused = gsm != null && gsm.IsPaused;
            bool gustActive = ArenaHazardRuntime.IsWindGustActive;

            _windAudio.volume = 0.55f * CapsuleArena.Core.Audio.SfxService.VolumeScale;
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