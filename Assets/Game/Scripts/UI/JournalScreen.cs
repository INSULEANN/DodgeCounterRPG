using System;
using System.Collections.Generic;
using System.Globalization;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>What happened so far: the story read from MetaDefinitions.narrative, and the activity of each day.</summary>
    public class JournalScreen : MonoBehaviour
    {
        private const float HeaderHeight = 520f, Gap = 24f;
        private const int ChartDays = 7, ListedDays = 14;

        private MetaUIManager host;
        private RectTransform header, viewport, content, list;
        private PixelTabs tabs;
        private float listHeight, topInset, bottomInset;
        private int shownSteps, shownDay;
        private Canvas canvas;
        private float shownScale;

        public bool ShowsDays { get; private set; }
        private GameProgress Progress => host.Progress;

        public void Build(MetaUIManager owner)
        {
            host = owner;
            canvas = GetComponentInParent<Canvas>();
            var art = PixelUI.Picture("Art", transform, 0, 0, 1080, 1080, PixelUI.Art("journal") ?? PixelUI.Art("camp"));
            art.color = new Color(0.45f, 0.45f, 0.55f);
            PixelUI.FadeToPage(transform, 240, 600);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 600, 1080, 480), PixelUI.Page);
            content = PixelUI.Scroll("Scroll", transform, out viewport);

            header = PixelUI.Box("Header", transform, 0, 0, 1080, HeaderHeight);
            host.BuildBack(header, host.ShowCamp);
            PixelText.Create("Title", header, 0, 170, 1080, 110, "JOURNAL", 13, PixelUI.Ink);
            PixelUI.Label("Subtitle", header, 0, 292, 1080, 50, "Your story and your days on the road.", 32, PixelUI.Muted, TextAnchor.MiddleCenter, true);
            tabs = new PixelTabs(header, 370, new[] { "Story", "Days" }, i => { host.PlayMove(); Open(i == 1); });
        }

        public void Open(bool days)
        {
            ShowsDays = days;
            tabs.Select(days ? 1 : 0);
            Rebuild();
            content.anchoredPosition = Vector2.zero;
        }

        /// <summary>Redraws only when today's steps or the date changed.</summary>
        public void Refresh()
        {
            if (shownSteps != Progress.Activity.TotalSteps || shownDay != Progress.Today) Rebuild();
        }

        /// <summary>Lines break differently at another screen size, so the story cards are measured again.</summary>
        private void LateUpdate()
        {
            if (list != null && canvas.scaleFactor != shownScale) Rebuild();
        }

        private void Rebuild()
        {
            shownScale = canvas.scaleFactor;
            shownSteps = Progress.Activity.TotalSteps;
            shownDay = Progress.Today;
            if (list != null)
            {
                list.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(list.gameObject);
            }
            list = PixelUI.Box("List", content, 0, 0, 1080, 100);
            listHeight = ShowsDays ? BuildDays() : BuildStory();
            Layout();
        }

        private float BuildStory()
        {
            float y = 0f;
            foreach (var beat in Progress.Definitions.narrative)
            {
                bool open = Progress.Profile.unlockedBeats.Contains(beat.id);
                Text text = null;
                float height = 170f;
                if (open)
                {
                    text = PixelUI.Label("Text", list, 188, y + 96, 830, 60, beat.text, 34, PixelUI.Ink, TextAnchor.UpperLeft);
                    height = Mathf.Max(height, Mathf.Ceil(text.preferredHeight) + 136f); // the card grows with the story
                }
                var card = PixelUI.Panel("Beat_" + beat.id, list, 24, y, 1032, height, PixelUI.PanelFill, open ? PixelUI.Gold : PixelUI.PanelBorder);
                PixelUI.Icon(open ? "book" : "lock", card, 36, 41, 88);
                PixelUI.Label("Title", card, 164, 30, 830, 60, beat.title, 42, open ? PixelUI.Gold : PixelUI.Muted);
                if (open)
                    text.transform.parent.SetAsLastSibling(); // drawn over the card
                else PixelUI.Label("Need", card, 164, 92, 830, 46, Need(beat, Progress), 30, PixelUI.Muted);
                y += height + Gap;
            }
            return y;
        }

        private float BuildDays()
        {
            var records = new Dictionary<int, DayRecord>();
            foreach (var d in Progress.Profile.days) records[d.day] = d;

            int goal = Progress.Definitions.streakDailySteps, most = goal, total = 0;
            for (int i = 0; i < ChartDays; i++)
                if (records.TryGetValue(shownDay - i, out var r)) { most = Mathf.Max(most, r.steps); total += r.steps; }

            const float chartTop = 170f, chartHeight = 260f;
            var chart = PixelUI.Panel("Chart", list, 24, 0, 1032, 540, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Header", chart, 36, 32, 560, 48, "LAST 7 DAYS", 5, PixelUI.Ink, 0f);
            PixelUI.Label("Total", chart, 560, 28, 436, 56, total.ToString("N0") + " steps", 30, PixelUI.Muted, TextAnchor.MiddleRight);
            for (int i = 0; i < ChartDays; i++)
            {
                int day = shownDay - (ChartDays - 1 - i);
                int steps = records.TryGetValue(day, out var r) ? r.steps : 0;
                float x = 40 + i * 136, h = Mathf.Round(chartHeight * steps / most);
                UIFactory.Image("Bar", PixelUI.Box("Bar" + i, chart, x + 28, chartTop + chartHeight - Mathf.Max(h, 6), 80, Mathf.Max(h, 6)),
                    steps == 0 ? PixelUI.Track : steps >= goal ? PixelUI.Green : PixelUI.Orange);
                PixelUI.Label("Steps", chart, x, chartTop + chartHeight - h - 48, 136, 40, steps > 0 ? Short(steps) : "", 28, PixelUI.Ink, TextAnchor.MiddleCenter);
                PixelUI.Label("Day", chart, x, chartTop + chartHeight + 10, 136, 40, day == shownDay ? "Today" : Format(day, "ddd"), 28,
                    day == shownDay ? PixelUI.Gold : PixelUI.Muted, TextAnchor.MiddleCenter);
            }
            PixelUI.Label("Goal", chart, 36, 484, 960, 40, "Green: " + goal.ToString("N0") + " steps or more, the streak goal", 27, PixelUI.Muted, TextAnchor.MiddleCenter);

            var days = Progress.Profile.days.FindAll(d => d.steps > 0 || d.battlesWon > 0 || d.questsClaimed > 0);
            days.Sort((a, b) => b.day.CompareTo(a.day));
            float y = 540 + Gap;
            for (int i = 0; i < days.Count && i < ListedDays; i++)
            {
                var d = days[i];
                var card = PixelUI.Panel("Day_" + d.day, list, 24, y, 1032, 170, PixelUI.PanelFill, PixelUI.PanelBorder);
                PixelUI.Label("Date", card, 36, 24, 460, 60, d.day == shownDay ? "Today" : Format(d.day, "ddd d MMM"), 38, PixelUI.Ink);
                PixelUI.Label("Steps", card, 496, 24, 500, 60, d.steps.ToString("N0") + " steps", 38, d.steps >= goal ? PixelUI.Green : PixelUI.Ink, TextAnchor.MiddleRight);
                PixelUI.Label("Move", card, 36, 92, 560, 50, RunScreen.Km(d.distanceMeters) + " km   " + (int)(d.activeSeconds / 60) + " min   " + (int)d.calories + " kcal (est.)", 29, PixelUI.Muted);
                PixelUI.Label("Game", card, 596, 92, 400, 50, Count(d.questsClaimed, "quest") + "   " + Count(d.battlesWon, "win"), 29, PixelUI.Muted, TextAnchor.MiddleRight);
                y += 170 + Gap;
            }
            if (days.Count == 0)
            {
                PixelUI.Label("Empty", list, 60, y + 20, 960, 100, "Nothing here yet. Your first walk starts the log.", 34, PixelUI.Muted, TextAnchor.MiddleCenter);
                y += 140;
            }
            return y;
        }

        /// <summary>What unlocks a story beat, with the progress so far.</summary>
        public static string Need(NarrativeBeat beat, GameProgress progress)
        {
            switch (beat.trigger)
            {
                case BeatTrigger.Level: return "Reach level " + beat.threshold;
                case BeatTrigger.TotalSteps: return progress.Activity.TotalSteps.ToString("N0") + " / " + beat.threshold.ToString("N0") + " steps in total";
                case BeatTrigger.BossDefeated: return "Defeat " + beat.targetId;
                default: return "";
            }
        }

        private static string Count(int n, string noun) => n + " " + noun + (n == 1 ? "" : "s");
        private static string Format(int day, string format) => GameCalendar.Date(day).ToString(format, CultureInfo.InvariantCulture);
        private static string Short(int steps) => steps < 1000 ? steps.ToString() : (Math.Floor(steps / 100.0) / 10).ToString("0.#", CultureInfo.InvariantCulture) + "k";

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
