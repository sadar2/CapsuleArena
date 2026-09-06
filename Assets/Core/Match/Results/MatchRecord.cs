using System;
using UnityEngine;

namespace CapsuleArena.Core.Match.Results
{
    /// <summary>
    /// Motivo por el cual concluyÃ³ el partido.
    /// </summary>
    public enum MatchEndReason
    {
        /// <summary>El tiempo reglamentario del partido expirÃ³.</summary>
        TimeExpired,
        /// <summary>Uno o ambos jugadores abandonaron voluntariamente al menÃº principal.</summary>
        ExitToMenu,
        /// <summary>PÃ©rdida de conexiÃ³n o caÃ­da de red.</summary>
        Disconnect,
        /// <summary>RendiciÃ³n declarada.</summary>
        Forfeit,
        /// <summary>TerminaciÃ³n forzada por el administrador del servidor.</summary>
        AdminTerminate
    }

    /// <summary>
    /// Vencedor resultante del encuentro.
    /// </summary>
    public enum MatchWinner
    {
        /// <summary>Victoria del Equipo A (Azul).</summary>
        TeamA,
        /// <summary>Victoria del Equipo B (Naranja).</summary>
        TeamB,
        /// <summary>Empate tÃ©cnico en el marcador.</summary>
        Draw
    }

    /// <summary>
    /// PROPÃ“SITO:
    /// Acta inmutable de resultado de partido.
    /// DiseÃ±ada para serializaciÃ³n y persistencia local sin conexiÃ³n (JSON offline-first)
    /// y posterior sincronizaciÃ³n con las APIs del backend web.
    /// Almacena identificadores Ãºnicos (GUID y cÃ³digo corto de 8 caracteres), fechas UTC ISO 8601,
    /// modalidad y arena jugada, marcador final de goles, equipo ganador y flags de clasificaciÃ³n.
    ///
    /// DÃ“NDE SE COLOCA (UNITY):
    /// Clase de datos pura serializable (POCO / DTO). No es un componente MonoBehaviour.
    /// </summary>
    [Serializable]
    public sealed class MatchRecord
    {
        // Identity
        [SerializeField] private string matchId;          // GUID (internal)
        [SerializeField] private string matchCode;        // short human-friendly code (optional)

        // Timestamps
        [SerializeField] private string createdAtUtcIso;  // ISO 8601 (UTC)

        // Match config snapshot (minimal for now)
        [SerializeField] private string sessionType;      // Local / Online (string to decouple enums across assemblies)
        [SerializeField] private string mode;             // OneVsOne / TwoVsTwo etc.
        [SerializeField] private string arenaId;
        [SerializeField] private string arenaScene;
        [SerializeField] private int durationMinutes;

        // Outcome
        [SerializeField] private MatchEndReason endReason;
        [SerializeField] private int teamAScore;
        [SerializeField] private int teamBScore;
        [SerializeField] private MatchWinner winner;

        // Ranking / points policy
        [SerializeField] private bool isRanked;

        // Sync (future)
        [SerializeField] private bool isSynced;
        [SerializeField] private string remoteId;

        // ---- Public getters (no setters) ----
        /// <summary>Identificador Ãºnico global del partido (GUID en formato hexadecimal de 32 caracteres).</summary>
        public string MatchId => matchId;
        /// <summary>CÃ³digo alfanumÃ©rico amigable de 8 caracteres derivado del GUID para visualizaciÃ³n en UI.</summary>
        public string MatchCode => matchCode;
        /// <summary>Fecha y hora de creaciÃ³n en formato ISO 8601 UTC.</summary>
        public string CreatedAtUtcIso => createdAtUtcIso;

        /// <summary>Tipo de sesiÃ³n ("Local" u "Online").</summary>
        public string SessionType => sessionType;
        /// <summary>Modalidad de partido ("OneVsOne", "TwoVsTwo").</summary>
        public string Mode => mode;
        /// <summary>Identificador del tema de arena ("chinese_castle", "ruis", etc.).</summary>
        public string ArenaId => arenaId;
        /// <summary>Nombre de la escena de Unity cargada.</summary>
        public string ArenaScene => arenaScene;
        /// <summary>DuraciÃ³n programada del partido en minutos.</summary>
        public int DurationMinutes => durationMinutes;

        /// <summary>Causa de terminaciÃ³n del encuentro.</summary>
        public MatchEndReason EndReason => endReason;
        /// <summary>Goles marcados por el Equipo A.</summary>
        public int TeamAScore => teamAScore;
        /// <summary>Goles marcados por el Equipo B.</summary>
        public int TeamBScore => teamBScore;
        /// <summary>Equipo ganador o empate.</summary>
        public MatchWinner Winner => winner;

        /// <summary>
        /// Determina si el partido es vÃ¡lido para el cÃ³mputo de puntos de clasificaciÃ³n/ranking
        /// (False si fue un abandono prematuro o desconexiÃ³n).
        /// </summary>
        public bool IsRanked => isRanked;

        /// <summary>Indica si el acta ha sido sincronizada exitosamente con el backend.</summary>
        public bool IsSynced => isSynced;
        /// <summary>Identificador remoto retornado por la base de datos del backend.</summary>
        public string RemoteId => remoteId;

        private MatchRecord() { } // for JsonUtility

        /// <summary>
        /// MÃ©todo de fÃ¡brica para instanciar un nuevo registro inmutable de partido:
        /// Genera el GUID, deriva el cÃ³digo alfanumÃ©rico, calcula el ganador y estampa la hora UTC.
        /// </summary>
        public static MatchRecord Create(
            string sessionType,
            string mode,
            string arenaId,
            string arenaScene,
            int durationMinutes,
            MatchEndReason endReason,
            int teamAScore,
            int teamBScore,
            DateTime utcNow,
            bool isRanked)
        {
            var id = Guid.NewGuid().ToString("N"); // 32 chars, no dashes
            var code = GenerateShortCode(id);

            var w = ComputeWinner(teamAScore, teamBScore);

            return new MatchRecord
            {
                matchId = id,
                matchCode = code,
                createdAtUtcIso = utcNow.ToString("O"),

                sessionType = sessionType,
                mode = mode,
                arenaId = arenaId,
                arenaScene = arenaScene,
                durationMinutes = durationMinutes,

                endReason = endReason,
                teamAScore = teamAScore,
                teamBScore = teamBScore,
                winner = w,

                isRanked = isRanked,

                isSynced = false,
                remoteId = null
            };
        }

        private static MatchWinner ComputeWinner(int a, int b)
        {
            if (a > b) return MatchWinner.TeamA;
            if (b > a) return MatchWinner.TeamB;
            return MatchWinner.Draw;
        }

        /// <summary>
        /// Genera un cÃ³digo legible de 8 caracteres alfanumÃ©ricos mediante un hash Base32 simplificado
        /// (omite caracteres ambiguos como 'I' y 'O').
        /// </summary>
        private static string GenerateShortCode(string guidNoDashes)
        {
            unchecked
            {
                int hash = 23;
                for (int i = 0; i < guidNoDashes.Length; i++)
                    hash = hash * 31 + guidNoDashes[i];

                // base32-ish alphabet (no I, O to avoid confusion)
                const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                uint v = (uint)hash;

                char[] buf = new char[8];
                for (int i = 0; i < buf.Length; i++)
                {
                    buf[i] = alphabet[(int)(v % (uint)alphabet.Length)];
                    v /= (uint)alphabet.Length;
                }
                return new string(buf);
            }
        }
    }
}