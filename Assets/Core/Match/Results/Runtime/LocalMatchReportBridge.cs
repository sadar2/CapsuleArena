using System.Collections;
using CapsuleArena.Core.Match.Results;
using CapsuleArena.Core.Match.Timing;
using CapsuleArena.UI.Networking;
using Gameplay.Match;
using Unity.Netcode;
using UnityEngine;

namespace CapsuleArena.Core.Match.Results.Runtime
{
    /// <summary>
    /// Muestra PanelReportEndGame al acabar una partida local por tiempo.
    /// </summary>
    public sealed class LocalMatchReportBridge : MonoBehaviour
    {
        private MatchEndCoordinator _coordinator;
        private MatchTimerService _timer;
        private bool _shown;

        private IEnumerator Start()
        {
            if (IsOnlineSession())
                yield break;

            float timeout = 2f;
            while (timeout > 0f)
            {
                if (TryHook())
                    yield break;

                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            Debug.LogError("[LocalMatchReportBridge] No se pudo enganchar al timer/coordinator.", this);
        }

        private void OnDestroy()
        {
            Unhook();
        }

        private bool TryHook()
        {
            var runner = FindFirstObjectByType<LocalMatchTimerRunner>();
            if (runner == null || runner.Service == null)
                return false;

            var coordinator = FindFirstObjectByType<MatchEndCoordinator>();

            Unhook();

            _timer = runner.Service;
            _timer.OnMatchEnded += HandleTimeExpired;

            if (coordinator != null)
            {
                _coordinator = coordinator;
                _coordinator.OnMatchRecordSaved += HandleMatchRecordSaved;
            }

            Debug.Log("[LocalMatchReportBridge] Hooked to match end.", this);
            return true;
        }

        private void Unhook()
        {
            if (_timer != null)
            {
                _timer.OnMatchEnded -= HandleTimeExpired;
                _timer = null;
            }

            if (_coordinator != null)
            {
                _coordinator.OnMatchRecordSaved -= HandleMatchRecordSaved;
                _coordinator = null;
            }
        }

        private void HandleTimeExpired()
        {
            if (_shown || IsOnlineSession())
                return;

            ReadLocalScores(out int a, out int b);
            int minutes = 2;
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                minutes = Mathf.Clamp(MatchConfigStore.Current.matchDurationMinutes, 2, 15);

            Debug.Log($"[LocalMatchReportBridge] Time expired -> show panel score={a}-{b} duration={minutes}min", this);
            ShowOnce(a, b, minutes);
        }

        private void HandleMatchRecordSaved(MatchRecord record)
        {
            if (record == null || _shown || IsOnlineSession())
                return;

            if (record.EndReason != MatchEndReason.TimeExpired)
                return;

            ShowOnce(record.TeamAScore, record.TeamBScore, record.DurationMinutes);
        }

        private void ShowOnce(int teamAScore, int teamBScore, int durationMinutes)
        {
            if (_shown)
                return;

            _shown = true;
            OnlineMatchReportEndPanelController.EnsureInstance()
                .Show(teamAScore, teamBScore, durationMinutes);
        }

        private static void ReadLocalScores(out int a, out int b)
        {
            a = 0;
            b = 0;
            var score = Object.FindFirstObjectByType<ScoreManager>();
            if (score == null)
                return;

            a = score.ScoreTeamA;
            b = score.ScoreTeamB;
        }

        private static bool IsOnlineSession()
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening;
        }
    }
}
