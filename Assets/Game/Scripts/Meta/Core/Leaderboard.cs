using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    // Stored on the server by number: only append.
    public enum LeaderboardMetric { FarthestRun = 0, LongestRun = 1 }
    public enum LeaderboardScope { Daily = 0, Season = 1, AllTime = 2, Weekly = 3 }

    public struct LeaderboardBoard : IEquatable<LeaderboardBoard>
    {
        public LeaderboardMetric metric;
        public LeaderboardScope scope;
        public int period;

        public LeaderboardBoard(LeaderboardMetric metric, LeaderboardScope scope, int period)
        {
            this.metric = metric;
            this.scope = scope;
            this.period = scope == LeaderboardScope.AllTime ? 0 : period;
        }

        public bool Equals(LeaderboardBoard o) => metric == o.metric && scope == o.scope && period == o.period;
        public override bool Equals(object o) => o is LeaderboardBoard b && Equals(b);
        public override int GetHashCode() => ((int)metric * 7 + (int)scope) * 100003 + period;
    }

    public class LeaderboardEntry
    {
        public int rank;
        public string playerId = "";
        public string displayName = "";
        public string classId = "";
        public int level;
        public string titleId = "";
        public string bannerId = "";
        /// <summary>Metres or seconds, by metric.</summary>
        public int value;
        public bool isMe;
    }

    public struct LeaderboardScore
    {
        public LeaderboardBoard board;
        public int value;
    }

    public class LeaderboardPage
    {
        /// <summary>Empty when the page was read.</summary>
        public string error = "";
        public List<LeaderboardEntry> entries = new List<LeaderboardEntry>();
        /// <summary>The player's own row, also when it is below the listed ones. Null without a score.</summary>
        public LeaderboardEntry me;
        public int players;
    }

    /// <summary>
    /// Run rankings. Callbacks instead of return values, because the real implementation is a network call.
    /// It sends the public card (name, class, level, title, banner) and best runs only: no steps, body data or places.
    /// </summary>
    public interface ILeaderboardService
    {
        /// <summary>False: this device only, so ranks mean nothing and pay nothing.</summary>
        bool IsOnline { get; }
        /// <summary>done(true) once the scores are stored. A lower score never replaces a higher one.</summary>
        void Submit(LeaderboardEntry card, List<LeaderboardScore> scores, Action<bool> done);
        void Fetch(LeaderboardBoard board, int maxEntries, Action<LeaderboardPage> done);
    }

    /// <summary>In-memory stand-in: ranks whatever was submitted during this session on this device.</summary>
    public sealed class LocalLeaderboardService : ILeaderboardService
    {
        private readonly Dictionary<LeaderboardBoard, Dictionary<string, LeaderboardEntry>> boards = new Dictionary<LeaderboardBoard, Dictionary<string, LeaderboardEntry>>();
        private string me = "";

        public bool IsOnline => false;

        public void Submit(LeaderboardEntry card, List<LeaderboardScore> scores, Action<bool> done)
        {
            if (card.isMe) me = card.playerId;
            foreach (var rows in boards.Values) // the card may be newer than the score
                if (rows.TryGetValue(card.playerId, out var row)) rows[card.playerId] = Row(card, row.value);
            foreach (var s in scores)
            {
                if (!boards.TryGetValue(s.board, out var board)) boards[s.board] = board = new Dictionary<string, LeaderboardEntry>();
                int best = board.TryGetValue(card.playerId, out var old) ? Math.Max(old.value, s.value) : s.value;
                board[card.playerId] = Row(card, best);
            }
            done?.Invoke(true);
        }

        private LeaderboardEntry Row(LeaderboardEntry card, int value) => new LeaderboardEntry
        {
            playerId = card.playerId, displayName = card.displayName, classId = card.classId, level = card.level,
            titleId = card.titleId, bannerId = card.bannerId, value = value, isMe = card.playerId == me
        };

        public void Fetch(LeaderboardBoard board, int maxEntries, Action<LeaderboardPage> done)
        {
            var page = new LeaderboardPage();
            if (boards.TryGetValue(board, out var rows)) page.entries.AddRange(rows.Values);
            page.entries.Sort((a, b) => b.value != a.value ? b.value.CompareTo(a.value) : string.CompareOrdinal(a.playerId, b.playerId));
            page.players = page.entries.Count;
            for (int i = 0; i < page.entries.Count; i++) // equal scores share a rank
                page.entries[i].rank = i > 0 && page.entries[i].value == page.entries[i - 1].value ? page.entries[i - 1].rank : i + 1;
            page.me = page.entries.Find(e => e.isMe);
            if (page.entries.Count > maxEntries) page.entries.RemoveRange(maxEntries, page.entries.Count - maxEntries);
            done(page);
        }
    }

    [Serializable]
    public class RankRewardDefinition
    {
        public LeaderboardScope scope;
        /// <summary>For this rank and better, down to the next smaller one.</summary>
        public int maxRank;
        public List<Reward> rewards = new List<Reward>();
    }

    /// <summary>The player's best runs per period, what to send, and rewards for the period that just ended.</summary>
    public sealed class RankingSystem
    {
        /// <summary>A Monday. Everyone shares the same ranking seasons, unlike quest seasons, which start with the player.</summary>
        private static readonly int SeasonAnchor = GameCalendar.Day(new DateTime(2026, 1, 5));

        private readonly PlayerProfile profile;
        private readonly MetaDefinitions defs;
        private readonly CharacterSystem character;
        private readonly Dictionary<LeaderboardBoard, int> sent = new Dictionary<LeaderboardBoard, int>();
        private string sentCard = "";
        private bool sending;
        private int session;

        public RankingSystem(PlayerProfile profile, MetaDefinitions defs, CharacterSystem character)
        {
            this.profile = profile;
            this.defs = defs;
            this.character = character;
        }

        public int Period(LeaderboardScope scope, int day)
        {
            switch (scope)
            {
                case LeaderboardScope.Daily: return day;
                case LeaderboardScope.Weekly: return GameCalendar.Week(day);
                case LeaderboardScope.Season: return (int)Math.Floor((day - SeasonAnchor) / (double)Math.Max(1, defs.seasonLengthDays));
                default: return 0;
            }
        }

        public LeaderboardBoard Board(LeaderboardMetric metric, LeaderboardScope scope, int day) => new LeaderboardBoard(metric, scope, Period(scope, day));

        public static int Value(RunRecord run, LeaderboardMetric metric) =>
            // Time moving, not time on the clock: a run left on by mistake must not win.
            metric == LeaderboardMetric.FarthestRun ? (int)run.distanceMeters : (int)Math.Min(run.activeSeconds, run.seconds);

        /// <summary>The player's best run in the board's period, or 0.</summary>
        public int Best(LeaderboardBoard board)
        {
            int best = 0;
            foreach (var r in profile.runs)
                if (Period(board.scope, r.day) == board.period) best = Math.Max(best, Value(r, board.metric));
            return best;
        }

        public LeaderboardEntry Card => new LeaderboardEntry
        {
            playerId = profile.playerId, displayName = profile.characterName, classId = profile.classId, level = profile.level,
            titleId = profile.titleId, bannerId = profile.bannerId, isMe = true
        };

        /// <summary>Another account or service: everything is sent again.</summary>
        public void ForgetSent()
        {
            sent.Clear();
            sentCard = "";
            sending = false;
            session++;
        }

        /// <summary>Sends what changed since the last successful call. Cheap to call often; the previous period is included for runs finished offline.</summary>
        public void Submit(ILeaderboardService service, int today)
        {
            if (!profile.HasCharacter || sending) return;
            var scores = new List<LeaderboardScore>();
            foreach (LeaderboardMetric metric in Enum.GetValues(typeof(LeaderboardMetric)))
                foreach (LeaderboardScope scope in Enum.GetValues(typeof(LeaderboardScope)))
                    for (int back = 0; back < (scope == LeaderboardScope.AllTime ? 1 : 2); back++)
                    {
                        var board = new LeaderboardBoard(metric, scope, Period(scope, today) - back);
                        int best = Best(board);
                        if (best > 0 && (!sent.TryGetValue(board, out int old) || best > old)) scores.Add(new LeaderboardScore { board = board, value = best });
                    }
            var card = Card;
            string look = card.classId + "|" + card.level + "|" + card.titleId + "|" + card.bannerId;
            if (scores.Count == 0 && look == sentCard) return;
            sending = true;
            int started = session;
            service.Submit(card, scores, ok =>
            {
                if (started != session) return;
                sending = false;
                if (!ok) return;
                sentCard = look;
                foreach (var s in scores) sent[s.board] = s.value;
            });
        }

        // ---------------- Rewards ----------------

        public static string ClaimId(LeaderboardBoard board) => "rank:" + board.metric + ":" + board.scope;

        /// <summary>The board that ended last, whose ranks no longer change.</summary>
        public LeaderboardBoard Finished(LeaderboardMetric metric, LeaderboardScope scope, int today) => new LeaderboardBoard(metric, scope, Period(scope, today) - 1);

        public RankRewardDefinition RewardFor(LeaderboardScope scope, int rank)
        {
            RankRewardDefinition best = null;
            foreach (var r in defs.rankRewards)
                if (r.scope == scope && rank > 0 && rank <= r.maxRank && (best == null || r.maxRank < best.maxRank)) best = r;
            return best;
        }

        public bool IsClaimed(LeaderboardBoard board) => profile.rankClaims.Exists(c => c.questId == ClaimId(board) && c.periodKey == board.period);

        /// <summary>The reward waiting on this page of a finished board, or null.</summary>
        public RankRewardDefinition Waiting(ILeaderboardService service, LeaderboardBoard board, LeaderboardPage page, int today)
        {
            if (!service.IsOnline || page.error != "" || page.me == null || page.players < defs.rankRewardMinPlayers) return null;
            if (board.scope == LeaderboardScope.AllTime || board.period >= Period(board.scope, today) || IsClaimed(board)) return null;
            return RewardFor(board.scope, page.me.rank);
        }

        public bool Claim(ILeaderboardService service, LeaderboardBoard board, LeaderboardPage page, int today)
        {
            var reward = Waiting(service, board, page, today);
            if (reward == null) return false;
            profile.rankClaims.Add(new QuestClaim { questId = ClaimId(board), periodKey = board.period });
            character.Grant(reward.rewards);
            return true;
        }
    }
}
