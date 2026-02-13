using System;
using UnityEngine;

namespace CapsuleArena.Core.Match.Results
{
    public enum MatchEndReason
    {
        TimeExpired,
        ExitToMenu,
        // Future:
        Disconnect,
        Forfeit,
        AdminTerminate
    }

    public enum MatchWinner
    {
        TeamA,
        TeamB,
        Draw
    }

    /// <summary>
    /// Immutable match result record.
    /// Designed for offline persistence and future online sync.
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
        public string MatchId => matchId;
        public string MatchCode => matchCode;
        public string CreatedAtUtcIso => createdAtUtcIso;

        public string SessionType => sessionType;
        public string Mode => mode;
        public string ArenaId => arenaId;
        public string ArenaScene => arenaScene;
        public int DurationMinutes => durationMinutes;

        public MatchEndReason EndReason => endReason;
        public int TeamAScore => teamAScore;
        public int TeamBScore => teamBScore;
        public MatchWinner Winner => winner;

        /// <summary>
        /// True if the match should count for ranking/points. False for abandons/disconnects/etc.
        /// </summary>
        public bool IsRanked => isRanked;

        public bool IsSynced => isSynced;
        public string RemoteId => remoteId;

        private MatchRecord() { } // for JsonUtility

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

        // Human-friendly code: 8 chars from GUID hash (not security, just UX).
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
