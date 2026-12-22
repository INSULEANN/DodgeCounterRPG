using System.Collections.Generic;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>
    /// The road ahead: story beats and fights in the order of MetaDefinitions.mapOrder. The rules are in NarrativeSystem and StageSystem.
    /// </summary>
    public class MapScreen : MonoBehaviour
    {
        private const float HeaderHeight = 370f, StopStep = 300f, StopSize = 170f;

        private class Stop
        {
            public string id, title;
            public NarrativeBeat beat;
            public StageDefinition stage; // a stop has one of the two
            public bool open, done;
        }

        private MetaUIManager host;
        private RectTransform header, viewport, content, list, dialog, dialogPanel, details;
        private readonly List<Stop> stops = new List<Stop>();
        private float listHeight, topInset, bottomInset;

        public bool DetailsOpen => dialog.gameObject.activeSelf;
        private GameProgress Progress => host.Progress;

        public void Build(MetaUIManager owner)
        {
            host = owner;
            var art = PixelUI.Picture("Art", transform, -130, 0, 1340, 838, PixelUI.Art("map") ?? PixelUI.Art("road"));
            art.color = new Color(0.6f, 0.6f, 0.65f);
            PixelUI.FadeToPage(transform, 200, 600);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 600, 1080, 240), PixelUI.Page);
            content = PixelUI.Scroll("Scroll", transform, out viewport);

            header = PixelUI.Box("Header", transform, 0, 0, 1080, HeaderHeight);
            host.BuildBack(header, host.ShowCamp);
            PixelText.Create("Title", header, 0, 170, 1080, 110, "MAP", 13, PixelUI.Ink);
            PixelUI.Label("Subtitle", header, 0, 292, 1080, 50, "Every step opens the road.", 32, PixelUI.Ink, TextAnchor.MiddleCenter, true);

            dialog = PixelUI.Dialog("Details", transform, 960, out dialogPanel);
        }

        public void Open()
        {
            CloseDetails();
            ReadStops();
            Rebuild();
            int next = Mathf.Max(0, stops.FindIndex(s => !s.done));
            content.anchoredPosition = new Vector2(0, Mathf.Max(0, next - 1) * StopStep); // the scroll area clamps it
        }

        private void ReadStops()
        {
            stops.Clear();
            foreach (var id in Progress.Definitions.mapOrder)
            {
                var stage = Progress.Definitions.Stage(id);
                var beat = Progress.Definitions.narrative.Find(b => b.id == id);
                if (stage != null) stops.Add(new Stop { id = id, title = stage.title, stage = stage, open = Progress.Stages.IsOpen(stage), done = Progress.Stages.IsCleared(id) });
                else if (beat != null)
                {
                    bool read = Progress.Profile.unlockedBeats.Contains(id);
                    stops.Add(new Stop { id = id, title = beat.title, beat = beat, open = read, done = read });
                }
            }
        }

        private void Rebuild()
        {
            Discard(list);
            list = PixelUI.Box("List", content, 0, 0, 1080, 100);
            for (int i = 0; i + 1 < stops.Count; i++) BuildRoad(i);
            for (int i = 0; i < stops.Count; i++) BuildStop(i);
            float y = 40 + stops.Count * StopStep;
            PixelUI.Label("More", list, 60, y, 960, 80, "The road goes on. More stages later.", 32, PixelUI.Muted, TextAnchor.MiddleCenter);
            listHeight = y + 110;
            Layout();
        }

        private static float StopX(int i) => i % 2 == 0 ? 90 : 820;

        private void BuildRoad(int i)
        {
            var from = new Vector2(StopX(i) + StopSize / 2, 40 + i * StopStep + StopSize / 2);
            var to = new Vector2(StopX(i + 1) + StopSize / 2, 40 + (i + 1) * StopStep + StopSize / 2);
            Color color = stops[i].done && stops[i + 1].open ? PixelUI.Gold : PixelUI.Track;
            const int dots = 16;
            for (int d = 3; d < dots - 4; d++) // ends before the next stop's text
            {
                Vector2 p = Vector2.Lerp(from, to, d / (float)dots);
                UIFactory.Image("Dot", PixelUI.Box("Road", list, Mathf.Round(p.x) - 9, Mathf.Round(p.y) + 20, 18, 18), color);
            }
        }

        private void BuildStop(int i)
        {
            var s = stops[i];
            bool left = i % 2 == 0;
            float x = StopX(i), y = 40 + i * StopStep;
            var node = PixelUI.Panel("Stop_" + s.id, list, x, y, StopSize, StopSize, s.open ? PixelUI.GoldFill : PixelUI.CardFill, s.open ? PixelUI.Gold : PixelUI.PanelBorder);
            PixelUI.Icon(!s.open ? "lock" : s.beat == null ? "swords" : "book", node, 37, 37, 96);
            PixelUI.Button(node, () => { host.PlayMove(); ShowDetails(s.id); });

            var anchor = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            float textX = left ? x + StopSize + 30 : x - 30 - 640;
            PixelUI.Label("Kind", list, textX, y + 10, 640, 40, s.beat == null ? "Battle" : "Story", 28, PixelUI.Muted, anchor, true);
            PixelUI.Label("Title", list, textX, y + 48, 640, 60, s.title, 44, s.open ? PixelUI.Ink : PixelUI.Muted, anchor, true);
            PixelUI.Label("State", list, textX, y + 108, 640, 44, !s.open ? Need(s) : s.beat != null ? "Tap to read" : s.done ? "Cleared. Tap to fight again" : "Tap to fight", 28,
                s.open ? PixelUI.Green : PixelUI.Muted, anchor, true);
        }

        /// <summary>What opens a locked stop, with the progress so far.</summary>
        private string Need(Stop s)
        {
            return s.stage != null ? Progress.Stages.Need(s.stage) : JournalScreen.Need(s.beat, Progress);
        }

        // =====================================================================
        // Details
        // =====================================================================

        public void ShowDetails(string stopId)
        {
            var s = stops.Find(x => x.id == stopId);
            if (s == null) return;
            dialog.gameObject.SetActive(true);
            Discard(details);
            details = PixelUI.Box("Content", dialogPanel, 0, 0, 960, 960);
            PixelUI.Icon(!s.open ? "lock" : s.beat == null ? "swords" : "book", details, 420, 44, 120);
            PixelUI.Label("Title", details, 60, 180, 840, 70, s.title, 50, PixelUI.Gold, TextAnchor.MiddleCenter);
            PixelUI.Label("Text", details, 80, 260, 800, 320, s.beat != null ? (s.open ? s.beat.text : "Locked\n" + Need(s)) : Fight(s), 36, PixelUI.Ink, TextAnchor.MiddleCenter);

            if (s.stage != null && s.open)
                Action("Fight", s.done ? "FIGHT AGAIN" : "FIGHT", () => host.EnterCombat(s.id));
            else if (!s.open && (s.stage != null ? Progress.Stages.NeedsSteps(s.stage) : s.beat.trigger != BeatTrigger.BossDefeated))
                Action("GoTrain", "TRAIN", host.ShowRun);
            var close = PixelUI.Panel("CloseDetails", details, 80, 790, 800, 120, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelText.Create("Label", close, 0, 0, 800, 120, "CLOSE", 6, PixelUI.Muted);
            PixelUI.Button(close, () => { host.PlayMove(); CloseDetails(); });
        }

        private string Fight(Stop s)
        {
            var stage = s.stage;
            string text = stage.text + "\n\n" + (stage.enemies.Count == 0 ? "All " + host.EnemyCount + " enemies in a row" : string.Join(", then ", stage.enemies)) + "\nRecommended level " + stage.level;
            if (!s.open) return text + "\n<color=#ACA392>Locked. " + Need(s) + "</color>";
            return text + "\n<color=#F3B24A>" + (s.done ? RewardsLeft(Progress) : "First win: " + MetaUIManager.Describe(stage.firstClear, Progress.Definitions)) + "</color>";
        }

        /// <summary>For a stage that was cleared before.</summary>
        public static string RewardsLeft(GameProgress progress)
        {
            int left = progress.FightRewardsLeft;
            return left > 0 ? "Paid replays left today: " + left + " of " + progress.Definitions.dailyRewardedFights : "No replay rewards left today. Walk to earn more.";
        }

        private void Action(string name, string label, System.Action clicked)
        {
            var b = PixelUI.Panel(name, details, 80, 610, 800, 150, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", b, 0, 0, 800, 150, label, 9, PixelUI.Gold);
            PixelUI.Button(b, clicked);
        }

        public void CloseDetails() => dialog.gameObject.SetActive(false);

        private static void Discard(RectTransform old)
        {
            if (old == null) return;
            old.gameObject.SetActive(false); // Destroy waits until the end of the frame
            Destroy(old.gameObject);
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
