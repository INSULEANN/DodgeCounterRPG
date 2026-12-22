using System;
using DodgeCounter.Combat;
using DodgeCounter.Data;
using DodgeCounter.Meta;
using DodgeCounter.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>
    /// Sound, fight difficulty, body data, the step source and reminders. Holds no values: each setting stays with its owner
    /// (MusicManager, AudioManager, DifficultyManager, ReminderService), which also remembers it.
    /// </summary>
    public class SettingsScreen : MonoBehaviour
    {
        private const float HeaderHeight = 370f, Gap = 24f;
        private static readonly string[] DifficultyNotes =
        {
            "Longer wind-ups, wide timing windows, gentle damage.",
            "The intended experience. Balanced windows and damage.",
            "Short wind-ups, narrow windows, longer combos."
        };

        private MetaUIManager host;
        private MusicManager music;
        private AudioManager sfx;
        private DifficultyManager difficulty;
        private RectTransform header, viewport, content, list;
        private float listHeight, topInset, bottomInset;

        public void Build(MetaUIManager owner, MusicManager musicManager, AudioManager audioManager, DifficultyManager difficultyManager)
        {
            host = owner;
            music = musicManager;
            sfx = audioManager;
            difficulty = difficultyManager;
            var art = PixelUI.Picture("Art", transform, 0, 0, 1080, 1080, PixelUI.Art("camp"));
            art.color = new Color(0.35f, 0.35f, 0.4f);
            PixelUI.FadeToPage(transform, 200, 600);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 600, 1080, 480), PixelUI.Page);
            content = PixelUI.Scroll("Scroll", transform, out viewport);

            header = PixelUI.Box("Header", transform, 0, 0, 1080, HeaderHeight);
            host.BuildBack(header, host.CloseSettings);
            PixelText.Create("Title", header, 0, 190, 1080, 110, "SETTINGS", 13, PixelUI.Ink);
        }

        public void Open()
        {
            Rebuild();
            content.anchoredPosition = Vector2.zero;
        }

        private void Rebuild()
        {
            if (list != null)
            {
                list.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(list.gameObject);
            }
            list = PixelUI.Box("List", content, 0, 0, 1080, 100);

            var sound = Section("SOUND", 0, 330);
            Switch(sound, "Music", 104, !music.Muted, music.ToggleMute);
            Switch(sound, "Sound effects", 210, !sfx.Muted, sfx.ToggleMute);
            float y = 330 + Gap;

            var fight = Section("COMBAT", y, 600);
            PixelUI.Label("DifficultyLabel", fight, 36, 96, 960, 50, "Difficulty", 34, PixelUI.Ink);
            var names = new string[difficulty.PresetCount];
            for (int i = 0; i < names.Length; i++) names[i] = difficulty.PresetName(i);
            Choice(fight, "Difficulty_", 152, names, difficulty.Index, difficulty.Apply);
            if (difficulty.Index < DifficultyNotes.Length)
                PixelUI.Label("DifficultyNote", fight, 36, 262, 960, 50, DifficultyNotes[difficulty.Index], 28, PixelUI.Muted);
            PixelUI.Label("HintLabel", fight, 36, 336, 960, 50, "Dodge direction hints", 34, PixelUI.Ink);
            Choice(fight, "Hints_", 392, Enum.GetNames(typeof(IndicatorMode)), (int)difficulty.Indicators, i => difficulty.SetIndicators((IndicatorMode)i));
            PixelUI.Label("HintNote", fight, 36, 502, 960, 50, "Used from the next fight on.", 28, PixelUI.Muted);
            y += 600 + Gap;

            var body = Section("BODY", y, 210);
            var b = host.Progress.Profile.body;
            PixelUI.Label("Values", body, 36, 100, 690, 84, b.IsComplete ? b.age + " years,  " + BodyScreen.Number(b.weightKg) + " kg,  " + BodyScreen.Number(b.heightCm) + " cm" : "Not set. Calories use an average.", 32, PixelUI.Ink);
            var edit = PixelUI.Panel("EditBodySettings", body, 768, 100, 240, 84, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", edit, 0, 0, 240, 84, "EDIT", 6, PixelUI.Gold);
            PixelUI.Button(edit, () => { host.PlayMove(); host.ShowBody(false); });
            y += 210 + Gap;

            var steps = Section("STEPS", y, 250);
            PixelUI.Label("Status", steps, 36, 96, 960, 50, host.SensorMessage, 32, PixelUI.Ink);
            PixelUI.Label("Note", steps, 36, 146, 960, 80, host.IsSimulated ? "On a phone the game uses its step counter."
                : host.CountsWhileLocked ? "Steps count with the screen off or the game closed." : "Keep the game open while you move, or steps are missed.", 28, PixelUI.Muted);
            y += 250 + Gap;

            var reminders = host.Reminders;
            var daily = Section("REMINDERS", y, 440);
            Switch(daily, "Daily reminder", 104, reminders.On, () => reminders.SetOn(!reminders.On, () => { if (isActiveAndEnabled) Rebuild(); }));
            PixelUI.Label("HourLabel", daily, 36, 206, 960, 50, "Time", 34, PixelUI.Ink);
            Choice(daily, "ReminderHour_", 258, Array.ConvertAll(ReminderService.Hours, h => h + ":00"), Array.IndexOf(ReminderService.Hours, reminders.Hour), i => reminders.SetHour(ReminderService.Hours[i]));
            PixelUI.Label("ReminderNote", daily, 36, 370, 960, 50, !reminders.Works ? "Reminders appear on a phone only."
                : reminders.On && reminders.Asked && !reminders.Allowed ? "Blocked. Allow notifications in the phone's settings."
                : "At most one a day, only while the step goal is open.", 28, PixelUI.Muted);
            y += 440 + Gap;

            var account = Section("ACCOUNT", y, 210);
            var state = host.Accounts.State;
            bool inside = state == AccountState.LoggedIn;
            var who = PixelUI.Label("Status", account, 36, 100, 690, 84, "", 32, PixelUI.Ink);
            who.supportRichText = false;
            who.text = inside ? "Logged in as " + host.Accounts.Username : state == AccountState.NotConfigured ? "Not connected yet. No account needed."
                : state == AccountState.NeedsUsername ? "Choose a name to join the ranking." : "Only needed for the leaderboard.";
            var login = PixelUI.Panel("OpenAccount", account, 768, 100, 240, 84, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelText.Create("Label", login, 0, 0, 240, 84, inside ? "OPEN" : "LOG IN", 5, PixelUI.Muted);
            PixelUI.Button(login, () => { host.PlayMove(); host.ShowAccount(); });
            y += 210 + Gap;

            PixelUI.Label("Version", list, 60, y, 960, 60, "Version " + Application.version + "   -   Your character is saved on this device only.", 28, PixelUI.Muted, TextAnchor.MiddleCenter);
            listHeight = y + 90;
            Layout();
        }

        private RectTransform Section(string title, float y, float height)
        {
            var panel = PixelUI.Panel("Section_" + title, list, 24, y, 1032, height, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Header", panel, 36, 32, 560, 48, title, 5, PixelUI.Gold, 0f);
            return panel;
        }

        private void Switch(RectTransform parent, string title, float y, bool on, Action toggle)
        {
            PixelUI.Label(title + "Label", parent, 36, y, 690, 84, title, 36, PixelUI.Ink);
            var b = PixelUI.Panel("Switch_" + title, parent, 768, y, 240, 84, on ? PixelUI.GoldFill : PixelUI.CardFill, on ? PixelUI.Gold : PixelUI.PanelBorder);
            PixelText.Create("Label", b, 0, 0, 240, 84, on ? "ON" : "OFF", 6, on ? PixelUI.Gold : PixelUI.Muted);
            PixelUI.Button(b, () => Change(toggle));
        }

        private void Choice(RectTransform parent, string prefix, float y, string[] names, int current, Action<int> pick)
        {
            float step = 984f / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                bool on = i == current;
                var b = PixelUI.Panel(prefix + names[i], parent, 24 + i * step, y, step - 12, 100, on ? PixelUI.GoldFill : PixelUI.CardFill, on ? PixelUI.Gold : PixelUI.PanelBorder);
                PixelText.Create("Label", b, 0, 0, step - 12, 100, names[i], 6, on ? PixelUI.Gold : PixelUI.Muted);
                PixelUI.Button(b, () => { if (index != current) Change(() => pick(index)); });
            }
        }

        private void Change(Action change)
        {
            change();
            PlayerPrefs.Save(); // phones may close the game without warning
            host.PlayMove();
            Rebuild();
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
