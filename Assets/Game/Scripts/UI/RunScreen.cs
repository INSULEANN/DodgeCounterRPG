using System;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>
    /// TRAIN: get ready -> run -> STOP -> "Enough for today?" -> keep running or finish -> summary.
    /// The run itself is GameProgress.Run; this screen only shows it.
    /// </summary>
    public class RunScreen : MonoBehaviour
    {
        private const float RedrawSeconds = 0.2f;
        private const float DigitWidth = 118f;

        private MetaUIManager host;
        private RectTransform page, footer, back, start, stop, speed, pauseDialog, summary, claimButton;
        private Image hero;
        private Text status, distance, pace, steps, calories, goalText, pauseText, summaryText, rewardText;
        private PixelText title, speedLabel;
        private PixelBar goalBar;
        private readonly RectTransform[] digits = new RectTransform[8];
        private readonly PixelText[] digitGlyphs = new PixelText[8];
        private float redraw;
        private Vector2 heroHome;

        private GameProgress Progress => host.Progress;
        private RunSession Run => host.Progress.Run;
        public bool SummaryOpen => summary.gameObject.activeSelf;
        public bool PauseOpen => pauseDialog.gameObject.activeSelf;

        public void Build(MetaUIManager owner)
        {
            host = owner;

            PixelUI.Picture("Road", transform, -130, 0, 1340, 838, PixelUI.Art("road")).color = new Color(0.8f, 0.8f, 0.85f);
            PixelUI.FadeToPage(transform, 480, 840);

            page = PixelUI.Box("Page", transform, 0, 0, 1080, 1600);
            back = PixelUI.Panel("Back", page, 24, 30, 220, 100, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Label", back, 0, 0, 220, 100, "BACK", 5, PixelUI.Ink);
            PixelUI.Button(back, () => { host.PlayMove(); host.ShowCamp(); });
            speed = PixelUI.Panel("SimSpeed", page, 756, 30, 300, 100, PixelUI.PanelFill, PixelUI.PanelBorder);
            speedLabel = PixelText.Create("Label", speed, 0, 0, 300, 100, "", 5, PixelUI.Gold);
            PixelUI.Button(speed, host.CycleSimulatedSpeed);

            hero = PixelUI.Picture("Hero", page, 340, 250, 400, 450, null);
            heroHome = hero.rectTransform.anchoredPosition;
            title = PixelText.Create("Title", page, 0, 740, 1080, 60, "", 6, PixelUI.Gold);

            for (int i = 0; i < digits.Length; i++)
            {
                digitGlyphs[i] = PixelText.Create("Digit" + i, page, 0, 830, DigitWidth, 160, "", 20, PixelUI.Ink);
                digits[i] = (RectTransform)digitGlyphs[i].transform;
            }

            string[] names = { "Distance", "Pace", "Steps", "Calories" };
            string[] units = { "km", "min / km", "steps", "kcal (est.)" };
            string[] icons = { "flag", "clock", "boot", "food" };
            var values = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                var card = PixelUI.Panel(names[i], page, 24 + i % 2 * 526, 1030 + i / 2 * 184, 506, 166, PixelUI.PanelFill, PixelUI.PanelBorder);
                PixelUI.Icon(icons[i], card, 32, 45, 76);
                values[i] = PixelUI.Label("Value", card, 136, 24, 340, 74, "", 58, PixelUI.Ink);
                PixelUI.Label("Unit", card, 136, 98, 340, 42, units[i], 28, PixelUI.Muted);
            }
            distance = values[0];
            pace = values[1];
            steps = values[2];
            calories = values[3];

            var goal = PixelUI.Panel("Goal", page, 24, 1400, 1032, 126, PixelUI.PanelFill, PixelUI.PanelBorder);
            goalText = PixelUI.Label("Text", goal, 36, 16, 960, 50, "", 32, PixelUI.Ink);
            goalBar = PixelBar.Create("Bar", goal, 36, 78, 960, 22, PixelUI.Green);

            footer = UIFactory.Rect("Footer", transform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(1080, 340));
            status = PixelUI.Label("Status", footer, 40, 0, 1000, 80, "", 30, PixelUI.Muted, TextAnchor.MiddleCenter);
            start = PixelUI.Panel("Start", footer, 140, 90, 800, 200, new Color32(188, 108, 26, 255), new Color32(246, 176, 84, 255));
            PixelText.Create("Label", start, 0, 0, 800, 200, "START", 13, PixelUI.Ink);
            PixelUI.Button(start, () => host.StartRun());
            stop = PixelUI.Panel("Stop", footer, 140, 90, 800, 200, new Color32(150, 30, 32, 255), new Color32(226, 90, 80, 255));
            PixelText.Create("Label", stop, 0, 0, 800, 200, "STOP", 13, PixelUI.Ink);
            PixelUI.Button(stop, () => host.PauseRun());

            BuildPauseDialog();
            BuildSummary();
        }

        private void BuildPauseDialog()
        {
            pauseDialog = PixelUI.Dialog("PauseDialog", transform, 720, out var panel);
            PixelText.Create("Title", panel, 0, 60, 960, 70, "ENOUGH FOR TODAY?", 7, PixelUI.Gold);
            pauseText = PixelUI.Label("Text", panel, 40, 160, 880, 120, "", 40, PixelUI.Ink, TextAnchor.MiddleCenter);
            var keep = PixelUI.Panel("KeepRunning", panel, 80, 310, 800, 150, new Color32(188, 108, 26, 255), new Color32(246, 176, 84, 255));
            PixelText.Create("Label", keep, 0, 0, 800, 150, "KEEP RUNNING", 8, PixelUI.Ink);
            PixelUI.Button(keep, () => host.ResumeRun());
            var finish = PixelUI.Panel("Finish", panel, 80, 490, 800, 150, PixelUI.CardFill, PixelUI.Muted);
            PixelText.Create("Label", finish, 0, 0, 800, 150, "FINISH", 8, PixelUI.Ink);
            PixelUI.Button(finish, () => host.FinishRun());
        }

        private void BuildSummary()
        {
            summary = PixelUI.Dialog("Summary", transform, 980, out var panel);
            PixelText.Create("Title", panel, 0, 60, 960, 80, "RUN COMPLETE!", 9, PixelUI.Gold);
            summaryText = PixelUI.Label("Text", panel, 100, 180, 760, 300, "", 42, PixelUI.Ink);
            summaryText.lineSpacing = 1.25f;
            rewardText = PixelUI.Label("Reward", panel, 60, 500, 840, 90, "", 36, PixelUI.Green, TextAnchor.MiddleCenter);
            claimButton = PixelUI.Panel("SeeRewards", panel, 80, 610, 800, 140, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", claimButton, 0, 0, 800, 140, "SEE REWARDS", 8, PixelUI.Gold);
            PixelUI.Button(claimButton, () => { host.PlayMove(); host.ShowQuests(); });
            var camp = PixelUI.Panel("ToCamp", panel, 80, 780, 800, 140, PixelUI.CardFill, PixelUI.Muted);
            PixelText.Create("Label", camp, 0, 0, 800, 140, "BACK TO CAMP", 7, PixelUI.Ink);
            PixelUI.Button(camp, () => { host.PlayMove(); host.ShowCamp(); });
        }

        // =====================================================================
        // Data
        // =====================================================================

        public void Open()
        {
            summary.gameObject.SetActive(false);
            hero.sprite = PixelUI.Art(Progress.Profile.classId);
            hero.enabled = hero.sprite != null;
            Refresh();
        }

        public void ShowSummary(RunRecord run, bool saved, int newRewards)
        {
            Refresh();
            summaryText.text = Row("Time", FormatTime(run.seconds)) + "\n" + Row("Distance", Km(run.distanceMeters) + " km") + "\n" +
                               Row("Steps", run.steps.ToString("N0")) + "\n" + Row("Calories (est.)", Mathf.FloorToInt((float)run.calories) + " kcal");
            rewardText.color = newRewards > 0 ? PixelUI.Green : PixelUI.Muted;
            rewardText.text = !saved ? "No steps were counted, so this run was not saved."
                : newRewards > 0 ? newRewards + (newRewards == 1 ? " new quest reward is ready!" : " new quest rewards are ready!")
                : "Every step counts toward your next quest.";
            claimButton.gameObject.SetActive(host.AnyClaimable);
            summary.gameObject.SetActive(true);
        }

        private static string Row(string name, string value) => "<color=#ACA392>" + name + ":</color>  " + value;

        private void Update()
        {
            if (host == null) return;
            bool running = Run.State == RunState.Running;
            // A small bounce, in whole art pixels.
            float bounce = running ? Mathf.Round(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) * 4f) * 5f : 0f;
            hero.rectTransform.anchoredPosition = heroHome + Vector2.up * bounce;
            redraw += Time.unscaledDeltaTime;
            if (running && redraw >= RedrawSeconds) Refresh();
        }

        public void Refresh()
        {
            redraw = 0f;
            var state = Run.State;
            title.SetText(state == RunState.Running ? "RUNNING" : state == RunState.Paused ? "PAUSED" : "READY TO RUN");
            back.gameObject.SetActive(state == RunState.Idle);
            start.gameObject.SetActive(state == RunState.Idle);
            stop.gameObject.SetActive(state == RunState.Running);
            pauseDialog.gameObject.SetActive(state == RunState.Paused);
            speed.gameObject.SetActive(host.IsSimulated);
            speedLabel.SetText("SIM X" + host.SimulatedSpeed);
            status.text = state == RunState.Running ? (host.CountsWhileLocked ? "You can lock the phone. Your steps keep counting." : "Keep the game open and the screen on while you run.") : host.SensorMessage;

            bool idle = state == RunState.Idle;
            SetTimer(FormatTime(idle ? 0 : Run.Seconds));
            distance.text = Km(idle ? 0 : Run.DistanceMeters);
            pace.text = FormatPace(idle ? 0 : Run.SecondsPerKm);
            steps.text = (idle ? 0 : Run.Steps).ToString("N0");
            calories.text = Mathf.FloorToInt(idle ? 0f : (float)Run.Calories).ToString("N0");
            pauseText.text = FormatTime(Run.Seconds) + "   -   " + Km(Run.DistanceMeters) + " km\n" + Run.Steps.ToString("N0") + " steps";
            RefreshGoal();
        }

        /// <summary>Today's next step quest, counting every step of the day.</summary>
        private void RefreshGoal()
        {
            int today = Progress.Activity.Day(Progress.Today).steps, target = 0;
            foreach (var s in host.TrackQuests("exploration"))
            {
                target = s.quest.target;
                if (!s.complete) break;
            }
            goalBar.Set(target > 0 ? (float)today / target : 1f);
            goalText.text = today >= target ? "Today: " + today.ToString("N0") + " steps. All step quests done!"
                : "Today: " + today.ToString("N0") + " / " + target.ToString("N0") + " steps";
        }

        /// <summary>One sprite per digit: a sprite per second would never stop growing the text cache.</summary>
        private void SetTimer(string text)
        {
            float left = (1080f - text.Length * DigitWidth) / 2f;
            for (int i = 0; i < digits.Length; i++)
            {
                bool used = i < text.Length;
                digits[i].gameObject.SetActive(used);
                if (!used) continue;
                digits[i].offsetMin = new Vector2(left + i * DigitWidth, digits[i].offsetMin.y);
                digits[i].offsetMax = new Vector2(left + (i + 1) * DigitWidth, digits[i].offsetMax.y);
                digitGlyphs[i].SetText(text[i].ToString());
            }
        }

        public static string FormatTime(double seconds)
        {
            var t = TimeSpan.FromSeconds(Math.Floor(Math.Max(0, seconds)));
            return t.TotalHours >= 1 ? (int)t.TotalHours + ":" + t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00")
                : t.Minutes.ToString("00") + ":" + t.Seconds.ToString("00");
        }

        /// <summary>Slower than an hour per kilometre is standing still.</summary>
        public static string FormatPace(double secondsPerKm) =>
            secondsPerKm <= 0 || secondsPerKm >= 3600 ? "--:--" : FormatTime(secondsPerKm);

        public static string Km(double meters) => (Math.Floor(meters / 10) / 100).ToString("0.00");

        public void SetInsets(float top, float bottom)
        {
            PixelUI.SetTop(page, top);
            footer.offsetMin = new Vector2(0, bottom);
            footer.offsetMax = new Vector2(1080, bottom + 340);
        }
    }
}
