using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    public struct Reminder
    {
        /// <summary>Local time.</summary>
        public DateTime at;
        public string title;
        public string text;
    }

    /// <summary>
    /// Which reminders to leave with the phone. They are written before the game closes and cannot look at the steps
    /// again, so the texts never claim how many steps the player has.
    /// At most one a day, none once today's goal is reached, and none after a few days away.
    /// </summary>
    public static class ReminderPlan
    {
        public const int DaysAhead = 3;

        public static List<Reminder> Create(GameProgress game, int hour)
        {
            var plan = new List<Reminder>();
            if (!game.Profile.HasCharacter) return plan;
            int today = game.Today;
            bool done = game.Activity.Day(today).steps >= game.Definitions.streakDailySteps;
            int streak = game.Streak.Current(today);
            string goal = game.Definitions.streakDailySteps.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " steps";
            for (int i = 0; i <= DaysAhead; i++)
            {
                var at = GameCalendar.Date(today + i).AddHours(hour);
                if (at <= game.Now || (i == 0 && done)) continue;
                // Whether the streak still lives is known for today, and for tomorrow once today counted.
                bool keeps = streak > 0 && (i == 0 || (i == 1 && done));
                plan.Add(new Reminder
                {
                    at = at,
                    title = keeps ? "Keep your " + streak + "-day streak" : i <= 1 ? "Today's steps" : "The road is waiting",
                    text = keeps ? "Reach " + goal + " today, then open the game to count them."
                        : i <= 1 ? "The daily goal is " + goal + ". Open the game to see how far you are."
                        : "A short walk is enough to start again."
                });
            }
            return plan;
        }
    }
}
