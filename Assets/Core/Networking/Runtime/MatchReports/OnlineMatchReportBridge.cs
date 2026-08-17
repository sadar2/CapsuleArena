using System;
using CapsuleArena.Core.Auth;
using CapsuleArena.Core.Match.Results;
using CapsuleArena.Core.Match.Results.Persistence;
using CapsuleArena.Core.Match.Results.Runtime;
using CapsuleArena.Core.Networking.Runtime;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CapsuleArena.Core.Networking.Runtime.MatchReports
{
    /// <summary>
    /// Fase 8.6: envía POST /matches/report al acabar una partida online
    /// (tiempo) o al abandonar.
    /// </summary>
    public sealed class OnlineMatchReportBridge : MonoBehaviour
    {
        public static OnlineMatchReportBridge Instance { get; private set; }

        private MatchEndCoordinator _coordinator;
        private bool _reported;
        private string _activeMatchKey;

        public static OnlineMatchReportBridge EnsureInstance()
        {
            if (Instance != null)
                return Instance;

            var go = new GameObject("OnlineMatchReportBridge");
            return go.AddComponent<OnlineMatchReportBridge>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnhookCoordinator();
            if (Instance == this)
                Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryHookCoordinator();
        }

        private void Start()
        {
            TryHookCoordinator();
        }

        /// <summary>Llamar al entrar en InMatch para permitir un report fresco.</summary>
        public void BeginOnlineMatch(string matchKey)
        {
            _reported = false;
            _activeMatchKey = string.IsNullOrWhiteSpace(matchKey)
                ? Guid.NewGuid().ToString("N")
                : matchKey;
            AuthTrace.Info($"Match report listo. key={_activeMatchKey}");
            TryHookCoordinator();
        }

        /// <summary>
        /// Fin por tiempo sincronizado desde el HOST (marcador autoritativo).
        /// Guarda MatchRecord local, loguea y POST /matches/report.
        /// </summary>
        public void ApplyNetworkTimeExpired(int teamAScore, int teamBScore, int durationMinutes)
        {
            if (_reported)
                return;

            if (!IsOnlineSession())
                return;

            string mode = ResolveMode();
            int minutes = Mathf.Clamp(durationMinutes, 2, 15);

            var record = MatchRecord.Create(
                sessionType: "Online",
                mode: mode,
                arenaId: "Default",
                arenaScene: "SceneOnlineMatch",
                durationMinutes: minutes,
                endReason: MatchEndReason.TimeExpired,
                teamAScore: teamAScore,
                teamBScore: teamBScore,
                utcNow: DateTime.UtcNow,
                isRanked: true
            );

            try
            {
                new MatchFileRepository().Save(record);
            }
            catch (Exception e)
            {
                AuthTrace.Warn($"No se pudo guardar MatchRecord local: {e.Message}");
            }

            string personal = ResolvePersonalResult(record);
            Debug.Log(
                $"[OnlineMatchReportBridge] MatchRecord online TimeExpired. " +
                $"key={_activeMatchKey} fileId={record.MatchId} code={record.MatchCode} " +
                $"score={teamAScore}-{teamBScore} winner={record.Winner} personalResult={personal} ranked=true");

            string matchId = !string.IsNullOrWhiteSpace(_activeMatchKey)
                ? _activeMatchKey
                : record.MatchId;

            SendReport(new ReportMatchRequestDto
            {
                clientMatchId = TruncateId(matchId),
                endReason = "time_expired",
                isRanked = true,
                result = personal,
                teamAScore = teamAScore,
                teamBScore = teamBScore,
                mode = mode
            });
        }

        public void ReportAbandonFromLeave()
        {
            if (_reported)
                return;

            if (!IsOnlineSession())
                return;

            string matchId = !string.IsNullOrWhiteSpace(_activeMatchKey)
                ? _activeMatchKey + "_abandon"
                : Guid.NewGuid().ToString("N");

            SendReport(new ReportMatchRequestDto
            {
                clientMatchId = TruncateId(matchId),
                endReason = "abandon",
                isRanked = false,
                result = "abandon",
                teamAScore = 0,
                teamBScore = 0,
                mode = ResolveMode()
            });
        }

        private void TryHookCoordinator()
        {
            var coordinator = FindFirstObjectByType<MatchEndCoordinator>();
            if (coordinator == null || coordinator == _coordinator)
                return;

            UnhookCoordinator();
            _coordinator = coordinator;
            _coordinator.OnMatchRecordSaved += HandleMatchRecordSaved;
            AuthTrace.Info("MatchEndCoordinator enganchado para report online.");
        }

        private void UnhookCoordinator()
        {
            if (_coordinator == null)
                return;

            _coordinator.OnMatchRecordSaved -= HandleMatchRecordSaved;
            _coordinator = null;
        }

        private void HandleMatchRecordSaved(MatchRecord record)
        {
            if (record == null || _reported)
                return;

            if (!IsOnlineSession())
                return;

            // Solo el fin limpio por tiempo cuenta como ranked.
            if (record.EndReason != MatchEndReason.TimeExpired || !record.IsRanked)
                return;

            string result = ResolvePersonalResult(record);
            string matchId = !string.IsNullOrWhiteSpace(record.MatchId)
                ? record.MatchId
                : (_activeMatchKey ?? Guid.NewGuid().ToString("N"));

            SendReport(new ReportMatchRequestDto
            {
                clientMatchId = TruncateId(matchId),
                endReason = "time_expired",
                isRanked = true,
                result = result,
                teamAScore = record.TeamAScore,
                teamBScore = record.TeamBScore,
                mode = string.IsNullOrWhiteSpace(record.Mode) ? ResolveMode() : record.Mode
            });
        }

        private void SendReport(ReportMatchRequestDto body)
        {
            var auth = AuthSession.Instance;
            if (auth == null || !auth.IsAuthenticated)
            {
                AuthTrace.Warn("No se pudo reportar partida: sin sesión.");
                return;
            }

            _reported = true;
            AccountApiClient.EnsureInstance().ReportMatch(auth.Token, body, r =>
            {
                if (r == null || !r.ok)
                {
                    AuthTrace.Warn($"Report match falló: {(r != null ? r.userMessage : "null")}");
                    return;
                }

                AuthTrace.Info(
                    $"Report match OK status={r.data.status} points={(r.data.stats != null ? r.data.stats.points : 0)}");
            });
        }

        private static string ResolvePersonalResult(MatchRecord record)
        {
            if (record.Winner == MatchWinner.Draw)
                return "draw";

            // 1v1: host = TeamA (índice 0), cliente = TeamB.
            bool isHost = NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer;
            if (isHost)
                return record.Winner == MatchWinner.TeamA ? "win" : "loss";

            return record.Winner == MatchWinner.TeamB ? "win" : "loss";
        }

        private static bool IsOnlineSession()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return MatchConfigStore.Current.sessionType == SessionType.Online;

            if (MatchConfigReceiver.Instance != null && MatchConfigReceiver.Instance.Config != null)
                return MatchConfigReceiver.Instance.Config.sessionType == SessionType.Online;

            var lobby = OnlineLobbyService2.Instance;
            return lobby != null && lobby.State == OnlineLobbyState2.InMatch;
        }

        private static string ResolveMode()
        {
            if (MatchConfigStore.HasConfig && MatchConfigStore.Current != null)
                return MatchConfigStore.Current.onlineMode.ToString();

            return "OneVsOne";
        }

        private static string TruncateId(string id)
        {
            if (string.IsNullOrEmpty(id))
                return Guid.NewGuid().ToString("N");
            return id.Length <= 64 ? id : id.Substring(0, 64);
        }
    }
}
