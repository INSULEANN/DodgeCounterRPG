using System;

namespace DodgeCounter.Meta
{
    /// <summary>Turns local dates into the period numbers used by quests, streaks and leaderboards.</summary>
    public static class GameCalendar
    {
        private static readonly DateTime Epoch = new DateTime(1970, 1, 1);

        public static int Day(DateTime local) => (int)(local.Date - Epoch).TotalDays;

        public static DateTime Date(int day) => Epoch.AddDays(day);

        /// <summary>Weeks start on Monday.</summary>
        public static int Week(int day) => (day + 3) / 7;

        public static int WeekStart(int day) => Week(day) * 7 - 3;

        public static int Season(int day, int seasonStartDay, int lengthDays) =>
            Math.Max(0, day - seasonStartDay) / Math.Max(1, lengthDays);

        public static int SeasonStart(int day, int seasonStartDay, int lengthDays) =>
            seasonStartDay + Season(day, seasonStartDay, lengthDays) * Math.Max(1, lengthDays);
    }
}
