using System.Collections.Generic;

namespace CapsuleArena.Core.Match.Results.Persistence
{
    public interface IMatchRepository
    {
        void Save(MatchRecord record);
        MatchRecord Load(string matchId);
        IReadOnlyList<MatchRecord> LoadAll(int limit = 100);
    }
}
