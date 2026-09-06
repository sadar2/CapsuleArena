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
    /// PROPÃ“SITO:
    /// Puente que conecta la finalizaciÃ³n del tiempo reglamentario en partidas locales
    /// con el despliegue del panel de reporte de estadÃ­sticas finales (<see cref="OnlineMatchReportEndPanelController"/>).
    /// Espera a que el temporizador de partido expire o a que <see cref="MatchEndCoordinator"/> guarde el acta,
    /// extrae el marcador de goles de ambos equipos desde <see cref="ScoreManager"/>
    /// y abre el panel <c>PanelReportEndGame</c> en pantalla.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// En el GameObject "MatchSystems" de la escena local de entrenamiento/partida ("Training2players").
    ///
    /// DEPENDENCIAS:
    /// - <see cref="LocalMatchTimerRunner"/> y <see cref="MatchEndCoordinator"/>.
    /// - <see cref="ScoreManager"/> para consultar el marcador de goles.
    /// - <see cref="OnlineMatchReportEndPanelController"/> para mostrar el panel de fin de partida.
    /// </summary>
    public sealed class LocalMatchReportBridge : MonoBehaviour
    {
        private MatchEndCoordinator _coordinator;
        private MatchTimerService _timer;
        private bool _shown;

        /// <summary>
        /// Comprueba que no sea una sesiÃ³n online y busca enlazarse al timer y coordinador durante un timeout de 2 segundos.
        /// </summary>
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

        /// <summary>
        /// Desvincula los eventos al destruirse el objeto.
        /// </summary>
        private void OnDestroy()
        {
            Unhook();
        }

        /// <summary>
        /// Intenta suscribirse al evento <see cref="MatchTimerService.OnMatchEnded"/> y al guardado del acta.
        /// </summary>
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

        /// <summary>
        /// Limpia las suscripciones previas.
        /// </summary>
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

        /// <summary>
        /// NotificaciÃ³n de tiempo agotado: lee los goles actuales y muestra el panel.
        /// </summary>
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

        /// <summary>
        /// NotificaciÃ³n de acta guardada por el coordinador: si finalizÃ³ por tiempo, asegura el despliegue del panel.
        /// </summary>
        private void HandleMatchRecordSaved(MatchRecord record)
        {
            if (record == null || _shown || IsOnlineSession())
                return;

            if (record.EndReason != MatchEndReason.TimeExpired)
                return;

            ShowOnce(record.TeamAScore, record.TeamBScore, record.DurationMinutes);
        }

        /// <summary>
        /// Invoca de forma Ãºnica el controlador del panel de fin de partida.
        /// </summary>
        private void ShowOnce(int teamAScore, int teamBScore, int durationMinutes)
        {
            if (_shown)
                return;

            _shown = true;
            OnlineMatchReportEndPanelController.EnsureInstance()
                .Show(teamAScore, teamBScore, durationMinutes);
        }

        /// <summary>
        /// Obtiene los goles acumulados de ambos equipos desde la instancia de <see cref="ScoreManager"/>.
        /// </summary>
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

        /// <summary>
        /// Verifica si existe una sesiÃ³n de Netcode activa para descartar la lÃ³gica local.
        /// </summary>
        private static bool IsOnlineSession()
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening;
        }
    }
}