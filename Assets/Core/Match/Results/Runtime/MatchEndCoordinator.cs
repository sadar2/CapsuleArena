using System;
using System.Collections;
using System.Reflection;
using CapsuleArena.Core.Match.Results.Persistence;
using CapsuleArena.Core.Match.Timing;
using Gameplay.Match;
using UnityEngine;

namespace CapsuleArena.Core.Match.Results.Runtime
{
    /// <summary>
    /// PROPÃ“SITO:
    /// Coordinador central responsable de compilar, generar y persistir en disco el acta final de partido (<see cref="MatchRecord"/>):
    /// - Escucha la expiraciÃ³n de tiempo de <see cref="MatchTimerService.OnMatchEnded"/> (motivo: <see cref="MatchEndReason.TimeExpired"/>, clasificada: true).
    /// - Escucha la solicitud de salida voluntaria de <see cref="ExitToMenuHandler.OnExitRequested"/> (motivo: <see cref="MatchEndReason.ExitToMenu"/>, clasificada: false).
    /// - Resuelve la configuraciÃ³n del partido desde <see cref="MatchConfigStore"/> o <see cref="MatchConfigReceiver"/>.
    /// - Lee por reflexiÃ³n el marcador final de goles del gestor de puntuaciÃ³n (<see cref="ScoreManager"/>).
    /// - Guarda el registro localmente mediante <see cref="MatchFileRepository"/> y notifica el evento <see cref="OnMatchRecordSaved"/>.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" o gestor de partido en las escenas de juego.
    ///
    /// DEPENDENCIAS E INSPECTOR:
    /// - <see cref="timerRunner"/>: Referencia al ejecutor del temporizador de partido.
    /// - <see cref="scoreManager"/>: Componente de puntuaciÃ³n (se detecta automÃ¡ticamente si es null).
    /// - <see cref="MatchFileRepository"/> para la persistencia en disco.
    /// </summary>
    public sealed class MatchEndCoordinator : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Ejecutor del temporizador del cual se escucha la seÃ±al de tiempo agotado.")]
        [SerializeField] private LocalMatchTimerRunner timerRunner;

        [Header("Score Source (Optional)")]
        [Tooltip("MonoBehaviour que mantiene los tanteos (ej. ScoreManager).")]
        [SerializeField] private MonoBehaviour scoreManager;
        [Tooltip("Nombre de propiedad o campo para el marcador del Equipo A.")]
        [SerializeField] private string teamAScoreMemberName = "";
        [Tooltip("Nombre de propiedad o campo para el marcador del Equipo B.")]
        [SerializeField] private string teamBScoreMemberName = "";

        [Header("Persistence")]
        [Tooltip("Si es true, guarda el acta cuando se agota el tiempo reglamentario.")]
        [SerializeField] private bool saveOnTimeExpired = true;
        [Tooltip("Si es true, guarda el acta si el jugador sale voluntariamente al menÃº.")]
        [SerializeField] private bool saveOnExitToMenu = true;

        /// <summary>Evento emitido cuando el acta de partido ha sido persistida en disco con Ã©xito.</summary>
        public event Action<MatchRecord> OnMatchRecordSaved;

        private MatchTimerService _timer;
        private IMatchRepository _repo;
        private bool _saved;

        /// <summary>
        /// Inicializa el repositorio de archivos, espera a que el timer runner arranque el servicio
        /// y se suscribe a los eventos de fin de partido y salida al menÃº.
        /// </summary>
        private IEnumerator Start()
        {
            var nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm != null && nm.IsListening)
            {
                Debug.Log("[MatchEndCoordinator] Skip: sesión Netcode activa.", this);
                enabled = false;
                yield break;
            }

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

        /// <summary>
        /// Desvincula los eventos al destruirse el objeto.
        /// </summary>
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
        /// <summary>
        /// Callback de tiempo finalizado: guarda el acta marcada como competitiva/clasificada (isRanked: true).
        /// </summary>
        private void HandleTimeExpired()
        {
            Debug.Log("[MatchEndCoordinator] Match ended by time.", this);
            if (!saveOnTimeExpired) return;
            SaveRecordOnce(MatchEndReason.TimeExpired, isRanked: true, logTag: "TimeExpired");
        }

        /// <summary>
        /// Callback de abandono voluntario al menÃº: guarda el acta marcada como no clasificada (isRanked: false).
        /// </summary>
        private void HandleExitToMenu()
        {
            if (!saveOnExitToMenu) return;
            SaveRecordOnce(MatchEndReason.ExitToMenu, isRanked: false, logTag: "ExitToMenu");
        }

        // --------------------
        // Save pipeline
        // --------------------
        /// <summary>
        /// Construye y persiste en disco el acta <see cref="MatchRecord"/> de forma idempotente (solo una vez por partida).
        /// </summary>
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
        /// <summary>
        /// Resuelve la configuraciÃ³n activa del partido consultando el receptor o la tienda estÃ¡tica.
        /// </summary>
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
        /// <summary>
        /// Lee los tanteos de ambos equipos del componente gestor de puntuaciÃ³n mediante reflexiÃ³n dinÃ¡mica.
        /// </summary>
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