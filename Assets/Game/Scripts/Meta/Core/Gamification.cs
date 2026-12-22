using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    public struct QuestStatus
    {
        public QuestDefinition quest;
        public int progress;
        public bool complete;
        public bool claimed;
        public bool CanClaim => complete && !claimed;
        public float Fraction => quest.target <= 0 ? 1f : Math.Min(1f, (float)progress / quest.target);
    }

    /// <summary>
    /// Daily, weekly and season quests. Progress is always computed from the activity log, so it cannot drift from
    /// the recorded activity; only claims are saved. A new period resets a quest by itself.
    /// </summary>
    public sealed class QuestSystem
    {
        private readonly PlayerProfile profile;
        private readonly MetaDefinitions defs;
        private readonly ActivityLog log;
        private readonly CharacterSystem character;

        public event Action<QuestDefinition> Claimed;

        public QuestSystem(PlayerProfile profile, MetaDefinitions defs, ActivityLog log, CharacterSystem character)
        {
            this.profile = profile;
            this.defs = defs;
            this.log = log;
            this.character = character;
        }

        public List<QuestStatus> List(QuestPeriod period, int today)
        {
            var list = new List<QuestStatus>();
            foreach (var q in defs.quests) if (q.period == period) list.Add(Status(q, today));
            return list;
        }

        public QuestStatus Status(QuestDefinition q, int today)
        {
            int key = PeriodKey(q.period, today);
            int progress = log.Sum(q.metric, PeriodStart(q.period, today), today);
            return new QuestStatus
            {
                quest = q, progress = progress, complete = progress >= q.target,
                claimed = profile.claims.Exists(c => c.questId == q.id && c.periodKey == key)
            };
        }

        public bool Claim(string questId, int today)
        {
            var q = defs.Quest(questId);
            if (q == null || !Status(q, today).CanClaim) return false;
            profile.claims.Add(new QuestClaim { questId = q.id, periodKey = PeriodKey(q.period, today) });
            // The bonus chest counts the other daily quests, never itself.
            if (q.period == QuestPeriod.Daily && q.metric != ActivityMetric.QuestsClaimed) log.Day(today).questsClaimed++;
            character.Grant(q.rewards);
            Claimed?.Invoke(q);
            return true;
        }

        /// <summary>The unfinished daily quest closest to completion ("Next Move" on the camp screen).</summary>
        public bool TryGetNextMove(int today, out QuestStatus next)
        {
            next = default;
            bool found = false;
            foreach (var s in List(QuestPeriod.Daily, today))
            {
                if (s.complete || s.quest.metric == ActivityMetric.QuestsClaimed) continue;
                if (found && s.Fraction <= next.Fraction) continue;
                next = s;
                found = true;
            }
            return found;
        }

        private int PeriodKey(QuestPeriod p, int today)
        {
            switch (p)
            {
                case QuestPeriod.Daily: return today;
                case QuestPeriod.Weekly: return GameCalendar.Week(today);
                default: return GameCalendar.Season(today, profile.seasonStartDay, defs.seasonLengthDays);
            }
        }

        private int PeriodStart(QuestPeriod p, int today)
        {
            switch (p)
            {
                case QuestPeriod.Daily: return today;
                case QuestPeriod.Weekly: return GameCalendar.WeekStart(today);
                default: return GameCalendar.SeasonStart(today, profile.seasonStartDay, defs.seasonLengthDays);
            }
        }
    }

    /// <summary>Consecutive days that reached the daily step goal.</summary>
    public sealed class StreakSystem
    {
        private readonly PlayerProfile profile;
        private readonly MetaDefinitions defs;
        private readonly ActivityLog log;

        public StreakSystem(PlayerProfile profile, MetaDefinitions defs, ActivityLog log)
        {
            this.profile = profile;
            this.defs = defs;
            this.log = log;
        }

        /// <summary>Call after activity changes. Returns true when today was just added to the streak.</summary>
        public bool Refresh(int today)
        {
            if (profile.streakLastDay >= today || log.Day(today).steps < defs.streakDailySteps) return false;
            profile.streakCount = profile.streakLastDay == today - 1 ? profile.streakCount + 1 : 1;
            profile.streakLastDay = today;
            profile.streakBest = Math.Max(profile.streakBest, profile.streakCount);
            return true;
        }

        /// <summary>Streak to display: still alive today if yesterday counted, otherwise 0.</summary>
        public int Current(int today) => profile.streakLastDay >= today - 1 ? profile.streakCount : 0;
    }

    /// <summary>Story beats unlocked by level, total steps and defeated bosses.</summary>
    public sealed class NarrativeSystem
    {
        private readonly PlayerProfile profile;
        private readonly MetaDefinitions defs;
        private readonly ActivityLog log;

        public event Action<NarrativeBeat> BeatUnlocked;

        public NarrativeSystem(PlayerProfile profile, MetaDefinitions defs, ActivityLog log)
        {
            this.profile = profile;
            this.defs = defs;
            this.log = log;
        }

        public void Refresh()
        {
            if (!profile.HasCharacter) return;
            foreach (var beat in defs.narrative)
            {
                if (profile.unlockedBeats.Contains(beat.id) || !IsMet(beat)) continue;
                profile.unlockedBeats.Add(beat.id);
                BeatUnlocked?.Invoke(beat);
            }
        }

        private bool IsMet(NarrativeBeat b)
        {
            switch (b.trigger)
            {
                case BeatTrigger.NewGame: return true;
                case BeatTrigger.Level: return profile.level >= b.threshold;
                case BeatTrigger.TotalSteps: return log.TotalSteps >= b.threshold;
                case BeatTrigger.BossDefeated: return profile.defeatedBosses.Contains(b.targetId);
            }
            return false;
        }
    }
}
