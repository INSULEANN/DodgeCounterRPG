using System;
using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.Meta
{
    /// <summary>The phone's notifications.</summary>
    public interface IReminderCenter
    {
        bool Works { get; }
        /// <summary>Shows the phone's question the first time. Later it only reports the answer.</summary>
        void Ask(Action<bool> done);
        /// <summary>Drops every waiting reminder and leaves these instead.</summary>
        void Replace(List<Reminder> reminders);
        /// <summary>Removes reminders already on the lock screen.</summary>
        void ClearShown();
    }

    /// <summary>Editor and PC.</summary>
    public sealed class NoReminders : IReminderCenter
    {
        public bool Works => false;
        public void Ask(Action<bool> done) => done(false);
        public void Replace(List<Reminder> reminders) { }
        public void ClearShown() { }
    }

    /// <summary>The player's choice (on/off, hour) and keeping the phone's reminders up to date with it.</summary>
    public sealed class ReminderService
    {
        public const string PrefOn = "dc.reminders", PrefHour = "dc.reminderHour", PrefAsked = "dc.reminderAsked", PrefAllowed = "dc.reminderAllowed";
        public static readonly int[] Hours = { 12, 17, 19, 21 };

        private readonly IReminderCenter center;
        private readonly GameProgress progress;
        private string sent;

        public ReminderService(IReminderCenter center, GameProgress progress)
        {
            this.center = center;
            this.progress = progress;
        }

        public bool Works => center.Works;
        public bool On => PlayerPrefs.GetInt(PrefOn, 1) == 1;
        public int Hour => PlayerPrefs.GetInt(PrefHour, 19);
        public bool Asked => PlayerPrefs.GetInt(PrefAsked, 0) == 1;
        public bool Allowed => PlayerPrefs.GetInt(PrefAllowed, 0) == 1;

        /// <summary>The phone's question means more once the player has a reward to come back for.</summary>
        public bool ShouldAsk => Works && On && !Asked && (progress.Profile.runs.Count > 0 || progress.Profile.claims.Count > 0);

        public void Ask(Action done = null)
        {
            if (!Works) return;
            PlayerPrefs.SetInt(PrefAsked, 1);
            center.Ask(allowed =>
            {
                PlayerPrefs.SetInt(PrefAllowed, allowed ? 1 : 0);
                PlayerPrefs.Save();
                sent = null;
                Refresh();
                done?.Invoke();
            });
        }

        public void SetOn(bool on, Action done = null)
        {
            PlayerPrefs.SetInt(PrefOn, on ? 1 : 0);
            if (on) Ask(done); // the answer may have changed in the phone's settings
            Refresh();
        }

        public void SetHour(int hour)
        {
            PlayerPrefs.SetInt(PrefHour, hour);
            Refresh();
        }

        /// <summary>Cheap to call often: the phone is only told about changes.</summary>
        public void Refresh()
        {
            if (!Works) return;
            var plan = On && Asked ? ReminderPlan.Create(progress, Hour) : new List<Reminder>();
            string key = "";
            foreach (var r in plan) key += r.at.Ticks + r.title + r.text + "\n";
            if (key == sent) return;
            sent = key;
            center.Replace(plan);
        }

        public void ClearShown() => center.ClearShown();
    }
}
