using UnityEngine;

namespace CapsuleArena.Core.Match.Timing
{
    public sealed class LocalMatchTimerRunner : MonoBehaviour
    {
        public MatchTimerService Service { get; private set; }

        [Header("References")]
        [SerializeField] private LocalMatchClock localClock;

        [Header("Debug")]
        [SerializeField] private bool autoFindClockOnStart = true;

        private void Start()
        {
            Debug.Log("[LocalMatchTimerRunner] Start() called", this);

            if (localClock == null && autoFindClockOnStart)
                localClock = GetComponent<LocalMatchClock>();

            if (localClock == null)
            {
                Debug.LogError("[LocalMatchTimerRunner] LocalMatchClock reference missing.", this);
                enabled = false;
                return;
            }

            if (localClock != null)
                localClock.UseUnscaledTime = true;

            MatchConfig cfg = null;

            // MatchConfigStore es la fuente de verdad del launch; Receiver puede quedar stale (DDOL).
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
            {
                Debug.Log("[LocalMatchTimerRunner] Using MatchConfigStore.Current", this);
                cfg = MatchConfigStore.Current;
                if (MatchConfigReceiver.Instance != null)
                    MatchConfigReceiver.Instance.RefreshFromStore();
            }
            else if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
            {
                Debug.Log("[LocalMatchTimerRunner] Using MatchConfigReceiver.Instance.Config", this);
                cfg = MatchConfigReceiver.Instance.Config;
            }
            else
            {
                var receiver = FindFirstObjectByType<MatchConfigReceiver>();
                if (receiver != null && receiver.Config != null)
                {
                    Debug.Log("[LocalMatchTimerRunner] Using FindFirstObjectByType<MatchConfigReceiver>().Config", this);
                    cfg = receiver.Config;
                }
            }

            if (cfg == null)
            {
                Debug.LogWarning("[LocalMatchTimerRunner] No MatchConfig found. Using defaults.", this);
                cfg = new MatchConfig
                {
                    sessionType = SessionType.Local,
                    localMode = LocalMode.OneVsOne,
                    arenaScene = "Training2Players",
                    matchDurationMinutes = 2,
                    player1Input = PlayerInputType.KeyboardMouse,
                    player2Input = PlayerInputType.Gamepad
                };
            }

            int minutes = Mathf.Clamp(cfg.matchDurationMinutes, 2, 15);
            float durationSeconds = minutes * 60f;

            Service = new MatchTimerService();
            Service.Initialize(localClock, durationSeconds);

            Debug.Log($"[LocalMatchTimerRunner] Service initialized. Duration={minutes}min ({durationSeconds}s)", this);
        }



        private void OnDestroy()
        {
            Service?.Dispose();
        }
    }
}
