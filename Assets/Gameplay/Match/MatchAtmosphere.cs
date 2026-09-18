using CapsuleArena.Core.Match.Timing;
using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÓSITO:
    /// Controlador integral de atmósfera dinámica, rotación continua de nubes y ciclo de iluminación
    /// (Día -> Atardecer -> Noche) sincronizado con el progreso del partido en CapsuleArena.
    /// 
    /// CARACTERÍSTICAS TÉCNICAS:
    /// 1. Rotación Procedural de Nubes:
    ///    - Anima la propiedad `_Rotation` del shader panorámico a velocidad constante independiente de pausas.
    ///    - Opera sobre instancias en memoria (`new Material`) para NUNCA ensuciar ni modificar los assets `.mat` en disco.
    /// 2. Ciclo de 3 Fases Ambientales:
    ///    - Fase 1 (Día, 0% - 45%): Cielo diurno brillante, sol cálido a 50°.
    ///    - Fase 2 (Atardecer, 45% - 75%): Cielo crepuscular, tonalidad ámbar/dorada, sol descendente a 12°.
    ///    - Fase 3 (Noche, 75% - 100%): Cielo estrellado/nocturno, luz lunar azulada fría y contraste lumínico.
    /// 3. Sincronización Lumínica (Directional Light & Ambient):
    ///    - Detecta automáticamente la luz de sol principal en la escena.
    ///    - Interpola color, intensidad, elevación angular y luz ambiental sin tirones visuales.
    /// 4. Gestión de Memoria Segura:
    ///    - Restaura la configuración original y destruye los clones en memoria en OnDisable/OnDestroy.
    /// </summary>
    public sealed class MatchAtmosphere : MonoBehaviour
    {
        [Header("Clouds / Skybox Motion")]
        [Tooltip("Velocidad angular de giro del cielo y nubes en grados por segundo.")]
        [SerializeField] private float cloudRotationSpeed = 1.5f;

        [Header("Lighting & Sun")]
        [Tooltip("Referencia a la Directional Light principal. Si es null, se autodescubre.")]
        [SerializeField] private Light sunLight;

        [Tooltip("Si es verdadero, anima el ángulo de inclinación del sol según la hora del día.")]
        [SerializeField] private bool animateSunAngle = true;

        [Header("Time Thresholds (Normalized 0..1)")]
        [Range(0.1f, 0.8f)]
        [SerializeField] private float sunsetStartProgress = 0.45f;

        [Range(0.2f, 0.95f)]
        [SerializeField] private float nightStartProgress = 0.75f;

        // Assets y clones en memoria
        private MatchAtmosphereCatalog _catalog;
        private Material _originalSkybox;
        private Material _instancedDay;
        private Material _instancedSun;
        private Material _instancedNight;
        private Material _activeSkybox;

        // Estado de rotación y progreso
        private float _currentRotation = 0f;
        private float _lastProgress = 0f;
        private float _fallbackElapsed = 0f;
        private bool _capturedEnvironment = false;

        // Caché de estado original de iluminación
        private Color _originalLightColor;
        private float _originalLightIntensity;
        private Quaternion _originalLightRotation;
        private Color _originalAmbientLight;
        private float _originalAmbientIntensity;

        // Paleta de iluminación según fases
        private static readonly Color DaySunColor = new Color(1f, 0.96f, 0.86f, 1f);
        private static readonly Color SunsetSunColor = new Color(1f, 0.62f, 0.35f, 1f);
        private static readonly Color DuskSunColor = new Color(0.85f, 0.45f, 0.30f, 1f);
        private static readonly Color NightSunColor = new Color(0.38f, 0.48f, 0.78f, 1f);

        private static readonly Color DayAmbientColor = new Color(0.42f, 0.44f, 0.48f, 1f);
        private static readonly Color SunsetAmbientColor = new Color(0.48f, 0.38f, 0.32f, 1f);
        private static readonly Color NightAmbientColor = new Color(0.16f, 0.18f, 0.26f, 1f);

        private const float DayIntensity = 1.05f;
        private const float SunsetIntensity = 0.82f;
        private const float NightIntensity = 0.40f;

        private void Awake()
        {
            ResolveSunLight();
        }

        private void OnEnable()
        {
            _catalog = MatchAtmosphereCatalog.Load();
            CaptureEnvironment();
            CreateInstancedMaterials();

            // Arrancar con el progreso actual del encuentro
            float initialProgress = CalculateMatchProgress();
            ApplyAtmosphere(initialProgress, forceApply: true);
        }

        private void OnDisable()
        {
            RestoreEnvironment();
            DestroyInstancedMaterials();
        }

        private void OnDestroy()
        {
            DestroyInstancedMaterials();
        }

        /// <summary>
        /// Actualiza la rotación de nubes y evalúa la evolución temporal del partido en cada frame.
        /// </summary>
        private void Update()
        {
            // 1. Rotación continua de nubes independiente de pausas físicas
            UpdateCloudRotation();

            // 2. Progreso temporal de la partida (0.0 a 1.0)
            float progress = CalculateMatchProgress();
            ApplyAtmosphere(progress, forceApply: false);
        }

        /// <summary>
        /// Anima la propiedad _Rotation del material de Skybox actualmente activo.
        /// </summary>
        private void UpdateCloudRotation()
        {
            if (cloudRotationSpeed > 0.0001f)
            {
                _currentRotation = (_currentRotation + cloudRotationSpeed * Time.unscaledDeltaTime) % 360f;
                if (_activeSkybox != null && _activeSkybox.HasProperty("_Rotation"))
                {
                    _activeSkybox.SetFloat("_Rotation", _currentRotation);
                }
            }
        }

        /// <summary>
        /// Aplica la atmósfera (Skybox, sol y luz ambiental) en función del progreso normalizado del partido.
        /// </summary>
        private void ApplyAtmosphere(float progress, bool forceApply)
        {
            progress = Mathf.Clamp01(progress);

            // Determinar qué material debe estar asignado
            Material targetSkybox;
            if (progress < sunsetStartProgress)
            {
                targetSkybox = _instancedDay != null ? _instancedDay : _instancedSun;
            }
            else if (progress < nightStartProgress)
            {
                targetSkybox = _instancedSun != null ? _instancedSun : _instancedDay;
            }
            else
            {
                targetSkybox = _instancedNight != null ? _instancedNight : (_instancedSun != null ? _instancedSun : _instancedDay);
            }

            if (forceApply || targetSkybox != _activeSkybox)
            {
                _activeSkybox = targetSkybox;
                if (_activeSkybox != null)
                {
                    if (_activeSkybox.HasProperty("_Rotation"))
                        _activeSkybox.SetFloat("_Rotation", _currentRotation);

                    RenderSettings.skybox = _activeSkybox;
                }
            }

            // Interpolación de iluminación dinámica continua
            UpdateLighting(progress);
            _lastProgress = progress;
        }

        /// <summary>
        /// Interpola el color, intensidad y ángulo del sol, así como la luz ambiental global.
        /// </summary>
        private void UpdateLighting(float progress)
        {
            Color lightColor;
            float lightIntensity;
            Color ambientColor;
            float sunPitch;

            if (progress < sunsetStartProgress)
            {
                // De Inicio a Inicio-Atardecer: Día pleno
                float t = Mathf.Clamp01(progress / Mathf.Max(0.01f, sunsetStartProgress));
                lightColor = Color.Lerp(DaySunColor, DaySunColor, t);
                lightIntensity = Mathf.Lerp(DayIntensity, DayIntensity * 0.98f, t);
                ambientColor = Color.Lerp(DayAmbientColor, DayAmbientColor, t);
                sunPitch = Mathf.Lerp(52f, 42f, t);
            }
            else if (progress < nightStartProgress)
            {
                // Atardecer / Crepúsculo
                float range = Mathf.Max(0.01f, nightStartProgress - sunsetStartProgress);
                float t = Mathf.Clamp01((progress - sunsetStartProgress) / range);

                if (t < 0.65f)
                {
                    float subT = t / 0.65f;
                    lightColor = Color.Lerp(DaySunColor, SunsetSunColor, subT);
                    lightIntensity = Mathf.Lerp(DayIntensity * 0.98f, SunsetIntensity, subT);
                    ambientColor = Color.Lerp(DayAmbientColor, SunsetAmbientColor, subT);
                    sunPitch = Mathf.Lerp(42f, 18f, subT);
                }
                else
                {
                    float subT = (t - 0.65f) / 0.35f;
                    lightColor = Color.Lerp(SunsetSunColor, DuskSunColor, subT);
                    lightIntensity = Mathf.Lerp(SunsetIntensity, SunsetIntensity * 0.75f, subT);
                    ambientColor = Color.Lerp(SunsetAmbientColor, DuskSunColor * 0.5f, subT);
                    sunPitch = Mathf.Lerp(18f, 6f, subT);
                }
            }
            else
            {
                // Noche
                float range = Mathf.Max(0.01f, 1f - nightStartProgress);
                float t = Mathf.Clamp01((progress - nightStartProgress) / range);

                lightColor = Color.Lerp(DuskSunColor, NightSunColor, t);
                lightIntensity = Mathf.Lerp(SunsetIntensity * 0.75f, NightIntensity, t);
                ambientColor = Color.Lerp(SunsetAmbientColor * 0.6f, NightAmbientColor, t);
                // La luz de luna entra desde un ángulo inclinado nocturno
                sunPitch = Mathf.Lerp(6f, 32f, t);
            }

            // Aplicar a la Directional Light
            if (sunLight != null)
            {
                sunLight.color = lightColor;
                sunLight.intensity = lightIntensity;

                if (animateSunAngle)
                {
                    Vector3 euler = sunLight.transform.eulerAngles;
                    euler.x = sunPitch;
                    // Rotar suavemente el azimuth (eje Y) hacia el oeste en el ocaso
                    if (progress >= sunsetStartProgress && progress < nightStartProgress)
                    {
                        float sunsetT = (progress - sunsetStartProgress) / (nightStartProgress - sunsetStartProgress);
                        euler.y = Mathf.Lerp(_originalLightRotation.eulerAngles.y, _originalLightRotation.eulerAngles.y + 25f, sunsetT);
                    }
                    else if (progress >= nightStartProgress)
                    {
                        euler.y = _originalLightRotation.eulerAngles.y + 180f; // Luna en oposición
                    }
                    else
                    {
                        euler.y = _originalLightRotation.eulerAngles.y;
                    }
                    sunLight.transform.rotation = Quaternion.Euler(euler);
                }
            }

            // Aplicar luz ambiental
            RenderSettings.ambientLight = ambientColor;
        }

        /// <summary>
        /// Calcula la fracción de tiempo transcurrido en el encuentro (0.0 = inicio, 1.0 = fin).
        /// </summary>
        private float CalculateMatchProgress()
        {
            if (TryGetMatchTime(out float remaining, out float duration) && duration > 0.5f)
            {
                float elapsed = Mathf.Clamp(duration - remaining, 0f, duration);
                return Mathf.Clamp01(elapsed / duration);
            }

            // Fallback de progresión temporal para escenas de test sin reloj formal
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CurrentState == MatchState.Playing && !gsm.IsGameplayFrozen)
            {
                _fallbackElapsed += Time.unscaledDeltaTime;
                float fallbackDuration = ResolveConfiguredDuration();
                return Mathf.Clamp01(_fallbackElapsed / fallbackDuration);
            }

            return 0f;
        }

        /// <summary>
        /// Intenta consultar el tiempo restante y duración del partido desde las fuentes activas.
        /// </summary>
        private bool TryGetMatchTime(out float remaining, out float duration)
        {
            remaining = 0f;
            duration = 0f;

            var runner = FindFirstObjectByType<LocalMatchTimerRunner>();
            if (runner != null && runner.Service != null && runner.Service.IsInitialized)
            {
                remaining = runner.Service.RemainingSeconds;
                duration = runner.Service.DurationSeconds;
                if (duration > 0.5f)
                    return true;
            }

            var clock = FindFirstObjectByType<LocalMatchClock>();
            if (clock != null)
            {
                remaining = clock.RemainingSeconds;
                duration = clock.ElapsedSeconds + clock.RemainingSeconds;
                if (duration > 0.5f)
                    return true;
            }

            duration = ResolveConfiguredDuration();
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CurrentState == MatchState.Playing && !gsm.IsGameplayFrozen)
                _fallbackElapsed += Time.unscaledDeltaTime;

            remaining = Mathf.Max(0f, duration - _fallbackElapsed);
            return duration > 0.5f;
        }

        private static float ResolveConfiguredDuration()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return Mathf.Clamp(MatchConfigStore.Current.matchDurationMinutes, 2, 15) * 60f;
            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                return Mathf.Clamp(MatchConfigReceiver.Instance.Config.matchDurationMinutes, 2, 15) * 60f;
            return 120f;
        }

        /// <summary>
        /// Autodescubre la Directional Light de la escena si no se asignó en el Inspector.
        /// </summary>
        private void ResolveSunLight()
        {
            if (sunLight != null) return;

            var lights = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    sunLight = lights[i];
                    break;
                }
            }
        }

        /// <summary>
        /// Crea copias en memoria de los materiales del catálogo para manipular _Rotation sin ensuciar Git.
        /// </summary>
        private void CreateInstancedMaterials()
        {
            DestroyInstancedMaterials();

            if (_catalog == null) return;

            if (_catalog.skyboxDay != null)
            {
                _instancedDay = new Material(_catalog.skyboxDay) { name = "Skybox_Day_Runtime" };
            }
            if (_catalog.skyboxSun != null)
            {
                _instancedSun = new Material(_catalog.skyboxSun) { name = "Skybox_Sunset_Runtime" };
            }
            if (_catalog.skyboxNight != null)
            {
                _instancedNight = new Material(_catalog.skyboxNight) { name = "Skybox_Night_Runtime" };
            }
        }

        /// <summary>
        /// Libera las instancias creadas en memoria.
        /// </summary>
        private void DestroyInstancedMaterials()
        {
            if (_instancedDay != null) { Destroy(_instancedDay); _instancedDay = null; }
            if (_instancedSun != null) { Destroy(_instancedSun); _instancedSun = null; }
            if (_instancedNight != null) { Destroy(_instancedNight); _instancedNight = null; }
            _activeSkybox = null;
        }

        /// <summary>
        /// Preserva el estado original del entorno y luces antes de modificarlo en la partida.
        /// </summary>
        private void CaptureEnvironment()
        {
            if (_capturedEnvironment) return;
            _capturedEnvironment = true;

            _originalSkybox = RenderSettings.skybox;
            if (_originalSkybox != null && _originalSkybox.HasProperty("_Rotation"))
            {
                _currentRotation = _originalSkybox.GetFloat("_Rotation");
            }

            ResolveSunLight();
            if (sunLight != null)
            {
                _originalLightColor = sunLight.color;
                _originalLightIntensity = sunLight.intensity;
                _originalLightRotation = sunLight.transform.rotation;
            }

            _originalAmbientLight = RenderSettings.ambientLight;
            _originalAmbientIntensity = RenderSettings.ambientIntensity;
        }

        /// <summary>
        /// Restaura el Skybox original, la luz direccional y el ambiente al estado previo.
        /// </summary>
        private void RestoreEnvironment()
        {
            if (!_capturedEnvironment) return;

            if (_originalSkybox != null)
            {
                RenderSettings.skybox = _originalSkybox;
            }

            if (sunLight != null)
            {
                sunLight.color = _originalLightColor;
                sunLight.intensity = _originalLightIntensity;
                sunLight.transform.rotation = _originalLightRotation;
            }

            RenderSettings.ambientLight = _originalAmbientLight;
            RenderSettings.ambientIntensity = _originalAmbientIntensity;

            _capturedEnvironment = false;
        }
    }
}