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
    /// PROPÃ“SITO:
    /// Puente de enlace para el reporte formal de resultados de partidas online hacia el backend central.
    /// Responsable de:
    /// 1. Capturar el fin de partida por tiempo reglamentario (<see cref="ApplyNetworkTimeExpired"/>) o abandono (<see cref="ReportAbandonFromLeave"/>).
    /// 2. Persistir localmente el historial de partido mediante <see cref="MatchFileRepository"/>.
    /// 3. Transmitir el resultado competitivo (Victoria/Derrota/Empate) a la API REST del backend
    ///    mediante <c>POST /matches/report</c> para el cÃ³mputo de clasificaciones y estadÃ­sticas del jugador.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Singleton persistente (<see cref="Object.DontDestroyOnLoad"/>) instanciado dinÃ¡micamente mediante
    /// <see cref="EnsureInstance"/> o al iniciar sesiones online.
    ///
    /// DEPENDENCIAS:
    /// - <see cref="AuthSession"/>: Comprueba sesiÃ³n activa y suministra el token de sesiÃ³n.
    /// - <see cref="AccountApiClient"/>: Cliente HTTP que ejecuta la peticiÃ³n de reporte hacia el backend.
    /// - <see cref="MatchEndCoordinator"/>: Escucha el evento de guardado de informe cuando finaliza la partida local/online.
    /// </summary>
    public sealed class OnlineMatchReportBridge : MonoBehaviour
    {
        public static OnlineMatchReportBridge Instance { get; private set; }

        private MatchEndCoordinator _coordinator;
        private bool _reported;
        private string _activeMatchKey;

        /// <summary>
        /// Asegura la existencia del singleton persistente en la jerarquÃ­a.
        /// </summary>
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

        /// <summary>
        /// Prepara el puente para una nueva partida online reseteando la bandera de reporte.
        /// </summary>
        /// <param name="matchKey">Clave identificadora Ãºnica de la partida.</param>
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
        /// Fin por tiempo reglamentario sincronizado desde el Host autoritativo.
        /// Guarda el registro local en disco y transmite el reporte competitivo al backend.
        /// </summary>
        /// <param name="teamAScore">Goles anotados por el Equipo A (Rojo).</param>
        /// <param name="teamBScore">Goles anotados por el Equipo B (Azul).</param>
        /// <param name="durationMinutes">DuraciÃ³n total de juego en minutos.</param>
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

        /// <summary>
        /// Notifica al backend la rendiciÃ³n o abandono prematuro voluntario de la partida.
        /// </summary>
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

        /// <summary>
        /// EnvÃ­a el DTO de informe mediante <see cref="AccountApiClient.ReportMatch"/>.
        /// </summary>
        private void SendReport(ReportMatchRequestDto body)
        {
            var auth = AuthSession.Instance;
            if (auth == null || !auth.IsAuthenticated)
            {
                AuthTrace.Warn("No se pudo reportar partida: sin sesiÃ³n.");
                return;
            }

            _reported = true;
            AccountApiClient.EnsureInstance().ReportMatch(auth.Token, body, r =>
            {
                if (r == null || !r.ok)
                {
                    AuthTrace.Warn($"Report match fallÃ³: {(r != null ? r.userMessage : "null")}");
                    return;
                }

                AuthTrace.Info(
                    $"Report match OK status={r.data.status} points={(r.data.stats != null ? r.data.stats.points : 0)}");
            });
        }

        /// <summary>
        /// Resuelve el resultado personal ("win", "loss" o "draw") en funciÃ³n del rol y equipo en la sesiÃ³n.
        /// </summary>
        private static string ResolvePersonalResult(MatchRecord record)
        {
            if (record.Winner == MatchWinner.Draw)
                return "draw";

            // 1v1 canÃ³nico: Host = TeamA, Cliente = TeamB.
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