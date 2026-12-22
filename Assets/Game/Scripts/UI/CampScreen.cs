using System.Collections.Generic;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>Home screen: hero, today's activity, Train / Combat, next move and progress tracks.</summary>
    public class CampScreen : MonoBehaviour
    {
        /// <summary>Scale of the calorie bar only; there is no calorie quest.</summary>
        private const int CalorieGoal = 600;

        /// <summary>A quest track shown as a line with one stop per tier.</summary>
        private class TrackView
        {
            public string trackId;
            public PixelBar line;
            public readonly List<RectTransform> stops = new List<RectTransform>();
            public RectTransform ready;
            public Text status;
        }

        private MetaUIManager host;
        private RectTransform content, page, trainButton, combatButton;
        private Text streak, coins, heroName, level, className, xp, nextLevel;
        private Text steps, minutes, calories, moveTitle, moveText, moveReward;
        private PixelBar xpBar, stepBar, minuteBar, calorieBar;
        private Image hero, combatIcon, combatLock;
        private PixelText combatLabel;
        private readonly List<TrackView> tracks = new List<TrackView>();
        private float contentHeight;

        private GameProgress Progress => host.Progress;

        public void Build(MetaUIManager owner)
        {
            host = owner;

            content = PixelUI.Scroll("Scroll", transform, out _);
            PixelUI.Picture("Camp", content, 0, 0, 1080, 1080, PixelUI.Art("camp"));
            PixelUI.FadeToPage(content, 720, 1080);

            page = PixelUI.Box("Page", content, 0, 0, 1080, 100);
            BuildHero();
            float y = BuildEnergy(930);
            y = BuildNextMove(y + 28);
            y = BuildTracks(y + 28);
            contentHeight = y + 28 + NavBar.Height;
        }

        // =====================================================================
        // Layout
        // =====================================================================

        private void BuildHero()
        {
            // Darkens the stall behind the name and level so the text stays readable.
            for (int i = 0; i < 10; i++)
                UIFactory.Image("Shade", PixelUI.Box("Shade" + i, page, i * 52, 290, 52, 460), new Color(0, 0, 0, 0.6f * (1f - i / 10f)));

            var pill = PixelUI.Panel("Streak", page, 24, 30, 400, 100, new Color32(64, 22, 18, 235), new Color32(160, 64, 52, 255));
            PixelUI.Icon("flame", pill, 26, 18, 62);
            streak = PixelUI.Label("Text", pill, 104, 0, 290, 100, "", 40, new Color32(255, 170, 150, 255));

            coins = host.BuildWallet(page);

            heroName = PixelUI.Label("Name", page, 40, 300, 800, 90, "", 62, PixelUI.Ink, outline: true);
            heroName.supportRichText = false;
            PixelUI.Label("LevelLabel", page, 40, 400, 300, 44, "Level", 34, PixelUI.Muted, outline: true);
            level = PixelUI.Label("Level", page, 40, 440, 300, 104, "", 92, PixelUI.Ink, outline: true);
            className = PixelUI.Label("Class", page, 40, 556, 400, 54, "", 42, PixelUI.Gold, outline: true);
            xp = PixelUI.Label("Xp", page, 40, 612, 420, 42, "", 30, PixelUI.Ink, outline: true);
            xpBar = PixelBar.Create("XpBar", page, 40, 662, 420, 22, PixelUI.Gold);
            nextLevel = PixelUI.Label("NextLevel", page, 40, 694, 420, 40, "", 28, PixelUI.Muted, outline: true);

            hero = PixelUI.Picture("Hero", page, 450, 400, 400, 450, null);

            string[] icons = { "avatar", "bag", "book" };
            string[] names = { "Avatar", "Inventory", "Journal" };
            for (int i = 0; i < 3; i++)
            {
                string title = names[i];
                var b = PixelUI.Panel(title, page, 872, 300 + i * 200, 184, 184, PixelUI.PanelFill, PixelUI.PanelBorder);
                PixelUI.Icon(icons[i], b, 52, 26, 80);
                PixelUI.Label("Text", b, 0, 120, 184, 40, title, 28, PixelUI.Ink, TextAnchor.MiddleCenter);
                PixelUI.Button(b, () =>
                {
                    host.PlayMove();
                    if (title == "Avatar") host.ShowProfile();
                    else if (title == "Journal") host.ShowJournal();
                    else host.ShowHero(HeroTab.Gear);
                });
            }

            var map = PixelUI.Panel("Map", page, 40, 756, 330, 128, PixelUI.PanelFill, PixelUI.Gold);
            PixelUI.Icon("map", map, 30, 24, 80);
            PixelText.Create("Label", map, 120, 0, 190, 128, "MAP", 7, PixelUI.Gold);
            PixelUI.Button(map, () => { host.PlayMove(); host.ShowMap(); });
        }

        private float BuildEnergy(float y)
        {
            const float height = 690;
            var panel = PixelUI.Panel("DailyEnergy", page, 24, y, 1032, height, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelUI.Icon("bolt", panel, 306, 34, 56);
            PixelText.Create("Header", panel, 370, 36, 400, 50, "DAILY ENERGY", 5, PixelUI.Ink, 0f);

            stepBar = BuildMeter(panel, 0, "boot", "Activity", "steps", PixelUI.Green, StepTicks(), out steps);
            minuteBar = BuildMeter(panel, 1, "clock", "Training", "active", PixelUI.Blue, new[] { (0f, "0m"), (1 / 3f, "20m"), (2 / 3f, "40m"), (1f, "60m") }, out minutes);
            calorieBar = BuildMeter(panel, 2, "food", "Calories", "burned (est.)", PixelUI.Orange, new[] { (0f, "0"), (0.5f, "300"), (1f, "600") }, out calories);

            trainButton = PixelUI.Panel("Train", panel, 36, 410, 470, 240, new Color32(188, 108, 26, 255), new Color32(246, 176, 84, 255));
            PixelUI.Icon("boot", trainButton, 36, 60, 120);
            PixelText.Create("Label", trainButton, 170, 0, 280, 240, "TRAIN", 7, PixelUI.Ink);
            PixelUI.Button(trainButton, host.ShowRun);

            combatButton = PixelUI.Panel("Combat", panel, 526, 410, 470, 240, new Color32(150, 30, 32, 255), new Color32(226, 90, 80, 255));
            combatIcon = PixelUI.Icon("swords", combatButton, 30, 60, 120);
            combatLock = PixelUI.Icon("lock", combatButton, 30, 60, 120);
            combatLabel = PixelText.Create("Label", combatButton, 160, 0, 300, 240, "COMBAT", 7, PixelUI.Ink);
            PixelUI.Button(combatButton, () => host.EnterCombat());
            return y + height;
        }

        private static (float, string)[] StepTicks() => new[] { (0f, "0"), (0.3f, "3k"), (0.6f, "6k"), (1f, "10k") };

        private static PixelBar BuildMeter(RectTransform panel, int column, string icon, string title, string unit, Color color, (float at, string text)[] ticks, out Text value)
        {
            float x = 36 + column * 330;
            const float w = 300;
            PixelUI.Icon(icon, panel, x + 46, 118, 46);
            PixelUI.Label("Title", panel, x + 104, 116, 200, 50, title, 32, PixelUI.Muted);
            value = PixelUI.Label("Value", panel, x, 172, w, 70, "", 52, PixelUI.Ink, TextAnchor.MiddleCenter);
            PixelUI.Label("Unit", panel, x, 240, w, 40, unit, 28, PixelUI.Muted, TextAnchor.MiddleCenter);
            var bar = PixelBar.Create("Bar", panel, x, 300, w, 22, color);
            foreach (var t in ticks)
            {
                var anchor = t.at <= 0f ? TextAnchor.MiddleLeft : t.at >= 1f ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
                float left = t.at <= 0f ? x : t.at >= 1f ? x + w - 80 : x + w * t.at - 40;
                PixelUI.Label("Tick", panel, left, 328, 80, 38, t.text, 26, PixelUI.Muted, anchor);
            }
            return bar;
        }

        private float BuildNextMove(float y)
        {
            const float height = 260;
            var panel = PixelUI.Panel("NextMove", page, 24, y, 1032, height, PixelUI.PanelFill, PixelUI.Gold);
            var frame = PixelUI.Box("RoadFrame", panel, 700, 8, 316, height - 16);
            frame.gameObject.AddComponent<RectMask2D>();
            PixelUI.Picture("Road", frame, -40, 0, 391, 244, PixelUI.Art("road"));
            var badge = PixelUI.Panel("Badge", panel, 30, 60, 140, 140, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelUI.Icon("scroll", badge, 26, 26, 88);
            PixelText.Create("Header", panel, 200, 34, 460, 40, "NEXT MOVE", 5, PixelUI.Gold, 0f);
            moveTitle = PixelUI.Label("Title", panel, 200, 82, 490, 52, "", 36, PixelUI.Ink);
            moveText = PixelUI.Label("Text", panel, 200, 132, 490, 44, "", 30, PixelUI.Muted);
            moveReward = PixelUI.Label("Reward", panel, 200, 184, 490, 44, "", 32, PixelUI.Gold);
            return y + height;
        }

        private float BuildTracks(float y)
        {
            const float cardHeight = 270;
            var panel = PixelUI.Panel("ProgressTracks", page, 24, y, 1032, 130 + 2 * (cardHeight + 20), PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Header", panel, 40, 40, 700, 50, "PROGRESS TRACKS", 5, PixelUI.Ink, 0f);
            BuildTrack(panel, 110, cardHeight, "exploration", "Exploration Track", "Take steps. Discover more.", "boot", PixelUI.Green, v => v % 1000 == 0 ? v / 1000 + "k" : v.ToString());
            BuildTrack(panel, 110 + cardHeight + 20, cardHeight, "training", "Training Track", "Keep moving. Get stronger.", "clock", PixelUI.Blue, v => v + "m");
            return y + 130 + 2 * (cardHeight + 20);
        }

        private void BuildTrack(RectTransform panel, float y, float height, string trackId, string title, string subtitle, string icon, Color color, System.Func<int, string> format)
        {
            var view = new TrackView { trackId = trackId };
            var card = PixelUI.Panel("Track_" + trackId, panel, 24, y, 984, height, PixelUI.CardFill, PixelUI.PanelBorder);
            var badge = PixelUI.Panel("Badge", card, 28, 64, 130, 130, PixelUI.PanelFill, PixelUI.Gold);
            PixelUI.Icon(icon, badge, 25, 25, 80);
            PixelUI.Label("Title", card, 190, 28, 500, 50, title, 38, PixelUI.Ink);
            PixelUI.Label("Subtitle", card, 190, 76, 500, 42, subtitle, 30, PixelUI.Muted);
            view.status = PixelUI.Label("Status", card, 660, 34, 290, 60, "", 30, PixelUI.Muted, TextAnchor.MiddleRight);
            view.ready = PixelUI.Panel("Ready_" + trackId, card, 730, 28, 226, 84, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", view.ready, 0, 0, 226, 84, "REWARD", 5, PixelUI.Gold);
            PixelUI.Button(view.ready, () => { host.PlayMove(); host.ShowQuests(); }); // rewards are claimed there

            const float left = 200, width = 700, lineY = 168;
            view.line = PixelBar.Create("Line", card, left, lineY, width, 12, color);
            var tiers = host.TrackQuests(trackId);
            for (int i = 0; i < tiers.Count; i++)
            {
                float x = left + width * (i + 1) / tiers.Count;
                view.stops.Add(PixelUI.Panel("Stop" + i, card, x - 22, lineY - 16, 44, 44, PixelUI.Track, PixelUI.Muted));
                PixelUI.Label("Tick" + i, card, x - 60, lineY + 34, 120, 40, format(tiers[i].quest.target), 28, PixelUI.Muted, TextAnchor.MiddleCenter);
            }
            tracks.Add(view);
        }

        // =====================================================================
        // Data
        // =====================================================================

        public void Refresh()
        {
            var profile = Progress.Profile;
            var character = Progress.Character;
            if (!profile.HasCharacter) return;
            int today = Progress.Today;
            var day = Progress.Activity.Day(today);

            streak.text = Progress.Streak.Current(today) + " day streak";
            coins.text = profile.coins.ToString("N0");
            heroName.text = profile.characterName;
            level.text = profile.level.ToString();
            className.text = character.Class.displayName;
            bool maxed = profile.level >= Progress.Definitions.maxLevel;
            int need = CharacterSystem.ExpToNext(profile.level);
            xp.text = maxed ? "MAX LEVEL" : profile.exp.ToString("N0") + " / " + need.ToString("N0") + " XP";
            xpBar.Set(maxed ? 1f : (float)profile.exp / need);
            nextLevel.text = maxed ? "" : "to Level " + (profile.level + 1);
            hero.sprite = PixelUI.Art(profile.classId);
            hero.enabled = hero.sprite != null;

            steps.text = day.steps.ToString("N0");
            stepBar.Set(day.steps / 10000f);
            int activeMinutes = (int)(day.activeSeconds / 60);
            minutes.text = activeMinutes + " min";
            minuteBar.Set(activeMinutes / 60f);
            calories.text = Mathf.FloorToInt((float)day.calories) + " kcal";
            calorieBar.Set((float)day.calories / CalorieGoal);

            bool unlocked = character.CombatUnlocked;
            PixelUI.Recolor(combatButton, unlocked ? new Color32(150, 30, 32, 255) : new Color32(52, 38, 36, 255), unlocked ? new Color32(226, 90, 80, 255) : new Color32(104, 84, 78, 255));
            combatIcon.enabled = unlocked;
            combatLock.enabled = !unlocked;
            combatLabel.SetText(unlocked ? "COMBAT" : "LV " + Progress.Definitions.combatUnlockLevel);
            combatLabel.SetColor(unlocked ? PixelUI.Ink : PixelUI.Muted);

            if (Progress.Quests.TryGetNextMove(today, out var next))
            {
                moveTitle.text = next.quest.title;
                moveText.text = Remaining(next);
                moveReward.text = MetaUIManager.Describe(next.quest.rewards, Progress.Definitions);
            }
            else
            {
                moveTitle.text = "All daily moves done";
                moveText.text = "New ones arrive tomorrow.";
                moveReward.text = "";
            }

            foreach (var t in tracks) RefreshTrack(t);
        }

        private static string Remaining(QuestStatus s)
        {
            string left = (s.quest.target - s.progress).ToString("N0");
            switch (s.quest.metric)
            {
                case ActivityMetric.Steps: return left + " more steps to go";
                case ActivityMetric.ActiveMinutes: return left + " more minutes to go";
                default: return left + " to go";
            }
        }

        private void RefreshTrack(TrackView view)
        {
            var tiers = host.TrackQuests(view.trackId);
            bool canClaim = false;
            int claimed = 0;
            float filled = 0f;
            int from = 0;
            for (int i = 0; i < tiers.Count; i++)
            {
                var s = tiers[i];
                canClaim |= s.CanClaim;
                if (s.claimed) claimed++;
                // Stops are evenly spaced, so each stretch fills on its own scale.
                filled += Mathf.Clamp01((float)(s.progress - from) / Mathf.Max(1, s.quest.target - from));
                from = s.quest.target;
                PixelUI.Recolor(view.stops[i], s.claimed ? PixelUI.Green : s.complete ? PixelUI.Gold : PixelUI.Track, s.complete ? PixelUI.Ink : PixelUI.Muted);
            }
            view.line.Set(tiers.Count == 0 ? 0f : filled / tiers.Count);
            view.ready.gameObject.SetActive(canClaim);
            view.status.text = canClaim ? "" : claimed + " / " + tiers.Count + " claimed";
        }

        public void SetInsets(float top, float bottom)
        {
            content.sizeDelta = new Vector2(0, contentHeight + top + bottom);
            PixelUI.SetTop(page, top);
        }

        public void ScrollToTop() => content.anchoredPosition = Vector2.zero;
    }
}
