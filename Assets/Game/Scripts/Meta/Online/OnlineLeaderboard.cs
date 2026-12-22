using System;
using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.Meta
{
    /// <summary>Run rankings on the server, for logged-in players. The functions are in Server/supabase.sql.</summary>
    public sealed class OnlineLeaderboard : ILeaderboardService
    {
        [Serializable] private class ScoreRow { public int metric, scope, period, value; }
        [Serializable] private class SubmitBody { public string p_class, p_title, p_banner; public int p_level; public List<ScoreRow> p_scores = new List<ScoreRow>(); }
        [Serializable] private class FetchBody { public int p_metric, p_scope, p_period, p_max; }
        [Serializable] private class EntryRow { public int rank, level, value; public string id, username, class_id, title_id, banner_id; public bool is_me; }
        [Serializable] private class PageReply { public int players; public List<EntryRow> entries; public EntryRow me; }

        private readonly AccountService account;
        private readonly Func<bool> maySubmit;

        /// <param name="maySubmit">False while the save belongs to another account.</param>
        public OnlineLeaderboard(AccountService account, Func<bool> maySubmit)
        {
            this.account = account;
            this.maySubmit = maySubmit;
        }

        public bool IsOnline => account.State == AccountState.LoggedIn;

        public void Submit(LeaderboardEntry card, List<LeaderboardScore> scores, Action<bool> done)
        {
            if (!IsOnline || !maySubmit()) { done(false); return; }
            var body = new SubmitBody { p_class = card.classId, p_level = card.level, p_title = card.titleId ?? "", p_banner = card.bannerId ?? "" };
            foreach (var s in scores)
                body.p_scores.Add(new ScoreRow { metric = (int)s.board.metric, scope = (int)s.board.scope, period = s.board.period, value = s.value });
            account.Authorized("POST", "/rest/v1/rpc/submit_scores", JsonUtility.ToJson(body), r => done(r.Ok));
        }

        public void Fetch(LeaderboardBoard board, int maxEntries, Action<LeaderboardPage> done)
        {
            if (!IsOnline) { done(new LeaderboardPage { error = "Log in to see the ranking." }); return; }
            var body = new FetchBody { p_metric = (int)board.metric, p_scope = (int)board.scope, p_period = board.period, p_max = maxEntries };
            account.Authorized("POST", "/rest/v1/rpc/leaderboard", JsonUtility.ToJson(body), r =>
            {
                var reply = r.Ok ? AccountService.Parse<PageReply>(r.body) : null;
                if (reply == null || reply.entries == null) { done(new LeaderboardPage { error = r.status == 0 ? "No connection." : "The ranking could not be read." }); return; }
                var page = new LeaderboardPage { players = reply.players, entries = reply.entries.ConvertAll(Entry) };
                if (reply.me != null && reply.me.rank > 0) page.me = Entry(reply.me);
                done(page);
            });
        }

        private static LeaderboardEntry Entry(EntryRow e) => new LeaderboardEntry
        {
            rank = e.rank, playerId = e.id, displayName = e.username, classId = e.class_id, level = e.level,
            titleId = e.title_id, bannerId = e.banner_id, value = e.value, isMe = e.is_me
        };
    }
}
