using System;
using System.Collections.Generic;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>
    /// Farthest or longest run, by period, with another player's card, the player's own records and rewards for the
    /// period that just ended. Without a server or an account it shows this phone's runs only and gives them no rank.
    /// </summary>
    public class LeaderboardScreen : MonoBehaviour
    {
        private const float HeaderHeight = 646f, RowHeight = 120f, Gap = 16f;
        private const int Rows = 50, You = 4;
        private static readonly LeaderboardScope[] Scopes = { LeaderboardScope.Daily, LeaderboardScope.Weekly, LeaderboardScope.Season, LeaderboardScope.AllTime };

        private MetaUIManager host;
        private RectTransform header, viewport, content, list, card, cardPanel, cardContent;
        private Text subtitle;
        private PixelTabs kinds, periods;
        private readonly HashSet<LeaderboardBoard> waiting = new HashSet<LeaderboardBoard>();
        private bool finished;
        private int request; // answers to older requests are ignored
        private float listHeight, topInset, bottomInset;

        public bool PlayerOpen => card.gameObject.activeSelf;
        /// <summary>The page on screen, or null while loading and on the You tab.</summary>
        public LeaderboardPage Shown { get; private set; }

        private GameProgress Progress => host.Progress;
        private RankingSystem Ranking => host.Progress.Ranking;
        private LeaderboardMetric Metric => (LeaderboardMetric)kinds.Current;

        public void Build(MetaUIManager owner)
        {
            host = owner;
            var art = PixelUI.Picture("Art", transform, 0, 0, 1080, 1080, PixelUI.Art("leaderboard") ?? PixelUI.Art("camp"));
            art.color = new Color(0.5f, 0.45f, 0.4f);
            PixelUI.FadeToPage(transform, 240, 600);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 600, 1080, 480), PixelUI.Page);
            content = PixelUI.Scroll("Scroll", transform, out viewport);

            header = PixelUI.Box("Header", transform, 0, 0, 1080, HeaderHeight);
            PixelText.Create("Title", header, 0, 170, 1080, 110, "LEADERBOARD", 13, PixelUI.Ink);
            subtitle = PixelUI.Label("Subtitle", header, 0, 292, 1080, 50, "", 32, PixelUI.Muted, TextAnchor.MiddleCenter, true);
            kinds = new PixelTabs(header, 370, new[] { "Farthest", "Longest" }, i => { host.PlayMove(); kinds.Select(i); Load(); });
            periods = new PixelTabs(header, 500, new[] { "Daily", "Weekly", "Season", "All", "You" }, i => { host.PlayMove(); periods.Select(i); finished = false; Load(); });
            kinds.Select(0);
            periods.Select(0);
            card = PixelUI.Dialog("PlayerCard", transform, 960, out cardPanel);
        }

        public void Open()
        {
            card.gameObject.SetActive(false);
            finished = false;
            waiting.Clear();
            Progress.SubmitScores();
            Load();
            CheckRewards();
        }

        // =====================================================================
        // Loading
        // =====================================================================

        private LeaderboardBoard Board() => finished
            ? Ranking.Finished(Metric, Scopes[periods.Current], Progress.Today)
            : Ranking.Board(Metric, Scopes[periods.Current], Progress.Today);

        private void Load()
        {
            Shown = null;
            int mine = ++request;
            ShowDots();
            content.anchoredPosition = Vector2.zero;
            var service = Progress.Leaderboard;
            subtitle.text = Subtitle();
            NewList();
            if (periods.Current == You) { BuildYou(); return; }

            var state = host.Accounts.State;
            if (state == AccountState.LoggedOut || state == AccountState.NeedsUsername)
            {
                Message(state == AccountState.LoggedOut ? "Log in to see how far others ran\nand to rank your own runs." : "Choose a name to join the ranking.",
                    "LeaderboardLogin", state == AccountState.LoggedOut ? "LOG IN" : "CHOOSE NAME", host.ShowAccount);
                return;
            }
            Message("Loading...", null, null, null);
            var board = Board();
            service.Fetch(board, Rows, page =>
            {
                if (this == null || mine != request) return;
                Shown = page;
                NewList();
                if (page.error != "") Message(page.error, "Retry", "TRY AGAIN", Load);
                else BuildPage(board, page);
            });
        }

        private string Subtitle()
        {
            switch (host.Accounts.State)
            {
                case AccountState.NotConfigured: return "Not online yet. Only your own runs are shown.";
                case AccountState.LoggedIn: return host.SaveBelongsToAnotherAccount ? "This phone's runs belong to another account." : "Your best run counts.";
                default: return "";
            }
        }

        /// <summary>Looks for unclaimed rewards of finished periods the player ran in.</summary>
        private void CheckRewards()
        {
            var service = Progress.Leaderboard;
            if (!service.IsOnline || host.SaveBelongsToAnotherAccount) return;
            foreach (LeaderboardMetric metric in Enum.GetValues(typeof(LeaderboardMetric)))
                foreach (var scope in Scopes)
                {
                    if (scope == LeaderboardScope.AllTime) continue;
                    var board = Ranking.Finished(metric, scope, Progress.Today);
                    if (Ranking.IsClaimed(board) || Ranking.Best(board) <= 0) continue;
                    service.Fetch(board, 1, page =>
                    {
                        if (this == null || Ranking.Waiting(service, board, page, Progress.Today) == null) return;
                        waiting.Add(board);
                        ShowDots();
                    });
                }
        }

        private void ShowDots()
        {
            for (int i = 0; i < Scopes.Length; i++)
            {
                bool any = false;
                foreach (var b in waiting) any |= b.scope == Scopes[i];
                periods.SetDot(i, any);
            }
            for (int k = 0; k < 2; k++)
            {
                bool any = false;
                foreach (var b in waiting) any |= (int)b.metric == k && periods.Current != You && b.scope == Scopes[periods.Current];
                kinds.SetDot(k, any);
            }
        }

        // =====================================================================
        // Rows
        // =====================================================================

        private void BuildPage(LeaderboardBoard board, LeaderboardPage page)
        {
            float y = 0;
            if (board.scope != LeaderboardScope.AllTime)
            {
                PixelUI.Label("Period", list, 40, y, 560, 100, PeriodName(board), 36, PixelUI.Ink, outline: true);
                var other = PixelUI.Panel("OtherPeriod", list, 616, y, 440, 100, PixelUI.CardFill, PixelUI.PanelBorder);
                PixelUI.Label("Label", other, 0, 0, 440, 100, finished ? "Show current" : "Show " + Previous(board.scope), 34, PixelUI.Gold, TextAnchor.MiddleCenter);
                PixelUI.Button(other, () => { host.PlayMove(); finished = !finished; Load(); });
                y += 116;
            }
            var reward = host.SaveBelongsToAnotherAccount ? null : Ranking.Waiting(Progress.Leaderboard, board, page, Progress.Today);
            if (reward != null)
            {
                var claim = PixelUI.Panel("ClaimRank", list, 24, y, 1032, 150, PixelUI.GoldFill, PixelUI.Gold);
                PixelUI.Label("Text", claim, 40, 0, 620, 150, "You finished in place " + page.me.rank + "\n" + MetaUIManager.Describe(reward.rewards, Progress.Definitions), 36, PixelUI.Ink);
                PixelText.Create("Label", claim, 690, 0, 320, 150, "CLAIM", 8, PixelUI.Gold);
                PixelUI.Button(claim, () =>
                {
                    if (!host.ClaimRankReward(board, page)) return;
                    waiting.Remove(board);
                    Load();
                });
                y += 166;
            }
            if (page.entries.Count == 0)
            {
                PixelUI.Label("Empty", list, 60, y + 60, 960, 120, finished ? "Nobody ran in this period." : "No runs here yet. Yours can be the first.", 36, PixelUI.Muted, TextAnchor.MiddleCenter);
                y += 240;
            }
            bool listed = false;
            foreach (var e in page.entries) { listed |= e.isMe; y = BuildRow(e, board.metric, y); }
            if (page.me != null && !listed)
            {
                PixelUI.Label("Dots", list, 0, y, 1080, 40, "...", 36, PixelUI.Muted, TextAnchor.MiddleCenter);
                y = BuildRow(page.me, board.metric, y + 50);
            }
            Finish(y);
        }

        private float BuildRow(LeaderboardEntry e, LeaderboardMetric metric, float y)
        {
            bool ranked = Progress.Leaderboard.IsOnline, top = ranked && e.rank <= 3;
            var row = PixelUI.Panel(e.isMe ? "Rank_Me" : "Rank_" + e.playerId, list, 24, y, 1032, RowHeight, e.isMe ? PixelUI.GoldFill : PixelUI.PanelFill, top || e.isMe ? PixelUI.Gold : PixelUI.PanelBorder);
            PixelText.Create("Place", row, 10, 0, 134, RowHeight, ranked ? e.rank.ToString() : "-", e.rank > 999 ? 4 : 7, top ? PixelUI.Gold : PixelUI.Muted);
            PixelUI.Icon("avatar", row, 150, 24, 72);
            PlayerText("Name", row, 250, 14, 480, 54, e.displayName, 38, PixelUI.Ink, TextAnchor.MiddleLeft);
            PixelUI.Label("Level", row, 250, 66, 480, 40, "Level " + e.level + " " + ClassName(e), 26, PixelUI.Muted);
            PixelUI.Label("Score", row, 736, 0, 260, RowHeight, Score(e.value, metric), 38, PixelUI.Ink, TextAnchor.MiddleRight);
            PixelUI.Button(row, () => { host.PlayMove(); ShowPlayer(e, metric); });
            return y + RowHeight + Gap;
        }

        /// <summary>Text another player chose: never read as markup, and shrunk to fit.</summary>
        private static void PlayerText(string name, Transform parent, float x, float y, float w, float h, string text, int size, Color color, TextAnchor anchor)
        {
            var label = PixelUI.Label(name, parent, x, y, w, h, "", size, color, anchor);
            label.supportRichText = false;
            label.text = text;
            QuestScreen.FitOneLine(label);
        }

        private string ClassName(LeaderboardEntry e) => Progress.Definitions.Class(e.classId)?.displayName ?? "";

        private static string Score(int value, LeaderboardMetric metric) => metric == LeaderboardMetric.FarthestRun ? RunScreen.Km(value) + " km" : RunScreen.FormatTime(value);

        private string PeriodName(LeaderboardBoard board)
        {
            if (!finished) return board.scope == LeaderboardScope.Daily ? "Today" : board.scope == LeaderboardScope.Weekly ? "This week" : "This season";
            string s = Previous(board.scope);
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        private static string Previous(LeaderboardScope scope) => scope == LeaderboardScope.Daily ? "yesterday" : scope == LeaderboardScope.Weekly ? "last week" : "last season";

        // =====================================================================
        // You
        // =====================================================================

        private void BuildYou()
        {
            string[] units = { "best today", "best this week", "best this season", "best ever" }, icons = { "clock", "scroll", "flag", "crown" };
            for (int i = 0; i < Scopes.Length; i++)
            {
                int best = Ranking.Best(Ranking.Board(Metric, Scopes[i], Progress.Today));
                PixelUI.StatCard(list, 40 + i % 2 * 514, i / 2 * 164, icons[i], best > 0 ? Score(best, Metric) : "-", units[i]);
            }
            float y = 344;
            PixelUI.Label("Rule", list, 60, y, 960, 90, Metric == LeaderboardMetric.FarthestRun ? "Your farthest run counts, not the total of the day." : "Only the time you were moving counts.", 32, PixelUI.Muted, TextAnchor.MiddleCenter);
            y += 110;
            var rewards = Progress.Definitions.rankRewards;
            var panel = PixelUI.Panel("RankRewards", list, 24, y, 1032, 184 + rewards.Count * 60, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Header", panel, 36, 32, 900, 48, "REWARDS", 5, PixelUI.Gold, 0f);
            for (int i = 0; i < rewards.Count; i++)
            {
                var r = rewards[i];
                PixelUI.Label("Place", panel, 36, 100 + i * 60, 560, 56, r.scope + (r.maxRank == 1 ? "  -  1st place" : "  -  top " + r.maxRank), 32, PixelUI.Ink);
                PixelUI.Label("Reward", panel, 560, 100 + i * 60, 436, 56, MetaUIManager.Describe(r.rewards, Progress.Definitions), 32, PixelUI.Gold, TextAnchor.MiddleRight);
            }
            PixelUI.Label("Note", panel, 36, 110 + rewards.Count * 60, 960, 50, "Paid when the period ends, with " + Progress.Definitions.rankRewardMinPlayers + " players or more.", 28, PixelUI.Muted);
            Finish(y + 200 + rewards.Count * 60);
        }

        // =====================================================================
        // Player card
        // =====================================================================

        private void ShowPlayer(LeaderboardEntry e, LeaderboardMetric metric)
        {
            card.gameObject.SetActive(true);
            if (cardContent != null)
            {
                cardContent.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(cardContent.gameObject);
            }
            cardContent = PixelUI.Box("Content", cardPanel, 0, 0, 960, 960);
            var defs = Progress.Definitions;
            var look = defs.Cosmetic(e.bannerId);
            var banner = PixelUI.Box("Banner", cardContent, 10, 10, 940, 400);
            banner.gameObject.AddComponent<RectMask2D>();
            CollectionScreen.Banner(banner, look != null && look.kind == CosmeticKind.Banner ? look : defs.cosmetics.Find(c => c.kind == CosmeticKind.Banner), 940, 400);
            var hero = PixelUI.Art(defs.Class(e.classId) != null ? e.classId : "");
            if (hero != null) PixelUI.Picture("Hero", cardContent, 310, 30, 340, 380, hero);
            PlayerText("Name", cardContent, 60, 430, 840, 76, e.displayName, 54, PixelUI.Ink, TextAnchor.MiddleCenter);
            var title = defs.Cosmetic(e.titleId);
            PixelUI.Label("PlayerTitle", cardContent, 60, 506, 840, 50, title != null && title.kind == CosmeticKind.Title ? title.displayName : "", 36, PixelUI.Gold, TextAnchor.MiddleCenter);
            PixelUI.Label("Level", cardContent, 60, 560, 840, 50, "Level " + e.level + " " + ClassName(e), 34, PixelUI.Muted, TextAnchor.MiddleCenter);
            PixelUI.Label("Score", cardContent, 60, 630, 840, 90, (metric == LeaderboardMetric.FarthestRun ? "Farthest run  " : "Longest run  ") + Score(e.value, metric), 44, PixelUI.Ink, TextAnchor.MiddleCenter);
            var close = PixelUI.Panel("ClosePlayer", cardContent, 80, 780, 800, 130, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelText.Create("Label", close, 0, 0, 800, 130, "CLOSE", 6, PixelUI.Muted);
            PixelUI.Button(close, () => { host.PlayMove(); card.gameObject.SetActive(false); });
        }

        // =====================================================================
        // Layout
        // =====================================================================

        private void NewList()
        {
            if (list != null)
            {
                list.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(list.gameObject);
            }
            list = PixelUI.Box("List", content, 0, 0, 1080, 100);
        }

        private void Message(string text, string button, string label, Action clicked)
        {
            PixelUI.Label("Message", list, 60, 80, 960, 160, text, 38, PixelUI.Muted, TextAnchor.MiddleCenter);
            if (button != null)
            {
                var b = PixelUI.Panel(button, list, 240, 270, 600, 130, PixelUI.GoldFill, PixelUI.Gold);
                PixelText.Create("Label", b, 0, 0, 600, 130, label, 7, PixelUI.Gold);
                PixelUI.Button(b, () => { host.PlayMove(); clicked(); });
            }
            Finish(420);
        }

        private void Finish(float height)
        {
            listHeight = height;
            Layout();
        }

        public void SetInsets(float top, float bottom)
        {
            topInset = top;
            bottomInset = bottom;
            PixelUI.SetTop(header, top);
            Layout();
        }

        private void Layout()
        {
            viewport.offsetMax = new Vector2(0, -(topInset + HeaderHeight));
            content.sizeDelta = new Vector2(0, listHeight + NavBar.Height + bottomInset);
        }
    }
}
