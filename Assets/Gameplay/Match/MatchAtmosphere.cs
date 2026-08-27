using CapsuleArena.Core.Match.Timing;
using UnityEngine;

namespace Gameplay.Match
{
    /// <summary>
    /// Primera mitad: SkyboxDay. Segunda mitad: SkyboxSun (sin tinte naranja).
    /// </summary>
    public sealed class MatchAtmosphere : MonoBehaviour
    {
        private const float BlendSeconds = 2.5f;

        private MatchAtmosphereCatalog _catalog;
        private Material _originalSkybox;
        private float _blend;
        private bool _captured;
        private float _fallbackElapsed;

        private void OnEnable()
        {
            _catalog = MatchAtmosphereCatalog.Load();
            CaptureEnvironment();
            ApplySkybox(0f);
        }

        private void OnDisable()
        {
            if (_captured)
                RenderSettings.skybox = _originalSkybox;
        }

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

        private bool IsSecondHalf()
        {
            if (!TryGetMatchTime(out float remaining, out float duration) || duration < 1f)
                return false;
            return remaining <= duration * 0.5f;
        }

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

        private Material DaySky() => _catalog != null ? _catalog.skyboxDay : null;
        private Material SunSky() => _catalog != null ? _catalog.skyboxSun : null;

        private void CaptureEnvironment()
        {
            if (_captured)
                return;
            _captured = true;
            _originalSkybox = RenderSettings.skybox;
        }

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
