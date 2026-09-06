using CapsuleArena.Core.Match.Timing;
using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Controlador del ciclo ambiental y de iluminaciÃ³n diurna durante el desarrollo del encuentro.
    /// Transiciona progresivamente el Skybox de la escena desde el cielo matutino/mediodÃ­a
    /// (<see cref="MatchAtmosphereCatalog.skyboxDay"/>) durante la primera mitad del partido,
    /// hasta el cielo de atardecer (<see cref="MatchAtmosphereCatalog.skyboxSun"/>) al cruzar la mitad
    /// del tiempo reglamentario.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" o en la raÃ­z de entorno de las escenas de partido
    /// ("SceneOnlineMatch", "Training2players").
    ///
    /// DEPENDENCIAS:
    /// - <see cref="MatchAtmosphereCatalog"/> para obtener los materiales de cielo asignados.
    /// - <see cref="LocalMatchTimerRunner"/> o <see cref="LocalMatchClock"/> para monitorizar el tiempo transcurrido.
    /// - <see cref="RenderSettings.skybox"/> para modificar el fondo de renderizado global.
    /// </summary>
    public sealed class MatchAtmosphere : MonoBehaviour
    {
        private const float BlendSeconds = 2.5f;

        private MatchAtmosphereCatalog _catalog;
        private Material _originalSkybox;
        private float _blend;
        private bool _captured;
        private float _fallbackElapsed;

        /// <summary>
        /// Carga el catÃ¡logo de atmÃ³sferas, almacena el skybox original y arranca con el cielo diurno.
        /// </summary>
        private void OnEnable()
        {
            _catalog = MatchAtmosphereCatalog.Load();
            CaptureEnvironment();
            ApplySkybox(0f);
        }

        /// <summary>
        /// Restaura el Skybox original al desactivar el componente o salir de la escena.
        /// </summary>
        private void OnDisable()
        {
            if (_captured)
                RenderSettings.skybox = _originalSkybox;
        }

        /// <summary>
        /// Actualiza la transiciÃ³n del cielo de forma suave e insensible al Time.timeScale (<see cref="Time.unscaledDeltaTime"/>).
        /// </summary>
        private void Update()
        {
            float target = IsSecondHalf() ? 1f : 0f;
            float step = BlendSeconds > 0.01f ? Time.unscaledDeltaTime / BlendSeconds : 1f;
            float next = Mathf.MoveTowards(_blend, target, step);
            if (!Mathf.Approximately(next, _blend))
                ApplySkybox(next);
            else if (_blend < 0.01f && target < 0.01f && RenderSettings.skybox != DaySky())
                ApplySkybox(0f);
        }

        /// <summary>
        /// Determina si el partido ha ingresado en su segunda mitad comparando el tiempo restante contra la duraciÃ³n total.
        /// </summary>
        private bool IsSecondHalf()
        {
            if (!TryGetMatchTime(out float remaining, out float duration) || duration < 1f)
                return false;
            return remaining <= duration * 0.5f;
        }

        /// <summary>
        /// Intenta consultar el tiempo restante y duraciÃ³n del partido desde las distintas fuentes disponibles:
        /// runner local, reloj de partido o cronÃ³metro fallback basado en <see cref="GameStateManager"/>.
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

        /// <summary>
        /// Resuelve la duraciÃ³n configurada del partido en segundos a partir de las fuentes de configuraciÃ³n activas.
        /// </summary>
        private static float ResolveConfiguredDuration()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return Mathf.Clamp(MatchConfigStore.Current.matchDurationMinutes, 2, 15) * 60f;
            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                return Mathf.Clamp(MatchConfigReceiver.Instance.Config.matchDurationMinutes, 2, 15) * 60f;
            return 120f;
        }

        private Material DaySky() => _catalog != null ? _catalog.skyboxDay : null;
        private Material SunSky() => _catalog != null ? _catalog.skyboxSun : null;

        /// <summary>
        /// Preserva el material del Skybox predeterminado en la escena antes de aplicar modificaciones.
        /// </summary>
        private void CaptureEnvironment()
        {
            if (_captured)
                return;
            _captured = true;
            _originalSkybox = RenderSettings.skybox;
        }

        /// <summary>
        /// Asigna el Skybox activo en <see cref="RenderSettings.skybox"/> segÃºn el factor de mezcla (0 = DÃ­a, 1 = Atardecer).
        /// </summary>
        private void ApplySkybox(float t)
        {
            _blend = Mathf.Clamp01(t);
            CaptureEnvironment();

            var day = DaySky();
            var sun = SunSky();
            if (_blend < 0.5f)
            {
                if (day != null)
                    RenderSettings.skybox = day;
            }
            else if (sun != null)
                RenderSettings.skybox = sun;
        }
    }
}