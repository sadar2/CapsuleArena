using System.Collections;
using UnityEngine;
using CapsuleArena.Core.Audio;

namespace Gameplay.Match
{
    /// <summary>
    /// =================================================================================================
    /// PROPÓSITO:
    /// Efecto audiovisual de celebración de gol (Opción A):
    /// 1. Emite la fanfarria sonora de gol ("Audio/SFX/Goal.mp3") inmediatamente al anotarse el punto.
    /// 2. Dispara un rayo/proyectil eléctrico aditivo en blanco y azul eléctrico que viaja a gran velocidad
    ///    en arco desde la portería hasta el punto central de saque/respawn de la arena.
    /// 3. Al impactar en el centro, genera una explosión eléctrica con chispas radiantes, destello de luz
    ///    y anillo de choque justo en el instante en que el balón reaparece para el saque neutral.
    /// =================================================================================================
    /// </summary>
    public class GoalLightningEffect : MonoBehaviour
    {
        private static GoalLightningEffect _activeRunner;
        private static Material _runtimeParticleMat;
        private static float _lastTriggerTime = -10f;

        [Header("Audio")]
        [Tooltip("Clip alternativo de sonido de gol si no se utiliza SfxService.")]
        [SerializeField] private AudioClip fallbackGoalClip;

        [Header("Visual Settings")]
        [Tooltip("Material aditivo utilizado para las partículas y el rayo.")]
        [SerializeField] private Material electricMaterial;

        [Tooltip("Duración en segundos del viaje del rayo desde la portería hasta el centro.")]
        [SerializeField] private float travelDuration = 0.65f;

        [Tooltip("Altura máxima del arco parabólico durante el vuelo.")]
        [SerializeField] private float arcHeight = 3.5f;

        [Tooltip("Color primario del núcleo (Blanco brillante).")]
        [SerializeField] private Color coreColor = Color.white;

        [Tooltip("Color secundario eléctrico (Azul eléctrico / Cyan intenso).")]
        [SerializeField] private Color electricBlueColor = new Color(0.1f, 0.75f, 1f, 1f);

        private void Awake()
        {
            if (_activeRunner == null)
                _activeRunner = this;
        }

        private void OnDestroy()
        {
            if (_activeRunner == this)
                _activeRunner = null;
        }

        /// <summary>
        /// Dispara el efecto audiovisual de gol desde la posición de la portería indicada.
        /// </summary>
        /// <param name="originPos">Posición de origen (portería donde entró la pelota).</param>
        public static void Trigger(Vector3 originPos)
        {
            // Evitar duplicaciones si se notifica desde múltiples triggers en el mismo frame
            if (Time.time - _lastTriggerTime < 0.4f)
                return;

            _lastTriggerTime = Time.time;

            // 1. Reproducir sonido de gol
            PlayGoalSound();

            // 2. Determinar destino (kickoff/respawn del balón)
            Vector3 targetPos = ResolveTargetRespawnPosition();

            // 3. Ejecutar proyectil y estallido eléctrico
            EnsureRunner().StartCoroutine(LaunchLightningFlow(originPos, targetPos));
        }

        /// <summary>
        /// Dispara el efecto localizando la portería correspondiente al equipo indicado.
        /// </summary>
        public static void TriggerForTeam(Team scoringTeam)
        {
            Vector3 origin = Vector3.zero;
            var goals = FindObjectsByType<GoalTrigger>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < goals.Length; i++)
            {
                if (goals[i] != null && goals[i].GoalForTeam == scoringTeam)
                {
                    origin = goals[i].transform.position;
                    break;
                }
            }

            Trigger(origin);
        }

        private static void PlayGoalSound()
        {
            try
            {
                var sfx = SfxService.EnsureInstance();
                if (sfx != null)
                {
                    sfx.PlayGoal();
                    return;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[GoalLightningEffect] Fallback al reproducir SfxService: {ex.Message}");
            }

            // Fallback con clip cargado dinámicamente si SfxService no estuviese presente
            if (_activeRunner != null && _activeRunner.fallbackGoalClip != null)
            {
                AudioSource.PlayClipAtPoint(_activeRunner.fallbackGoalClip, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 1f);
            }
        }

        private static Vector3 ResolveTargetRespawnPosition()
        {
            if (BallRespawnManager.Instance != null)
                return BallRespawnManager.Instance.GetKickoffPosition();

            var respawnMgr = FindFirstObjectByType<BallRespawnManager>();
            if (respawnMgr != null)
                return respawnMgr.GetKickoffPosition();

            return Vector3.up * 0.5f;
        }

        private static GoalLightningEffect EnsureRunner()
        {
            if (_activeRunner != null)
                return _activeRunner;

            var go = new GameObject("[GoalLightningRunner]");
            DontDestroyOnLoad(go);
            _activeRunner = go.AddComponent<GoalLightningEffect>();
            return _activeRunner;
        }

        private static Material GetParticleMaterial(Material customMat = null)
        {
            if (customMat != null)
                return customMat;

            if (_runtimeParticleMat != null)
                return _runtimeParticleMat;

            // Intentar cargar material de assets si existe
            var loaded = Resources.Load<Material>("Materials/M_Goal_Lightning_Additive");
            if (loaded != null)
            {
                _runtimeParticleMat = loaded;
                return _runtimeParticleMat;
            }

            // Crear dinámicamente con Universal Render Pipeline/Particles/Unlit o Sprites/Default
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Particles/Standard Unlit")
                ?? Shader.Find("Sprites/Default");

            _runtimeParticleMat = new Material(shader)
            {
                name = "Runtime_Goal_Lightning_Additive"
            };

            if (_runtimeParticleMat.HasProperty("_Surface"))
                _runtimeParticleMat.SetFloat("_Surface", 1f);
            if (_runtimeParticleMat.HasProperty("_Blend"))
                _runtimeParticleMat.SetFloat("_Blend", 1f);
            if (_runtimeParticleMat.HasProperty("_SrcBlend"))
                _runtimeParticleMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (_runtimeParticleMat.HasProperty("_DstBlend"))
                _runtimeParticleMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (_runtimeParticleMat.HasProperty("_ZWrite"))
                _runtimeParticleMat.SetFloat("_ZWrite", 0f);

            _runtimeParticleMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _runtimeParticleMat.EnableKeyword("_COLORBLENDING_MODE_ADD");

            if (_runtimeParticleMat.HasProperty("_BaseColor"))
                _runtimeParticleMat.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1f, 1f));
            if (_runtimeParticleMat.HasProperty("_Color"))
                _runtimeParticleMat.SetColor("_Color", new Color(0.85f, 0.95f, 1f, 1f));
            if (_runtimeParticleMat.HasProperty("_EmissionColor"))
                _runtimeParticleMat.SetColor("_EmissionColor", new Color(0.5f, 2.5f, 6.0f, 1f));

            return _runtimeParticleMat;
        }

        private static IEnumerator LaunchLightningFlow(Vector3 startPos, Vector3 targetPos)
        {
            float duration = _activeRunner != null ? _activeRunner.travelDuration : 0.65f;
            float arc = _activeRunner != null ? _activeRunner.arcHeight : 3.5f;
            Material mat = GetParticleMaterial(_activeRunner != null ? _activeRunner.electricMaterial : null);

            // Crear el objeto proyectil del rayo eléctrico
            GameObject projectile = new GameObject("Goal_Lightning_Bolt");
            projectile.transform.position = startPos;

            // 1. Trail Renderer de alta energía
            TrailRenderer trail = projectile.AddComponent<TrailRenderer>();
            trail.material = mat;
            trail.time = 0.35f;
            trail.startWidth = 0.75f;
            trail.endWidth = 0.05f;
            trail.minVertexDistance = 0.05f;

            Gradient trailGrad = new Gradient();
            trailGrad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.white, 0.0f),
                    new GradientColorKey(new Color(0.1f, 0.85f, 1f), 0.35f),
                    new GradientColorKey(new Color(0.0f, 0.45f, 1f), 0.75f),
                    new GradientColorKey(new Color(0.0f, 0.15f, 0.8f), 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1.0f, 0.0f),
                    new GradientAlphaKey(0.9f, 0.6f),
                    new GradientAlphaKey(0.0f, 1.0f)
                }
            );
            trail.colorGradient = trailGrad;

            // 2. Luz puntual de iluminación dinámica
            GameObject lightObj = new GameObject("Bolt_Light");
            lightObj.transform.SetParent(projectile.transform, false);
            Light boltLight = lightObj.AddComponent<Light>();
            boltLight.type = LightType.Point;
            boltLight.color = new Color(0.25f, 0.8f, 1f);
            boltLight.range = 8.5f;
            boltLight.intensity = 3.5f;

            // 3. Sistema de chispas en vuelo
            ParticleSystem flightSparks = projectile.AddComponent<ParticleSystem>();
            var psMain = flightSparks.main;
            psMain.playOnAwake = true;
            psMain.loop = true;
            psMain.simulationSpace = ParticleSystemSimulationSpace.World;
            psMain.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
            psMain.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f);
            psMain.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            psMain.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.15f, 0.75f, 1f, 1f));

            var psEmission = flightSparks.emission;
            psEmission.rateOverTime = 55f;

            var psShape = flightSparks.shape;
            psShape.shapeType = ParticleSystemShapeType.Sphere;
            psShape.radius = 0.25f;

            var psRenderer = flightSparks.GetComponent<ParticleSystemRenderer>();
            psRenderer.sharedMaterial = mat;

            flightSparks.Play();

            // Trayectoria en arco con aceleración y ligero zig-zag eléctrico
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Curva de avance ligeramente no lineal (sale rápido y culmina potente)
                float smoothT = Mathf.SmoothStep(0f, 1f, t);

                // Altura de arco parabólico
                float currentArc = Mathf.Sin(smoothT * Mathf.PI) * arc;

                // Posición base
                Vector3 currentPos = Vector3.Lerp(startPos, targetPos, smoothT) + Vector3.up * currentArc;

                // Jitter aleatorio simula la inestabilidad de un rayo eléctrico
                Vector3 jitter = Random.insideUnitSphere * 0.12f;
                projectile.transform.position = currentPos + jitter;

                yield return null;
            }

            projectile.transform.position = targetPos;

            // Detener emisión de chispas de vuelo y desvanecer trail
            flightSparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(projectile, 0.4f);

            // 4. Estallido eléctrico de impacto en el punto de respawn
            SpawnKickoffImpactBurst(targetPos, mat);
        }

        /// <summary>
        /// Genera la explosión/nova eléctrica al llegar al punto de respawn del balón.
        /// </summary>
        private static void SpawnKickoffImpactBurst(Vector3 centerPos, Material mat)
        {
            GameObject impactObj = new GameObject("Goal_Lightning_Impact");
            impactObj.transform.position = centerPos;

            // Destello de luz intenso en el centro
            Light impactLight = impactObj.AddComponent<Light>();
            impactLight.type = LightType.Point;
            impactLight.color = new Color(0.35f, 0.85f, 1f);
            impactLight.range = 14f;
            impactLight.intensity = 7f;

            // Sistema de partículas para la explosión radial de rayos y chispas
            ParticleSystem burstPs = impactObj.AddComponent<ParticleSystem>();
            var bMain = burstPs.main;
            bMain.playOnAwake = false;
            bMain.loop = false;
            bMain.simulationSpace = ParticleSystemSimulationSpace.World;
            bMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            bMain.startSpeed = new ParticleSystem.MinMaxCurve(5f, 13f);
            bMain.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            bMain.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.2f, 0.8f, 1f, 1f));

            // Fricción/amortiguación para que las chispas se frenen en el aire
            var limitVel = burstPs.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.dampen = 0.35f;

            // Disminución de tamaño hacia el final
            var sizeOverLife = burstPs.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            // Ráfaga concentrada (Burst)
            var bEmission = burstPs.emission;
            bEmission.rateOverTime = 0f;
            bEmission.SetBursts(new ParticleSystem.Burst[]
            {
                new ParticleSystem.Burst(0.0f, 45, 60)
            });

            var bShape = burstPs.shape;
            bShape.shapeType = ParticleSystemShapeType.Sphere;
            bShape.radius = 0.3f;

            var bRenderer = burstPs.GetComponent<ParticleSystemRenderer>();
            bRenderer.sharedMaterial = mat;

            // Onda de choque horizontal en el suelo
            GameObject ringObj = new GameObject("Ground_Shockwave");
            ringObj.transform.SetParent(impactObj.transform, false);
            ringObj.transform.localPosition = Vector3.up * 0.05f;

            ParticleSystem ringPs = ringObj.AddComponent<ParticleSystem>();
            var rMain = ringPs.main;
            rMain.playOnAwake = false;
            rMain.loop = false;
            rMain.simulationSpace = ParticleSystemSimulationSpace.World;
            rMain.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            rMain.startSpeed = new ParticleSystem.MinMaxCurve(6f, 11f);
            rMain.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            rMain.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(0.05f, 0.65f, 1f, 1f));

            var rEmission = ringPs.emission;
            rEmission.rateOverTime = 0f;
            rEmission.SetBursts(new ParticleSystem.Burst[]
            {
                new ParticleSystem.Burst(0.0f, 25, 35)
            });

            var rShape = ringPs.shape;
            rShape.shapeType = ParticleSystemShapeType.Circle;
            rShape.radius = 0.4f;
            rShape.rotation = new Vector3(90f, 0f, 0f);

            var rRenderer = ringPs.GetComponent<ParticleSystemRenderer>();
            rRenderer.sharedMaterial = mat;

            // Ejecutar explosión
            burstPs.Play();
            ringPs.Play();

            // Corrutina para desvanecer la luz y destruir los objetos creados
            EnsureRunner().StartCoroutine(FadeOutLightAndDestroy(impactObj, impactLight, 0.35f, 1.2f));
        }

        private static IEnumerator FadeOutLightAndDestroy(GameObject root, Light lightComp, float fadeDuration, float totalLifetime)
        {
            float initialIntensity = lightComp != null ? lightComp.intensity : 0f;
            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                if (lightComp != null)
                {
                    lightComp.intensity = Mathf.Lerp(initialIntensity, 0f, elapsed / fadeDuration);
                }
                yield return null;
            }

            if (lightComp != null)
                lightComp.enabled = false;

            float remaining = totalLifetime - fadeDuration;
            if (remaining > 0f)
                yield return new WaitForSeconds(remaining);

            if (root != null)
                Destroy(root);
        }
    }
}
