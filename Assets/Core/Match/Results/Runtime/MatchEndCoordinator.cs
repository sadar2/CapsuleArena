using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using CapsuleArena.Core.Match.Results.Persistence;
using CapsuleArena.Core.Match.Timing;

namespace CapsuleArena.Core.Match.Results.Runtime
{
    /// <summary>
    /// Orchestrates match end (Phase 7.2): builds and persists a MatchRecord when the match ends
    /// either by time expiration or by exiting to menu early.
    /// UI and navigation are handled elsewhere (GameState/PostMatch, Scene load).
    /// </summary>
    public sealed class MatchEndCoordinator : MonoBehaviour
    {
        [Header("Sources")]
        [SerializeField] private LocalMatchTimerRunner timerRunner;

        [Tooltip("Reference to the ScoreManager (drag the real component). Scores are read by reflection to avoid compile-time coupling.")]
        [SerializeField] private MonoBehaviour scoreManager;

        [Header("Score Reflection (optional overrides)")]
        [Tooltip("Property/field name for Team A score. If empty, auto-detection is used.")]
        [SerializeField] private string teamAScoreMemberName = "";

        [Tooltip("Property/field name for Team B score. If empty, auto-detection is used.")]
        [SerializeField] private string teamBScoreMemberName = "";

        [Header("Persistence")]
        [SerializeField] private bool saveOnTimeExpired = true;
        [SerializeField] private bool saveOnExitToMenu = true;

        public event Action<MatchRecord> OnMatchRecordSaved;

        private MatchTimerService _timer;
        private IMatchRepository _repo;
        private bool _saved;

        private IEnumerator Start()
        {
            if (timerRunner == null)
                timerRunner = FindFirstObjectByType<LocalMatchTimerRunner>();

            if (timerRunner == null)
            {
                Debug.LogError("[MatchEndCoordinator] TimerRunner missing in scene.", this);
                yield break;
            }

            // Wait until LocalMatchTimerRunner has initialized the Service (Start order is not guaranteed).
            float timeout = 1.0f;
            while (timerRunner.Service == null && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (timerRunner.Service == null)
            {
                Debug.LogError("[MatchEndCoordinator] TimerRunner.Service still null after waiting.", this);
                yield break;
            }

            _timer = timerRunner.Service;
            _timer.OnMatchEnded += HandleTimeExpired;

            if (saveOnExitToMenu)
                ExitToMenuHandler.OnExitRequested += HandleExitToMenu;

            _repo = new MatchFileRepository();
            _saved = false;

            if (scoreManager == null)
                scoreManager = FindComponentByTypeName("ScoreManager");

            Debug.Log("[MatchEndCoordinator] Wired to MatchTimerService.OnMatchEnded (and ExitToMenu if enabled).", this);
        }

        private void OnDestroy()
        {
            if (_timer != null)
                _timer.OnMatchEnded -= HandleTimeExpired;

            if (saveOnExitToMenu)
                ExitToMenuHandler.OnExitRequested -= HandleExitToMenu;
        }

        // --------------------
        // End triggers
        // --------------------
        private void HandleTimeExpired()
        {
            Debug.Log("[MatchEndCoordinator] Match ended by time.", this);
            if (!saveOnTimeExpired) return;
            SaveRecordOnce(MatchEndReason.TimeExpired, isRanked: true, logTag: "TimeExpired");
        }

        private void HandleExitToMenu()
        {
            if (!saveOnExitToMenu) return;
            SaveRecordOnce(MatchEndReason.ExitToMenu, isRanked: false, logTag: "ExitToMenu");
        }

        // --------------------
        // Save pipeline
        // --------------------
        private void SaveRecordOnce(MatchEndReason reason, bool isRanked, string logTag)
        {
            if (_saved) return;
            _saved = true;

            var cfg = ResolveMatchConfig();
            ReadScores(out int aScore, out int bScore);

            var record = MatchRecord.Create(
                sessionType: cfg.sessionType,
                mode: cfg.mode,
                arenaId: cfg.arenaId,
                arenaScene: cfg.arenaScene,
                durationMinutes: cfg.durationMinutes,
                endReason: reason,
                teamAScore: aScore,
                teamBScore: bScore,
                utcNow: DateTime.UtcNow,
                isRanked: isRanked
            );

            try
            {
                _repo.Save(record);
                Debug.Log($"[MatchEndCoordinator] MatchRecord saved ({logTag}). id={record.MatchId} code={record.MatchCode} ranked={record.IsRanked} winner={record.Winner} score={aScore}-{bScore}");
                OnMatchRecordSaved?.Invoke(record);
            }
            catch (Exception e)
            {
                Debug.LogError($"[MatchEndCoordinator] Failed to save MatchRecord ({logTag}): {e.Message}", this);
            }
        }

        // --------------------
        // Config resolving
        // --------------------
        private (string sessionType, string mode, string arenaId, string arenaScene, int durationMinutes) ResolveMatchConfig()
        {
            MatchConfig cfg = null;

            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                cfg = MatchConfigReceiver.Instance.Config;
            else if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                cfg = MatchConfigStore.Current;

            if (cfg == null)
            {
                // Defaults consistent with your MatchConfigReceiver fallback
                return ("Local", "OneVsOne", "Default", "Training2Players", 2);
            }

            string sessionType = cfg.sessionType.ToString();
            string mode = (cfg.sessionType == SessionType.Local) ? cfg.localMode.ToString() : cfg.onlineMode.ToString();

            return (sessionType, mode, cfg.arenaId, cfg.arenaScene, cfg.matchDurationMinutes);
        }

        // --------------------
        // Score reading (reflection)
        // --------------------
        private void ReadScores(out int aScore, out int bScore)
        {
            aScore = 0;
            bScore = 0;

            if (scoreManager == null)
            {
                Debug.LogWarning("[MatchEndCoordinator] ScoreManager reference not set; saving scores as 0-0.");
                return;
            }

            bool aOk = TryReadIntMember(scoreManager, teamAScoreMemberName, out aScore, fallbackCandidates: new[]
            {
                "TeamAScore", "ScoreTeamA", "teamAScore", "teamA", "A", "ScoreA"
            });

            bool bOk = TryReadIntMember(scoreManager, teamBScoreMemberName, out bScore, fallbackCandidates: new[]
            {
                "TeamBScore", "ScoreTeamB", "teamBScore", "teamB", "B", "ScoreB"
            });

            if (!aOk || !bOk)
            {
                Debug.LogWarning("[MatchEndCoordinator] Could not read scores by reflection. Provide member names in inspector or implement a score provider interface.");
            }
        }

        private static bool TryReadIntMember(MonoBehaviour target, string preferredName, out int value, string[] fallbackCandidates)
        {
            value = 0;
            var t = target.GetType();

            // 1) preferred explicit name
            if (!string.IsNullOrWhiteSpace(preferredName))
            {
                if (TryReadIntByName(t, target, preferredName, out value))
                    return true;
            }

            // 2) candidates
            foreach (var name in fallbackCandidates)
            {
                if (TryReadIntByName(t, target, name, out value))
                    return true;
            }

            return false;
        }

        private static bool TryReadIntByName(Type t, MonoBehaviour target, string name, out int value)
        {
            value = 0;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

            var prop = t.GetProperty(name, flags);
            if (prop != null && prop.PropertyType == typeof(int) && prop.CanRead)
            {
                value = (int)prop.GetValue(target);
                return true;
            }

            var field = t.GetField(name, flags);
            if (field != null && field.FieldType == typeof(int))
            {
                value = (int)field.GetValue(target);
                return true;
            }

            return false;
        }

        private MonoBehaviour FindComponentByTypeName(string typeName)
        {
            var all = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
            foreach (var c in all)
            {
                if (c == null) continue;
                if (c.GetType().Name == typeName)
                    return c;
            }
            return null;
        }
    }
}
