using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    /// <summary>
    /// The whole RPG layer behind one object. UI screens read from here and call these methods; nothing else needs
    /// to know how the systems depend on each other. The clock is injected so tests can move time.
    /// </summary>
    public sealed class GameProgress
    {
        private readonly Func<DateTime> clock;

        public PlayerProfile Profile { get; }
        public MetaDefinitions Definitions { get; }
        public ActivityLog Activity { get; }
        public CharacterSystem Character { get; }
        public QuestSystem Quests { get; }
        public StreakSystem Streak { get; }
        public NarrativeSystem Narrative { get; }
        public ILeaderboardService Leaderboard { get; }

        /// <summary>Raised after any change worth saving or redrawing.</summary>
        public event Action Changed;

        public GameProgress(PlayerProfile profile, MetaDefinitions definitions, ILeaderboardService leaderboard, Func<DateTime> clock)
        {
            Profile = profile;
            Definitions = definitions;
            Leaderboard = leaderboard;
            this.clock = clock;
            if (string.IsNullOrEmpty(profile.playerId)) profile.playerId = Guid.NewGuid().ToString("N");
            if (profile.seasonStartDay <= 0) profile.seasonStartDay = Today;

            Activity = new ActivityLog(profile);
            Character = new CharacterSystem(profile, definitions);
            Quests = new QuestSystem(profile, definitions, Activity, Character);
            Streak = new StreakSystem(profile, definitions, Activity);
            Narrative = new NarrativeSystem(profile, definitions, Activity);
        }

        public int Today => GameCalendar.Day(clock());

        public bool CreateCharacter(string name, string classId)
        {
            if (!Character.Create(name, classId)) return false;
            AfterChange();
            return true;
        }

        public void AddActivity(ActivitySample sample)
        {
            if (sample.IsEmpty) return;
            Activity.Add(Today, sample);
            Streak.Refresh(Today);
            AfterChange();
        }

        public bool ClaimQuest(string questId)
        {
            if (!Quests.Claim(questId, Today)) return false;
            AfterChange();
            return true;
        }

        public void RecordVictory(string enemyName, bool isBoss, IEnumerable<Reward> rewards)
        {
            Activity.Day(Today).battlesWon++;
            if (isBoss && !Profile.defeatedBosses.Contains(enemyName)) Profile.defeatedBosses.Add(enemyName);
            if (rewards != null) Character.Grant(rewards);
            AfterChange();
        }

        public void SubmitScores()
        {
            if (!Profile.HasCharacter) return;
            int today = Today;
            int season = GameCalendar.Season(today, Profile.seasonStartDay, Definitions.seasonLengthDays);
            int seasonStart = GameCalendar.SeasonStart(today, Profile.seasonStartDay, Definitions.seasonLengthDays);
            Leaderboard.Submit(LeaderboardScope.Daily, today, Entry(Activity.Day(today).steps));
            Leaderboard.Submit(LeaderboardScope.Season, season, Entry(Activity.Sum(ActivityMetric.Steps, seasonStart, today)));
            Leaderboard.Submit(LeaderboardScope.AllTime, 0, Entry(Activity.TotalSteps));
        }

        /// <summary>Call after changing Character directly (stats, skills, items, shop).</summary>
        public void AfterChange()
        {
            Narrative.Refresh();
            Changed?.Invoke();
        }

        private LeaderboardEntry Entry(int steps) =>
            new LeaderboardEntry { playerId = Profile.playerId, displayName = Profile.characterName, steps = steps };
    }
}
