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
        public RunSession Run { get; }
        public StageSystem Stages { get; }
        public CosmeticSystem Cosmetics { get; }
        public RankingSystem Ranking { get; }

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
            Run = new RunSession(clock, profile.activeRun);
            Stages = new StageSystem(profile, definitions, Activity, Character);
            Cosmetics = new CosmeticSystem(profile, definitions, Activity);
            Ranking = new RankingSystem(profile, definitions, Character);
            Narrative = new NarrativeSystem(profile, definitions, Activity);
        }

        public DateTime Now => clock();
        public int Today => GameCalendar.Day(clock());

        public bool CreateCharacter(string name, string classId)
        {
            if (!Character.Create(name, classId)) return false;
            AfterChange();
            return true;
        }

        public void AddActivity(ActivitySample sample)
        {
            Record(Today, sample);
        }

        private void Record(int day, ActivitySample sample)
        {
            if (sample.IsEmpty) return;
            double calories = CalorieModel.Estimate(Profile.body, sample);
            Activity.Add(day, sample, calories);
            Run.Add(sample, calories);
            Streak.Refresh(day);
            AfterChange();
        }

        /// <summary>How many of the phone's steps for this day are not counted yet.</summary>
        public int MissingSteps(int day, int phoneSteps) => phoneSteps <= 0 ? 0 : Math.Max(0, phoneSteps - Activity.Day(day).steps);

        /// <summary>Raises a day to the phone's own totals. Safe to repeat.</summary>
        public void SyncDay(int day, int phoneSteps, double phoneMeters, double activeSeconds)
        {
            if (phoneSteps <= 0) return;
            Record(day, new ActivitySample
            {
                steps = MissingSteps(day, phoneSteps),
                distanceMeters = Math.Max(0, phoneMeters - Activity.Day(day).distanceMeters),
                activeSeconds = activeSeconds
            });
        }

        /// <summary>For calories from now on; earlier days keep their estimate.</summary>
        public void SetBody(BodyData body)
        {
            Profile.body = body ?? new BodyData();
            AfterChange();
        }

        /// <summary>Ends the run. It is kept only when steps were counted; saved tells which.</summary>
        public RunRecord FinishRun(out bool saved)
        {
            var run = Run.Finish(Today);
            saved = run != null && run.steps > 0;
            if (!saved) return run;
            Profile.runs.Add(run);
            AfterChange();
            return run;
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
            if (rewards != null) PayFight(rewards);
            AfterChange();
        }

        // One fight = one try at a stage, whatever number of enemies it has.
        private int paidFightDay = -1;
        private bool fightDecided;
        private readonly List<Reward> heldRewards = new List<Reward>();

        public int FightRewardsLeft => Math.Max(0, Definitions.dailyRewardedFights - Activity.Day(Today).rewardedFights);

        public void StartFight()
        {
            fightDecided = false;
            paidFightDay = -1;
            heldRewards.Clear();
        }

        /// <summary>The first enemy beaten uses up one of the day's paid fights. After the limit, rewards wait for a first clear.</summary>
        private void PayFight(IEnumerable<Reward> rewards)
        {
            if (!fightDecided)
            {
                fightDecided = true;
                if (FightRewardsLeft > 0)
                {
                    paidFightDay = Today;
                    Activity.Day(Today).rewardedFights++;
                }
            }
            if (paidFightDay >= 0) Character.Grant(rewards);
            else heldRewards.AddRange(rewards);
        }

        /// <summary>
        /// Pays the stage's reward the first time. Returns false when it was cleared before.
        /// A first clear always pays in full and does not use up a paid fight.
        /// </summary>
        public bool ClearStage(string stageId)
        {
            if (!Stages.Clear(stageId)) return false;
            Character.Grant(heldRewards);
            if (paidFightDay >= 0) Activity.Day(paidFightDay).rewardedFights--;
            StartFight();
            AfterChange();
            return true;
        }

        /// <summary>Before the first fight. Saves from before the training existed skip it once a stage is cleared.</summary>
        public bool NeedsTraining => !Profile.trainingDone && Profile.clearedStages.Count == 0;

        public void FinishTraining()
        {
            Profile.trainingDone = true;
            AfterChange();
        }

        public bool ChooseCosmetic(string id)
        {
            if (!Cosmetics.Choose(id)) return false;
            AfterChange();
            return true;
        }

        /// <summary>Best runs and the public card. Sends only what changed.</summary>
        public void SubmitScores() => Ranking.Submit(Leaderboard, Today);

        public bool ClaimRankReward(LeaderboardBoard board, LeaderboardPage page)
        {
            if (!Ranking.Claim(Leaderboard, board, page, Today)) return false;
            AfterChange();
            return true;
        }

        /// <summary>Call after changing Character directly (stats, skills, items, shop).</summary>
        public void AfterChange()
        {
            Narrative.Refresh();
            Changed?.Invoke();
        }
    }
}
