using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    public enum LeaderboardScope { Daily, Season, AllTime }

    public struct LeaderboardEntry
    {
        public int rank;
        public string playerId;
        public string displayName;
        public int steps;
    }

    /// <summary>
    /// Step rankings. Callbacks instead of return values, because the real implementation is a network call.
    /// TODO: a server-backed implementation (e.g. Firebase). It must send only playerId, displayName and steps.
    /// </summary>
    public interface ILeaderboardService
    {
        void Submit(LeaderboardScope scope, int periodKey, LeaderboardEntry entry);
        void Fetch(LeaderboardScope scope, int periodKey, int maxEntries, Action<List<LeaderboardEntry>> onResult);
    }

    /// <summary>In-memory stand-in: ranks whatever was submitted during this session on this device.</summary>
    public sealed class LocalLeaderboardService : ILeaderboardService
    {
        private readonly Dictionary<string, Dictionary<string, LeaderboardEntry>> boards = new Dictionary<string, Dictionary<string, LeaderboardEntry>>();

        public void Submit(LeaderboardScope scope, int periodKey, LeaderboardEntry entry)
        {
            string key = Key(scope, periodKey);
            if (!boards.TryGetValue(key, out var board)) boards[key] = board = new Dictionary<string, LeaderboardEntry>();
            board[entry.playerId] = entry;
        }

        public void Fetch(LeaderboardScope scope, int periodKey, int maxEntries, Action<List<LeaderboardEntry>> onResult)
        {
            var list = boards.TryGetValue(Key(scope, periodKey), out var board) ? new List<LeaderboardEntry>(board.Values) : new List<LeaderboardEntry>();
            list.Sort((a, b) => b.steps.CompareTo(a.steps));
            if (list.Count > maxEntries) list.RemoveRange(maxEntries, list.Count - maxEntries);
            for (int i = 0; i < list.Count; i++) { var e = list[i]; e.rank = i + 1; list[i] = e; }
            onResult(list);
        }

        private static string Key(LeaderboardScope scope, int periodKey) => scope + ":" + (scope == LeaderboardScope.AllTime ? 0 : periodKey);
    }
}
