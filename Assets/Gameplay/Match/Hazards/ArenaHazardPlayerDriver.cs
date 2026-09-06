using UnityEngine;
using UnityEngine.UI;

namespace Gameplay.Match.Hazards
{
    /// <summary>
    /// Viento, gravedad extra, tumbar por grietas y flash de fuego.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ArenaHazardPlayerDriver : MonoBehaviour
    {
        private Rigidbody _rb;
        private PlayerJump _jump;
        private PlayerTeam _team;
        private float _nextTripCheck;
        private float _tripRamp;
        private float _knockUntil = -1f;
        private float _uprightYaw;
        private RigidbodyConstraints _savedConstraints;
        private bool _knockedDown;
        private float _immuneUntil = -1f;
        private Image _fireOverlay;
        private float _fireUntil;

        public bool IsKnockedDown => _knockedDown && Time.time < _knockUntil;
        public bool IsImmune => _knockedDown || (Time.time < _knockUntil) || (Time.time < _immuneUntil);
        public bool BlocksControl => IsKnockedDown;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _jump = GetComponent<PlayerJump>();
            _team = GetComponent<PlayerTeam>() ?? GetComponentInParent<PlayerTeam>();
            ArenaHazardRuntime.OnChanged += HandleHazardChanged;
        }

        private void OnDestroy()
        {
            ArenaHazardRuntime.OnChanged -= HandleHazardChanged;
        }

        private void HandleHazardChanged()
        {
            bool rocksOn = ArenaHazardRuntime.Unique == UniqueScenarioHazard.Rocks
                           && !ArenaHazardRuntime.UniqueWarning;
            if (!rocksOn)
                _tripRamp = 0f;
        }

        private void FixedUpdate()
        {
            if (_rb == null)
                return;

            if (_knockedDown)
            {
                TickKnockdown();
                return;
            }

            var t = ArenaHazardDirector.Instance != null
                ? ArenaHazardDirector.Instance.Settings
                : null;
            if (t == null)
                return;

            Vector3 extra = ArenaHazardGameplay.ExtraGravity(t);
            if (extra.sqrMagnitude > 0.0001f)
                _rb.AddForce(extra, ForceMode.Acceleration);

            TryRockTrip(t);
        }

        private void Update()
        {
            if (_fireOverlay == null)
                return;

            float a = 0f;
            if (_fireUntil > Time.unscaledTime)
            {
                float t = ArenaHazardDirector.Instance != null
                    ? ArenaHazardDirector.Instance.Settings.fireScreenSeconds
                    : 1.8f;
                a = Mathf.Clamp01((_fireUntil - Time.unscaledTime) / Mathf.Max(0.1f, t)) * 0.7f;
            }

            var c = _fireOverlay.color;
            c.a = a;
            _fireOverlay.color = c;
        }

        public void FlashFire(float seconds)
        {
            EnsureFireOverlay();
            _fireUntil = Time.unscaledTime + Mathf.Max(0.1f, seconds);
        }

        public bool TryTripOnJumpTakeoff()
        {
            if (ArenaHazardRuntime.Unique != UniqueScenarioHazard.Rocks || ArenaHazardRuntime.UniqueWarning)
                return false;
            if (IsImmune)
                return false;

            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            float chance = t != null ? t.rockJumpTripChance : 0.34f;

            if (Random.value < chance)
            {
                BeginKnockdown(t);
                CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayFall();
                return true;
            }

            return false;
        }

        public void TryTripOnLanding()
        {
            if (ArenaHazardRuntime.Unique != UniqueScenarioHazard.Rocks || ArenaHazardRuntime.UniqueWarning)
                return;
            if (IsImmune)
                return;

            var t = ArenaHazardDirector.Instance != null ? ArenaHazardDirector.Instance.Settings : null;
            float chance = t != null ? t.rockJumpTripChance : 0.34f;

            if (Random.value < chance)
            {
                BeginKnockdown(t);
                CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayFall();
            }
        }

        private void TryRockTrip(ArenaHazardDirector.Tuning t)
        {
            if (ArenaHazardRuntime.Unique != UniqueScenarioHazard.Rocks || ArenaHazardRuntime.UniqueWarning)
                return;
            if (IsImmune)
                return;
            if (_jump != null && !_jump.IsGroundedStable)
                return;
            if (Time.time < _nextTripCheck)
                return;

            _nextTripCheck = Time.time + Mathf.Max(0.25f, t.rockTripInterval);
            float chance = t.rockTripChance + _tripRamp;
            if (ArenaHazardGameplay.IsLeader(_team))
                chance += t.rockTripChanceLeaderBonus;
            chance = Mathf.Clamp(chance, 0f, t.rockTripChanceMax);

            if (Random.value > chance)
            {
                _tripRamp += t.rockTripChanceRampPerSecond;
                return;
            }

            _tripRamp = 0f;
            BeginKnockdown(t);
            CapsuleArena.Core.Audio.SfxService.EnsureInstance().PlayFall();
        }

        private void BeginKnockdown(ArenaHazardDirector.Tuning t)
        {
            if (_rb == null)
                return;

            float dur = t != null ? Mathf.Max(0.35f, t.rockKnockdownSeconds) : 1f;
            if (_knockedDown && Time.time < _knockUntil)
                return;

            _uprightYaw = transform.eulerAngles.y;
            _savedConstraints = _rb.constraints;
            _knockUntil = Time.time + dur;
            _knockedDown = true;
            _nextTripCheck = Time.time + dur + 1.2f;

            _rb.constraints = RigidbodyConstraints.FreezeRotationY;
            if (!_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }

            Quaternion down = Quaternion.Euler(0f, _uprightYaw, 90f);
            _rb.MoveRotation(down);
            transform.rotation = down;
        }

        private void TickKnockdown()
        {
            if (Time.time < _knockUntil)
            {
                Quaternion down = Quaternion.Euler(0f, _uprightYaw, 90f);
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                    _rb.MoveRotation(down);
                }
                else
                    transform.rotation = down;
                return;
            }

            EndKnockdown();
        }

        private void EndKnockdown()
        {
            _knockedDown = false;
            _knockUntil = -1f;
            _immuneUntil = Time.time + 1.2f;
            Quaternion up = Quaternion.Euler(0f, _uprightYaw, 0f);
            if (_rb != null)
            {
                _rb.constraints = _savedConstraints;
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                    _rb.MoveRotation(up);
                }
            }

            transform.rotation = up;
        }

        private void OnDisable()
        {
            if (_knockedDown)
                EndKnockdown();
        }

        private void EnsureFireOverlay()
        {
            if (_fireOverlay != null)
                return;

            Camera cam = GetComponentInChildren<Camera>(true);
            if (cam == null)
                return;

            var canvasGo = new GameObject("FireHitCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(cam.transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 0.2f;
            canvas.sortingOrder = 90;

            var imgGo = new GameObject("FireHit", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(canvasGo.transform, false);
            var rt = imgGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _fireOverlay = imgGo.GetComponent<Image>();
            _fireOverlay.color = new Color(1f, 0.22f, 0.04f, 0f);
            _fireOverlay.raycastTarget = false;
        }
    }
}
